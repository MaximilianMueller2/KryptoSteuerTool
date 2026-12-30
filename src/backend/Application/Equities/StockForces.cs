using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Equities;

/// <summary>Ein Tag, an dem sich die Aktie weit stärker bewegte, als der Markt erklärt.</summary>
/// <param name="Market">So viel hätte die Aktie allein wegen des Gesamtmarkts gemacht, in Prozent.</param>
/// <param name="Results">An diesem Tag oder am Handelstag davor kamen Geschäftszahlen.</param>
public sealed record OwnDay(DateOnly Day, double Percent, double Market, bool Results);

/// <param name="Market">Davon erklärt der Gesamtmarkt so viel, in Prozent.</param>
public sealed record RecentMove(DateOnly From, double Percent, double Market);

/// <summary>Woher die täglichen Bewegungen einer Aktie kamen. Die drei Anteile ergeben zusammen 100.</summary>
/// <param name="Days">So viele Handelstage gehen ein.</param>
/// <param name="Market">Anteil des Gesamtmarkts (S&amp;P 500).</param>
/// <param name="Tech">Was zusätzlich davon abhing, ob Technologie oder der Rest gefragt war.</param>
/// <param name="Beta">So stark ging die Aktie im Schnitt mit, wenn sich der Gesamtmarkt um 1 % bewegte.</param>
/// <param name="OwnDays">Die auffälligsten eigenen Tage, jüngster zuerst.</param>
public sealed record StockInfluence(int Days, DateOnly From, DateOnly Through, double Market, double Tech, double Own, double Beta, IReadOnlyList<OwnDay> OwnDays, RecentMove Recent);

/// <summary>
/// Zerlegt die Tagesbewegungen einer US-Aktie in Gesamtmarkt, Technologie und die Firma selbst, allein aus gemeinsamen Schwankungen (Korrelationen). Das beschreibt die Vergangenheit und sagt keine Richtung voraus.
/// Zinsen, Dollar und Öl stehen mit Absicht nicht dabei: Nur bei wenigen Aktien war ein Zusammenhang klar, siehe docs/38-faktoren.md. Reine Funktion.
/// </summary>
public static class StockForces
{
    private const int Window = 250, LeastDays = 100, RecentDays = 21, MostOwnDays = 4, FreshDays = 7;

    /// <summary>Ab so vielen Standardabweichungen gilt ein eigener Tag als auffällig, und nie unter einem Prozent.</summary>
    private const double Unusual = 2.5, Least = 0.01;

    private sealed record Move(DateOnly Before, DateOnly Day, double Stock, double Market, double Tech);

    /// <param name="closes">Um Splits bereinigt, ältester zuerst, in US-Dollar wie die beiden Vergleiche.</param>
    /// <param name="market">Fonds auf den S&amp;P 500; seine Tage gelten als Handelstage.</param>
    /// <param name="tech">Fonds auf US-Technologie.</param>
    /// <param name="results">Tage mit Geschäftszahlen, falls bekannt.</param>
    /// <returns><c>null</c> bei zu wenigen gemeinsamen oder veralteten Kursen.</returns>
    public static StockInfluence? Of(IReadOnlyList<SeriesPoint> closes, IReadOnlyList<SeriesPoint> market, IReadOnlyList<SeriesPoint> tech, IReadOnlyCollection<DateOnly> results, DateOnly today)
    {
        var moves = Moves(closes, market, tech);
        if (moves.Length < LeastDays || today.DayNumber - moves[^1].Day.DayNumber > FreshDays) return null;
        double[] s = [.. moves.Select(m => m.Stock)], m = [.. moves.Select(m => m.Market)], t = [.. moves.Select(m => m.Tech)];
        var (sm, st, mt) = (Correlation(s, m), Correlation(s, t), Correlation(m, t));
        if (sm is not { } withMarket || st is not { } withTech || mt is not { } both || both * both > 0.999) return null;

        var alone = withMarket * withMarket;
        var together = (alone + withTech * withTech - 2 * withMarket * withTech * both) / (1 - both * both);
        var beta = withMarket * Math.Sqrt(Variance(s) / Variance(m));
        double[] own = [.. moves.Select(x => x.Stock - beta * x.Market)];
        var limit = Math.Max(Least, Unusual * Math.Sqrt(Variance(own)));
        OwnDay[] days =
        [
            .. moves.Select((x, i) => (Move: x, Own: own[i])).Where(x => Math.Abs(x.Own) > limit).OrderByDescending(x => Math.Abs(x.Own)).Take(MostOwnDays).OrderByDescending(x => x.Move.Day)
                .Select(x => new OwnDay(x.Move.Day, Percent(x.Move.Stock), Percent(beta * x.Move.Market), results.Contains(x.Move.Day) || results.Contains(x.Move.Before))),
        ];
        var recent = moves[^RecentDays..];
        return new(moves.Length, moves[0].Day, moves[^1].Day, 100 * alone, 100 * (together - alone), 100 * (1 - together), beta, days, new(recent[0].Before, Percent(recent.Sum(x => x.Stock)), Percent(beta * recent.Sum(x => x.Market))));
    }

    /// <summary>Bewegungen zwischen zwei Handelstagen, an denen es alle drei Kurse gibt. Kontrakte laufen auch am Wochenende; diese Tage gehen im Montag auf.</summary>
    private static Move[] Moves(IReadOnlyList<SeriesPoint> closes, IReadOnlyList<SeriesPoint> market, IReadOnlyList<SeriesPoint> tech)
    {
        if (closes.Count == 0) return [];
        var (stock, other) = (closes.ToDictionary(p => p.Day, p => (double)p.Value), tech.Where(p => p.Day >= closes[0].Day).ToDictionary(p => p.Day, p => (double)p.Value));
        var days = market.Where(p => p.Day >= closes[0].Day && p.Value > 0).ToArray();
        return
        [
            .. days.Zip(days.Skip(1)).Where(d => Both(stock, d) && Both(other, d)).TakeLast(Window).Select(d => new Move(d.First.Day, d.Second.Day, Log(stock, d), Math.Log((double)(d.Second.Value / d.First.Value)), Log(other, d))),
        ];

        static bool Both(Dictionary<DateOnly, double> all, (SeriesPoint First, SeriesPoint Second) d) => all.GetValueOrDefault(d.First.Day) > 0 && all.GetValueOrDefault(d.Second.Day) > 0;
        static double Log(Dictionary<DateOnly, double> all, (SeriesPoint First, SeriesPoint Second) d) => Math.Log(all[d.Second.Day] / all[d.First.Day]);
    }

    private static double Percent(double log) => (Math.Exp(log) - 1) * 100;

    private static double Variance(double[] a)
    {
        var mean = a.Average();
        return a.Average(v => (v - mean) * (v - mean));
    }

    /// <returns><c>null</c>, wenn sich eine der Reihen nie bewegt.</returns>
    private static double? Correlation(double[] a, double[] b)
    {
        var (x, y, scale) = (a.Average(), b.Average(), Math.Sqrt(Variance(a) * Variance(b)));
        return scale == 0 ? null : a.Zip(b, (v, w) => (v - x) * (w - y)).Average() / scale;
    }
}
