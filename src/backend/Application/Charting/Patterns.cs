namespace KryptoSteuer.Application.Charting;

public enum PatternId
{
    // Umkehr
    DoubleTop, DoubleBottom, TripleTop, TripleBottom, HeadAndShoulders, InverseHeadAndShoulders, RoundingTop, RoundingBottom, BearishDiamond, BullishDiamond,
    // Dreiecke, Keile, Flaggen
    AscendingTriangle, DescendingTriangle, SymmetricTriangle, ExpandingTriangle, RisingWedge, FallingWedge, Rectangle, BullishFlag, BearishFlag, BullishPennant, BearishPennant,
    CupAndHandle, InverseCupAndHandle,
    // Harmonische Muster
    BullishBat, BearishBat, BullishAbcd, BearishAbcd, BullishThreeDrives, BearishThreeDrives,
    // Kerzen
    Hammer, HangingMan, InvertedHammer, ShootingStar, BullishEngulfing, BearishEngulfing, MorningStar, EveningStar, ThreeWhiteSoldiers, ThreeBlackCrows, Doji, SpinningTop,
    // Lagen
    SupportTest, ResistanceTest, GoldenCross, DeathCross, BottomZone, TopZone,
}

/// <summary>Noch ohne Ausbruch, Ausbruch läuft, Ziel erreicht, Stopp erreicht, Zeit abgelaufen.</summary>
public enum PatternState { Forming, Active, Target, Stopped, Expired }

/// <summary>Punkt im Schaubild; Kurse sind logarithmisch.</summary>
public readonly record struct ChartPoint(int Index, double Price, string? Label = null);

/// <param name="Up">Erwartete Richtung; <c>null</c>, solange das Muster in beide Richtungen ausbrechen kann.</param>
/// <param name="Known">Kerze, ab der das Muster erkennbar war.</param>
/// <param name="Entry">Kerze des Ausbruchs; <c>null</c> davor.</param>
/// <param name="Trigger">Kurs, dessen Bruch das Muster bestätigt.</param>
/// <param name="Exit">Kerze, an der Ziel oder Stopp erreicht war.</param>
/// <param name="Outline">Linienzüge zum Einzeichnen.</param>
public sealed record FoundPattern(
    PatternId Id, bool? Up, int Start, int Known, int? Entry, double Trigger, double? Stop, double? Target, PatternState State, int? Exit, IReadOnlyList<IReadOnlyList<ChartPoint>> Outline);

/// <summary>Verfolgt einen Einstieg bis Ziel, Stopp oder Zeitablauf.</summary>
public static class TradeRun
{
    public static int Limit(int length) => Math.Clamp(3 * length, 20, 250);

    /// <summary>Berühren Ziel und Stopp dieselbe Kerze, zählt der Stopp.</summary>
    public static (PatternState State, int? Exit) Follow(Series s, int entry, double target, double stop, int limit)
    {
        var up = target > stop;
        for (var i = entry + 1; i < s.Count && i <= entry + limit; i++)
        {
            if (up ? s.Low[i] <= stop : s.High[i] >= stop) return (PatternState.Stopped, i);
            if (up ? s.High[i] >= target : s.Low[i] <= target) return (PatternState.Target, i);
        }

        return entry + limit < s.Count ? (PatternState.Expired, entry + limit) : (PatternState.Active, null);
    }
}

/// <summary>
/// Chartmuster nach festen Regeln. Grundlage sind Wendepunkte zweier Größen; ein Muster zählt erst, wenn sein letzter Wendepunkt erkennbar war, und handelbar wird es erst mit
/// einem Schlusskurs jenseits der Linie. Toleranzen beziehen sich auf die Höhe des Musters, damit sie auf jeder Zeitebene gleich streng sind.
/// </summary>
public static class PatternFinder
{
    private static readonly double[] Sizes = [2.5, 5];
    /// <summary>Flaggen und Wimpel sind klein gegenüber der Bewegung davor, die auch die durchschnittliche Schwankung hochtreibt.</summary>
    private const double PauseSize = 1.5;
    private const double Same = 0.2, Shoulder = 0.35, Outside = 0.1;
    /// <summary>Eine Flagge oder ein Wimpel braucht davor eine Bewegung von mindestens so vielen Musterhöhen.</summary>
    private const double Pole = 2;
    private const int MinLength = 8;
    /// <summary>Verlangt ein Muster mehr als eine Verdreifachung oder einen Fall unter ein Drittel, ist sein Ziel keine brauchbare Angabe mehr.</summary>
    private static readonly double FarthestTarget = Math.Log(3);

