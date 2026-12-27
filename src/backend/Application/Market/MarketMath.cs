using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Market;

/// <summary>Rechenhilfen für Tagesreihen, reine Funktionen. <see cref="double.NaN"/> heißt „kein Wert“. Nur Anzeige, keine Geldbeträge der Steuer.</summary>
public static class MarketMath
{
    /// <summary>Kürzere Unterbrechungen zählen nicht als neue Phase.</summary>
    private const int EpisodeGap = 30;
    private const int Buckets = 5;
    private const int MinDays = 700;

    /// <summary>
    /// Verteilt Werte auf jeden Kalendertag, Lücken übernehmen den letzten Wert. <paramref name="lagDays"/> verschiebt sie auf den Tag, an dem sie veröffentlicht waren,
    /// damit Rückblicke nichts verwenden, was damals noch niemand wusste.
    /// </summary>
    public static double[] Align(IReadOnlyList<SeriesPoint> points, DateOnly start, int count, int lagDays = 0)
    {
        var result = Enumerable.Repeat(double.NaN, count).ToArray();
        var next = 0;
        var value = double.NaN;
        for (var i = 0; i < count; i++)
        {
            for (; next < points.Count && points[next].Day.DayNumber + lagDays <= start.DayNumber + i; next++) value = (double)points[next].Value;
            result[i] = value;
        }

        return result;
    }

    /// <summary>Veränderung zum Vorjahresmonat in Prozent, für Monatsreihen.</summary>
    public static IReadOnlyList<SeriesPoint> YearOverYear(IReadOnlyList<SeriesPoint> monthly)
    {
        var byDay = monthly.ToDictionary(p => p.Day, p => p.Value);
        return monthly.Where(p => byDay.TryGetValue(p.Day.AddYears(-1), out var before) && before != 0)
            .Select(p => new SeriesPoint(p.Day, (p.Value / byDay[p.Day.AddYears(-1)] - 1) * 100)).ToArray();
    }

    public static double[] Change(double[] x, int days) => Shifted(x, days, (now, before) => now - before);
    public static double[] PercentChange(double[] x, int days) => Shifted(x, days, (now, before) => before == 0 ? double.NaN : (now / before - 1) * 100);

    /// <summary>Abstand zum gleitenden Durchschnitt in Prozent.</summary>
    public static double[] AboveAverage(double[] x, int days)
    {
        var first = Array.FindIndex(x, v => !double.IsNaN(v));
        var result = Enumerable.Repeat(double.NaN, x.Length).ToArray();
        if (first < 0) return result;
        var average = BitcoinIndicators.Sma(x[first..], days);
        for (var i = 0; i < average.Length; i++)
            if (average[i] is { } a && a != 0) result[first + i] = (x[first + i] / a - 1) * 100;
        return result;
    }

    /// <summary>Mittel der letzten Tage gegenüber dem längeren Mittel in Prozent.</summary>
    public static double[] OverAverage(double[] x, int days, int over) => [.. OutlookDrivers.Ratio(x, days, over).Select(v => (Math.Exp(v) - 1) * 100)];

    /// <summary>Gleichlauf der Wochenveränderungen über ein Fenster: 1 = gleich, 0 = kein Zusammenhang, -1 = gegenläufig.</summary>
    public static double[] Correlation(double[] a, double[] b, int window)
    {
        var ra = Shifted(a, 7, (now, before) => Math.Log(now / before));
        var rb = Shifted(b, 7, (now, before) => Math.Log(now / before));
        var result = Enumerable.Repeat(double.NaN, a.Length).ToArray();
        for (var i = window - 1; i < a.Length; i++)
        {
            double sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0;
            for (var j = i - window + 1; j <= i; j++)
            {
                sa += ra[j];
                sb += rb[j];
                saa += ra[j] * ra[j];
                sbb += rb[j] * rb[j];
                sab += ra[j] * rb[j];
            }

            var divisor = Math.Sqrt((saa - sa * sa / window) * (sbb - sb * sb / window));
            if (divisor > 1e-12) result[i] = (sab - sa * sb / window) / divisor;
        }

        return result;
    }

    /// <summary>
    /// Teilt die Geschichte des Merkmals ab <paramref name="from"/> in fünf gleich große Stufen und zählt, wie oft Bitcoin nach Tagen in der heutigen Stufe
    /// <paramref name="horizon"/> Tage später höher stand.
    /// </summary>
    public static Evidence? Look(double[] feature, double[] closes, int horizon, int from)
    {
        var today = feature.Length > 0 ? feature[^1] : double.NaN;
        var days = Enumerable.Range(Math.Max(0, from), Math.Max(0, closes.Length - horizon - Math.Max(0, from))).Where(i => !double.IsNaN(feature[i])).ToArray();
        if (double.IsNaN(today) || days.Length < MinDays) return null;
        var sorted = days.Select(i => feature[i]).Order().ToArray();
        var edges = Enumerable.Range(1, Buckets - 1).Select(k => sorted[sorted.Length * k / Buckets]).ToArray();
        int Bucket(double v) => edges.Count(e => v >= e);
        bool Up(int i) => closes[i + horizon] > closes[i];
        var similar = days.Where(i => Bucket(feature[i]) == Bucket(today)).ToArray();
        if (similar.Length < 60) return null;
        double Share(IEnumerable<int> x) => x.Average(i => Up(i) ? 1d : 0d);
        var usual = Share(days);
        var middle = days[days.Length / 2];
        var early = similar.Where(i => i < middle).ToArray();
        var late = similar.Where(i => i >= middle).ToArray();
        var stable = early.Length >= EpisodeGap && late.Length >= EpisodeGap
            && Math.Sign(Share(early) - Share(days.Where(i => i < middle))) == Math.Sign(Share(late) - Share(days.Where(i => i >= middle)));
        return new Evidence(horizon, Share(similar), usual, 1 + similar.Zip(similar.Skip(1)).Count(p => p.Second - p.First > EpisodeGap), stable);
    }

    private static double[] Shifted(double[] x, int days, Func<double, double, double> f) => x.Select((v, i) => i < days ? double.NaN : f(v, x[i - days])).ToArray();
}
