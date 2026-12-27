namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Zyklus eines anderen Coins: Wann Tief und Hoch kommen, gibt Bitcoins Zyklus vor; wie tief und wie hoch, folgt aus den Verläufen des Coins in diesem Zeitraum.
/// </summary>
public static class LedCycle
{
    /// <summary>Unter diesem Anteil lohnt keine Angabe mehr, wo der Kurs sonst hinliefe.</summary>
    private const double MinAhead = 0.05;
    private const int WindowRuns = 1000, WindowDays = 550;

    /// <param name="walk">Verläufe des Coins ohne Bitcoin.</param>
    public static (CycleView View, PriceBox[] Boxes)? Build(IReadOnlyList<double> closes, double[] logs, DateOnly start, BitcoinLead lead, BitcoinLead.Led led, float[][] walk)
    {
        if (lead.Cycle(led.Day) is not var (bitcoin, anchor)) return null;
        var paths = led.Paths;
        var (now, price) = (closes.Count - 1, closes[^1]);
        var (turn, next) = (bitcoin.Current, bitcoin.Next[0]);
        var from = Math.Max(0, anchor.DayNumber - start.DayNumber);
        if (from >= now) return null;

        // Bisher äußerster Kurs des Coins seit Bitcoins letztem Wendepunkt.
        var seen = from;
        for (var i = from; i <= now; i++) if (turn.IsTop ? closes[i] > closes[seen] : closes[i] < closes[seen]) seen = i;
        var bound = Math.Log(closes[seen] / price);
        double Holds(IEnumerable<float[]> of) => of.Average(p => PriceOutlook.Touches(p, 365, bound, turn.IsTop) ? 0d : 1);

        // Läuft der Zeitraum schon, stehen die Bereiche so, wie sie an seinem Beginn aussahen; sonst wanderten sie dem Kurs hinterher.
        var before = Math.Min(now, turn.Window.Start.DayNumber - start.DayNumber - 1);
        var due = before == now ? Stage(turn.Due, turn.Window, paths, now) : lead.Follow(logs, start, before, WindowRuns, WindowDays, keep: true) is { } then ? Stage(turn.Due, turn.Window, then.Paths, before) : null;
        var beyond = paths.Select(p => Extreme(p, turn.IsTop, 0, 365)).Where(v => turn.IsTop ? v > bound : v < bound).Order().ToArray();
        var ahead = beyond.Length < MinAhead * paths.Length ? null : Of(turn.Due, beyond, price);
        var view = new CycleView(
            new(turn.IsTop, start.AddDays(seen), PriceOutlook.Rounded(closes[seen]), new(Holds(paths), Holds(paths.Take(paths.Length / 2)), Holds(walk)), ahead, due ?? Of(turn.Due, [bound], price)),
            Stage(next, next.Window, paths, now) is { } following ? [following] : [], []);
        return (view, [.. Boxes(due, turn.Window, true).Concat(Boxes(view.Next.FirstOrDefault(), next.Window, false)).OrderBy(b => b.IsSell)]);

        // Äußerster Kurs je Verlauf im Zeitraum, gesehen von einem Tag davor.
        CycleStage? Stage(CycleStage stage, (DateOnly Start, DateOnly End) window, float[][] seenFrom, int day)
        {
            var (skip, end) = (Math.Max(0, window.Start.DayNumber - start.DayNumber - day - 1), Math.Min(seenFrom[0].Length, window.End.DayNumber - start.DayNumber - day));
            return end <= skip ? null : Of(stage, [.. seenFrom.Select(p => Extreme(p, stage.IsTop, skip, end)).Order()], closes[day]);
        }

        CycleStage Of(CycleStage stage, double[] sorted, double from)
        {
            double Price(double q) => PriceOutlook.Rounded(from * Math.Exp(PriceOutlook.Quantile(sorted, q)));
            return stage with { P10 = Price(0.1), P25 = Price(0.25), P50 = Price(0.5), P75 = Price(0.75), P90 = Price(0.9) };
        }

        IEnumerable<PriceBox> Boxes(CycleStage? s, (DateOnly Start, DateOnly End) window, bool current)
        {
            if (s is null) yield break;
            (double From, double To)[] ranges = s.IsTop ? [(s.P25, s.P50), (s.P50, s.P75), (s.P75, s.P90)] : [(s.P50, s.P75), (s.P25, s.P50), (s.P10, s.P25)];
            foreach (var (low, high) in ranges.Where(r => r.From < r.To)) yield return PriceOutlook.Box(closes, start, paths, s.IsTop, low, high, window, current);
        }
    }

    private static double Extreme(float[] path, bool top, int from, int to)
    {
        var best = path[from];
        for (var d = from + 1; d < to; d++) if (top ? path[d] > best : path[d] < best) best = path[d];
        return best;
    }
}
