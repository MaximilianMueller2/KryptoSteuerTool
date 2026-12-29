namespace KryptoSteuer.Application.Bitcoin;

/// <param name="Level">Früherer Wendekurs, an dem der Verlauf hier dreht.</param>
/// <param name="Goal">Ziel eines Schritts statt eines Schwungs dazwischen.</param>
public sealed record RoutePoint(DateOnly Day, double Price, double? Level, bool Goal);

/// <summary>Beispielhafter Weg durch ein Szenario.</summary>
/// <param name="Every">Tage zwischen zwei Werten von <paramref name="Low"/> und <paramref name="High"/>; der erste Wert gilt für heute.</param>
/// <param name="Low">Unterer Rand des Korridors, in dem 80 % der Verläufe mit diesem Szenario liegen.</param>
public sealed record WaveRoute(IReadOnlyList<RoutePoint> Points, int Every, IReadOnlyList<double> Low, IReadOnlyList<double> High);

/// <summary>
/// Kurse laufen nicht in geraden Linien. Deshalb folgt der Pfeil einem der Verläufe, die das Szenario nehmen: dem, der nah an deren Mitte bleibt, die Ziele zur üblichen Zeit erreicht
/// und dessen Schwünge an früheren Wendekursen drehen.
/// </summary>
internal static class WaveRoutes
{
    private const int MinPaths = 20, Finalists = 60, MaxTurns = 4, Values = 40;
    private const double Low = 0.1, High = 0.9;
    /// <summary>Gewicht der Wendekurse gegenüber der Nähe zur Mitte.</summary>
    private const double LevelWeight = 0.5;

    /// <param name="taken">Verläufe mit diesem Szenario und die Tage, an denen sie seine Schritte erreichten.</param>
    /// <param name="goals">Richtung und Mitte des Zielbereichs je gezeigtem Schritt, als logarithmische Veränderung ab heute.</param>
    public static WaveRoute? Build(IReadOnlyList<(float[] Path, List<int> Hits)> taken, IReadOnlyList<(bool Up, double Middle)> goals, int decisive, IReadOnlyList<PriceLevel> levels, double swing, DateOnly day, double price)
    {
        // Folgeschritte nur, wenn genug Verläufe sie noch nehmen.
        while (goals.Count > decisive + 1 && taken.Count(t => t.Hits.Count >= goals.Count) < MinPaths) goals = [.. goals.Take(goals.Count - 1)];
        var group = taken.Where(t => t.Hits.Count >= goals.Count).ToArray();
        if (group.Length < MinPaths) return null;

        int[] due = [.. goals.Select((_, i) => Ranks.Median<int>(group.Select(t => t.Hits[i]).ToArray()))];
        // Der Pfeil soll dann ankommen, wann es auch der genannte Zeitraum sagt: in der mittleren Hälfte der Ankünfte.
        (int Early, int Late)[] window = [.. goals.Select((_, i) => Quarters(taken.Where(t => t.Hits.Count > i).Select(t => t.Hits[i])))];
        var timely = group.Where(t => window.Take(decisive + 1).Select((w, i) => t.Hits[i] >= w.Early && t.Hits[i] <= w.Late).All(x => x)).ToArray();
        var middle = Ranks.Middles([.. group.Select(t => t.Path)], due[^1], parallel: false);
        double[] known = [.. levels.Select(l => Math.Log(l.Price / price))];
        var (unit, near) = (Math.Log(1 + swing), PriceLevels.Width(swing));

        var best = (timely.Length > 0 ? timely : group).Select(t => (t.Path, t.Hits, Off: Apart(t.Path, middle) / unit + due.Select((d, i) => Math.Abs(t.Hits[i] - d) / (double)due[^1]).Sum()))
            .OrderBy(t => t.Off).Take(Finalists).Select(t => (t.Off, Ends: Ends(t.Path, t.Hits, goals, window, unit / 2), t.Path)).Select(t => (t.Off, t.Ends, Turns: Turns(t.Path, t.Ends, goals, swing)))
            .MinBy(t => t.Off + LevelWeight * (t.Turns.Count == 0 ? 0.5 : t.Turns.Average(p => Math.Min(1, Distance(p.Value) / (3 * near)))));

        var points = new List<RoutePoint> { new(day, PriceOutlook.Rounded(price), null, false) };
        for (var i = 0; i < goals.Count; i++)
        {
            foreach (var (_, at, value) in best.Turns.Where(t => t.Step == i))
            {
                double? level = Distance(value) <= near ? known.MinBy(k => Math.Abs(k - value)) : null;
                points.Add(new(day.AddDays(at), PriceOutlook.Rounded(price * Math.Exp(level ?? value)), level is { } l ? PriceOutlook.Rounded(price * Math.Exp(l)) : null, false));
            }

            points.Add(new(day.AddDays(best.Ends[i].Day), PriceOutlook.Rounded(price * Math.Exp(best.Ends[i].Value)), null, true));
        }

        var last = points[^1].Day.DayNumber - day.DayNumber;
        var every = Math.Max(1, last / Values);
        var edges = Edges([.. taken.Select(t => t.Path)], [.. Enumerable.Range(1, last / every).Select(k => k * every)]);
        return new(points, every, [PriceOutlook.Rounded(price), .. edges.Select(e => PriceOutlook.Rounded(price * Math.Exp(e.Low)))], [PriceOutlook.Rounded(price), .. edges.Select(e => PriceOutlook.Rounded(price * Math.Exp(e.High)))]);

        double Distance(double value) => known.Length == 0 ? double.MaxValue : known.Min(k => Math.Abs(k - value));
    }

