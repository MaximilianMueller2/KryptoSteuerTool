namespace KryptoSteuer.Application.Bitcoin;

public enum WaveSetup { Third, Fifth, Correction }

public sealed record WavePoint(DateOnly Day, double Price, bool IsTop, string Label);

/// <summary>Eine nach den Regeln gültige Zählung, deren Ziel und Grenze noch nicht erreicht sind.</summary>
/// <param name="Swing">Kleinste gezählte Bewegung, z. B. 0,15 für 15 %.</param>
/// <param name="Up">Erwartete Richtung.</param>
/// <param name="Limit">Fällt oder steigt der Kurs darüber hinaus, war die Zählung falsch.</param>
/// <param name="Hits">Frühere gleichartige Lagen, in denen das Ziel vor der Grenze erreicht wurde.</param>
/// <param name="Chance">So oft wäre das bei rein zufälliger Bewegung zu erwarten, allein aus den Abständen zu Ziel und Grenze.</param>
public sealed record WaveCount(double Swing, WaveSetup Setup, bool Up, IReadOnlyList<WavePoint> Points, double Target, double Limit, int Hits, int Cases, double Chance);

/// <summary>
/// Elliott-Wellen streng nach den drei Grundregeln: Welle 2 läuft nicht hinter den Beginn von Welle 1 zurück, Welle 3 ist nicht die kürzeste, Welle 4 überschneidet Welle 1 nicht.
/// Gezählt wird auf logarithmischer Skala. Weil Zählungen sonst Ansichtssache sind, gelten feste Ziele und Grenzen, und jede Lage wird an der Geschichte geprüft.
/// </summary>
public static class ElliottWaves
{
    private static readonly double[] Swings = [0.1, 0.15, 0.2, 0.3];
    private static readonly DateOnly CheckFrom = new(2013, 1, 1);
    private const double MinRetrace = 0.382, MaxRetrace = 0.786, CorrectionTarget = 0.382;

    private sealed record Setup(WaveSetup Kind, int Sign, Pivot[] Points, int Known, double Target, double Limit);

    /// <summary>Alle offenen Zählungen, größte Bewegung zuerst.</summary>
    public static IReadOnlyList<WaveCount> Open(IReadOnlyList<double> closes, DateOnly start)
    {
        var result = new List<WaveCount>();
        foreach (var swing in Swings.OrderDescending())
        {
            var pivots = ZigZag.Find(closes, swing);
            var setups = Enumerable.Range(1, pivots.Count).SelectMany(count => At(pivots, count)).Select(s => (Setup: s, Outcome: Outcome(s, closes))).ToArray();
            foreach (var (s, _) in setups.Where(s => s.Setup.Known == pivots[^1].Known && s.Outcome is null && Between(s.Setup, closes[^1])))
            {
                var before = setups.Where(o => o.Setup.Kind == s.Kind && o.Outcome is not null && start.AddDays(o.Setup.Known) >= CheckFrom && Between(o.Setup, closes[o.Setup.Known])).ToArray();
                result.Add(new(swing, s.Kind, s.Target > s.Limit, [.. s.Points.Select((p, i) => new WavePoint(start.AddDays(p.Index), p.Price, p.IsTop, i.ToString(System.Globalization.CultureInfo.InvariantCulture)))],
                    s.Target, s.Limit, before.Count(o => o.Outcome == true), before.Length, before.Length == 0 ? 0 : before.Average(o => ByChance(o.Setup, closes[o.Setup.Known]))));
            }
        }

        return result;
    }

    /// <summary>Regelgerechte Lagen, die am letzten der ersten <paramref name="count"/> Wendepunkte enden.</summary>
    private static IEnumerable<Setup> At(IReadOnlyList<Pivot> pivots, int count)
    {
        double V(Pivot p, int sign) => sign * Math.Log(p.Price);
        foreach (var sign in (int[])[1, -1])
        {
            // Der Beginn eines Aufwärtsimpulses ist ein Tief, der eines Abwärtsimpulses ein Hoch.
            Pivot[]? Last(int n) => count >= n && pivots[count - n].IsTop == sign < 0 ? [.. Enumerable.Range(count - n, n).Select(i => pivots[i])] : null;
            Setup Make(WaveSetup kind, Pivot[] points, double target, double limit) => new(kind, sign, points, points[^1].Known, Math.Exp(sign * target), Math.Exp(sign * limit));

            if (Last(3) is { } three)
            {
                var v = three.Select(p => V(p, sign)).ToArray();
                var retrace = (v[1] - v[2]) / (v[1] - v[0]);
                if (v[2] > v[0] && retrace is >= MinRetrace and <= MaxRetrace) yield return Make(WaveSetup.Third, three, v[2] + v[1] - v[0], v[0]);
            }

            if (Last(5) is { } five)
            {
                var v = five.Select(p => V(p, sign)).ToArray();
                if (v[2] > v[0] && v[3] > v[1] && v[4] > v[1]) yield return Make(WaveSetup.Fifth, five, v[3], v[1]);
            }

            if (Last(6) is { } six)
            {
                var v = six.Select(p => V(p, sign)).ToArray();
                double first = v[1] - v[0], third = v[3] - v[2], fifth = v[5] - v[4];
                if (v[2] > v[0] && v[3] > v[1] && v[4] > v[1] && v[5] > v[3] && !(third < first && third < fifth))
                    yield return Make(WaveSetup.Correction, six, v[5] - CorrectionTarget * (v[5] - v[0]), v[5]);
            }
        }
    }

    /// <summary><c>true</c>, wenn das Ziel zuerst kam, <c>false</c> bei der Grenze, <c>null</c>, solange beides offen ist.</summary>
    private static bool? Outcome(Setup s, IReadOnlyList<double> closes)
    {
        var up = s.Target > s.Limit;
        for (var i = s.Known + 1; i < closes.Count; i++)
        {
            if (up ? closes[i] >= s.Target : closes[i] <= s.Target) return true;
            if (up ? closes[i] <= s.Limit : closes[i] >= s.Limit) return false;
        }

        return null;
    }

    private static bool Between(Setup s, double price) => price > Math.Min(s.Target, s.Limit) && price < Math.Max(s.Target, s.Limit);

    /// <summary>Zufallsbewegung ohne Trend: Je näher das Ziel im Vergleich zur Grenze liegt, desto eher wird es zuerst erreicht.</summary>
    private static double ByChance(Setup s, double price) => Math.Abs(Math.Log(price / s.Limit)) / Math.Abs(Math.Log(s.Target / s.Limit));
}
