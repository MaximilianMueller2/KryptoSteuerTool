namespace KryptoSteuer.Application.Bitcoin;

public sealed record WavePoint(DateOnly Day, double Price, bool IsTop, string Label);

/// <summary>Ein Pfeil des Szenarios: Der Kurs erreicht den Bereich zwischen <paramref name="From"/> und <paramref name="To"/>.</summary>
/// <param name="Label">Nummer oder Buchstabe der erwarteten Welle; leer, wenn die Zählung damit hinfällig wäre.</param>
/// <param name="From">Zuerst erreichter Rand; ab hier zählt der Schritt als eingetreten.</param>
/// <param name="Chance">Anteil aller Verläufe, die bis hierhin so laufen.</param>
/// <param name="Early">Ein Viertel dieser Verläufe war schon früher da, bis <paramref name="Late"/> sind es drei Viertel.</param>
public sealed record ScenarioStep(string Label, bool Up, double From, double To, double Chance, DateOnly Early, DateOnly Middle, DateOnly Late);

public enum ScenarioKind
{
    /// <summary>Die Zählung läuft weiter wie von Elliott beschrieben.</summary>
    Count,

    /// <summary>Erst die Gegenbewegung, dann über deren Ausgangspunkt hinaus: Die vorige Bewegung war beendet.</summary>
    Turn,

    /// <summary>Ohne nennenswerte Gegenbewegung weiter in die bisherige Richtung.</summary>
    Straight,

    /// <summary>Die Zählung war falsch.</summary>
    Broken,
}

/// <param name="Chance">Anteil der Verläufe, in denen das Szenario eintritt. Die Szenarien schließen sich gegenseitig aus.</param>
/// <param name="Limit">Hinter diesem Kurs ist das Szenario hinfällig.</param>
/// <param name="Route">Beispielhafter Verlauf mit Schwüngen; leer, wenn zu wenige Verläufe das Szenario nehmen.</param>
public sealed record Scenario(ScenarioKind Kind, double Chance, double Limit, IReadOnlyList<ScenarioStep> Steps, WaveRoute? Route = null);

/// <summary>Rückrechnung des jeweils wahrscheinlichsten Szenarios.</summary>
/// <param name="Named">Durchschnittlich genannte Chance.</param>
/// <param name="Happened">So oft trat es ein.</param>
/// <param name="Inside">Anteil der Tage, an denen der Kurs dann im Korridor des Pfeils lag.</param>
public sealed record ScenarioRecord(int Cases, double Named, double Happened, double? Inside = null);

/// <summary>Elliott-Zählung bis heute und die Szenarien danach, das wahrscheinlichste zuerst.</summary>
/// <param name="Id"><c>weeks</c>, <c>months</c> oder <c>years</c>.</param>
/// <param name="Swing">Kleinste gezählte Bewegung als Anteil des Kurses; sie folgt der üblichen Schwankung des Coins.</param>
/// <param name="Running">Die laufende Welle.</param>
/// <param name="Up">Richtung der laufenden Welle.</param>
/// <param name="Open">Anteil der Verläufe, in denen bis zum Ende des Zeitraums keines der Szenarien eintritt.</param>
/// <param name="Record"><c>null</c>, wenn es zu wenige frühere Fälle gibt.</param>
public sealed record ScenarioView(string Id, int Days, double Swing, string Running, bool Up, IReadOnlyList<WavePoint> Points, IReadOnlyList<Scenario> Scenarios, double Open, ScenarioRecord? Record)
{
    /// <summary>Unterstützungen und Widerstände, an denen die Pfeile drehen.</summary>
    public IReadOnlyList<PriceLevel> Levels { get; init; } = [];
}

/// <summary>
/// Setzt die Elliott-Zählung in die Zukunft fort. Woher die Kurse stammen: feste Verhältnisse der Wellen zueinander (Fibonacci), gemessen auf logarithmischer Skala.
/// Woher die Chancen stammen: aus den Verläufen der Prognose, nicht aus der Zählung. Es gilt die Zählung mit den meisten bestätigten Wellen, über die im Zeitraum meist entschieden wird.
/// </summary>
public static class WaveScenarios
{
    /// <param name="Factor">Kleinste gezählte Bewegung in üblichen Tagesschwankungen.</param>
    public sealed record Scale(string Id, double Factor, int Days);