    private readonly record struct Line(int Index, double Price, double Slope)
    {
        public double At(int i) => Price + Slope * (i - Index);
        public static Line Flat(double price) => new(0, price, 0);
        public static Line Through(Swing a, Swing b) => new(a.Index, a.Price, (b.Price - a.Price) / (b.Index - a.Index));
        /// <summary>Ausgleichsgerade.</summary>
        public static Line Fit(IReadOnlyList<Swing> p)
        {
            double x = p.Average(q => (double)q.Index), y = p.Average(q => q.Price);
            var slope = p.Sum(q => (q.Index - x) * (q.Price - y)) / p.Sum(q => (q.Index - x) * (q.Index - x));
            return new(0, y - slope * x, slope);
        }
    }

    /// <param name="Up">Muster bei Ausbruch nach oben; <c>null</c>, wenn ein Schluss über der oberen Linie es ungültig macht.</param>
    /// <param name="Rise">Abstand vom Einstieg zum Ziel nach oben.</param>
    private sealed record Candidate(
        PatternId? Up, PatternId? Down, int Start, int Known, int Until, Line Upper, Line Lower, double StopUp, double StopDown, double Rise, double Fall, Func<int, IReadOnlyList<IReadOnlyList<ChartPoint>>> Outline);

    public static IReadOnlyList<FoundPattern> Find(Series s)
    {
        var found = new List<FoundPattern>();
        foreach (var size in Sizes)
        {
            var swings = Structure.Find(s, size);
            for (var k = 3; k < swings.Count; k++)
            {
                foreach (var c in Reversals(swings, k).Concat(Channels(s, swings, k)))
                    if (Resolve(s, c) is { } p) found.Add(p);
                found.AddRange(Harmonics(s, swings, k));
            }
        }

        var pauses = Structure.Find(s, PauseSize);
        for (var k = 4; k < pauses.Count; k++)
            foreach (var c in Channels(s, pauses, k))
                if ((c.Up ?? c.Down) is PatternId.BullishFlag or PatternId.BearishFlag or PatternId.BullishPennant or PatternId.BearishPennant && Resolve(s, c) is { } p) found.Add(p);

        found.AddRange(Rounded(s));
        found.RemoveAll(p => p.Target is { } target && Math.Abs(target - p.Trigger) > FarthestTarget);
        return Distinct(found);
    }

    /// <summary>Dasselbe Muster taucht über beide Größen und benachbarte Wendepunkte mehrfach auf; es bleibt je Ausbruch das längste.</summary>
    private static List<FoundPattern> Distinct(List<FoundPattern> found)
    {
        var result = new List<FoundPattern>();
        foreach (var group in found.GroupBy(p => (p.Id, p.Up, Open: p.Entry is null)))
        {
            FoundPattern? last = null;
            foreach (var p in group.OrderBy(p => p.Entry ?? p.Known).ThenBy(p => p.Start))
            {
                // Zwei gleiche Muster überschneiden sich nicht im Einstieg.
                if (last is not null && (p.Entry ?? p.Known) - (last.Entry ?? last.Known) <= Math.Max(3, (last.Known - last.Start) / 4)) continue;
                result.Add(last = p);
            }
        }

        result.Sort((a, b) => (a.Entry ?? a.Known).CompareTo(b.Entry ?? b.Known));
        return result;
    }

