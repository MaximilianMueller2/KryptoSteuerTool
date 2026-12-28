using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Assets;

/// <summary>Alle Trend-Indikatoren eines Werts, je Eintrag in <see cref="Days"/> ein Wert; <c>null</c>, solange die Vorgeschichte fehlt.</summary>
/// <param name="PerWeek">Kurse je Woche: 5 an der Börse, 7 bei Coins; 0 bei Monatswerten.</param>
public sealed record TrendLines(IReadOnlyList<DateOnly> Days, IReadOnlyList<double> Closes, int PerWeek, IReadOnlyDictionary<string, double?[]> Values)
{
    public bool Monthly => PerWeek == 0;
    public double?[] this[string id] => Values.TryGetValue(id, out var v) ? v : [];
    public double? At(string id, int i) => Values.TryGetValue(id, out var v) ? v[i] : null;
}

/// <summary>
/// Die bekannten Trend-Indikatoren in ihrer üblichen Rechnung. Jeder Wert nutzt nur Kurse bis zu seinem Tag. „200 Tage“ sind Handelstage, wie an der Börse üblich: bei Aktien fünf je Woche, bei Coins sieben.
/// Reine Funktion.
/// </summary>
public static class TrendIndicators
{
    public const string Ma50 = "ma50", Ma200 = "ma200", Week200 = "week200", Month10 = "month10", Mayer = "mayer", Rsi = "rsi", WeekRsi = "weekRsi", Macd = "macd", MacdSignal = "macdSignal",
        BandUpper = "bandUpper", BandLower = "bandLower", BandPosition = "bandPosition", Drawdown = "drawdown", Momentum = "momentum", Volatility = "volatility", Relative = "relative";

    private const int RsiLength = 14, Band = 20, VolatilityDays = 30, RelativeDays = 90, Year = 365;

    /// <param name="points">Nach Tag sortiert.</param>
    /// <param name="whole">Der ganze Markt zum Vergleich; <c>null</c>, wenn es keinen gibt.</param>
    public static TrendLines? Calculate(IReadOnlyList<SeriesPoint> points, bool monthly, IReadOnlyList<SeriesPoint>? whole = null)
    {
        points = [.. points.Where(p => p.Value > 0)];
        if (points.Count < 2) return null;
        DateOnly[] days = [.. points.Select(p => p.Day)];
        double[] closes = [.. points.Select(p => (double)p.Value)];
        var values = new Dictionary<string, double?[]>
        {
            [Drawdown] = FromHigh(days, closes),
            [Momentum] = ChangeSince(days, closes, Year),
        };
        if (whole is { Count: > 0 }) values[Relative] = RelativeTo(days, closes, whole, RelativeDays);
        if (monthly)
        {
            values[Month10] = BitcoinIndicators.Sma(closes, 10);
            return new(days, closes, 0, values);
        }

        var perWeek = PerWeek(days);
        values[Ma50] = BitcoinIndicators.Sma(closes, 50);
        values[Ma200] = BitcoinIndicators.Sma(closes, 200);
        values[Week200] = BitcoinIndicators.Sma(closes, 200 * perWeek);
        values[Mayer] = [.. values[Ma200].Select((m, i) => closes[i] / m)];
        values[Rsi] = Strength(closes, RsiLength);
        values[WeekRsi] = WeekStrength(days, closes, perWeek);
        (values[Macd], values[MacdSignal]) = Convergence(closes);
        (values[BandLower], values[BandUpper]) = Bands(closes);
        values[BandPosition] = [.. closes.Select((c, i) => values[BandLower][i] is { } low && values[BandUpper][i] is { } high && high > low ? (c - low) / (high - low) * 100 : (double?)null)];
        values[Volatility] = Swings(closes, perWeek);
        return new(days, closes, perWeek, values);
    }

    /// <summary>Fünf oder sieben Kurse je Woche, gemessen an der letzten Zeit: Terminkontrakte laufen auch am Wochenende.</summary>
    private static int PerWeek(IReadOnlyList<DateOnly> days)
    {
        var recent = days.Skip(Math.Max(0, days.Count - 200)).ToArray();
        return recent.Length * 7d / Math.Max(1, recent[^1].DayNumber - recent[0].DayNumber + 1) > 6 ? 7 : 5;
    }

    /// <summary>Relative Strength Index nach Wilder: 0 bis 100.</summary>
    public static double?[] Strength(IReadOnlyList<double> closes, int length)
    {
        var result = new double?[closes.Count];
        double up = 0, down = 0;
        for (var i = 1; i < closes.Count; i++)
        {
            var change = closes[i] - closes[i - 1];
            var (gain, loss) = (Math.Max(change, 0), Math.Max(-change, 0));
            if (i <= length)
            {
                up += gain / length;
                down += loss / length;
            }
            else
            {
                up += (gain - up) / length;
                down += (loss - down) / length;
            }

            if (i >= length) result[i] = up + down == 0 ? 50 : 100 * up / (up + down);
        }

        return result;
    }

