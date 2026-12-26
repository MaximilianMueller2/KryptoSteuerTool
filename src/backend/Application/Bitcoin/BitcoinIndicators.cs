namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Regenbogen: Regression log10(Kurs) = Achsenabschnitt + Steigung · log10(Tage seit dem ersten Block), dazu neun gleich hohe Bänder.
/// <paramref name="Edges"/> sind die zehn Bandgrenzen als Abstand zur Regression (log10).
/// </summary>
public sealed record Rainbow(double Slope, double Intercept, IReadOnlyList<double> Edges)
{
    public double Residual(double price, DateOnly day) =>
        Math.Log10(price) - Intercept - Slope * Math.Log10(day.DayNumber - BitcoinIndicators.Genesis.DayNumber);

    /// <summary>Lage zwischen unterster (0) und oberster (1) Grenze.</summary>
    public double PositionOf(double price, DateOnly day) => Math.Clamp((Residual(price, day) - Edges[0]) / (Edges[^1] - Edges[0]), 0, 1);
}

/// <summary>
/// Kennzahlen aus den Tagesschlusskursen, reine Funktionen. Es wird mit <c>double</c> gerechnet: Logarithmen und Regressionen für Schaubilder,
/// keine Geldbeträge und nichts, was in die Steuer eingeht.
/// </summary>
public static class BitcoinIndicators
{
    /// <summary>Tag des ersten Blocks nach dem Genesis-Block; Nullpunkt der Regression.</summary>
    public static readonly DateOnly Genesis = new(2009, 1, 9);

    /// <summary>Kurzzeithalter sind nach gängiger Abgrenzung Anleger, die höchstens 155 Tage halten.</summary>
    public const int ShortTermDays = 155;

    public const int RainbowBands = 9;

    private const int MinRainbowDays = 730;
    private const int StrengthWindow = 4 * 365;

    public static double?[] Sma(IReadOnlyList<double> values, int days)
    {
        var result = new double?[values.Count];
        // Kahan-Summe, damit sich Rundungsfehler über Tausende Tage nicht aufschaukeln.
        double sum = 0, rest = 0;
        void Add(double v)
        {
            var y = v - rest;
            var t = sum + y;
            rest = t - sum - y;
            sum = t;
        }

        for (var i = 0; i < values.Count; i++)
        {
            Add(values[i]);
            if (i >= days) Add(-values[i - days]);
            if (i >= days - 1) result[i] = sum / days;
        }

        return result;
    }

    public static double?[] Ema(IReadOnlyList<double> values, int days)
    {
        var result = new double?[values.Count];
        if (values.Count < days) return result;
        var weight = 2d / (days + 1);
        var ema = values.Take(days).Average();
        result[days - 1] = ema;
        for (var i = days; i < values.Count; i++) result[i] = ema = values[i] * weight + ema * (1 - weight);
        return result;
    }

    public static Rainbow? FitRainbow(IReadOnlyList<double> closes, DateOnly start)
    {
        if (closes.Count < MinRainbowDays) return null;
        var x = closes.Select((_, i) => Math.Log10(start.AddDays(i).DayNumber - Genesis.DayNumber)).ToArray();
        var y = closes.Select(Math.Log10).ToArray();
        double mx = x.Average(), my = y.Average(), sxy = 0, sxx = 0;
        for (var i = 0; i < x.Length; i++)
        {
            sxy += (x[i] - mx) * (y[i] - my);
            sxx += (x[i] - mx) * (x[i] - mx);
        }

        var slope = sxy / sxx;
        var intercept = my - slope * mx;
        // Einzelne Ausreißer sollen die Bänder nicht dehnen: 1 % der Tage liegt darüber, 1 % darunter.
        var residuals = x.Select((v, i) => y[i] - intercept - slope * v).Order().ToArray();
        double low = residuals[(int)(residuals.Length * 0.01)], high = residuals[(int)(residuals.Length * 0.99)];
        if (high <= low) return null;
        return new Rainbow(slope, intercept, Enumerable.Range(0, RainbowBands + 1).Select(i => low + (high - low) * i / RainbowBands).ToArray());
    }

    /// <summary>
    /// Bulle oder Bär: Abstand des Kurses zum 155-Tage-Durchschnitt (Näherung für den Einstand der Kurzzeithalter), geteilt durch seine
    /// übliche Schwankung der letzten vier Jahre; −2 (Bär) bis +2 (Bulle).
    /// </summary>
    public static double?[] Strength(IReadOnlyList<double> closes)
    {
        var average = Sma(closes, ShortTermDays);
        var result = new double?[closes.Count];
        var window = new Queue<double>();
        double squares = 0;
        for (var i = 0; i < closes.Count; i++)
        {
            if (average[i] is not { } mean) continue;
            var distance = Math.Log(closes[i] / mean);
            window.Enqueue(distance * distance);
            squares += distance * distance;
            if (window.Count > StrengthWindow) squares -= window.Dequeue();
            var usual = Math.Sqrt(squares / window.Count);
            result[i] = usual > 1e-9 ? Math.Clamp(distance / usual, -2, 2) : 0;
        }

        return result;
    }

    /// <summary>Tage, an denen <paramref name="line"/> von unten über <paramref name="other"/> steigt.</summary>
    public static IReadOnlyList<int> CrossesAbove(IReadOnlyList<double?> line, IReadOnlyList<double?> other) =>
        Enumerable.Range(1, Math.Max(0, line.Count - 1)).Where(i => line[i - 1] <= other[i - 1] && line[i] > other[i]).ToArray();
}