    public static readonly IReadOnlyList<Scale> Scales = [new("weeks", 3, 120), new("months", 6, 365), new("years", 12, 1460)];

    /// <param name="Named">Damals genannte Chance des wahrscheinlichsten Szenarios.</param>
    /// <param name="Inside">Anteil der Tage im Korridor, falls das Szenario eintrat.</param>
    public sealed record Checked(double Named, bool Happened, ScenarioKind Kind, string Running, double? Inside = null);

    private const int LookBack = 4 * 365;
    /// <summary>Seltenere Schritte beruhen auf zu wenigen Verläufen und fallen weg, außer sie machen das Szenario aus.</summary>
    private const double MinStep = 0.02;
    /// <summary>Seltenere Folgeschritte stehen nur in der Karte, nicht im Pfeil.</summary>
    private const double ShownStep = 0.1;
    /// <summary>Bleibt bei einer Zählung mehr offen, liegen ihre Ziele für den Zeitraum zu weit weg.</summary>
    private const double MaxOpen = 0.35;

    private sealed record Goal(string Label, bool Up, double From, double To, double? Fail);

    /// <param name="Decisive">Mit diesem Schritt ist das Szenario eingetreten.</param>
    private sealed record Plan(ScenarioKind Kind, int Decisive, double Limit, Goal[] Goals);

    /// <summary>Alle Kurse logarithmisch und so gespiegelt, dass die laufende Welle steigt.</summary>
    private sealed record Counting(string Running, int Sign, Pivot[] Points, string[] Labels, Plan[] Plans);

    /// <param name="paths">Verläufe ab heute: logarithmische Veränderung je Tag.</param>
    public static IReadOnlyList<ScenarioView> Today(IReadOnlyList<double> closes, DateOnly start, float[][] paths, IReadOnlyDictionary<string, ScenarioRecord>? records = null)
    {
        var day = start.AddDays(closes.Count - 1);
        return [.. Scales.Select(s => View(s)).OfType<ScenarioView>()];

        ScenarioView? View(Scale scale)
        {
            var swing = Swing(closes, scale);
            var days = Math.Min(scale.Days, paths[0].Length);
            if (Best(closes, swing, paths, days) is not var (count, arrivals)) return null;
            var levels = PriceLevels.Find(closes, swing);
            var scenarios = count.Plans.Select((plan, p) =>
            {
                var steps = plan.Goals.Select((g, i) => Step(count, g, arrivals[p][i], paths.Length)).ToArray();
                return (Plan: plan, Steps: steps, steps[plan.Decisive].Chance);
            }).OrderByDescending(s => s.Chance).Select((s, rank) => new Scenario(s.Plan.Kind, s.Chance, Price(count, s.Plan.Limit), [.. s.Steps.TakeWhile((x, i) => i <= s.Plan.Decisive || x.Chance >= MinStep)],
                Route(count, s.Plan, s.Steps, levels, swing, days, rank == 0))).ToArray();
            return new(scale.Id, scale.Days, Math.Round(swing, 2), count.Running, count.Sign > 0,
                [.. count.Points.Select((p, i) => new WavePoint(start.AddDays(p.Index), p.Price, p.IsTop, count.Labels[i]))], scenarios, Math.Max(0, 1 - scenarios.Sum(s => s.Chance)), records?.GetValueOrDefault(scale.Id)) { Levels = levels };
        }

        // Nach dem Ziel kehrt der Kurs meist ein Stück um. Zeigte jeder Pfeil auch das, liefen Aufwärts und Abwärts am Ende in dieselbe Richtung.
        WaveRoute? Route(Counting count, Plan plan, ScenarioStep[] steps, IReadOnlyList<PriceLevel> levels, double swing, int days, bool further)
        {
            var (goals, now) = (Relative(count, plan, Math.Log(closes[^1])), Math.Log(closes[^1]));
            var taken = paths.Select(p => (Path: p, Hits: Hits(count.Sign, goals, p, days))).Where(p => p.Hits.Count > plan.Decisive).ToArray();
            var shown = steps.TakeWhile((s, i) => i <= plan.Decisive || (further && s.Chance >= ShownStep)).Select(s => (s.Up, Math.Log(Math.Sqrt(s.From * s.To)) - now)).ToArray();
            return WaveRoutes.Build(taken, shown, plan.Decisive, levels, swing, day, closes[^1]);
        }

        ScenarioStep Step(Counting count, Goal g, int[] arrivals, int runs)
        {
            DateOnly At(double q) => day.AddDays(arrivals.Length == 0 ? 0 : arrivals[(int)Math.Round((arrivals.Length - 1) * q)]);
            return new(g.Label, g.Up == count.Sign > 0, Price(count, g.From), Price(count, g.To), arrivals.Length / (double)runs, At(0.25), At(0.5), At(0.75));
        }
    }

