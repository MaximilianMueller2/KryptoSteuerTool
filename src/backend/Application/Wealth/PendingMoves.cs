using KryptoSteuer.Application.Banking;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Wealth;

/// <summary>Käufe eines Papiers oder Coins mit gleichem Betrag in gleichem Abstand.</summary>
/// <param name="Months">Abstand in Monaten; 0 bei Wochenplänen.</param>
/// <param name="Days">Abstand in Tagen; 0 bei Monatsplänen.</param>
public sealed record SavingsPlan(Guid AssetId, decimal Amount, int Months, int Days, DateOnly Last);

/// <summary>Ein Sparplan, der laut Bank seit dem letzten Export gelaufen sein dürfte. Nur Anzeige, nie eine Buchung.</summary>
public sealed record EstimatedBuy(Guid AccountId, Guid AssetId, decimal Amount, DateOnly Day);

/// <summary>Bewegungen seit dem letzten Export, die niemand erklärt: Kauf, Kartenzahlung oder Überweisung.</summary>
/// <param name="AmountEur">Zusammen; negativ heißt, es ging mehr ab als ein.</param>
public sealed record OpenMoves(Guid AccountId, string Account, int Count, decimal AmountEur, DateOnly Since);

/// <summary>
/// Schließt die Lücke zwischen zwei Exporten: Das Guthaben sinkt nach einem Kauf sofort, das Depot wächst erst mit dem nächsten Export. Bekannte Sparpläne zählen solange geschätzt mit ihrem
/// Kaufpreis; alles andere bleibt sichtbar offen, denn ob es ein Kauf war, weiß nur der Export. Reine Funktion.
/// </summary>
public static class PendingMoves
{
    /// <summary>So viele Ausführungen müssen zusammenpassen, damit es ein Plan ist und kein Zufall.</summary>
    private const int MinRuns = 3;
    private const decimal AmountTolerance = 0.05m;
    /// <summary>Wochenenden und Feiertage verschieben die Ausführung, die Bank bucht noch etwas später.</summary>
    private const int MonthlySlack = 5, WeeklySlack = 2;

    /// <summary>Laufende Sparpläne laut Buchungen eines Kontos.</summary>
    public static IReadOnlyList<SavingsPlan> PlansOf(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets)
    {
        var buys = transactions.Where(t => t.Type == TransactionType.Buy && t.Status != TransactionStatus.Ignored).Select(t => (Tx: t, Bought: t.Legs.Where(l => l.Direction == LegDirection.In && !l.IsFee).ToList(),
                Paid: t.Legs.Where(l => l.Direction == LegDirection.Out && assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Fiat, Symbol: "EUR" }).Sum(l => l.Amount)))
            .Where(b => b.Bought.Count == 1 && b.Paid > 0).Select(b => (b.Bought[0].AssetId, b.Paid, Day: BerlinTime.DateOf(b.Tx.TimestampUtc))).ToList();
        if (buys.Count == 0) return [];
        var newest = transactions.Max(t => BerlinTime.DateOf(t.TimestampUtc));
        return buys.GroupBy(b => b.AssetId).Select(g => PlanOf(g.Key, g.OrderBy(b => b.Day).Select(b => (b.Paid, b.Day)).ToList(), newest)).OfType<SavingsPlan>().ToList();
    }

    private static SavingsPlan? PlanOf(Guid asset, List<(decimal Paid, DateOnly Day)> buys, DateOnly newest)
    {
        foreach (var amount in buys.AsEnumerable().Reverse().Select(b => b.Paid).Distinct().Take(MinRuns))
        {
            var days = buys.Where(b => Math.Abs(b.Paid - amount) <= AmountTolerance).Select(b => b.Day).Distinct().TakeLast(MinRuns + 1).ToList();
            if (days.Count < MinRuns) continue;
            var gaps = days.Zip(days.Skip(1), (a, b) => b.DayNumber - a.DayNumber).ToList();
            var (months, every) = gaps.All(g => g is >= 26 and <= 36) ? (1, 0) : gaps.All(g => g is >= 85 and <= 98) ? (3, 0) : gaps.All(g => g is >= 12 and <= 16) ? (0, 14) : gaps.All(g => g is >= 5 and <= 9) ? (0, 7) : (0, 0);
            if (months + every == 0) continue;
            var plan = new SavingsPlan(asset, amount, months, every, days[^1]);
            // Fiel schon vor dem letzten Export eine Ausführung aus, ist der Plan beendet.
            return NextOf(plan, 1).AddDays(SlackOf(plan)) >= newest ? plan : null;
        }

        return null;
    }

    private static DateOnly NextOf(SavingsPlan p, int times) => p.Months > 0 ? p.Last.AddMonths(p.Months * times) : p.Last.AddDays(p.Days * times);

    private static int SlackOf(SavingsPlan p) => p.Months > 0 ? MonthlySlack : WeeklySlack;

    /// <param name="moves">Bewegungen nach dem letzten Export in Euro.</param>
    public static (IReadOnlyList<EstimatedBuy> Bought, IReadOnlyList<BankMove> Open) Explain(IReadOnlyList<BankMove> moves, IReadOnlyList<SavingsPlan> plans, DateOnly today)
    {
        var (bought, open) = (new List<EstimatedBuy>(), moves.OrderBy(m => m.Day).ToList());
        var expected = plans.SelectMany(p => Enumerable.Range(1, 60).Select(i => (Plan: p, Day: NextOf(p, i))).TakeWhile(e => e.Day <= today.AddDays(SlackOf(p)))).OrderBy(e => e.Day).ToList();
        while (expected.Count > 0)
        {
            var (plan, day) = expected[0];
            // Laufen mehrere Pläne mit demselben Betrag am selben Tag, ist die Zuordnung eindeutig, sobald gleich viele Abbuchungen da sind.
            var due = expected.Where(e => Math.Abs(e.Plan.Amount - plan.Amount) <= AmountTolerance && e.Day.DayNumber - day.DayNumber <= SlackOf(plan)).DistinctBy(e => e.Plan.AssetId).ToList();
            var paid = open.Where(m => Math.Abs(m.Amount + plan.Amount) <= AmountTolerance && due.Any(e => Math.Abs(m.Day.DayNumber - e.Day.DayNumber) <= SlackOf(e.Plan))).ToList();
            if (paid.Count == due.Count)
                foreach (var (d, m) in due.Zip(paid))
                {
                    bought.Add(new(m.AccountId, d.Plan.AssetId, -m.Amount, m.Day));
                    open.Remove(m);
                }

            foreach (var d in due) expected.Remove(d);
        }

        return (bought, open);
    }
}
