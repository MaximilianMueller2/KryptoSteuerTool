namespace KryptoSteuer.Application.Finance;

/// <summary>Voraussichtlicher Monat, wenn alles bleibt wie bisher.</summary>
/// <param name="Due">Verträge und feste Kosten, die in diesem Monat fällig werden.</param>
/// <param name="Spent">Alle Ausgaben: Fälliges, üblicher Alltag und ein Zuschlag für Seltenes.</param>
/// <param name="Left">Einkommen minus Ausgaben.</param>
/// <param name="Low">In acht von zehn Fällen bleibt so viel übrig wie zwischen <paramref name="Low"/> und <paramref name="High"/>.</param>
public sealed record ForecastMonth(DateOnly Month, decimal Income, decimal Due, decimal Spent, decimal Left, decimal Low, decimal High);

/// <summary>Nachgerechnete frühere Monate: wie oft das Ergebnis in der Spanne lag, die am Ende des Monats davor genannt worden wäre.</summary>
public sealed record ForecastChecks(int Count, int Hits);

/// <param name="Months">Zwölf volle Monate ab dem nächsten.</param>
/// <param name="Basis">Aus so vielen vollen Monaten gelernt.</param>
/// <param name="Checks"><c>null</c>, solange sich nichts nachrechnen lässt.</param>
public sealed record SavingForecast(IReadOnlyList<ForecastMonth> Months, int Basis, ForecastChecks? Checks);

/// <summary>Schreibt das eigene bisherige Verhalten fort: Einkommen, Verträge an ihrem Termin, Alltag. Reine Funktion; sagt nichts über Vermögen, Kurse oder Anlagen.</summary>
public static class SavingForecasts
{
    private const int Ahead = 12;
    /// <summary>Ohne jede Schwankung wäre die Spanne null, und ein Cent Unterschied zählte als Fehler.</summary>
    private const decimal Rounding = 1m;

    internal static SavingForecast? Build(MonthBasis basis, IReadOnlyList<Hindsight> before, decimal? income, DateOnly today)
    {
        if (income is not { } earns || !basis.Enough) return null;
        var next = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        return new([.. Enumerable.Range(0, Ahead).Select(i => MonthOf(basis, earns, next.AddMonths(i)))], basis.Whole.Count, Check(basis, before));
    }

    private static ForecastMonth MonthOf(MonthBasis basis, decimal income, DateOnly month)
    {
        var due = Liquidity.Due(basis.Shown.Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category)), month, month.AddMonths(1).AddDays(-1));
        var spent = due + basis.Everyday!.Value + basis.Rare!.Value;
        var spread = (decimal)(Liquidity.Spread(basis.Rest.Select(r => (double)r).ToList()) * Math.Sqrt(1 + 1.0 / basis.Rest.Count));
        return new(month, income, due, spent, income - spent, income - spent - spread, income - spent + spread);
    }

    /// <summary>Verglichen werden die Ausgaben: Ob ein Gehalt ein paar Tage früher kam, sagt nichts über das Verhalten.</summary>
    private static ForecastChecks? Check(MonthBasis basis, IReadOnlyList<Hindsight> before)
    {
        var checks = before.Select(b => (Expected: MonthOf(b.Basis, b.Income, basis.AllWhole[b.Index].Month), Actual: basis.AllWhole[b.Index].Spent.Values.Sum())).ToList();
        return checks.Count == 0 ? null : new(checks.Count, checks.Count(c => Math.Abs(c.Actual - c.Expected.Spent) <= c.Expected.High - c.Expected.Left + Rounding));
    }
}
