using System.Globalization;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Reports;

/// <summary>Ein Vorgang, den das Finanzamt gesondert erkennen soll: Airdrop, Hard Fork, DeFi, Umstellung oder Wrapping.</summary>
public sealed record SpecialRow(DateOnly Date, string Account, string Label, string Assets, string Treatment, string? Note, string TransactionId);

/// <summary>Kennzeichnet besondere Vorgänge eines Jahres nach Buchungsart und Notiz der Quelle und sagt, wie die App sie behandelt hat.</summary>
public static class SpecialEvents
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public static IReadOnlyList<SpecialRow> Build(
        int year, IEnumerable<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, Func<Guid, string> account, bool airdropsAreIncome) =>
        transactions.Where(t => t.Status != TransactionStatus.Ignored && BerlinTime.YearOf(t.TimestampUtc) == year)
            .Select(t => (Tx: t, Label: LabelOf(t, assets)))
            .Where(x => x.Label is not null)
            .OrderBy(x => x.Tx.TimestampUtc).ThenBy(x => x.Tx.ExternalId, StringComparer.Ordinal)
            .Select(x => new SpecialRow(BerlinTime.DateOf(x.Tx.TimestampUtc), account(x.Tx.AccountId), x.Label!, Amounts(x.Tx, assets), Treatment(x.Tx, x.Label!, airdropsAreIncome),
                x.Tx.Note, x.Tx.ExternalId ?? x.Tx.Id.ToString("N")[..8]))
            .ToList();

    private static string? LabelOf(Transaction tx, IReadOnlyDictionary<Guid, Asset> assets)
    {
        bool Says(string word) => tx.Note?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;
        if (Says("hard fork") || Says("hardfork")) return "Hard Fork";
        if (Says("defi")) return "DeFi";
        if (tx.Type == TransactionType.Airdrop) return "Airdrop";
        return Says("umstellung") || Says("wrapping") || (tx.Type == TransactionType.Trade && tx.Legs.Any(l => !l.IsFee && assets.TryGetValue(l.AssetId, out var a) && a.IsWrappedOf))
            ? "Umstellung oder Wrapping" : null;
    }

    private static string Treatment(Transaction tx, string label, bool airdropsAreIncome) => (label, tx.Type) switch
    {
        (_, TransactionType.Unknown) => "noch ungeklärt, nicht berechnet",
        ("Hard Fork", TransactionType.Airdrop) when !airdropsAreIncome =>
            "keine Einkünfte; Anschaffungskosten 0 EUR, Haltefrist ab Eingang. Die Kosten des ursprünglichen Coins sind nicht aufgeteilt",
        (_, TransactionType.Airdrop) => airdropsAreIncome
            ? "Einkünfte nach § 22 Nr. 3 EStG zum Marktwert, zugleich Anschaffung"
            : "keine Einkünfte (ohne Gegenleistung); Anschaffungskosten 0 EUR, Haltefrist ab Eingang",
        (_, TransactionType.Buy or TransactionType.Sell or TransactionType.Trade) => "Tausch: Veräußerung des Hingegebenen, Anschaffung des Erhaltenen",
        (_, TransactionType.Staking or TransactionType.Lending or TransactionType.Interest or TransactionType.Bonus or TransactionType.Mining) =>
            "Einkünfte nach § 22 Nr. 3 EStG zum Marktwert, zugleich Anschaffung",
        (_, TransactionType.Deposit or TransactionType.Withdrawal or TransactionType.TransferIn or TransactionType.TransferOut) =>
            "Übertragung; steuerneutral nur mit zugeordnetem eigenem Konto, sonst offener Befund",
        _ => "nach der Buchungsart",
    };

    private static string Amounts(Transaction tx, IReadOnlyDictionary<Guid, Asset> assets) =>
        string.Join(", ", tx.Legs.Where(l => !l.IsFee).OrderBy(l => l.Direction)
            .Select(l => $"{(l.Direction == LegDirection.In ? "+" : "−")}{l.Amount.ToString("#,##0.##########", De)} {(assets.TryGetValue(l.AssetId, out var a) ? a.Symbol : "?")}"));
}
