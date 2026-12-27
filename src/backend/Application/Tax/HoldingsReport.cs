using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Application.Tax;

/// <summary>
/// Aktueller Bestand je Konto und Asset aus den offenen Lots (Kosten in EUR, auf den Cent gerundet).
/// <paramref name="TaxFreeQuantity"/>: Teil, dessen Haltefrist schon vorbei ist; <paramref name="AllTaxFreeFrom"/>: Tag, ab dem das für alles gilt.
/// <paramref name="Open"/>: Zu diesem Coin sind Punkte ungeklärt. Dann hat die Berechnung Buchungen ausgelassen, und Menge und Kaufpreis können noch falsch sein.
/// </summary>
public sealed record HoldingView(
    Guid AccountId, string Account, string Asset, decimal Quantity, decimal CostEur, int Lots, DateOnly OldestAcquired, DateOnly NextTaxFreeFrom,
    decimal TaxFreeQuantity, DateOnly AllTaxFreeFrom, bool Open);

public static class HoldingsReport
{
    public static IReadOnlyList<HoldingView> Build(TaxEngineResult result, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyDictionary<Guid, string> accountNames, DateOnly today)
    {
        var open = result.Findings.Where(f => f.AssetId is not null && Affects(f.Kind)).Select(f => f.AssetId!.Value).ToHashSet();
        open.UnionWith(result.BlockedAssets);
        return result.Lots.Where(l => l.RemainingQuantity > 0)
            .GroupBy(l => (l.AccountId, l.AssetId))
            .Select(g => new HoldingView(
                g.Key.AccountId, accountNames.GetValueOrDefault(g.Key.AccountId, g.Key.AccountId.ToString("N")[..8]),
                assets.TryGetValue(g.Key.AssetId, out var a) ? a.Symbol : g.Key.AssetId.ToString("N")[..8],
                g.Sum(l => l.RemainingQuantity), Math.Round(g.Sum(l => l.RemainingCostEur), 2, MidpointRounding.AwayFromZero),
                g.Count(), g.Min(l => l.AcquiredBerlinDate), g.Min(l => l.TaxFreeFrom),
                g.Where(l => l.TaxFreeFrom <= today).Sum(l => l.RemainingQuantity), g.Max(l => l.TaxFreeFrom), open.Contains(g.Key.AssetId)))
            .OrderBy(h => h.Account, StringComparer.Ordinal).ThenBy(h => h.Asset, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Befunde, bei denen Coins fehlen oder zu viele stehen; ein fehlender Futures-Kurs etwa ändert den Bestand nicht.</summary>
    private static bool Affects(FindingKind kind) => kind is FindingKind.UnmatchedTransferOut or FindingKind.UnmatchedTransferIn
        or FindingKind.NegativeHolding or FindingKind.UnknownAcquisition or FindingKind.UnknownInflow or FindingKind.TransactionNeedsReview;
}
