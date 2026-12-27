using System.Text.Json.Serialization;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Erwartetes Hoch oder Tief: Zeitraum und Kurse, jeweils mit 80 % der Verläufe zwischen den äußeren Werten.</summary>
public sealed record CycleStage(bool IsTop, DateOnly From, DateOnly Middle, DateOnly To, double P10, double P25, double P50, double P75, double P90)
{
    /// <summary><see cref="From"/> bis <see cref="To"/>, gerundet auf ganze Monate.</summary>
    [JsonIgnore]
    public (DateOnly Start, DateOnly End) Window => (MonthEdge(From), MonthEdge(To).AddDays(-1));

    private static DateOnly MonthEdge(DateOnly day) => new DateOnly(day.Year, day.Month, 1).AddMonths(day.Day > 15 ? 1 : 0);
}

/// <summary>Anteile von 0 bis 1 je Rechnung.</summary>
public sealed record ModelShares(double Mix, double Cycle, double Walk);

/// <summary>Das Hoch oder Tief, das gerade gesucht wird, mit dem bisher äußersten Kurs.</summary>
/// <param name="Holds">Anteil der Verläufe, in denen dieser Kurs ein Jahr lang nicht über- oder unterboten wird.</param>
/// <param name="Ahead">Wo der Wendepunkt läge, wenn er noch kommt; <c>null</c>, wenn das nach dem Zyklus kaum noch vorkommt.</param>
/// <param name="Due">Wann und wo der Wendepunkt nach der Regel liegen sollte, gerechnet vom vorigen aus und ohne Rücksicht auf den Verlauf seitdem. Deshalb wandert er nicht mit dem Kurs.</param>
public sealed record CycleTurn(bool IsTop, DateOnly Day, double Price, ModelShares Holds, CycleStage? Ahead, CycleStage Due)
{
    /// <summary>Zeitraum um den Wendepunkt in ganzen Monaten, mindestens bis zum bisher äußersten Kurs.</summary>
    [JsonIgnore]
    public (DateOnly Start, DateOnly End) Window => Due.Window is var (start, end) && Day <= end ? (start, end) : (Due.Window.Start, new DateOnly(Day.Year, Day.Month, 1).AddMonths(1).AddDays(-1));
}

/// <summary>Was die Regel „jede Bewegung wird kleiner“ vorher gesagt hätte und was kam.</summary>
/// <param name="Open">Der Wendepunkt ist noch nicht bestätigt.</param>
public sealed record CycleCheck(bool IsTop, DateOnly Day, double Expected, double Actual, bool Open);

/// <param name="Next">Die beiden Wendepunkte nach <paramref name="Current"/>.</param>
public sealed record CycleView(CycleTurn Current, IReadOnlyList<CycleStage> Next, IReadOnlyList<CycleCheck> Checks);

/// <summary>
/// Vierjahreszyklus als Rechenmodell. Zwei Beobachtungen werden fortgeschrieben: Jeder Anstieg und jeder Rückgang fiel auf logarithmischer Skala kleiner aus als der vorige,
/// und die Hochs lagen etwa gleich lange nach dem Halving, die Tiefs etwa gleich lange nach dem Hoch. Wie weit es davon abweichen kann, folgt aus der bisherigen Streuung;
/// weil es nur wenige Zyklen gibt, sind die Ränder entsprechend weit (Student-t).
/// </summary>
internal sealed class CycleModel
{
    /// <summary>Kleinste angenommene Streuung: Drei ähnliche Werte sind noch keine Regel.</summary>
    private const double MinRatioSpread = 0.15, MinDaySpread = 30;
    private const int MinLeg = 120, HalvingGap = 1461;

    /// <summary>Tag seit Beginn der Kursreihe und logarithmischer Kurs.</summary>
    internal readonly record struct Turn(double Day, double Price);

    /// <param name="Done">Der gesuchte Wendepunkt ist schon erreicht.</param>
    /// <param name="Turns">Kommende Wendepunkte; mit <paramref name="Done"/> beginnt die Liste mit dem übernächsten.</param>
    internal sealed record Plan(bool Done, Turn[] Turns);

