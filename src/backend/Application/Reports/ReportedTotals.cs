using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Pricing;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Reports;

/// <summary>Gruppen, in denen Anbieter Kryptowerte ab dem Meldezeitraum 2026 an das Bundeszentralamt für Steuern melden (§ 11 KStTG).</summary>
public enum ReportedKind { BoughtForFiat, SoldForFiat, ReceivedInSwap, GivenInSwap, TransferredIn, RewardIn, AirdropIn, TransferredOut }

/// <summary>Summe eines Jahres je Konto, Coin und Gruppe. <c>ValueEur</c> fehlt, wenn für eine der Buchungen kein Kurs bekannt ist.</summary>
public sealed record ReportedRow(Guid AccountId, string Account, string Asset, ReportedKind Kind, string Label, int Count, decimal Quantity, decimal? ValueEur);

/// <summary>
/// Rechnet aus den eigenen Buchungen die Summen nach, die eine Börse meldet, damit sich beides vergleichen lässt. Reiner Abgleich: Das Ergebnis geht nicht in
/// die Steuer ein. Gebühren zählen nicht mit, Futures und reine Euro-Bewegungen auch nicht.
/// </summary>
public static class ReportedTotals
{
    /// <summary>Erster Meldezeitraum nach dem KStTG.</summary>
    public const int FirstYear = 2026;

    public static IReadOnlyList<ReportedRow> Build(
        int year, IEnumerable<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, IPriceBook prices, IEnumerable<Account> accounts)
    {
        // Eigene Wallets meldet niemand, Bankkonten halten keine Coins.
        var names = accounts.Where(a => a.Type is AccountType.Exchange or AccountType.Broker).ToDictionary(a => a.Id, a => a.Name);
        var sums = new Dictionary<(Guid Account, Guid Asset, ReportedKind Kind), (int Count, decimal Quantity, decimal? Value)>();

        foreach (var tx in transactions)
        {
            if (tx.Status == TransactionStatus.Ignored || !names.ContainsKey(tx.AccountId) || BerlinTime.YearOf(tx.TimestampUtc) != year) continue;
            foreach (var leg in tx.Legs.Where(l => !l.IsFee && IsCoin(l.AssetId)))
            {
                if (KindOf(tx, leg) is not { } kind) continue;
                var key = (tx.AccountId, leg.AssetId, kind);
                var value = ValueOf(tx, leg, kind);
                sums[key] = sums.TryGetValue(key, out var s) ? (s.Count + 1, s.Quantity + leg.Amount, s.Value + value) : (1, leg.Amount, value);
            }
        }

        return sums
            .Select(e => new ReportedRow(e.Key.Account, names[e.Key.Account], assets[e.Key.Asset].Symbol, e.Key.Kind, Label(e.Key.Kind), e.Value.Count, e.Value.Quantity,
                e.Value.Value is { } v ? Math.Round(v, 2, MidpointRounding.AwayFromZero) : null))
            .OrderBy(r => r.Account, StringComparer.Ordinal).ThenBy(r => r.Asset, StringComparer.Ordinal).ThenBy(r => r.Kind)
            .ToList();

        bool IsCoin(Guid id) => assets.TryGetValue(id, out var a) && a.Class is AssetClass.Crypto or AssetClass.Stablecoin;

        TransactionLeg? Other(Transaction tx, TransactionLeg leg) => tx.Legs.FirstOrDefault(l => !l.IsFee && l.Direction != leg.Direction);

        ReportedKind? KindOf(Transaction tx, TransactionLeg leg)
        {
            var into = leg.Direction == LegDirection.In;
            switch (tx.Type)
            {
                case TransactionType.Buy or TransactionType.Sell or TransactionType.Trade:
                    if (Other(tx, leg) is not { } other) return null;
                    return IsCoin(other.AssetId)
                        ? into ? ReportedKind.ReceivedInSwap : ReportedKind.GivenInSwap
                        : into ? ReportedKind.BoughtForFiat : ReportedKind.SoldForFiat;
                case TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation or TransactionType.Fee or TransactionType.Tax or TransactionType.Unknown:
                    return null;
                case TransactionType.Airdrop when into:
                    return ReportedKind.AirdropIn;
                case TransactionType.Staking or TransactionType.Lending or TransactionType.Interest or TransactionType.Bonus or TransactionType.Mining when into:
                    return ReportedKind.RewardIn;
                default:
                    return into ? ReportedKind.TransferredIn : ReportedKind.TransferredOut;
            }
        }

        // Gegen Euro zählt der gezahlte oder erhaltene Betrag, sonst der Marktwert des Coins, ersatzweise der der Gegenseite.
        decimal? ValueOf(Transaction tx, TransactionLeg leg, ReportedKind kind)
        {
            var other = Other(tx, leg);
            if (kind is ReportedKind.BoughtForFiat or ReportedKind.SoldForFiat) return Worth(other!, tx.TimestampUtc);
            return Worth(leg, tx.TimestampUtc) ?? (kind is ReportedKind.ReceivedInSwap or ReportedKind.GivenInSwap ? Worth(other!, tx.TimestampUtc) : null);
        }

        decimal? Worth(TransactionLeg leg, DateTimeOffset at) =>
            assets.TryGetValue(leg.AssetId, out var a) && a.Class == AssetClass.Fiat && a.Symbol == "EUR" ? leg.Amount : leg.Amount * prices.Find(leg.AssetId, at)?.EurPrice;
    }

    public static string Label(ReportedKind kind) => kind switch
    {
        ReportedKind.BoughtForFiat => "Gekauft",
        ReportedKind.SoldForFiat => "Verkauft",
        ReportedKind.ReceivedInSwap => "Im Tausch erhalten",
        ReportedKind.GivenInSwap => "Im Tausch gegeben",
        ReportedKind.TransferredIn => "Eingezahlt",
        ReportedKind.RewardIn => "Staking, Zinsen, Boni",
        ReportedKind.AirdropIn => "Airdrop, Hard Fork",
        ReportedKind.TransferredOut => "Ausgezahlt, bezahlt",
        _ => kind.ToString(),
    };
}
