using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>
/// Anfangsbestände aus den Bitget-Exporten: Die Spalten <c>Available</c> (Spot) und <c>Wallet balance</c> (Futures) nennen den Bestand nach jeder Zeile. Buchungen, die der
/// Abruf zuerst brachte, fehlen als Zeile der Datei; sie stehen hier an ihrer Stelle, sonst sähe jede davon wie eine Lücke aus.
/// </summary>
public sealed class BitgetOpeningBalances : IOpeningBalanceReader
{
    private const string FuturesBills = BitgetBundle.FuturesBills + ":";

    /// <summary>Ab so vielen Nachkommastellen lässt sich sagen, wie genau der Abruf ist; darunter sind es nur runde Beträge.</summary>
    private const int TellingDigits = 3;

    public string Source => BitgetCsvImporter.SourceName;

    public string ExternalIdPrefix => "";

    public IReadOnlyList<(string Source, string ExternalIdPrefix)> Companions { get; } = [(BitgetApiImporter.SourceName, FuturesBills)];

    public IReadOnlyList<CoinOpening> Read(IReadOnlyCollection<RawRecord> records, IReadOnlyList<CoinMove> moves)
    {
        var files = records.Where(r => r.Source == Source).ToList();
        var futures = BitgetCsvImporter.FuturesSteps(files);
        var inFile = futures.Select(s => (s.Id, s.Coin)).ToHashSet();
        var fetched = records.Where(r => r.Source == BitgetApiImporter.SourceName && r.ExternalId!.StartsWith(FuturesBills, StringComparison.Ordinal))
            .Select(Fetched).OfType<(BitgetStep Step, int Digits)>().Where(f => !inFile.Contains((f.Step.Id, f.Step.Coin))).ToList();
        var digits = fetched.Select(f => f.Digits).DefaultIfEmpty(0).Max();
        // Betrag und Gebühr können beide gekürzt sein.
        var rounding = digits >= TellingDigits ? 2 * (decimal)Math.Pow(10, -digits) : 0m;
        var others = moves.Where(m => m.Source != BitgetApiImporter.SourceName || m.ExternalId?.StartsWith(FuturesBills, StringComparison.Ordinal) != true)
            .Select(m => BitgetStep.Known(BitgetOrderId.At(m.TimestampUtc), m.Symbol, IsFutures(m.Type), m.Amount));
        return BitgetSpotCsv.Openings(files, futures, [.. fetched.Select(f => f.Step), .. others], rounding);
    }

    public IReadOnlyList<SourceRow> Rows(IEnumerable<RawRecord> records) => BitgetSpotCsv.SourceRows(records);

    private static bool IsFutures(TransactionType type) => type is TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation;

    /// <summary>Futures-Buchung des Abrufs. Ihre Nummer ist dieselbe wie in der Datei, deshalb ist ihre Stelle genau bekannt.</summary>
    private static (BitgetStep Step, int Digits)? Fetched(RawRecord record)
    {
        using var doc = JsonDocument.Parse(record.Payload);
        if (!doc.RootElement.TryGetProperty("item", out var item) || Text(item, "coin") is not { } coin) return null;
        var (amount, fee) = (Number(item, "amount"), Number(item, "fee"));
        var (change, transferred) = BitgetCsvImporter.EffectOf(Text(item, "businessType") ?? "", amount, fee);
        return (BitgetStep.Known(record.ExternalId![FuturesBills.Length..], coin, futures: true, change, transferred, record.Id), Math.Max(amount.Scale, fee.Scale));
    }

    private static string? Text(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText() : null;

    private static decimal Number(JsonElement item, string name) =>
        decimal.TryParse(Text(item, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;
}
