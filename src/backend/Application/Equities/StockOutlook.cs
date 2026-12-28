using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Equities;

/// <summary>Wo der Kurs nach einigen Tagen liegen kann, als Veränderung gegenüber heute in Prozent. Zwischen P25 und P75 lag er in der Hälfte der Fälle, zwischen P10 und P90 in 80 von 100.</summary>
public sealed record StockRange(int Days, double P10, double P25, double P75, double P90);

/// <summary>So oft traf dieselbe Rechnung früher, in Prozent. <paramref name="Periods"/>: Zeiträume, die sich nicht überschneiden.</summary>
public sealed record StockRecord(int Days, double Outer, double Inner, int Periods);

/// <param name="Through">Letzter Kurs, der eingeht.</param>
public sealed record StockForecast(IReadOnlyList<StockRange> Ranges, IReadOnlyList<StockRecord> Records, int Stocks, DateOnly MeasuredOn, DateOnly Through);

/// <summary>
/// Kursspanne einer einzelnen Aktie allein aus ihrer Schwankung der letzten 60 Tage. Eine Richtung nennt sie nicht. Gezeigt werden nur Zeiträume, in denen sie bei vielen Aktien
/// nachweislich traf (72 bis 88 % im 80-%-Bereich, mindestens vier getrennte Zeiträume), siehe docs/25-einzelaktien.md. Reine Funktion.
/// </summary>
public static class StockOutlook
{
    /// <summary>Stellen der Normalverteilung für 80 und 50 %.</summary>
    private const double Outer = 1.2816, Inner = 0.6745;
    private const int Window = 60, LeastMoves = 38, LongestGap = 6, FreshDays = 7;

    /// <summary>Gemessen mit <c>tools/ChartStudy -- aktien</c>; nach Änderungen an der Rechnung neu messen.</summary>
    public static readonly IReadOnlyList<StockRecord> Records = [new(7, 81, 53, 38), new(14, 82, 55, 19), new(30, 80, 53, 8), new(60, 78, 53, 4)];
    public const int StudyStocks = 92;
    public static readonly DateOnly MeasuredOn = new(2026, 12, 28);

    /// <param name="closes">Um Splits bereinigt, ältester zuerst.</param>
    /// <returns><c>null</c> bei zu wenigen oder veralteten Kursen.</returns>
    public static StockForecast? Of(IReadOnlyList<SeriesPoint> closes, DateOnly today)
    {
        if (closes.Count == 0 || today.DayNumber - closes[^1].Day.DayNumber > FreshDays || Daily(closes, closes.Count - 1) is not { } daily) return null;
        double At(double z, int days) => (Math.Exp(z * daily * Math.Sqrt(days)) - 1) * 100;
        return new([.. Records.Select(r => new StockRange(r.Days, At(-Outer, r.Days), At(-Inner, r.Days), At(Inner, r.Days), At(Outer, r.Days)))], Records, StudyStocks, MeasuredOn, closes[^1].Day);
    }

    /// <summary>Schwankung je Kalendertag in den 60 Tagen bis zum Kurs an Stelle <paramref name="end"/>. Zählt Kalendertage, damit Reihen mit und ohne Wochenende dasselbe ergeben.</summary>
    private static double? Daily(IReadOnlyList<SeriesPoint> closes, int end)
    {
        var (sum, days, moves) = (0.0, 0, 0);
        for (var i = end; i > 0 && closes[i - 1].Day >= closes[end].Day.AddDays(-Window); i--)
        {
            var gap = closes[i].Day.DayNumber - closes[i - 1].Day.DayNumber;
            if (gap > LongestGap || closes[i].Value <= 0 || closes[i - 1].Value <= 0) return null;
            var move = Math.Log((double)(closes[i].Value / closes[i - 1].Value));
            (sum, days, moves) = (sum + move * move, days + gap, moves + 1);
        }

        return moves < LeastMoves || sum == 0 ? null : Math.Sqrt(sum / days);
    }

    /// <summary>Rechnet für jeden früheren Tag nach, was die Rechnung damals gesagt hätte, und zählt die Treffer.</summary>
    public static IReadOnlyList<(StockRecord Record, int Cases)> Measure(IReadOnlyList<IReadOnlyList<SeriesPoint>> stocks, IReadOnlyList<int> horizons)
    {
        var result = new List<(StockRecord, int)>();
        foreach (var days in horizons)
        {
            var (cases, outer, inner, first, last) = (0, 0, 0, int.MaxValue, 0);
            foreach (var closes in stocks)
            {
                var index = closes.Select((c, i) => (c.Day, i)).ToDictionary(x => x.Day, x => x.i);
                for (var i = 0; i < closes.Count; i++)
                {
                    if (!index.TryGetValue(closes[i].Day.AddDays(days), out var later) || Daily(closes, i) is not { } daily) continue;
                    var z = Math.Abs(Math.Log((double)(closes[later].Value / closes[i].Value))) / (daily * Math.Sqrt(days));
                    (cases, outer, inner) = (cases + 1, outer + (z < Outer ? 1 : 0), inner + (z < Inner ? 1 : 0));
                    (first, last) = (Math.Min(first, closes[i].Day.DayNumber), Math.Max(last, closes[later].Day.DayNumber));
                }
            }

            if (cases > 0) result.Add((new(days, 100.0 * outer / cases, 100.0 * inner / cases, (last - first) / days), cases));
        }

        return result;
    }
}
