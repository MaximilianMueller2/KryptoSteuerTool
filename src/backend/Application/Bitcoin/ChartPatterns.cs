namespace KryptoSteuer.Application.Bitcoin;

public enum PatternKind { DoubleTop, DoubleBottom, HeadAndShoulders, InverseHeadAndShoulders, AscendingTriangle, DescendingTriangle, SymmetricTriangle, GoldenCross, DeathCross }

/// <param name="Day">Tag des Ausbruchs bzw. der Kreuzung.</param>
/// <param name="Up">Richtung, in die das Muster nach dem Lehrbuch weist.</param>
/// <param name="Change">Veränderung nach 60 Tagen in Prozent; <c>null</c>, solange sie nicht vergangen sind.</param>
public sealed record PatternEvent(PatternKind Kind, bool Up, DateOnly Day, double Price, double? Change);

/// <param name="Usual">So oft lief der Kurs in 60 Tagen auch ohne Muster in diese Richtung.</param>
public sealed record PatternStats(PatternKind Kind, bool Up, int Cases, int Right, double Usual, PatternEvent Last);

/// <summary>Klassische Chartmuster aus Tagesschlusskursen, erkannt nach festen Regeln und mit ihrer eigenen Trefferquote.</summary>
public static class ChartPatterns
{
    public const int HoldDays = 60;

    private const double Swing = 0.1;
    /// <summary>Zwei Hochs oder Tiefs gelten bis zu diesem Abstand als gleich hoch.</summary>
    private const double Equal = 0.035;
    private const int BreakWithin = 120;
    private static readonly DateOnly From = new(2013, 1, 1);

    public static IReadOnlyList<PatternStats> Analyze(IReadOnlyList<double> closes, DateOnly start)
    {
        var events = Find(closes, start);
        var first = Math.Max(0, From.DayNumber - start.DayNumber);
        var days = Enumerable.Range(first, Math.Max(0, closes.Count - HoldDays - first)).ToArray();
        var up = days.Length == 0 ? 0.5 : days.Average(i => closes[i + HoldDays] > closes[i] ? 1d : 0d);
        return [.. events.GroupBy(e => (e.Kind, e.Up)).Select(g =>
        {
            var closed = g.Where(e => e.Change is not null).ToArray();
            return new PatternStats(g.Key.Kind, g.Key.Up, closed.Length, closed.Count(e => e.Change > 0 == e.Up), g.Key.Up ? up : 1 - up, g.MaxBy(e => e.Day)!);
        }).OrderByDescending(s => s.Last.Day)];
    }

    public static IReadOnlyList<PatternEvent> Find(IReadOnlyList<double> closes, DateOnly start)
    {
        var result = new List<PatternEvent>();
        var seen = new HashSet<(PatternKind, bool, int)>();
        void Add(PatternKind kind, bool up, int? at)
        {
            if (at is not { } i || start.AddDays(i) < From || !seen.Add((kind, up, i))) return;
            result.Add(new(kind, up, start.AddDays(i), closes[i], i + HoldDays < closes.Count ? (closes[i + HoldDays] / closes[i] - 1) * 100 : null));
        }

        var pivots = ZigZag.Find(closes, Swing);
        for (var k = 4; k < pivots.Count; k++)
        {
            // Fünf Wendepunkte in Folge; der letzte ist erst ab seinem Known-Tag bekannt.
            var (a, b, c, d, e) = (pivots[k - 4], pivots[k - 3], pivots[k - 2], pivots[k - 1], pivots[k]);
            var until = Math.Min(k + 1 < pivots.Count ? pivots[k + 1].Known : closes.Count - 1, Math.Min(e.Known + BreakWithin, closes.Count - 1));
            int? Break(double level, bool above)
            {
                for (var i = e.Known; i <= until; i++) if (above ? closes[i] > level : closes[i] < level) return i;
                return null;
            }

            double Gap(Pivot x, Pivot y) => Math.Log(y.Price / x.Price);
            if (Math.Abs(Gap(c, e)) < Equal) Add(e.IsTop ? PatternKind.DoubleTop : PatternKind.DoubleBottom, !e.IsTop, Break(d.Price, !e.IsTop));
            if (Math.Abs(Gap(a, e)) < Swing)
            {
                if (e.IsTop && c.Price > a.Price && c.Price > e.Price) Add(PatternKind.HeadAndShoulders, false, Break(Math.Min(b.Price, d.Price), false));
                if (!e.IsTop && c.Price < a.Price && c.Price < e.Price) Add(PatternKind.InverseHeadAndShoulders, true, Break(Math.Max(b.Price, d.Price), true));
            }

            var (highs, lows) = e.IsTop ? (Gap(c, e), Gap(b, d)) : (Gap(b, d), Gap(c, e));
            var (high, low) = e.IsTop ? (e.Price, d.Price) : (d.Price, e.Price);
            PatternKind? triangle = Math.Abs(highs) < Equal && lows > Equal ? PatternKind.AscendingTriangle
                : highs < -Equal && Math.Abs(lows) < Equal ? PatternKind.DescendingTriangle
                : highs < -Equal && lows > Equal ? PatternKind.SymmetricTriangle : null;
            if (triangle is not { } kind) continue;
            var (over, under) = (Break(high, true), Break(low, false));
            // Es zählt nur der erste Ausbruch.
            if (over is not null && (under is null || over < under)) Add(kind, true, over);
            else Add(kind, false, under);
        }

        var short50 = BitcoinIndicators.Sma(closes, 50);
        var long200 = BitcoinIndicators.Sma(closes, 200);
        foreach (var i in BitcoinIndicators.CrossesAbove(short50, long200)) Add(PatternKind.GoldenCross, true, i);
        foreach (var i in BitcoinIndicators.CrossesAbove(long200, short50)) Add(PatternKind.DeathCross, false, i);
        return result;
    }
}