    /// <summary>Ob das wahrscheinlichste Szenario eines früheren Tages eintrat; <c>null</c> ohne Zählung.</summary>
    /// <param name="closes">Alle Kurse, auch die nach <paramref name="at"/>; sie dienen nur zum Vergleich.</param>
    public static Checked? Check(IReadOnlyList<double> closes, int at, Scale scale, float[][] paths)
    {
        double[] known = [.. closes.Take(at + 1)];
        if (Best(known, Swing(known, scale), paths, scale.Days) is not var (count, arrivals)) return null;
        var now = Math.Log(closes[at]);
        var (plan, chance) = count.Plans.Select((p, i) => (Plan: p, Chance: arrivals[i][p.Decisive].Length / (double)paths.Length)).MaxBy(p => p.Chance);
        float[] actual = [.. Enumerable.Range(1, scale.Days).Select(d => (float)(Math.Log(closes[at + d]) - now))];
        var goals = Relative(count, plan, now);
        if (Hits(count.Sign, goals, actual, scale.Days) is not { } hits || hits.Count <= plan.Decisive) return new(chance, false, plan.Kind, count.Running);
        float[][] taken = [.. paths.Where(p => Hits(count.Sign, goals, p, scale.Days).Count > plan.Decisive)];
        return new(chance, true, plan.Kind, count.Running, WaveRoutes.Inside(taken, actual, hits[plan.Decisive]));
    }

    /// <summary>Kleinste gezählte Bewegung, auf ganze Prozent gerundet, damit die Zählung nicht mit jedem Tag springt.</summary>
    private static double Swing(IReadOnlyList<double> closes, Scale scale)
    {
        var from = Math.Max(1, closes.Count - LookBack);
        var moves = Enumerable.Range(from, closes.Count - from).Select(i => Math.Log(closes[i] / closes[i - 1])).ToArray();
        var mean = moves.Average();
        return Math.Max(0.03, Math.Round(Math.Exp(scale.Factor * Math.Sqrt(moves.Average(m => (m - mean) * (m - mean)))) - 1, 2));
    }

    private static double Price(Counting count, double level) => PriceOutlook.Rounded(Math.Exp(count.Sign * level));

    /// <summary>Tage je Schritt, an denen die Verläufe ihn erreichten, aufsteigend.</summary>
    private static int[][] Arrivals(Counting count, Plan plan, double now, float[][] paths, int days)
    {
        var goals = Relative(count, plan, now);
        // Je Schritt gezählt, wie viele Verläufe ihn an welchem Tag erreichten; daraus folgt die aufsteigende Liste ohne Sortieren.
        int[][] counts = [.. goals.Select(_ => new int[days + 1])];
        Span<int> hits = stackalloc int[goals.Length];
        foreach (var path in paths)
        {
            var reached = Hits(count.Sign, goals, path, days, hits);
            for (var i = 0; i < reached; i++) counts[i][hits[i]]++;
        }

        return [.. counts.Select(perDay =>
        {
            var sorted = new int[perDay.Sum()];
            for (int day = 0, at = 0; day < perDay.Length; day++)
                for (var n = perDay[day]; n > 0; n--) sorted[at++] = day;
            return sorted;
        })];
    }

    private static (bool Up, double At, double? Fail)[] Relative(Counting count, Plan plan, double now) =>
        [.. plan.Goals.Select(g => (g.Up, g.From - count.Sign * now, g.Fail - count.Sign * now))];

    /// <summary>Tag je erreichtem Schritt. Es zählen nur Schritte, vor denen der Verlauf alle anderen in dieser Reihenfolge durchlief.</summary>
    private static List<int> Hits(int sign, (bool Up, double At, double? Fail)[] goals, float[] path, int days)
    {
        Span<int> hits = stackalloc int[goals.Length];
        return [.. hits[..Hits(sign, goals, path, days, hits)]];
    }

