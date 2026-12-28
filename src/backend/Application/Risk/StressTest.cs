using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Risk;

/// <summary>Was frühere Abstürze mit Aktien, Anleihen, Gold und Öl machten, und der gedachte Fall, in dem jede Anlage zugleich so schlecht läuft wie in ihrer schlimmsten Zeit. Reine Funktionen.</summary>
internal static class StressTest
{
    /// <summary>Bis August 1971 legten die USA den Goldpreis fest.</summary>
    private static readonly int FreeGold = MonthGrid.Index(new(1971, 9, 1));

    private const int BondYears = 10, Year = 12;

    public static IReadOnlyList<StressCase> Calculate(RiskMonths m, IReadOnlyList<PastCrash> crashes)
    {
        if (crashes.Count == 0) return [];
        // Preise zählen zum Monat selbst, nicht erst ab der Veröffentlichung: Hier geht es um die Wirkung, nicht um ein Zeichen.
        var (yields, gold, oil) = (m.Of(RiskIds.Yield10), m.Mean(RiskIds.Gold), m.Of(RiskIds.Oil));
        StressCase[] cases = [.. crashes.Select(c =>
        {
            var (peak, low) = (MonthGrid.Index(c.Peak), MonthGrid.Index(c.Trough));
            double? Move(double?[] price) => price[low] / price[peak] - 1;
            int? back = Enumerable.Range(low, m.Last + 1 - low).Where(t => m.Shares[t] >= m.Shares[peak]).Select(t => (int?)(t - low)).FirstOrDefault();
            return new StressCase(c.Peak, low - peak, back, c.Depth, Bonds(yields, peak, low), peak < FreeGold ? null : Move(gold), Move(oil));
        })];
        return
        [
            .. cases,
            // Anleihen und Gold fielen am stärksten, als Aktien nicht abstürzten; auch das kann ein unbekannter Schock mitbringen.
            new(
                null, cases.Max(c => c.Fall), cases.Max(c => c.Recovery), cases.Min(c => c.Shares), Least(cases.Min(c => c.Bonds), WorstYear(m, 0, t => Bonds(yields, t - Year, t))),
                Least(cases.Min(c => c.Gold), WorstYear(m, FreeGold, t => gold[t] / gold[t - Year] - 1)), Least(cases.Min(c => c.Oil), WorstYear(m, 0, t => oil[t] / oil[t - Year] - 1))),
        ];
    }

    private static double? WorstYear(RiskMonths m, int start, Func<int, double?> change) => Enumerable.Range(start + Year, Math.Max(0, m.Last + 1 - start - Year)).Min(change);

    private static double? Least(double? a, double? b) => a is null || b < a ? b : a;

    /// <summary>Wertentwicklung zehnjähriger Staatsanleihen samt Zinsen. Jeden Monat wird die alte zum neuen Zins verkauft und eine neue gekauft.</summary>
    private static double? Bonds(double?[] yields, int from, int to)
    {
        var value = 1.0;
        for (var t = from + 1; t <= to; t++)
        {
            if (yields[t - 1] / 100 is not { } old || yields[t] / 100 is not { } now) return null;
            var discount = Math.Pow(1 + now, -BondYears);
            value *= (now == 0 ? 1 + old * BondYears : old * (1 - discount) / now + discount) + old / 12;
        }

        return value - 1;
    }
}
