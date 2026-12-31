using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Voraussichtliches Guthaben am Ende eines Monats.</summary>
/// <param name="Low">In acht von zehn Fällen liegt das Guthaben zwischen <paramref name="Low"/> und <paramref name="High"/>.</param>
/// <param name="Due">Verträge, die in diesem Monat fällig werden, positiv.</param>
public sealed record LiquidityMonth(DateOnly Day, decimal Expected, decimal Low, decimal High, decimal Due);

/// <summary>Nachgerechnete frühere Prognosen: wie oft das Ergebnis nach drei Monaten in der Spanne lag.</summary>
public sealed record LiquidityChecks(int Count, int Hits);

/// <param name="Months">Zuerst das Ende des laufenden Monats, dann zwölf weitere.</param>
/// <param name="Checks"><c>null</c>, solange es keinen Zeitraum zum Nachrechnen gibt.</param>
public sealed record LiquidityView(DateOnly Today, decimal Cash, IReadOnlyList<LiquidityMonth> Months, LiquidityChecks? Checks);

/// <summary>Rechnet das Guthaben zwölf Monate voraus. Verträge stehen an ihrem Termin, der Rest folgt den eigenen Monaten. Reine Funktion.</summary>
public static class Liquidity
{
    private const int Ahead = 12, CheckAhead = 3, MostChecks = 12;

    /// <summary>Grenzen für 80 % (t-Verteilung) nach Zahl der Monate minus eins: Aus wenigen Monaten ist auch die Schwankung selbst unsicher.</summary>
    private static readonly double[] Wide = [3.078, 1.886, 1.638, 1.533, 1.476, 1.440, 1.415, 1.397, 1.383, 1.372, 1.363];

    private sealed record Flow(DateOnly Day, decimal Net, decimal Saved, decimal Spread, decimal Due);

    /// <summary>Halbe Breite des Bereichs, in dem acht von zehn Monaten liegen.</summary>
    internal static double Spread(IReadOnlyList<double> values)
    {
        var (mean, n) = (values.Average(), values.Count);
        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (n - 1)) * Wide[Math.Min(n - 2, Wide.Length - 1)];
    }

    internal static LiquidityView? Build(SpendingView view, MonthBasis basis, IReadOnlyList<Hindsight> before, decimal? income, bool stated, decimal? cash, DateOnly today)
    {
        if (cash is not { } money || income is not { } earns || !basis.Enough) return null;
        return new(today, money, [.. Flows(view, basis, earns, stated, today, Ahead).Select(f => new LiquidityMonth(f.Day, money + f.Net - f.Saved, money + f.Net - f.Saved - f.Spread, money + f.Net - f.Saved + f.Spread, f.Due))], Check(basis, before));
    }

    /// <summary>Was ab <paramref name="today"/> bis zum Ende jedes Monats zusammenkommt.</summary>
    private static List<Flow> Flows(SpendingView view, MonthBasis basis, decimal income, bool stated, DateOnly today, int months)
    {
        var start = new DateOnly(today.Year, today.Month, 1);
        var running = basis.Shown.Where(r => !r.Ended && r.Amount < 0).ToList();
        var daily = basis.Everyday!.Value + basis.Rare!.Value;
        var values = basis.Whole.Zip(basis.Rest, (m, rest) => (double)((stated ? 0m : m.Income) - rest)).ToList();
        var (deviation, n) = (Spread(values), values.Count);

        var result = new List<Flow>();
        var (net, saved, ahead) = (0m, 0m, 0m);
        for (var i = 0; i <= months; i++)
        {
            var (from, to) = (start.AddMonths(i), start.AddMonths(i + 1).AddDays(-1));
            // Vom laufenden Monat fehlt nur noch der Rest; was schon eingegangen ist, kommt nicht noch einmal.
            var part = i == 0 ? (to.DayNumber - today.DayNumber) / (decimal)to.Day : 1m;
            // Fälliges, das noch nicht gebucht ist (Feiertag, Wochenende), geht vom heutigen Guthaben noch ab.
            var due = Due(running.Where(r => !Categorizer.IsKept(r.Category)), i == 0 ? DateOnly.MinValue : from, to);
            net += (i == 0 ? income * Math.Max(0m, 1m - (view.Months.LastOrDefault(m => m.Month == start)?.Income ?? 0m) / (basis.Income ?? income)) : income) - daily * part - due;
            saved += Due(running.Where(r => Categorizer.IsKept(r.Category)), i == 0 ? DateOnly.MinValue : from, to);
            ahead += part;
            // Zwei Unsicherheiten: die Monate selbst und der Durchschnitt, aus dem sie geschätzt sind.
            result.Add(new(to, net, saved, (decimal)(deviation * Math.Sqrt((double)(ahead + ahead * ahead / n))), due));
        }

        return result;
    }

    internal static decimal Due(IEnumerable<RegularPayment> payments, DateOnly from, DateOnly to) => payments.Sum(r =>
        -r.Amount * Enumerable.Range(1, r.Left ?? 60).Select(i => Recurring.Following(r.Last, r.Rhythm, i)).SkipWhile(d => d < from).TakeWhile(d => d <= to).Count());

    /// <summary>Vergleicht frühere Prognosen mit dem, was dann kam. Umbuchungen bleiben außen vor.</summary>
    private static LiquidityChecks? Check(MonthBasis basis, IReadOnlyList<Hindsight> before)
    {
        var whole = basis.AllWhole;
        var (count, hits) = (0, 0);
        foreach (var b in before.Where(b => b.Index + CheckAhead <= whole.Count).TakeLast(MostChecks))
        {
            // Der letzte Tag eines Monats: Der laufende Monat hat nichts mehr übrig.
            var expected = Flows(b.View, b.Basis, b.Income, false, whole[b.Index].Month.AddDays(-1), CheckAhead)[^1];
            var actual = whole.Skip(b.Index).Take(CheckAhead).Sum(m => m.Income - m.Spent.Values.Sum());
            count++;
            if (Math.Abs(actual - expected.Net) <= expected.Spread + Rounding) hits++;
        }

        return count == 0 ? null : new(count, hits);
    }

    /// <summary>Ohne jede Schwankung wäre die Spanne null, und ein Cent Unterschied zählte als Fehler.</summary>
    private const decimal Rounding = 1m;
}

/// <summary>Der Stand am Ende eines früheren Monats, nur mit dem, was damals bekannt war.</summary>
/// <param name="Index">Der Monat danach in <see cref="MonthBasis.AllWhole"/>.</param>
internal sealed record Hindsight(int Index, SpendingView View, MonthBasis Basis, decimal Income)
{
    private const int Most = 14;

    /// <summary>Einmal für alle Prüfungen.</summary>
    public static IReadOnlyList<Hindsight> Of(SpendingView view, MonthBasis basis)
    {
        var (whole, result) = (basis.AllWhole, new List<Hindsight>());
        for (var i = Math.Max(Budgets.LeastMonths, whole.Count - Most); i < whole.Count; i++)
        {
            var then = whole[i].Month.AddDays(-1);
            // Volle Monate ändern sich nicht mehr; neu ist nur, was damals als regelmäßig galt.
            var known = view with { Months = [.. view.Months.TakeWhile(m => m.Month <= then)], KnownUntil = then, Regular = Lending.Bounded(Recurring.Find(view.Payees, then, then), view.Known, then) };
            if (MonthBasis.Of(known) is { Enough: true, Income: { } income } before) result.Add(new(i, known, before, income));
        }

        return result;
    }
}