    /// <summary>RSI aus Wochenschlüssen. Eine Woche zählt ab ihrem letzten Handelstag; bis dahin gilt die davor.</summary>
    private static double?[] WeekStrength(DateOnly[] days, double[] closes, int perWeek)
    {
        var lastDay = perWeek == 7 ? 6 : 4;
        var ends = new List<int>();
        for (var i = 0; i < days.Length; i++)
            if (i + 1 < days.Length ? WeekOf(days[i + 1]) != WeekOf(days[i]) : Weekday(days[i]) >= lastDay) ends.Add(i);
        var strength = Strength([.. ends.Select(e => closes[e])], RsiLength);
        var result = new double?[days.Length];
        var known = -1;
        for (var i = 0; i < days.Length; i++)
        {
            // Endet die Woche wegen eines Feiertags früher, ist das erst am nächsten Handelstag sicher.
            while (known + 1 < ends.Count && (ends[known + 1] < i || (ends[known + 1] == i && Weekday(days[i]) >= lastDay))) known++;
            if (known >= 0) result[i] = strength[known];
        }

        return result;
    }

    // Der 01.01.0001 war ein Montag.
    private static int WeekOf(DateOnly day) => day.DayNumber / 7;
    private static int Weekday(DateOnly day) => day.DayNumber % 7;

    /// <summary>MACD (12, 26, 9) in Prozent des Kurses, damit sich Werte vergleichen lassen.</summary>
    private static (double?[] Line, double?[] Signal) Convergence(double[] closes)
    {
        var (fast, slow) = (BitcoinIndicators.Ema(closes, 12), BitcoinIndicators.Ema(closes, 26));
        double?[] line = [.. closes.Select((c, i) => (fast[i] - slow[i]) / c * 100)];
        var first = Array.FindIndex(line, v => v is not null);
        if (first < 0) return (line, new double?[closes.Length]);
        return (line, [.. new double?[first], .. BitcoinIndicators.Ema([.. line.Skip(first).Select(v => v!.Value)], 9)]);
    }

    /// <summary>Bollinger Bands: 20 Tage, zwei Standardabweichungen.</summary>
    private static (double?[] Lower, double?[] Upper) Bands(double[] closes)
    {
        var (lower, upper) = (new double?[closes.Length], new double?[closes.Length]);
        for (var i = Band - 1; i < closes.Length; i++)
        {
            var window = closes.AsSpan(i - Band + 1, Band);
            double mean = 0, squares = 0;
            foreach (var c in window) mean += c / Band;
            foreach (var c in window) squares += (c - mean) * (c - mean) / Band;
            var width = 2 * Math.Sqrt(squares);
            (lower[i], upper[i]) = (mean - width, mean + width);
        }

        return (lower, upper);
    }

    /// <summary>Abstand zum höchsten Schluss der letzten 365 Tage in Prozent, höchstens 0; erst nach einem ganzen Jahr.</summary>
    private static double?[] FromHigh(DateOnly[] days, double[] closes)
    {
        var result = new double?[days.Length];
        var highs = new LinkedList<int>();
        for (var i = 0; i < days.Length; i++)
        {
            while (highs.Last is { } last && closes[last.Value] <= closes[i]) highs.RemoveLast();
            highs.AddLast(i);
            while (days[highs.First!.Value] <= days[i].AddDays(-Year)) highs.RemoveFirst();
            if (days[0] <= days[i].AddDays(1 - Year)) result[i] = (closes[i] / closes[highs.First.Value] - 1) * 100;
        }

        return result;
    }

    private static double?[] ChangeSince(DateOnly[] days, double[] closes, int span)
    {
        var result = new double?[days.Length];
        var then = -1;
        for (var i = 0; i < days.Length; i++)
        {
            while (days[then + 1] <= days[i].AddDays(-span)) then++;
            if (then >= 0) result[i] = (closes[i] / closes[then] - 1) * 100;
        }

        return result;
    }

    /// <summary>Um so viel Prozent lief der Wert in der Zeitspanne besser als der ganze Markt.</summary>
    private static double?[] RelativeTo(DateOnly[] days, double[] closes, IReadOnlyList<SeriesPoint> whole, int span)
    {
        var ratio = new double[days.Length];
        var next = 0;
        for (var i = 0; i < days.Length; i++)
        {
            while (next < whole.Count && whole[next].Day <= days[i]) next++;
            ratio[i] = next == 0 ? double.NaN : closes[i] / (double)whole[next - 1].Value;
        }

        return [.. ChangeSince(days, ratio, span).Select(v => v is { } x && double.IsFinite(x) ? x : (double?)null)];
    }

    /// <summary>Schwankung der letzten 30 Handelstage, auf ein Jahr hochgerechnet, in Prozent.</summary>
    private static double?[] Swings(double[] closes, int perWeek)
    {
        var result = new double?[closes.Length];
        for (var i = VolatilityDays; i < closes.Length; i++)
        {
            double mean = 0, squares = 0;
            for (var k = i - VolatilityDays + 1; k <= i; k++) mean += Math.Log(closes[k] / closes[k - 1]) / VolatilityDays;
            for (var k = i - VolatilityDays + 1; k <= i; k++) squares += Math.Pow(Math.Log(closes[k] / closes[k - 1]) - mean, 2) / (VolatilityDays - 1);
            result[i] = Math.Sqrt(squares * perWeek * 52) * 100;
        }

        return result;
    }
}
