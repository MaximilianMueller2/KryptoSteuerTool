using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Woraus die üblichen Kosten bestehen, in Euro je Monat; zusammen genau die Kosten des Budgets.</summary>
/// <param name="Everyday">Alles, was weder Vertrag noch Reise noch große Zahlung ist.</param>
/// <param name="Travel">Reisen, auf alle Monate verteilt.</param>
/// <param name="Trips">Etwa so viele Reisen in diesen Monaten: Zahlungen mit wenigen Tagen Abstand gehören zusammen.</param>
/// <param name="Large">Einzelne große Zahlungen, ebenso verteilt.</param>
/// <param name="Months">So viele Monate liegen zugrunde.</param>
public sealed record CostMakeup(decimal Fixed, decimal Everyday, decimal Travel, int Trips, decimal Large, int LargeCount, int Months)
{
    /// <summary>Ab diesem Betrag ist eine einzelne Zahlung für diesen Haushalt „groß“; ein großer Wocheneinkauf und Bargeld bleiben Alltag.</summary>
    public decimal LargeFrom { get; init; }
    /// <summary>Beim Bezugswert von <see cref="Yardstick"/>, also 8 und 4 % des Einkommens.</summary>
    private const decimal LargeAtReference = 200m, TripAtReference = 100m;
    private const int TripGap = 10;

    internal static CostMakeup? Of(SpendingView view, MonthBasis basis)
    {
        if (!basis.Enough || basis.Fixed is not { } fixedCosts) return null;
        var (largeFrom, tripFrom) = (view.Yardstick.Of(LargeAtReference), view.Yardstick.Of(TripAtReference));
        var months = basis.Whole.Select(m => m.Month).ToHashSet();
        var contracts = basis.Shown.Where(r => r.Amount < 0).SelectMany(r => r.PaymentIds).ToHashSet();
        var rest = view.Known.Where(k => Categorizer.IsSpending(k.Category) && k.Category != C.Repayment && !contracts.Contains(k.Payment.Id) && months.Contains(new(k.Payment.Day.Year, k.Payment.Day.Month, 1))).ToList();
        var travel = rest.Where(k => k.Category == C.Travel).Select(k => k.Payment).OrderBy(p => p.Day).ToList();
        var large = rest.Where(k => k.Category is not (C.Travel or C.Groceries or C.Cash) && k.Payment.Amount <= -largeFrom).ToList();
        var total = fixedCosts + basis.Everyday!.Value + basis.Rare!.Value;
        var perMonth = (Travel: Math.Max(0m, -travel.Sum(p => p.Amount)) / months.Count, Large: -large.Sum(k => k.Payment.Amount) / months.Count);
        return new(fixedCosts, Math.Max(0m, total - fixedCosts - perMonth.Travel - perMonth.Large), perMonth.Travel, TripsIn(travel, tripFrom), perMonth.Large, large.Count, months.Count) { LargeFrom = largeFrom };
    }

    private static int TripsIn(List<Payment> travel, decimal from)
    {
        var (trips, spent) = (0, 0m);
        for (var i = 0; i < travel.Count; i++)
        {
            spent -= travel[i].Amount;
            if (i + 1 < travel.Count && travel[i + 1].Day.DayNumber - travel[i].Day.DayNumber <= TripGap) continue;
            // Ein einzelner Fahrschein ist keine Reise.
            if (spent >= from) trips++;
            spent = 0m;
        }

        return trips;
    }
}
