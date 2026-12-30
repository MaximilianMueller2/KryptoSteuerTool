using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Kraken;

/// <summary>
/// Kontobuch von Kraken als Datei (Documents → Export → „Ledgers“, CSV). Die Spalten heißen wie die Felder der Schnittstelle; deshalb entstehen daraus dieselben Buchungen
/// mit denselben Nummern (<see cref="KrakenApiImporter"/>). Annahmen: docs/04-importe.md.
/// </summary>
public sealed class KrakenCsvImporter : IImporter
{
    public const string SourceName = "kraken-csv";

    private static readonly string[] Needed = ["txid", "refid", "time", "type", "asset", "amount", "fee"];
    private static readonly string[] Copied = ["refid", "type", "subtype", "aclass", "asset", "amount", "fee"];
    private static readonly string[] TimeFormats = ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFFF", "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ"];

    public string Source => SourceName;
    public IReadOnlyList<SourceId> TwinsOf(string externalId) => [new(KrakenApiImporter.SourceName, externalId)];
    public AccountPreset Preset { get; } = new("Kraken", "Kraken", AccountType.Exchange, "IE");

    private static CsvRow? HeaderOf(IEnumerable<CsvRow> rows) => CsvTable.Header(rows, [.. Needed.Select(n => new[] { n })]);

    public bool CanHandle(ImportInput input) => HeaderOf(CsvReader.Read(input.Content)) is not null;

    public ImportFileNote? Describe(ImportInput input) =>
        CsvTable.Header(CsvReader.Read(input.Content), ["ordertxid"], ["pair"], ["vol"], ["cost"]) is null ? null
            : new("Übersicht der Käufe und Verkäufe von Kraken. Sie stehen auch im Kontobuch („Ledgers“).", false, CanHandle,
                "Diese Datei von Kraken enthält nur Käufe und Verkäufe. Erstelle den Export „Ledgers“, dort steht alles.");

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        var rows = CsvReader.Read(input.Content).ToList();
        if (HeaderOf(rows) is not { } header)
        {
            context.AddError(1, $"Spalten fehlen: {string.Join(", ", Needed)}.");
            yield break;
        }

        string F(CsvRow row, string name) => CsvTable.Field(header, row, name);
        var ledger = new Dictionary<string, CsvRow>(StringComparer.Ordinal);
        var pending = new List<CsvRow>();
        foreach (var row in rows.Where(r => r.LineNumber > header.LineNumber && r.Fields.Any(f => f.Trim().Length > 0)))
        {
            context.RowsRead++;
            if (row.Fields.Count < header.Fields.Count) context.AddError(row.LineNumber, $"{row.Fields.Count} Spalten statt {header.Fields.Count}.");
            else if (F(row, "txid") is { Length: > 0 } id) ledger.TryAdd(id, row);
            else pending.Add(row);
        }

        // Eine Ein- oder Auszahlung steht erst ohne Nummer da und nach dem Abschluss noch einmal mit Nummer.
        var done = ledger.Values.Select(r => F(r, "refid")).ToHashSet(StringComparer.Ordinal);
        foreach (var row in pending.Where(r => !done.Contains(F(r, "refid"))))
            context.AddWarning($"Zeile {row.LineNumber}: {F(row, "type")} {F(row, "asset")} vom {F(row, "time")} war beim Export noch nicht abgeschlossen und ist nicht gebucht. Lade später einen neuen Export hoch.");

        foreach (var group in ledger.GroupBy(e => KrakenApiImporter.IsPaired(F(e.Value, "type")) && F(e.Value, "refid") is { Length: > 0 } reference ? reference : e.Key, StringComparer.Ordinal))
        {
            var lines = group.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Value).ToList();
            var payload = header.RawText.TrimEnd() + "\n" + string.Join('\n', lines.Select(l => l.RawText.TrimEnd()));
            yield return new RawRecord
            {
                Source = Source, ExternalId = $"kraken:{group.Key}", Payload = payload, FileHash = context.FileHash, ContentHash = IdempotencyKey.Sha256Hex(payload),
                LineNumber = lines.Min(l => l.LineNumber), ImportRunId = context.ImportRunId, ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        var rows = CsvReader.Read(Encoding.UTF8.GetBytes(record.Payload)).ToList();
        return KrakenApiImporter.Book([.. rows.Skip(1).Select(r => Entry(rows[0], r))], new ImportTxBuilder(record, context));
    }

    /// <summary>Die Zeile in der Form der Schnittstelle.</summary>
    private static JsonElement Entry(CsvRow header, CsvRow row)
    {
        var time = CsvTable.Field(header, row, "time");
        if (!DateTimeOffset.TryParseExact(time, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at))
            throw new ImportRowException($"Ungültiger Zeitpunkt '{time}'.");
        var entry = new JsonObject { ["time"] = at.ToUnixTimeMilliseconds() / 1000m };
        foreach (var name in Copied)
            if (CsvTable.Field(header, row, name) is { Length: > 0 } value) entry[name] = value;
        return JsonSerializer.SerializeToElement(entry);
    }
}