    /// <summary>Anteil der Tage bis <paramref name="days"/>, an denen der Kurs im Korridor lag.</summary>
    public static double? Inside(float[][] taken, float[] actual, int days)
    {
        if (taken.Length < MinPaths) return null;
        var inside = Edges(taken, [.. Enumerable.Range(1, days)]).Zip(actual).Count(p => p.Second >= p.First.Low && p.Second <= p.First.High);
        return inside / (double)days;
    }

    private static (double Low, double High)[] Edges(float[][] paths, int[] days) =>
        [.. Ranks.PerDay(paths, [.. days.Select(d => d - 1)], [(int)Math.Round((paths.Length - 1) * Low), (int)Math.Round((paths.Length - 1) * High)], parallel: false).Select(e => ((double)e[0], (double)e[1]))];

    /// <summary>Mittlerer Abstand eines Verlaufs zum mittleren Verlauf.</summary>
    private static double Apart(float[] path, float[] middle)
    {
        double sum = 0;
        for (var d = 0; d < middle.Length; d++) sum += Math.Abs(path[d] - middle[d]);
        return sum / middle.Length;
    }

    /// <summary>Wo der Verlauf in jedem Zielbereich dreht: höchstens in dessen Mitte, spätestens am Ende des genannten Zeitraums und bevor er zum nächsten Ziel aufbricht.</summary>
    private static (int Day, double Value)[] Ends(float[] path, List<int> hits, IReadOnlyList<(bool Up, double Middle)> goals, (int Early, int Late)[] window, double turn)
    {
        return [.. goals.Select((g, i) =>
        {
            var (sign, best) = (g.Up ? 1 : -1, hits[i]);
            for (var d = hits[i]; d <= Math.Min(Math.Max(hits[i], window[i].Late), i + 1 < goals.Count ? hits[i + 1] - 1 : path.Length) && sign * path[best - 1] < sign * g.Middle && sign * (path[best - 1] - path[d - 1]) < turn; d++)
                if (sign * path[d - 1] > sign * path[best - 1]) best = d;
            return (best, sign * Math.Min(sign * path[best - 1], sign * g.Middle));
        })];
    }

    /// <summary>Die größten Schwünge zwischen heute und jedem Ziel, höchstens <see cref="MaxTurns"/> je Schritt.</summary>
    private static List<(int Step, int Day, double Value)> Turns(float[] path, (int Day, double Value)[] ends, IReadOnlyList<(bool Up, double Middle)> goals, double swing)
    {
        var result = new List<(int, int, double)>();
        for (int i = 0, from = 0; i < goals.Count; from = ends[i++].Day)
        {
            double[] part = [from == 0 ? 1 : Math.Exp(path[from - 1]), .. path[from..ends[i].Day].Select(v => Math.Exp(v))];
            Pivot[] turns;
            var least = swing / 2;
            do
            {
                // Ein Hoch gleich nach einem Ziel oben gehört noch zu diesem Ziel; der letzte Schwung vor einem Ziel oben ist ein Tief.
                turns = [.. ZigZag.Find(part, least).SkipWhile((p, k) => k == 0 && (p.Index == 0 || (i > 0 && p.IsTop == goals[i - 1].Up)))];
                if (turns.Length > 0 && turns[^1].IsTop == goals[i].Up) turns = turns[..^1];
                least *= 1.25;
            }
            while (turns.Length > MaxTurns);
            result.AddRange(turns.Select(t => (i, from + t.Index, Math.Log(t.Price))));
        }

        return result;
    }

    private static (int Early, int Late) Quarters(IEnumerable<int> values)
    {
        var sorted = values.Order().ToArray();
        return (sorted[sorted.Length / 4], sorted[sorted.Length * 3 / 4]);
    }
}