    /// <summary>Dasselbe ohne eigene Liste: füllt <paramref name="result"/> und nennt die Zahl der erreichten Schritte.</summary>
    private static int Hits(int sign, (bool Up, double At, double? Fail)[] goals, float[] path, int days, Span<int> result)
    {
        var (reached, d) = (0, 0);
        foreach (var (up, at, fail) in goals)
        {
            // Ohne Grenze zum Scheitern wird keine je erreicht.
            var limit = fail ?? (up ? double.NegativeInfinity : double.PositiveInfinity);
            var hit = false;
            for (; d < days; d++)
            {
                double v = sign * path[d];
                if (up ? v >= at : v <= at)
                {
                    hit = true;
                    break;
                }

                if (up ? v <= limit : v >= limit) break;
            }

            if (!hit) break;
            result[reached++] = d + 1;
        }

        return reached;
    }

    /// <summary>Die Zählung samt Ankunftstagen je Szenario und Schritt.</summary>
    private static (Counting Count, int[][][] Arrivals)? Best(IReadOnlyList<double> closes, double swing, float[][] paths, int days)
    {
        (Counting Count, int[][][] Arrivals)? best = null;
        var least = double.MaxValue;
        foreach (var count in Find(closes, swing))
        {
            int[][][] arrivals = [.. count.Plans.Select(p => Arrivals(count, p, Math.Log(closes[^1]), paths, days))];
            var open = 1 - (count.Plans.Select((p, i) => arrivals[i][p.Decisive].Length).Sum() / (double)paths.Length);
            if (open < least) (best, least) = ((count, arrivals), open);
            if (open <= MaxOpen) return (count, arrivals);
        }

        return best;
    }

