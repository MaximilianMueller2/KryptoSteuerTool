using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bybit;

/// <summary>
/// Protokoll des Handelskontos von Bybit als Datei (<c>AssetChangeDetails_uta</c>). Jede Zeile wird in die Form der Schnittstelle gebracht und dort gebucht
/// (<see cref="BybitApiImporter"/>). Anders als die Schnittstelle nennt die Datei weder die Nummer der Ausführung noch, ob es Spot oder Futures war; beides ergibt sich aus
/// Zeitpunkt, Markt und Coin. Annahmen: docs/04-importe.md.
/// </summary>
public sealed class BybitCsvImporter : IImporter
{
    public const string SourceName = "bybit-csv";

    private static readonly string[]
        At = ["Time(UTC)", "Time (UTC)", "Time"], Kind = ["Type"], Coin = ["Currency"], Contract = ["Contract"], Change = ["Change"], Cash = ["Cash Flow"], Fee = ["Fee Paid"],
        Funding = ["Funding"], Price = ["Filled Price"], Balance = ["Wallet Balance"];

    private static readonly string[] TimeFormats = ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFFF", "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ"];

    public string Source => SourceName;
    public AccountPreset Preset { get; } = new("Bybit", "Bybit", AccountType.Exchange, "AT");

    private static CsvRow? HeaderOf(IEnumerable<CsvRow> rows) => CsvTable.Header(rows, At, Kind, Coin, Contract, Change, Cash, Fee, Funding, Price, Balance);

    public bool CanHandle(ImportInput input) => HeaderOf(CsvReader.Read(input.Content)) is not null;

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        var all = CsvReader.Read(input.Content).ToList();
        if (HeaderOf(all) is not { } header)
        {
            context.AddError(1, "Die Kopfzeile des Protokolls von Bybit fehlt.");
            yield break;
        }

        var rows = new List<CsvRow>();
        foreach (var row in all.Where(r => r.LineNumber > header.LineNumber && r.Fields.Any(f => f.Trim().Length > 0)))
        {
            context.RowsRead++;
            if (row.Fields.Count < header.Fields.Count) context.AddError(row.LineNumber, $"{row.Fields.Count} Spalten statt {header.Fields.Count}.");
            else rows.Add(row);
        }

        string F(CsvRow row, string[] names) => CsvTable.Field(header, row, names);
        if (rows.Count(r => TypeOf(F(r, Kind)).StartsWith("TRANSFER_", StringComparison.Ordinal)) is > 0 and var moved)
            context.AddWarning($"{moved} Überträge zwischen Handelskonto und Funding-Konto. Ein- und Auszahlungen stehen nicht in dieser Datei; Coins, die von außen kamen, erfragt die App beim Prüfen.");

