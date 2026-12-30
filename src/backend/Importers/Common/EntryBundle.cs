using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Common;

/// <summary>Einträge, die zusammen einen Vorgang ergeben, zum Beispiel die beiden Seiten eines Kaufs.</summary>
/// <param name="Id">Nummer des Vorgangs; daran erkennt der nächste Abruf ihn wieder.</param>
public sealed record EntryGroup(string Id, IReadOnlyList<JsonElement> Entries);

/// <summary>
/// Gemeinsame Grundlage für Börsen, die einen Vorgang auf mehrere Einträge verteilen. Das gespeicherte Bündel enthält jeden Eintrag unverändert, je Vorgang zusammengefasst.
/// </summary>
public abstract class EntryBundleImporter : IImporter
{
    public abstract string Source { get; }
    public bool IsApi => true;
    public abstract AccountPreset Preset { get; }
    AccountPreset? IImporter.Preset => Preset;

    /// <summary>Vorsatz der Nummern, z. B. <c>kraken</c>.</summary>
    protected abstract string Prefix { get; }

    private string Format => $"kryptosteuer-{Prefix}-bundle/1";

    /// <param name="to">Bis hierhin fehlt nichts.</param>
    public string BuildBundle(DateTimeOffset from, DateTimeOffset to, IEnumerable<EntryGroup> groups) => new JsonObject
    {
        ["format"] = Format,
        ["from"] = from.ToString("O", CultureInfo.InvariantCulture),
        ["to"] = to.ToString("O", CultureInfo.InvariantCulture),
        ["groups"] = new JsonArray([.. groups.Select(g => new JsonObject { ["id"] = g.Id, ["entries"] = new JsonArray([.. g.Entries.Select(e => JsonNode.Parse(e.GetRawText()))]) })]),
    }.ToJsonString();

    public bool CanHandle(ImportInput input)
    {
        try
        {
            using var doc = JsonDocument.Parse(input.Content);
            return Text(doc.RootElement, "format") == Format;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public ImportPeriod? DeclaredPeriod(ImportInput input)
    {
        using var doc = JsonDocument.Parse(input.Content);
        return new ImportPeriod(Moment(doc.RootElement, "from"), Moment(doc.RootElement, "to"));
    }

    public IEnumerable<RawRecord> Parse(ImportInput input, ImportContext context)
    {
        using var doc = JsonDocument.Parse(input.Content);
        var index = 0;
        foreach (var group in doc.RootElement.GetProperty("groups").EnumerateArray())
        {
            index++;
            context.RowsRead++;
            var payload = group.GetRawText();
            yield return new RawRecord
            {
                Source = Source, ExternalId = $"{Prefix}:{Text(group, "id")}", Payload = payload, FileHash = context.FileHash, ContentHash = IdempotencyKey.Sha256Hex(payload),
                LineNumber = index, ImportRunId = context.ImportRunId, ImportedAtUtc = context.ImportedAtUtc,
            };
        }
    }

    public IReadOnlyList<Transaction> Normalize(RawRecord record, ImportContext context)
    {
        using var doc = JsonDocument.Parse(record.Payload);
        return Normalize([.. doc.RootElement.GetProperty("entries").EnumerateArray()], new ImportTxBuilder(record, context));
    }

    /// <inheritdoc cref="IImporter.TwinsOf"/>
    public virtual IReadOnlyList<SourceId> TwinsOf(string externalId) => [];

    /// <inheritdoc cref="IImporter.MatchesByCoin"/>
    public virtual bool MatchesByCoin => false;

    private protected abstract IReadOnlyList<Transaction> Normalize(IReadOnlyList<JsonElement> entries, ImportTxBuilder b);

    /// <summary>Guthaben hinein oder hinaus, je nach Vorzeichen. Landeswährungen gelten nie als Coin.</summary>
    private protected static TransactionLeg Signed(ImportTxBuilder b, string coin, decimal amount, bool isFee = false)
    {
        var direction = amount < 0 ? LegDirection.Out : LegDirection.In;
        return Fiat.Is(coin) ? b.Leg(coin, AssetClass.Fiat, null, null, Math.Abs(amount), direction, isFee) : b.Leg(coin, Math.Abs(amount), direction, isFee);
    }

    private protected static TransactionLeg Fee(ImportTxBuilder b, string coin, decimal amount, bool isFee = true) => Signed(b, coin, -Math.Abs(amount), isFee);

    /// <summary>Kauf und Verkauf gegen Landeswährung, sonst Tausch.</summary>
    protected static TransactionType TradeType(string paid, string got) =>
        Fiat.Is(paid) == Fiat.Is(got) ? TransactionType.Trade : Fiat.Is(paid) ? TransactionType.Buy : TransactionType.Sell;

    protected static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString() : null;

    /// <summary>Unlesbare Beträge sind ein Fehler, nie 0.</summary>
    protected static decimal Number(JsonElement e, string name) =>
        decimal.TryParse(Text(e, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : throw new ImportRowException($"Feld {name}: '{Text(e, name)}' ist keine Zahl.");

    protected static DateTimeOffset Moment(JsonElement e, string name) =>
        DateTimeOffset.TryParse(Text(e, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t)
            ? t : throw new ImportRowException($"Zeitpunkt {name} fehlt.");
}

/// <summary>Landeswährungen der europäischen Börsen.</summary>
internal static class Fiat
{
    private static readonly HashSet<string> Codes =
        new(StringComparer.Ordinal) { "EUR", "USD", "GBP", "CHF", "CAD", "AUD", "JPY", "PLN", "CZK", "SEK", "DKK", "NOK", "HUF", "RON", "BGN", "TRY", "SGD", "AED", "BRL", "MXN" };

    public static bool Is(string symbol) => Codes.Contains(symbol);
}