    private static FoundPattern? Resolve(Series s, Candidate c)
    {
        var last = Math.Min(c.Until, s.Count - 1);
        for (var i = c.Known; i <= last; i++)
        {
            var above = s.Close[i] > c.Upper.At(i);
            if (!above && s.Close[i] >= c.Lower.At(i)) continue;
            if ((above ? c.Up : c.Down) is not { } id) return null;
            var stop = above ? c.StopUp : c.StopDown;
            var target = s.Close[i] + (above ? c.Rise : -c.Fall);
            if (above ? stop >= s.Close[i] : stop <= s.Close[i]) return null;
            var (state, exit) = TradeRun.Follow(s, i, target, stop, TradeRun.Limit(c.Known - c.Start));
            return new(id, above, c.Start, c.Known, i, (above ? c.Upper : c.Lower).At(i), stop, target, state, exit, c.Outline(i));
        }

        if (c.Until < s.Count - 1) return null;
        bool? up = c.Up is null ? false : c.Down is null ? true : null;
        var trigger = (up == true ? c.Upper : c.Lower).At(last);
        return new((c.Up ?? c.Down)!.Value, up, c.Start, c.Known, null, trigger, up is { } u ? u ? c.StopUp : c.StopDown : null,
            up is { } v ? trigger + (v ? c.Rise : -c.Fall) : null, PatternState.Forming, null, c.Outline(last));
    }

    private static ChartPoint P(Swing p, string? label = null) => new(p.Index, p.Price, label);