        // Beide Seiten eines Kaufs oder Umtauschs stehen untereinander, mit demselben Zeitpunkt und Markt.
        var groups = rows.GroupBy(r => TypeOf(F(r, Kind)) is var type && type == "TRADE" ? (F(r, At), F(r, Contract)) : BybitBundle.IsConversionType(type) ? (F(r, At), "#convert") : (F(r, At), $"#{r.LineNumber}"));
        var same = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var record in groups.SelectMany(g => g.Select(r => F(r, Coin)).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1 ? [g.ToList()] : g.Select(r => new List<CsvRow> { r })))
        {
            var payload = header.RawText.TrimEnd() + "\n" + string.Join('\n', record.Select(r => r.RawText.TrimEnd()));
            var number = same[payload] = same.GetValueOrDefault(payload) + 1;
            var hash = IdempotencyKey.Sha256Hex(number == 1 ? payload : $"{payload}#{number}");
            yield return new RawRecord
            {
                // Die Datei nennt keine Nummer; der Inhalt samt Guthaben danach ist eindeutig.
                Source = Source, ExternalId = $"bybit:file:{hash}", Payload = payload, FileHash = context.FileHash, ContentHash = hash,
                LineNumber = record.Min(r => r.LineNumber), ImportRunId = context.ImportRunId, ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        var lines = CsvReader.Read(Encoding.UTF8.GetBytes(record.Payload)).ToList();
        var rows = lines.Skip(1).Select(r => Entry(lines[0], r)).ToList();
        var b = new ImportTxBuilder(record, context);
        try
        {
            if (rows.Count == 1) return Single(b, rows[0]);
            return BybitJson.Text(rows[0], "type") == "TRADE" ? [.. Fills(b, rows)] : Conversion(b, rows);
        }
        catch (FormatException ex)
        {
            throw new ImportRowException(ex.Message);
        }
    }

    private static IReadOnlyList<Transaction> Single(ImportTxBuilder b, JsonElement row) =>
        BybitJson.Text(row, "type") is "TRANSFER_IN" or "TRANSFER_OUT" ? BybitApiImporter.LogRow(b, row, matched: true) : BybitApiImporter.LogRow(b, row, matched: false);

    /// <summary>Mehrere Ausführungen in derselben Sekunde: Zusammen gehört, was zum Kurs der Zeile passt. Was übrig bleibt, wird geprüft.</summary>
    private static IEnumerable<Transaction> Fills(ImportTxBuilder b, List<JsonElement> rows)
    {
        var symbol = BybitJson.Text(rows[0], "symbol") ?? "";
        var basis = rows.Where(r => symbol.StartsWith(BybitJson.Coin(r, "currency"), StringComparison.OrdinalIgnoreCase)).ToList();
        var quotes = rows.Except(basis).ToList();
        var number = 0;
        foreach (var row in basis)
        {
            var amount = Gross(row);
            var fitting = quotes.Where(q => Math.Sign(Gross(q)) == -Math.Sign(amount));
            var best = BybitJson.Number(row, "tradePrice") is { } price && price > 0
                ? fitting.OrderBy(q => Math.Abs(Math.Abs(Gross(q)) - Math.Abs(amount) * price)).Cast<JsonElement?>().FirstOrDefault()
                : fitting.Cast<JsonElement?>().FirstOrDefault();
            if (best is { } quote)
            {
                quotes.Remove(quote);
                yield return BybitApiImporter.Fill(b.Part(number++), [row, quote]);
            }
            else
            {
                yield return BybitApiImporter.Fill(b.Part(number++), [row]);
            }
        }

        foreach (var row in quotes) yield return BybitApiImporter.Fill(b.Part(number++), [row]);

        static decimal Gross(JsonElement row) => BybitBundle.Change(row) + (BybitJson.Number(row, "fee") ?? 0m);
    }

    private static IReadOnlyList<Transaction> Conversion(ImportTxBuilder b, List<JsonElement> rows)
    {
        var pair = rows.OrderBy(BybitBundle.Change).ToList();
        if (pair.Count != 2 || BybitBundle.Change(pair[0]) >= 0 || BybitBundle.Change(pair[1]) <= 0) return [.. rows.SelectMany((r, i) => BybitApiImporter.LogRow(b.Part(i), r, matched: false))];
        return b.One(BybitApiImporter.Exchange(b, BybitBundle.LogTime(pair[0]), "Umtausch",
            BybitJson.Coin(pair[0], "currency"), -BybitBundle.Change(pair[0]), BybitJson.Coin(pair[1], "currency"), BybitBundle.Change(pair[1])));
    }

    /// <summary>Die Zeile in der Form der Schnittstelle.</summary>
    private static JsonElement Entry(CsvRow header, CsvRow row)
    {
        string F(string[] names) => CsvTable.Field(header, row, names);
        decimal Number(string[] names) => CsvTable.Amount(F(names), names[0]) ?? 0m;
        var time = F(At);
        if (!DateTimeOffset.TryParseExact(time, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at))
            throw new ImportRowException($"Ungültiger Zeitpunkt '{time}'.");
        var change = CsvTable.Amount(F(Change), Change[0]) ?? throw new ImportRowException("Spalte Change ist leer.");
        var (type, symbol, coin) = (TypeOf(F(Kind)), F(Contract), F(Coin).ToUpperInvariant());
        var (cash, funding, fee) = (Number(Cash), Number(Funding), Number(Fee));

        // Die Schnittstelle nennt bezahlte Gebühren positiv, die Datei negativ. Welches Vorzeichen gilt, sagt die Summe der Zeile.
        if (fee != 0 || funding != 0)
        {
            (decimal Fee, decimal Funding)[] readings = [(-fee, funding), (fee, funding), (-fee, -funding), (fee, -funding)];
            var fitting = readings.Where(r => Math.Abs(cash + r.Funding - r.Fee - change) <= 0.000001m).ToList();
            if (fitting.Count == 0) throw new ImportRowException("Cash Flow, Funding und Fee Paid ergeben nicht die Änderung (Change).");
            (fee, funding) = fitting[0];
        }

        return JsonSerializer.SerializeToElement(new JsonObject
        {
            ["type"] = type, ["symbol"] = symbol, ["currency"] = coin, ["category"] = Category(type, symbol, coin), ["change"] = Text(change), ["fee"] = Text(fee), ["funding"] = Text(funding),
            ["tradePrice"] = CsvTable.Amount(F(Price), Price[0]) is { } price ? Text(price) : "", ["transactionTime"] = at.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture),
        });

        static string Text(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Bei Futures ändert sich nur das Guthaben, in dem abgerechnet wird: USDT oder USDC, bei „inverse“ der Coin selbst (BTCUSD). Beim Spot-Handel stehen immer beide Seiten da.
    /// Passt nichts davon, bleibt die Angabe leer und die Zeile wird geprüft.
    /// </summary>
    private static string Category(string type, string symbol, string coin)
    {
        if (type is not ("TRADE" or "SETTLEMENT" or "DELIVERY" or "LIQUIDATION" or "ADL") || symbol.Length == 0 || coin.Length == 0) return "";
        if (symbol.StartsWith(coin + "USD", StringComparison.OrdinalIgnoreCase) && !symbol.StartsWith(coin + "USDT", StringComparison.OrdinalIgnoreCase) && !symbol.StartsWith(coin + "USDC", StringComparison.OrdinalIgnoreCase)) return "inverse";
        return coin is "USDT" or "USDC" && !symbol.StartsWith(coin, StringComparison.OrdinalIgnoreCase) ? "linear" : "";
    }

    private static string TypeOf(string text) => text.Trim().ToUpperInvariant().Replace(' ', '_');
}
