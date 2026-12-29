using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Was die Buchungen über das eigene Verhalten sagen.</summary>
/// <param name="FuturesMonths">Monate mit gehebelten Geschäften in den letzten zwölf.</param>
/// <param name="DipMonths">Schwache Monate am Weltmarkt, in denen Wertpapiere gekauft oder verkauft wurden.</param>
/// <param name="Bought">Käufe in diesen Monaten.</param>
/// <param name="Sold">Verkäufe in diesen Monaten.</param>
/// <param name="Contradicts">Die Antwort lautet „abwarten“ oder „nachkaufen“, verkauft wurde aber mehr als gekauft.</param>
public sealed record ConductView(int FuturesMonths, int DipMonths, decimal Bought, decimal Sold, bool Contradicts);

/// <summary>Beobachtet, wie jemand in schwachen Monaten handelte. Was jemand tat, sagt mehr als was er vorhat. Reine Funktion.</summary>
public static class Conduct
{
    /// <summary>Weiter als 10 % unter dem Hoch der letzten zwölf Monate gilt ein Monat als schwach.</summary>
    private const double Dip = 0.10;
    private const int Year = 12, LeastMonths = 2;

    /// <param name="world">Weltkorb an Monatsenden.</param>
    /// <returns><c>null</c>, wenn es nichts zu beobachten gibt.</returns>
    public static ConductView? Of(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyList<(DateOnly Month, double Level)> world, RiskAnswers? answers, DateOnly today)
    {
        var since = new DateOnly(today.Year, today.Month, 1).AddMonths(1 - Year);
        var futures = transactions.Where(t => t.Status != TransactionStatus.Ignored && t.Type is TransactionType.FuturesPnL or TransactionType.FundingFee or TransactionType.Liquidation)
            .Select(t => MonthOf(BerlinTime.DateOf(t.TimestampUtc))).Where(m => m >= since).Distinct().Count();
        var dips = world.Where((w, i) => w.Level < (1 - Dip) * world.Skip(Math.Max(0, i - Year)).Take(Math.Min(i, Year) + 1).Max(x => x.Level)).Select(w => w.Month).ToHashSet();
        var trades = LongRun.TradesOf(transactions, assets).Where(t => dips.Contains(MonthOf(t.Day))).ToList();
        var months = trades.Select(t => MonthOf(t.Day)).Distinct().Count();
        if (futures == 0 && months < LeastMonths) return null;
        // Ein einzelner Monat wäre Zufall.
        if (months < LeastMonths) return new(futures, 0, 0m, 0m, false);
        var (bought, sold) = (trades.Where(t => t.Eur > 0).Sum(t => t.Eur), -trades.Where(t => t.Eur < 0).Sum(t => t.Eur));
        return new(futures, months, bought, sold, sold > bought && answers?.Reaction is Reaction.Wait or Reaction.BuyMore);
    }

    private static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);
}
