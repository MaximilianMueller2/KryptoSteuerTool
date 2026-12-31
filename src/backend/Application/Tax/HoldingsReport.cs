using KryptoSteuer.Application.Exchanges;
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
    decimal TaxFreeQuantity, DateOnly AllTaxFreeFrom, bool Open)
{
    /// <summary>Was genau ungeklärt ist und in welchem Jahr man es klärt.</summary>
    public HoldingGap? Gap { get; init; }

    /// <summary>Menge laut Buchungen, wenn die Börse eine andere nennt; <c>Quantity</c> ist dann die der Börse. Sonst <c>null</c>.</summary>
    public decimal? Booked { get; init; }

    /// <summary>Teil der Menge, der als Sicherheit in offenen Futures steckt und deshalb nicht frei ist.</summary>
    public decimal InFutures { get; init; }
}

/// <summary>
/// Der früheste offene Punkt zu einem Coin; spätere hängen oft an ihm. <paramref name="Asset"/> ist der Coin, bei dem man ihn klärt:
/// Fehlt bei einem Tausch der Kurs des einen, wartet auch der andere.
/// </summary>
public sealed record HoldingGap(FindingKind Kind, int? Year, string Asset);

public static class HoldingsReport
{
    /// <summary>So weit dürfen Börse und Buchungen auseinanderliegen, ohne dass es jemanden kümmern muss (Rundung, Gebühren von heute).</summary>
    private const decimal Tolerance = 0.002m;

    /// <param name="standings">Kontostände, die Börsen selbst nennen. Sie bestimmen die Menge; Kaufpreis und Haltefrist kennen nur die Buchungen.</param>
    public static IReadOnlyList<HoldingView> Build(TaxEngineResult result, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyDictionary<Guid, string> accountNames, IEnumerable<Transaction> transactions, DateOnly today,
        IReadOnlyDictionary<Guid, ExchangeStanding>? standings = null)
    {
        var open = result.Findings.Where(f => f.AssetId is not null && Affects(f.Kind)).Select(f => f.AssetId!.Value).ToHashSet();
        open.UnionWith(result.BlockedAssets);
        var gaps = GapsOf(result, open, assets, transactions);
        return result.Lots.Where(l => l.RemainingQuantity > 0)
            .GroupBy(l => (l.AccountId, l.AssetId))
            .Select(g =>
            {
                var symbol = NameOf(g.Key.AssetId, assets);
                var booked = g.Sum(l => l.RemainingQuantity);
                var standing = standings?.GetValueOrDefault(g.Key.AccountId);
                var quantity = standing is null ? booked : Math.Max(0m, Of(standing.Balances, symbol));
                var parts = Left(g.OrderBy(l => l.AcquiredAtUtc), booked - quantity);
                return new HoldingView(
                    g.Key.AccountId, accountNames.GetValueOrDefault(g.Key.AccountId, g.Key.AccountId.ToString("N")[..8]), symbol,
                    quantity, Math.Round(parts.Sum(p => p.Lot.RemainingCostEur * p.Quantity / p.Lot.RemainingQuantity), 2, MidpointRounding.AwayFromZero),
                    parts.Count, parts.Min(p => p.Lot.AcquiredBerlinDate), parts.Min(p => p.Lot.TaxFreeFrom),
                    parts.Where(p => p.Lot.TaxFreeFrom <= today).Sum(p => p.Quantity), parts.Max(p => p.Lot.TaxFreeFrom), open.Contains(g.Key.AssetId))
                {
                    Gap = gaps.GetValueOrDefault(g.Key.AssetId),
                    Booked = Math.Abs(booked - quantity) > booked * Tolerance ? booked : null,
                    InFutures = Math.Min(quantity, standing?.Positions?.Where(p => p.Coin.Equals(symbol, StringComparison.OrdinalIgnoreCase)).Sum(p => p.Margin ?? 0m) ?? 0m),
                };
            })
            .OrderBy(h => h.Account, StringComparer.Ordinal).ThenBy(h => h.Asset, StringComparer.Ordinal)
            .ToList();
    }

    private static decimal Of(IReadOnlyDictionary<string, decimal> balances, string symbol) =>
        balances.Where(b => b.Key.Equals(symbol, StringComparison.OrdinalIgnoreCase)).Sum(b => b.Value);

    /// <summary>Was nach dem Abgang <paramref name="gone"/> übrig ist; wie bei jedem Verkauf geht das zuerst Gekaufte zuerst. Ist alles weg, bleibt der jüngste Kauf mit Menge 0.</summary>
    private static List<(LotRecord Lot, decimal Quantity)> Left(IEnumerable<LotRecord> lots, decimal gone)
    {
        var left = new List<(LotRecord Lot, decimal Quantity)>();
        LotRecord? last = null;
        foreach (var lot in lots)
        {
            last = lot;
            var taken = Math.Clamp(gone, 0m, lot.RemainingQuantity);
            gone -= taken;
            if (lot.RemainingQuantity > taken) left.Add((lot, lot.RemainingQuantity - taken));
        }

        return left.Count > 0 ? left : [(last!, 0m)];
    }

    private static string NameOf(Guid id, IReadOnlyDictionary<Guid, Asset> assets) => assets.TryGetValue(id, out var a) ? a.Symbol : id.ToString("N")[..8];

    /// <summary>„Angehalten“ ist nur die Folge; genannt wird die Ursache, zuerst am Coin selbst, sonst in einer Buchung, an der er beteiligt war.</summary>
    private static Dictionary<Guid, HoldingGap> GapsOf(TaxEngineResult result, HashSet<Guid> open, IReadOnlyDictionary<Guid, Asset> assets, IEnumerable<Transaction> transactions)
    {
        if (open.Count == 0) return [];
        var causes = result.Findings.Where(f => f.AssetId is not null && (Affects(f.Kind) || f.Kind == FindingKind.MissingPrice)).OrderBy(f => f.TaxYear ?? int.MaxValue).ToList();
        var byTransaction = causes.Where(f => f.TransactionId is not null).ToLookup(f => f.TransactionId!.Value);
        var involved = transactions.Where(t => byTransaction.Contains(t.Id)).ToDictionary(t => t.Id, t => t.Legs.Select(l => l.AssetId).ToHashSet());
        return open.ToDictionary(id => id, id =>
        {
            var cause = causes.Find(f => f.AssetId == id) ?? causes.Find(f => f.TransactionId is { } t && involved.TryGetValue(t, out var legs) && legs.Contains(id));
            return cause is null ? new HoldingGap(FindingKind.AssetBlocked, null, NameOf(id, assets)) : new HoldingGap(cause.Kind, cause.TaxYear, NameOf(cause.AssetId!.Value, assets));
        });
    }

    /// <summary>Befunde, bei denen Coins fehlen oder zu viele stehen; ein fehlender Futures-Kurs etwa ändert den Bestand nicht.</summary>
    private static bool Affects(FindingKind kind) => kind is FindingKind.UnmatchedTransferOut or FindingKind.UnmatchedTransferIn
        or FindingKind.NegativeHolding or FindingKind.UnknownAcquisition or FindingKind.UnknownInflow or FindingKind.TransactionNeedsReview;
}