    /// <summary>Doppel- und Dreifachhoch, Schulter-Kopf-Schulter und Diamant, jeweils auch gespiegelt.</summary>
    private static IEnumerable<Candidate> Reversals(IReadOnlyList<Swing> all, int k)
    {
        var last = all[k];
        // Gespiegelt gerechnet: Mit sign = -1 werden aus Tiefs Hochs, dann gilt jede Regel nur einmal.
        var sign = last.IsTop ? 1 : -1;
        double V(Swing p) => sign * p.Price;

        Candidate Make(PatternId top, PatternId bottom, int first, Line neck, double extreme, double stop, double height, IReadOnlyList<ChartPoint> shape)
        {
            var (start, length) = (all[first].Index, last.Known - all[first].Index);
            var limit = Line.Flat(sign * (extreme + Outside * height));
            return new(sign > 0 ? null : bottom, sign > 0 ? top : null, start, last.Known, last.Known + length, sign > 0 ? limit : neck, sign > 0 ? neck : limit, sign * stop, sign * stop, height, height,
                end => [shape, [new(start, neck.At(start)), new(end, neck.At(end))]]);
        }

        if (k >= 3)
        {
            var (z, a, b, c) = (V(all[k - 3]), V(all[k - 2]), V(all[k - 1]), V(last));
            var height = (a + c) / 2 - b;
            // Davor muss der Kurs gestiegen sein, sonst gibt es nichts umzukehren.
            if (z < b && Math.Abs(a - c) <= Same * height)
                yield return Make(PatternId.DoubleTop, PatternId.DoubleBottom, k - 2, Line.Flat(sign * b), Math.Max(a, c), b + height / 2, height, [P(all[k - 2], "1"), P(all[k - 1]), P(last, "2")]);
        }

        if (k >= 5)
        {
            var p = Enumerable.Range(k - 5, 6).Select(i => V(all[i])).ToArray();
            var (z, a, b, c, d, e) = (p[0], p[1], p[2], p[3], p[4], p[5]);
            var neck = Math.Min(b, d);
            var height = (a + c + e) / 3 - neck;
            var points = Enumerable.Range(k - 4, 5).Select(i => all[i]).ToArray();
            if (z < neck && Math.Max(a, Math.Max(c, e)) - Math.Min(a, Math.Min(c, e)) <= Same * height && Math.Abs(b - d) <= Shoulder * height)
                yield return Make(PatternId.TripleTop, PatternId.TripleBottom, k - 4, Line.Flat(sign * neck), Math.Max(a, Math.Max(c, e)), neck + height / 2, height,
                    [.. points.Select((q, i) => P(q, i % 2 == 0 ? (i / 2 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : null))]);

            var line = Line.Through(all[k - 3], all[k - 1]);
            var head = c - sign * line.At(all[k - 2].Index);
            var (left, right) = (a - sign * line.At(all[k - 4].Index), e - sign * line.At(last.Index));
            if (z < Math.Min(b, d) && c > a && c > e && left > 0 && right > 0 && Math.Max(left, right) <= 0.85 * head && Math.Abs(left - right) <= Shoulder * head && Math.Abs(b - d) <= Shoulder * head)
                yield return Make(PatternId.HeadAndShoulders, PatternId.InverseHeadAndShoulders, k - 4, line, e + Same * head, sign * line.At(last.Known) + right / 2, head,
                    [P(points[0], "S"), P(points[1]), P(points[2], "K"), P(points[3]), P(points[4], "S")]);
        }

        if (k >= 7)
        {
            // Hochs t1 < t2 > t3 und Tiefs l1 > l2 < l3: erst auseinander, dann zusammen.
            var p = Enumerable.Range(k - 6, 7).Select(i => all[i]).ToArray();
            var v = p.Select(V).ToArray();
            var (z, t0, l1, t1, l2, t2, l3, t3) = (V(all[k - 7]), v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
            var top = Math.Max(t1, t2);
            var height = top - l2;
            if (z < Math.Min(t0, l2) && t0 < top - 0.15 * height && t3 < top - 0.15 * height && l1 > l2 + 0.15 * height && l3 > l2 + 0.15 * height)
            {
                var peak = t1 >= t2 ? p[2] : p[4];
                var lower = Line.Through(p[3], p[5]);
                yield return Make(PatternId.BearishDiamond, PatternId.BullishDiamond, k - 6, lower, t3 + 0.15 * height, t3, height, [P(p[0]), P(peak), P(p[6])]) with
                {
                    Outline = end => [[P(p[0]), P(peak), new(end, sign * t3)], [P(p[0]), P(p[3]), new(end, lower.At(end))]],
                };
            }
        }
    }

    /// <summary>Alles zwischen zwei Linien: Dreiecke, Keile, Rechtecke, Flaggen, Wimpel.</summary>
    private static IEnumerable<Candidate> Channels(Series s, IReadOnlyList<Swing> all, int k)
    {
        foreach (var count in (int[])[7, 6, 5])
        {
            if (k + 1 < count) continue;
            var points = Enumerable.Range(k + 1 - count, count).Select(i => all[i]).ToArray();
            var (start, end) = (points[0].Index, points[^1]);
            var length = end.Index - start;
            if (length < MinLength) continue;
            Swing[] tops = [.. points.Where(p => p.IsTop)], lows = [.. points.Where(p => !p.IsTop)];
            var (upper, lower) = (Line.Fit(tops), Line.Fit(lows));
            double first = upper.At(start) - lower.At(start), last = upper.At(end.Index) - lower.At(end.Index), height = Math.Max(first, last);
            if (first <= 0 || last <= 0.05 * height) continue;
            if (tops.Any(p => Math.Abs(p.Price - upper.At(p.Index)) > 0.12 * height) || lows.Any(p => Math.Abs(p.Price - lower.At(p.Index)) > 0.12 * height)) continue;
            var inside = true;
            for (var i = start; i <= end.Known && inside; i++) inside = s.Close[i] <= upper.At(i) + Outside * height && s.Close[i] >= lower.At(i) - Outside * height;
            if (!inside) continue;

            double u = upper.Slope * length / height, l = lower.Slope * length / height;
            var (closing, opening) = (last < 0.75 * first, last > 1.33 * first);
            // Bewegung davor, höchstens so lang wie das Muster selbst.
            var rise = start == 0 ? 0 : points[0].Price - s.Lowest(start - length, start - 1);
            var drop = start == 0 ? 0 : s.Highest(start - length, start - 1) - points[0].Price;
            bool poleUp = points[0].IsTop && rise >= Pole * height, poleDown = !points[0].IsTop && drop >= Pole * height;

            (PatternId? Up, PatternId? Down, double Rise, double Fall)? kind = (Math.Abs(u) <= Same, Math.Abs(l) <= Same) switch
            {
                (true, true) => (PatternId.Rectangle, PatternId.Rectangle, height, height),
                (true, false) when l > 0 => (PatternId.AscendingTriangle, null, height, height),
                (false, true) when u < 0 => (null, PatternId.DescendingTriangle, height, height),
                (false, false) when u < 0 && l > 0 => poleUp ? (PatternId.BullishPennant, null, rise, 0) : poleDown ? (null, PatternId.BearishPennant, 0, drop) : (PatternId.SymmetricTriangle, PatternId.SymmetricTriangle, height, height),
                (false, false) when u > 0 && l < 0 => (PatternId.ExpandingTriangle, PatternId.ExpandingTriangle, height, height),
                (false, false) when u > 0 && l > 0 && closing => (null, PatternId.RisingWedge, height, height),
                (false, false) when u < 0 && l < 0 && closing => (PatternId.FallingWedge, null, height, height),
                (false, false) when u < 0 && l < 0 && !opening && poleUp => (PatternId.BullishFlag, null, rise, 0),
                (false, false) when u > 0 && l > 0 && !opening && poleDown => (null, PatternId.BearishFlag, 0, drop),
                _ => null,
            };
            if (kind is not { } t) continue;
            yield return new(t.Up, t.Down, start, end.Known, end.Known + length, upper, lower, lows[^1].Price, tops[^1].Price, t.Rise, t.Fall,
                to => [[new(start, upper.At(start)), new(to, upper.At(to))], [new(start, lower.At(start)), new(to, lower.At(to))]]);
            // Das längste passende Muster genügt.
            yield break;
        }
    }

    /// <summary>Harmonische Muster (Bat, AB=CD, Three Drives). Einstieg, sobald der letzte Punkt erkennbar ist; Ziel ist der Rücklauf um 61,8 %.</summary>
    private static IEnumerable<FoundPattern> Harmonics(Series s, IReadOnlyList<Swing> all, int k)
    {
        var d = all[k];
        var sign = d.IsTop ? 1 : -1;
        double Leg(int i) => Math.Abs(all[i].Price - all[i - 1].Price);
        bool In(double v, double from, double to) => v >= from && v <= to;

        FoundPattern? Make(PatternId top, PatternId bottom, int first, double from, double stop, string labels)
        {
            var entry = d.Known;
            var target = d.Price + 0.618 * (from - d.Price);
            // Ist der Rücklauf schon gelaufen, bevor das Muster erkennbar war, gibt es keinen Einstieg.
            if (sign > 0 ? target >= s.Close[entry] || stop <= s.Close[entry] : target <= s.Close[entry] || stop >= s.Close[entry]) return null;
            var (state, exit) = TradeRun.Follow(s, entry, target, stop, TradeRun.Limit(entry - all[first].Index));
            return new(sign > 0 ? top : bottom, sign < 0, all[first].Index, entry, entry, d.Price, stop, target, state, exit,
                [[.. Enumerable.Range(first, k - first + 1).Select((i, n) => P(all[i], labels[n] == ' ' ? null : labels[n].ToString()))]]);
        }

        if (k >= 4)
        {
            double xa = Leg(k - 3), ab = Leg(k - 2), bc = Leg(k - 1), cd = Leg(k), ad = Math.Abs(d.Price - all[k - 3].Price);
            if (In(ab / xa, 0.35, 0.53) && In(bc / ab, 0.36, 0.91) && In(cd / bc, 1.55, 2.7) && In(ad / xa, 0.84, 0.93)
                && Make(PatternId.BearishBat, PatternId.BullishBat, k - 4, all[k - 3].Price, all[k - 4].Price + sign * s.Atr[d.Known] * 0.5, "XABCD") is { } bat) yield return bat;
            if (sign * (all[k - 2].Price - all[k - 4].Price) > 0 && sign * (d.Price - all[k - 2].Price) > 0
                && In(Leg(k - 2) / Leg(k - 3), 1.13, 1.75) && In(Leg(k) / Leg(k - 1), 1.13, 1.75) && In(Leg(k - 1) / Leg(k - 2), 0.38, 0.88)
                && Make(PatternId.BearishThreeDrives, PatternId.BullishThreeDrives, k - 4, all[k - 3].Price, d.Price + sign * s.Atr[d.Known], "1 2 3") is { } drives) yield return drives;
        }

        if (k >= 3 && In(Leg(k - 1) / Leg(k - 2), 0.38, 0.89) && In(Leg(k) / Leg(k - 1), 1.13, 2.62) && In(Leg(k) / Leg(k - 2), 0.9, 1.1)
            && Make(PatternId.BearishAbcd, PatternId.BullishAbcd, k - 3, all[k - 1].Price, d.Price + sign * s.Atr[d.Known], "ABCD") is { } abcd) yield return abcd;
    }

    /// <summary>Runde Böden und Dächer sowie Tasse mit Henkel: Der Verlauf passt gut zu einer Parabel, beide Ränder liegen gleich hoch.</summary>
    private static IEnumerable<FoundPattern> Rounded(Series s)
    {
        foreach (var length in (int[])[30, 45, 70, 110])
        {
            var x = Enumerable.Range(0, length).Select(i => 2d * i / (length - 1) - 1).ToArray();
            var square = x.Select(v => v * v).ToArray();
            double sq = square.Average(), sq4 = square.Average(v => v * v);
            var next = 0;
            for (var end = length; end < s.Count; end++)
            {
                if (end < next) continue;
                var start = end - length;
                // Rand links ist die erste Kerze; geprüft wird, wenn der Kurs auf seine Höhe zurückkehrt.
                double rim = s.Close[start], sum = 0, low = double.MaxValue, high = double.MinValue;
                if (Math.Abs(s.Close[end - 1] - rim) > 2 * s.Atr[end]) continue;
                for (var i = 0; i < length; i++)
                {
                    var c = s.Close[start + i];
                    (sum, low, high) = (sum + c, Math.Min(low, c), Math.Max(high, c));
                }

                var bottom = rim - low > high - rim;
                var (depth, over) = bottom ? (rim - low, high - rim) : (high - rim, rim - low);
                if (depth < 4 * s.Atr[end] || over > 0.2 * depth) continue;
                // Parabel y = a + b·x + c·x² durch kleinste Quadrate; die Mitten von x und x³ sind null.
                double mean = sum / length, xy = 0, x2y = 0, total = 0;
                for (var i = 0; i < length; i++)
                {
                    var y = s.Close[start + i] - mean;
                    (xy, x2y, total) = (xy + x[i] * y, x2y + square[i] * y, total + y * y);
                }

                double b = xy / length / sq, a2 = x2y / length / (sq4 - sq * sq);
                var explained = (b * b * sq + a2 * a2 * (sq4 - sq * sq)) * length / total;
                if (explained < 0.75 || a2 > 0 != bottom || Math.Abs(b / (2 * a2)) > 0.3) continue;

                var sign = bottom ? 1 : -1;
                var edge = bottom ? Math.Max(s.Close[start], s.Close[end - 1]) : Math.Min(s.Close[start], s.Close[end - 1]);
                double Curve(int i) => mean + b * x[i] + a2 * (square[i] - sq);
                IReadOnlyList<ChartPoint> shape = [.. Enumerable.Range(0, 13).Select(j => j * (length - 1) / 12).Select(i => new ChartPoint(start + i, Curve(i)))];
                double pullback = edge;
                var until = end + length / 2;
                next = until;
                var resolved = false;
                for (var i = end; i < s.Count && i <= until; i++)
                {
                    pullback = bottom ? Math.Min(pullback, s.Low[i]) : Math.Max(pullback, s.High[i]);
                    var handle = sign * (edge - pullback);
                    if (handle > 0.5 * depth)
                    {
                        resolved = true;
                        break;
                    }

                    if (sign * (s.Close[i] - edge) <= 0) continue;
                    var withHandle = i - end >= 3 && handle >= 0.1 * depth;
                    var id = (withHandle, bottom) switch
                    {
                        (true, true) => PatternId.CupAndHandle, (true, false) => PatternId.InverseCupAndHandle, (false, true) => PatternId.RoundingBottom, _ => PatternId.RoundingTop,
                    };
                    var stop = withHandle ? pullback : edge - sign * depth / 2;
                    var target = s.Close[i] + sign * depth;
                    var (state, exit) = TradeRun.Follow(s, i, target, stop, TradeRun.Limit(length));
                    yield return new(id, bottom, start, end, i, edge, stop, target, state, exit, [shape, [new(start, edge), new(i, edge)]]);
                    resolved = true;
                    break;
                }

                if (!resolved && until >= s.Count)
                    yield return new(bottom ? PatternId.RoundingBottom : PatternId.RoundingTop, bottom, start, end, null, edge, edge - sign * depth / 2, edge + sign * depth, PatternState.Forming, null,
                        [shape, [new(start, edge), new(s.Count - 1, edge)]]);
            }
        }
    }
}
