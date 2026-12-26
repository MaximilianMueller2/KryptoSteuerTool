namespace KryptoSteuer.Application.Charting;

/// <summary>Ein früherer Fall: Einstieg zum Schlusskurs, Ausstieg am Ziel, am Stopp oder nach Zeitablauf.</summary>
/// <param name="Usual">Anteil der Einstiege zu beliebigen Zeiten, die bei gleichem Ziel- und Stoppabstand das Ziel erreichten.</param>
/// <param name="Result">Ergebnis nach Gebühren als Vielfaches des eingegangenen Risikos (Abstand zum Stopp).</param>
public readonly record struct PatternCase(PatternId Id, bool Up, int At, bool Right, double Usual, double Result);

/// <summary>Bisherige Bilanz eines Musters.</summary>
/// <param name="Usual">Erwartete Treffer ohne das Muster, als Summe der Einzelwahrscheinlichkeiten.</param>
/// <param name="Average">Mittleres Ergebnis je Fall, als Vielfaches des Risikos.</param>
public sealed record PatternRecord(PatternId Id, bool Up, int Cases, int Right, double Usual, double Average);

/// <summary>Prüft jedes Signal an der Geschichte und vergleicht es mit Einstiegen zu beliebigen Zeiten.</summary>
public static class PatternRecords
{
    /// <summary>Kauf und Verkauf zusammen, 0,1 % je Seite.</summary>
    public const double Costs = 0.002;

    /// <summary>Signale ohne eigenes Ziel: so weit liegen Ziel und Stopp auseinander, in durchschnittlichen Schwankungen, und so viele Kerzen haben sie Zeit.</summary>
    public static (double Move, int Limit) Distance(PatternId id) => id switch
    {
        PatternId.GoldenCross or PatternId.DeathCross => (6, 120),
        PatternId.SupportTest or PatternId.ResistanceTest => (2, 40),
        _ => (2, 20),
    };

    private const int Samples = 120;

    public static IReadOnlyList<PatternRecord> Summarize(IEnumerable<PatternCase> cases) =>
        [.. cases.GroupBy(c => (c.Id, c.Up)).Select(g => new PatternRecord(g.Key.Id, g.Key.Up, g.Count(), g.Count(c => c.Right), g.Sum(c => c.Usual), g.Average(c => c.Result))).OrderBy(r => r.Id).ThenBy(r => r.Up)];

    public static IReadOnlyList<PatternCase> Cases(Series s, IReadOnlyList<FoundPattern> patterns, IReadOnlyList<ChartSignal> signals, IReadOnlyList<TurnZone> zones)
    {
        var cases = new List<PatternCase>();
        var trade = Trader(s);
        void Add(PatternId id, bool up, int at, double target, double stop, int limit)
        {
            if (trade(at, target, stop, limit) is { } t) cases.Add(new(id, up, at, t.Right, t.Usual, t.Result));
        }

        foreach (var p in patterns)
            if (p is { Entry: { } at, Up: { } up, Target: { } target, Stop: { } stop }) Add(p.Id, up, at, target, stop, TradeRun.Limit(p.Known - p.Start));

        // Eine Zone allein ist kein Einstieg. Geprüft wird, was nach ihrer Bestätigung geschah: Stopp am äußeren Rand, Ziel gleich weit entfernt.
        foreach (var z in zones)
        {
            if (z.Confirmed is not { } at) continue;
            var stop = z.IsTop ? z.High : z.Low;
            Add(z.IsTop ? PatternId.TopZone : PatternId.BottomZone, !z.IsTop, at, 2 * s.Close[at] - stop, stop, 2 * TurnZones.Hold);
        }

        foreach (var signal in signals)
        {
            if (signal.Up is not { } up) continue;
            var (move, limit) = Distance(signal.Id);
            var d = (up ? 1 : -1) * move * s.Atr[signal.At];
            Add(signal.Id, up, signal.At, s.Close[signal.At] + d, s.Close[signal.At] - d, limit);
        }

        return cases;
    }

    /// <summary>Rechnet einen Einstieg samt Vergleich mit beliebigen Zeiten aus; <c>null</c>, solange er noch läuft.</summary>
    public static Func<int, double, double, int, (bool Right, double Usual, double Result)?> Trader(Series s)
    {
        var usual = new Dictionary<(bool Up, int Target, int Stop, int Limit), double>();
        return (at, target, stop, limit) =>
        {
            var (state, exit) = TradeRun.Follow(s, at, target, stop, limit);
            if (state == PatternState.Active) return null;
            var up = target > stop;
            double entry = s.Close[at], price = state == PatternState.Target ? target : state == PatternState.Stopped ? stop : s.Close[exit!.Value];
            double Change(double to) => (up ? 1 : -1) * (Math.Exp(to - entry) - 1);
            var chance = Chance(up, Math.Abs(target - entry) / s.Atr[at], Math.Abs(stop - entry) / s.Atr[at], limit);
            return (state == PatternState.Target, chance, (Change(price) - Costs) / -Change(stop));
        };

        // Gleiche Abstände, gemessen in der Schwankung zum jeweiligen Zeitpunkt, an gleichmäßig verteilten Kerzen. Gerundet, damit sich ähnliche Fälle eine Rechnung teilen.
        double Chance(bool up, double target, double stop, int limit)
        {
            var key = (up, (int)Math.Round(target * 4), (int)Math.Round(stop * 4), (int)Math.Round(limit / 10d) * 10);
            if (usual.TryGetValue(key, out var known)) return known;
            double t = Math.Max(target, 0.1), d = Math.Max(stop, 0.1);
            int hits = 0, counted = 0, last = s.Count - 1 - limit;
            for (var n = 0; n < Samples && last > 30; n++)
            {
                var i = 30 + (int)((long)(last - 30) * n / Samples);
                var way = up ? s.Atr[i] : -s.Atr[i];
                counted++;
                if (TradeRun.Follow(s, i, s.Close[i] + way * t, s.Close[i] - way * d, limit).State == PatternState.Target) hits++;
            }

            // Zu wenig Geschichte: Erwartung einer Zufallsbewegung ohne Trend.
            return usual[key] = counted == 0 ? d / (t + d) : (double)hits / counted;
        }
    }
}