    private readonly record struct Guess(double Mean, double Spread, int Count)
    {
        public static Guess From(IReadOnlyList<double> values, double floor)
        {
            var mean = values.Average();
            var spread = values.Count < 2 ? 0 : Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1));
            return new(mean, Math.Max(spread, floor) * Math.Sqrt(1 + 1d / values.Count), values.Count);
        }

        public double Draw(Random random)
        {
            var freedom = Math.Max(2, Count - 1);
            double sum = 0;
            for (var i = 0; i < freedom; i++) sum += Math.Pow(Normal(random), 2);
            return Mean + Spread * Math.Clamp(Normal(random) / Math.Sqrt(sum / freedom), -3, 3);
        }

        private static double Normal(Random random) => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
    }

    private readonly int _now;
    private readonly double _price, _lastUp, _lastDown;
    private readonly Turn _anchor;
    private readonly int _halving;
    private readonly Guess _up, _down, _toTop, _toLow;

    public bool SeeksTop { get; }

    /// <summary>Äußerster Kurs seit dem letzten Wendepunkt.</summary>
    public Turn Seen { get; }

    private CycleModel(IReadOnlyList<double> closes, DateOnly start, IReadOnlyList<CycleExtreme> extremes, double[] ups, double[] downs, double[] toTop, double[] toLow)
    {
        _now = closes.Count - 1;
        _price = Math.Log(closes[_now]);
        (_lastUp, _lastDown) = (ups[^1], downs[^1]);
        (_up, _down) = (Ratios(ups), Ratios(downs));
        (_toTop, _toLow) = (Guess.From(toTop, MinDaySpread), Guess.From(toLow, MinDaySpread));
        var anchor = extremes[^1].Confirmed ? extremes[^1] : extremes[^2];
        SeeksTop = !anchor.IsTop;
        _anchor = new(anchor.Day.DayNumber - start.DayNumber, Math.Log(anchor.Price));
        var seen = (int)_anchor.Day;
        for (var i = seen; i <= _now; i++) if (SeeksTop ? closes[i] > closes[seen] : closes[i] < closes[seen]) seen = i;
        Seen = new(seen, Math.Log(closes[seen]));
        _halving = BitcoinCycles.Halvings.Last(h => h < start.AddDays(_now)).DayNumber - start.DayNumber;
        _start = start;
    }

    private readonly DateOnly _start;

    /// <summary><c>null</c>, solange weniger als zwei Anstiege und zwei Rückgänge bekannt sind.</summary>
    public static CycleModel? Learn(IReadOnlyList<double> closes, DateOnly start)
    {
        var extremes = BitcoinCycles.Extremes(closes, start);
        List<double> toTop = [], toLow = [];
        for (var i = 0; i < extremes.Count; i++)
        {
            var halving = BitcoinCycles.Halvings.LastOrDefault(h => h < extremes[i].Day);
            if (!extremes[i].IsTop || halving == default) continue;
            toTop.Add(extremes[i].Day.DayNumber - halving.DayNumber);
            if (i + 1 < extremes.Count && extremes[i + 1].Confirmed) toLow.Add(extremes[i + 1].Day.DayNumber - extremes[i].Day.DayNumber);
        }

        // Ein vorläufiges Hoch zählt als Anstieg mit, der noch laufende Rückgang nicht.
        var legs = Legs(extremes).Where(l => l.To.Confirmed || l.To.IsTop).ToArray();
        var ups = legs.Where(l => l.To.IsTop).Select(l => l.Size).ToArray();
        var downs = legs.Where(l => !l.To.IsTop).Select(l => l.Size).ToArray();
        return ups.Length < 2 || downs.Length < 2 || toTop.Count == 0 || toLow.Count == 0 ? null : new(closes, start, extremes, ups, downs, [.. toTop], [.. toLow]);
    }

    /// <summary>Prüft die Regel an jedem früheren Wendepunkt, nur mit den damals bekannten Bewegungen.</summary>
    public static IReadOnlyList<CycleCheck> Check(IReadOnlyList<CycleExtreme> extremes)
    {
        var result = new List<CycleCheck>();
        var before = new Dictionary<bool, List<double>> { [true] = [], [false] = [] };
        foreach (var (from, to, size) in Legs(extremes))
        {
            var known = before[to.IsTop];
            if (known.Count >= 2)
            {
                var expected = known[^1] * Math.Exp(Ratios([.. known]).Mean);
                // Ein Hoch gilt als gefallen, sobald ein Rückgang folgt; das letzte Tief kann noch unterboten werden.
                result.Add(new(to.IsTop, to.Day, from.Price * Math.Exp(to.IsTop ? expected : -expected), to.Price, !to.Confirmed && to == extremes[^1]));
            }

            known.Add(size);
        }

        return result;
    }

    private static IEnumerable<(CycleExtreme From, CycleExtreme To, double Size)> Legs(IReadOnlyList<CycleExtreme> extremes) =>
        extremes.Zip(extremes.Skip(1), (a, b) => (a, b, Math.Abs(Math.Log(b.Price / a.Price))));

    /// <summary>Um welchen Faktor (logarithmiert) sich die Größe von Bewegung zu Bewegung ändert.</summary>
    private static Guess Ratios(double[] sizes) => Guess.From([.. sizes.Zip(sizes.Skip(1), (a, b) => Math.Log(b / a))], MinRatioSpread);

    /// <summary>Zieht mögliche nächste Wendepunkte, mindestens drei und so viele, dass sie <paramref name="days"/> Tage abdecken.</summary>
    public Plan Draw(int days, Random random)
    {
        var turns = new List<Turn>();
        var (from, up, down, top, done) = (_anchor, _lastUp, _lastDown, SeeksTop, false);
        for (var first = true; turns.Count < 3 || turns[^1].Day < _now + days; first = false)
        {
            var size = top ? up *= Math.Exp(_up.Draw(random)) : down *= Math.Exp(_down.Draw(random));
            var next = new Turn(top ? HalvingAfter(from.Day) + _toTop.Draw(random) : from.Day + Math.Max(MinLeg, _toLow.Draw(random)), from.Price + (top ? size : -size));
            if (first && (next.Day <= _now + 1 || (top ? next.Price <= Seen.Price : next.Price >= Seen.Price)))
            {
                // Zeitfenster vorbei oder Ausmaß erreicht: Der bisher äußerste Kurs war der Wendepunkt.
                done = true;
                next = Seen;
                if (top) up = Seen.Price - from.Price;
                else down = from.Price - Seen.Price;
            }
            else
            {
                var last = turns.Count > 0 ? turns[^1] : new(_now, _price);
                next = new(Math.Max(next.Day, last.Day + (first ? 1 : MinLeg / 2)), top ? Math.Max(next.Price, last.Price) : Math.Min(next.Price, last.Price));
                turns.Add(next);
            }

            from = next;
            top = !top;
        }

        return new(done, [.. turns]);
    }

    /// <summary>Mögliche Lagen des gesuchten Wendepunkts, als wäre seit dem vorigen noch nichts bekannt.</summary>
    private IEnumerable<Turn> Due(int count)
    {
        var random = new Random(_start.AddDays((int)_anchor.Day).DayNumber);
        for (var i = 0; i < count; i++)
        {
            var size = SeeksTop ? _lastUp * Math.Exp(_up.Draw(random)) : _lastDown * Math.Exp(_down.Draw(random));
            yield return new(SeeksTop ? HalvingAfter(_anchor.Day) + _toTop.Draw(random) : _anchor.Day + Math.Max(MinLeg, _toLow.Draw(random)), _anchor.Price + (SeeksTop ? size : -size));
        }
    }

    /// <summary>Verlauf durch die Wendepunkte, dazwischen schwankt der Kurs wie in den letzten vier Jahren. Ergebnis: Veränderung zu heute, logarithmisch.</summary>
    /// <param name="noise">Summierte Schwankung ohne Trend ab heute, so lang wie nötig.</param>
    public void Fill(Plan plan, float[] path, Func<int, double[]> noise)
    {
        var last = Array.FindIndex(plan.Turns, t => t.Day >= _now + path.Length);
        var sum = noise((int)(plan.Turns[last].Day - _now) + 1);
        var (fromDay, fromPrice) = (0, _price);
        for (var k = 0; k <= last; k++)
        {
            var (toDay, toPrice) = ((int)(plan.Turns[k].Day - _now), plan.Turns[k].Price);
            // Vor dem ersten Wendepunkt darf der Kurs auch zurücklaufen, aber nicht über das hinaus, was der Zyklus zulässt.
            var bound = k > 0 ? fromPrice : plan.Done ? Seen.Price : _anchor.Price;
            var (low, high) = (Math.Min(Math.Min(bound, fromPrice), toPrice), Math.Max(Math.Max(bound, fromPrice), toPrice));
            var length = Math.Max(1, toDay - fromDay);
            for (var d = fromDay + 1; d <= toDay && d <= path.Length; d++)
            {
                var share = (d - fromDay) / (double)length;
                var value = fromPrice + (toPrice - fromPrice) * share + sum[d] - sum[fromDay] - (sum[toDay] - sum[fromDay]) * share;
                path[d - 1] = (float)(Math.Clamp(value, low, high) - _price);
            }

            (fromDay, fromPrice) = (toDay, toPrice);
        }
    }

    public CycleView View(IReadOnlyList<Plan> plans, ModelShares holds, IReadOnlyList<CycleExtreme> extremes)
    {
        CycleStage Stage(bool top, IEnumerable<Turn> turns)
        {
            var list = turns.ToArray();
            var days = list.Select(t => t.Day).Order().ToArray();
            var prices = list.Select(t => t.Price).Order().ToArray();
            DateOnly Day(double q) => _start.AddDays((int)PriceOutlook.Quantile(days, q));
            double Price(double q) => PriceOutlook.Rounded(Math.Exp(PriceOutlook.Quantile(prices, q)));
            return new(top, Day(0.1), Day(0.5), Day(0.9), Price(0.1), Price(0.25), Price(0.5), Price(0.75), Price(0.9));
        }

        var ahead = plans.Where(p => !p.Done).ToArray();
        return new(
            new(SeeksTop, _start.AddDays((int)Seen.Day), PriceOutlook.Rounded(Math.Exp(Seen.Price)), holds, ahead.Length >= plans.Count / 100 ? Stage(SeeksTop, ahead.Select(p => p.Turns[0])) : null, Stage(SeeksTop, Due(plans.Count))),
            [Stage(!SeeksTop, plans.Select(p => p.Turns[p.Done ? 0 : 1])), Stage(SeeksTop, plans.Select(p => p.Turns[p.Done ? 1 : 2]))],
            Check(extremes));
    }

    private double HalvingAfter(double day)
    {
        foreach (var h in BitcoinCycles.Halvings)
            if (h.DayNumber - _start.DayNumber is var known && known > day && known <= _now) return known;
        var next = _halving;
        while (next <= day) next += HalvingGap;
        return next;
    }
}
