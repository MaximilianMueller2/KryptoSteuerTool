using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Assets;

/// <summary>Ob ein Muster im Jahreslauf in zwei getrennten Zeiträumen trug. Reine Funktionen.</summary>
public static class Seasonality
{
    /// <summary>So viele Jahre braucht jeder Zeitraum.</summary>
    private const int MinYears = 5;

    public static SeasonView? Calculate(IReadOnlyList<MonthReturn> months, int split)
    {
        var (first, second) = (Of(m => m.Year < split), Of(m => m.Year >= split));
        if (first is null || second is null) return null;
        SeasonMonth[] all = [.. Enumerable.Range(0, 12).Select(i => new SeasonMonth(i + 1, first[i], second[i]))];
        var known = months.Where(m => !m.Running).ToArray();
        return new(known[0].Year, split, known[^1].Year, all, all.Count(m => m.First > first.Average() == m.Second > second.Average()));

        double[]? Of(Func<MonthReturn, bool> when)
        {
            var part = months.Where(m => !m.Running && when(m)).ToLookup(m => m.Month);
            return Enumerable.Range(1, 12).Any(m => part[m].Count() < MinYears) ? null : [.. Enumerable.Range(1, 12).Select(m => Math.Round(part[m].Average(x => x.Change) * 100, 2))];
        }
    }

    /// <summary>Lief das Winterhalbjahr (November bis April) in den Märkten besser als das Sommerhalbjahr?</summary>
    public static WinterRecord? Winter(IReadOnlyList<IReadOnlyList<MonthReturn>> markets, int split)
    {
        SignalHalf? Half(Func<MonthReturn, bool> when)
        {
            var gains = new List<double>();
            var years = new HashSet<int>();
            foreach (var market in markets)
            {
                var part = market.Where(m => !m.Running && when(m)).ToLookup(m => m.Month is >= 11 or <= 4);
                if (Math.Min(part[true].Count(), part[false].Count()) < MinYears * 6) continue;
                gains.Add((part[true].Average(Log) - part[false].Average(Log)) * 600);
                years.UnionWith(part.SelectMany(p => p).Select(m => m.Year));
            }

            return gains.Count < SignalRecords.MinMarkets ? null : new(years.Min(), years.Max(), gains.Count, gains.Count(g => g > 0), Math.Round(gains.Average(), 1), years.Count);
        }

        static double Log(MonthReturn m) => Math.Log(1 + m.Change);
        SignalHalf?[] halves = [Half(m => m.Year < split), Half(m => m.Year >= split)];
        return halves.Any(h => h is null) ? null : new(SignalRecords.Judge(true, halves!), halves!);
    }
}