    /// <summary>Alle gültigen Zählungen, die mit den meisten bestätigten Wellen zuerst.</summary>
    private static IEnumerable<Counting> Find(IReadOnlyList<double> closes, double swing)
    {
        var pivots = ZigZag.Find(closes, swing);
        if (pivots.Count < 2) return [];
        // Der letzte bestätigte Wendepunkt beginnt die laufende Welle.
        var sign = pivots[^1].IsTop ? -1 : 1;
        var x = sign * Math.Log(closes[^1]);
        (Pivot[] Points, double[] V)? Last(int n) => pivots.Count < n ? null : (pivots.TakeLast(n).ToArray(), [.. pivots.TakeLast(n).Select(p => sign * Math.Log(p.Price))]);
        return Candidates().OfType<Counting>();

        IEnumerable<Counting?> Candidates()
        {
            if (Last(8) is var (p8, v8) && IsImpulse(v8.AsSpan(0, 6), -1) && v8[7] > v8[5])
                yield return Push("C", p8, ["0", "1", "2", "3", "4", "5", "A", "B"], v8[7], Ladder(v8[7], v8[6] - v8[5], 0.618, 1, 1.618, 2.618), ["1", "2"]);
            if (Last(7) is var (p7, v7) && IsImpulse(v7.AsSpan(0, 6), 1))
                yield return Pull("B", "C", p7, ["0", "1", "2", "3", "4", "5", "A"], v7[6], v7[5], v7[5]);
            if (Last(6) is var (p6, v6) && IsImpulse(v6, -1) && x < v6[0])
                yield return Push("A", p6, ["0", "1", "2", "3", "4", "5"], v6[5], [.. Ladder(v6[5], v6[0] - v6[5], 0.382, 0.618, 0.786), v6[0]], ["B", "C"]);
            if (Last(5) is var (p5, v5) && v5[2] > v5[0] && v5[3] > v5[1] && v5[4] > v5[1])
                yield return Push("5", p5, ["0", "1", "2", "3", "4"], v5[4], [v5[3], .. Ladder(v5[4], v5[3] - v5[0], 1, 1.618, 2.618).Where(l => l > v5[3])], ["A", "B"]);
            // Welle 4 darf das Ende von Welle 1 nicht überschreiten.
            if (Last(4) is var (p4, v4) && v4[2] < v4[0] && v4[3] < v4[1] && v4[2] > v4[1])
                yield return Pull("4", "5", p4, ["0", "1", "2", "3"], v4[3], v4[2], v4[1]);
            if (Last(3) is var (p3, v3) && v3[2] > v3[0])
                yield return Push("3", p3, ["0", "1", "2"], v3[2], Ladder(v3[2], v3[1] - v3[0], 1, 1.618, 2.618, 4.236), ["4", "5"]);
            if (Last(2) is var (p2, v2))
            {
                yield return Pull("B", "C", p2, ["", "A"], v2[1], v2[0], v2[0]);
                yield return Push("1", p2, ["", "0"], v2[1], Ladder(v2[1], v2[0] - v2[1], 1.272, 1.618, 2.618, 4.236), ["2", "3"]);
            }
        }

        // Welle mit dem Trend: Ziel, danach Rücksetzer und nächste Welle; oder zuerst zurück hinter ihren Beginn.
        Counting? Push(string running, Pivot[] points, string[] labels, double origin, double[] levels, string[] then)
        {
            if (Zone(levels) is not var (near, far)) return null;
            var top = (near + far) / 2;
            var further = origin - 0.382 * (near - origin);
            return new(running, sign, points, labels,
            [
                new(ScenarioKind.Count, 0, origin, [new(running, true, near, far, origin), Back(then[0], origin, top), new(then[1], true, top, top + 0.382 * (top - origin), origin)]),
                new(ScenarioKind.Broken, 0, near, [new("", false, origin, further, near), Back("", x, (origin + further) / 2)]),
            ]);
        }

        // Gegenbewegung: danach neues Extrem, Bruch des Ausgangspunkts, oder die Gegenbewegung bleibt aus.
        Counting? Pull(string running, string next, Pivot[] points, string[] labels, double origin, double top, double limit)
        {
            var length = top - origin;
            var levels = running == "4" ? Ladder(origin, length, 0.382, 0.5) : Ladder(origin, length, 0.5, 0.786);
            if (x >= limit || levels[0] >= limit) return null;
            var (near, far) = (levels[0], Math.Min(levels[1], limit));
            var (further, beyond) = (origin - 0.382 * length, Math.Max(top, limit) + 0.272 * length);
            Goal[] first = x >= near ? [] : [new(running, true, near, far, origin)];
            Goal fall = new(next, false, origin, further, limit), rise = new("", true, limit, beyond, origin);
            Plan[] plans =
            [
                new(ScenarioKind.Count, first.Length, limit, [.. first, fall, Back("", Math.Max(x, (near + far) / 2), (origin + further) / 2)]),
                new(ScenarioKind.Turn, first.Length, origin, [.. first, rise, Back("", origin, (limit + beyond) / 2)]),
            ];
            return new(running, sign, points, labels, first.Length == 0 ? plans : [.. plans, new(ScenarioKind.Straight, 0, near, [fall with { Label = "", Fail = near }, Back("", top, (origin + further) / 2)])]);
        }

        // Übliche Gegenbewegung: 38,2 bis 61,8 % der Strecke davor.
        static Goal Back(string label, double from, double to) => new(label, from > to, to + 0.382 * (from - to), to + 0.618 * (from - to), null);

        // Der nächste Bereich, den der Kurs noch vor sich hat.
        (double Near, double Far)? Zone(double[] levels)
        {
            for (var i = 0; i + 1 < levels.Length; i++) if (levels[i] > x + Math.Log(1 + swing) / 4) return (levels[i], levels[i + 1]);
            return null;
        }
    }

    private static double[] Ladder(double origin, double length, params double[] ratios) => [.. ratios.Select(r => origin + r * length)];

    /// <summary>Fünf regelgerechte Wellen: 2 läuft nicht hinter den Beginn von 1 zurück, 3 ist nicht die kürzeste, 4 überschneidet 1 nicht.</summary>
    private static bool IsImpulse(ReadOnlySpan<double> v, int sign)
    {
        double V(ReadOnlySpan<double> s, int i) => sign * s[i];
        var (first, third, fifth) = (V(v, 1) - V(v, 0), V(v, 3) - V(v, 2), V(v, 5) - V(v, 4));
        return V(v, 2) > V(v, 0) && V(v, 3) > V(v, 1) && V(v, 4) > V(v, 1) && V(v, 5) > V(v, 3) && !(third < first && third < fifth);
    }
}
