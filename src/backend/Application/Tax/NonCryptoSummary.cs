using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Tax;

/// <summary>
/// Buchungen eines Kontos und Jahres ohne Krypto- oder Stablecoin-Bein, nach Bereich zusammengefasst. Sie sind gespeichert, fließen aber
/// nicht in die Krypto-Berechnung ein (z. B. Wertpapiere, Dividenden, Zinsen, Euro-Ein- und Auszahlungen). Beträge in EUR ungerundet;
/// gezählt werden nur Euro-Beine.
/// </summary>
public sealed record NonCryptoRow(Guid AccountId, string Account, string Category, int Count, decimal EurInEur, decimal EurOutEur);

public static class NonCryptoSummary
{
    public const string Securities = "Wertpapiere: Käufe und Verkäufe";
    public const string SecurityBookings = "Wertpapiere: Ein- und Ausbuchungen, Prämien";
    public const string Dividends = "Dividenden und Ausschüttungen";
    public const string Interest = "Zinsen";
    public const string Taxes = "Steuern (vom Broker einbehalten oder erstattet)";
    public const string Cash = "Ein- und Auszahlungen (Euro)";
    public const string Fees = "Gebühren";
    public const string Review = "Zur Prüfung (z. B. Kapitalmaßnahmen)";
    public const string Ignored = "Ignoriert (z. B. Kartenzahlungen)";
    public const string Other = "Sonstige";

    private static readonly string[] Order = [Securities, SecurityBookings, Dividends, Interest, Taxes, Cash, Fees, Review, Ignored, Other];

    public static IReadOnlyList<NonCryptoRow> Build(
        int year, IEnumerable<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyDictionary<Guid, string> accountNames)
    {
        bool Tracked(Guid id) => assets.GetValueOrDefault(id)?.Class is AssetClass.Crypto or AssetClass.Stablecoin;
        bool Security(Guid id) => assets.GetValueOrDefault(id)?.Class is AssetClass.Stock or AssetClass.Etf or AssetClass.Etn or AssetClass.Derivative;
        bool Eur(Guid id) => assets.GetValueOrDefault(id) is { Class: AssetClass.Fiat } a && a.Symbol.Equals("EUR", StringComparison.OrdinalIgnoreCase);

        string Category(Transaction t)
        {
            if (t.Status == TransactionStatus.Ignored) return Ignored;
            if (t.Status == TransactionStatus.NeedsReview) return Review;
            if (t.Legs.Any(l => Security(l.AssetId)))
                return t.Type is TransactionType.Buy or TransactionType.Sell or TransactionType.Trade ? Securities : SecurityBookings;
            return t.Type switch
            {
                TransactionType.Dividend => Dividends,
                TransactionType.Interest => Interest,
                TransactionType.Tax => Taxes,
                TransactionType.Deposit or TransactionType.Withdrawal or TransactionType.TransferIn or TransactionType.TransferOut => Cash,
                TransactionType.Fee => Fees,
                _ => Other,
            };
        }

        return transactions
            .Where(t => BerlinTime.YearOf(t.TimestampUtc) == year)
            // Buchungen ohne Beine sind nur dann Nicht-Krypto, wenn sie ignoriert wurden; sonst sind sie ein Befund der Berechnung.
            .Where(t => !t.Legs.Any(l => Tracked(l.AssetId)) && (t.Legs.Count > 0 || t.Status == TransactionStatus.Ignored))
            // In Euro abgerechnete Futures stehen im Futures-Ergebnis.
            .Where(t => t.Status != TransactionStatus.Ok || t.Type is not (TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation))
            .GroupBy(t => (t.AccountId, Category: Category(t)))
            .Select(g => new NonCryptoRow(g.Key.AccountId, accountNames.GetValueOrDefault(g.Key.AccountId, g.Key.AccountId.ToString("N")[..8]), g.Key.Category,
                g.Count(),
                g.SelectMany(t => t.Legs).Where(l => l.Direction == LegDirection.In && Eur(l.AssetId)).Sum(l => l.Amount),
                g.SelectMany(t => t.Legs).Where(l => l.Direction == LegDirection.Out && Eur(l.AssetId)).Sum(l => l.Amount)))
            .OrderBy(r => r.Account, StringComparer.Ordinal).ThenBy(r => Array.IndexOf(Order, r.Category))
            .ToList();
    }
}
