namespace KryptoSteuer.Application.Assets;

/// <summary>Ob ein Signal früher half, in zwei getrennten Zeiträumen geprüft.</summary>
public enum SignalVerdict
{
    /// <summary>Half in beiden Zeiträumen.</summary>
    Helped,
    /// <summary>Half nur in einem.</summary>
    Mixed,
    /// <summary>Half in keinem.</summary>
    Useless,
    /// <summary>Zu wenige Werte oder getrennte Fälle, um etwas zu sagen.</summary>
    Thin,
}

/// <summary>Ein bekanntes Signal mit seiner üblichen Lesart.</summary>
/// <param name="Indicator">Indikator, zu dem es gehört.</param>
/// <param name="Up">Üblich gilt es als gutes Zeichen.</param>
/// <param name="Level">Schwelle, falls es eine gibt.</param>
public sealed record TrendSignal(string Id, string Indicator, bool Up, double? Level, Func<TrendLines, int, bool?> Active);

/// <summary>Was in einem Zeitraum auf das Signal folgte.</summary>
/// <param name="Markets">Werte, bei denen es oft genug vorkam.</param>
/// <param name="Better">Davon liefen so viele im Jahr danach besser als in einem beliebigen Jahr.</param>
/// <param name="Gain">Mittlerer Unterschied zu einem beliebigen Jahr desselben Werts, in Prozentpunkten (logarithmisch).</param>
/// <param name="Cases">So viele Folgejahre, die sich nicht überschneiden, stecken darin. Märkte fallen gemeinsam, deshalb sagt diese Zahl mehr als die Zahl der Werte.</param>
public sealed record SignalHalf(int From, int To, int Markets, int Better, double Gain, int Cases);

public sealed record SignalRecord(string Id, string Indicator, bool Up, double? Level, SignalVerdict Verdict, IReadOnlyList<SignalHalf> Halves);

/// <summary>
/// Zeugnis der Trend-Signale: Verglichen wird das Jahr nach jedem Tag mit Signal mit allen Jahren desselben Werts im selben Zeitraum. Das Signal nutzt nur Kurse bis zu seinem Tag, gekauft würde am nächsten.
/// Reine Funktion.
/// </summary>
public static class SignalRecords
{
    /// <summary>So viele Werte und getrennte Folgejahre braucht ein Zeitraum für ein Urteil.</summary>
    public const int MinMarkets = 3, MinCases = 3;

    /// <summary>So viele Tage oder Monate muss ein Signal bei einem Wert bestanden haben, damit er zählt.</summary>
    private const int MinDays = 20, MinMonths = 3;

    /// <summary>Weniger als einen Prozentpunkt Unterschied nennt die App keinen Vorteil.</summary>
    private const double MinGain = 1;
    private const int Year = 365;

    /// <summary>Signale einer Klasse; die Schwellen sind die dort üblichen.</summary>
    public static IReadOnlyList<TrendSignal> Of(AssetClass kind, bool monthly)
    {
        var (deep, high) = kind == AssetClass.Crypto ? (70d, 2.4) : (30d, 1.2);
        if (monthly)
            return
            [
                Known("above-10m", TrendIndicators.Month10, true, (l, i) => l.At(TrendIndicators.Month10, i) is { } m ? l.Closes[i] > m : null),
                Over("momentum-up", TrendIndicators.Momentum, true, 0),
                Under("deep-drawdown", TrendIndicators.Drawdown, true, -deep),
                Over("near-high", TrendIndicators.Drawdown, true, -3),
            ];
        return
        [
            Under("week-rsi-low", TrendIndicators.WeekRsi, true, 30),
            Over("week-rsi-high", TrendIndicators.WeekRsi, false, 70),
            Under("mayer-low", TrendIndicators.Mayer, true, 0.8),
            Over("mayer-high", TrendIndicators.Mayer, false, high),
            Under("deep-drawdown", TrendIndicators.Drawdown, true, -deep),
            Over("near-high", TrendIndicators.Drawdown, true, -3),
            Known("below-200w", TrendIndicators.Week200, true, (l, i) => l.At(TrendIndicators.Week200, i) is { } m ? l.Closes[i] < m : null),
            Known("above-200", TrendIndicators.Ma200, true, (l, i) => l.At(TrendIndicators.Ma200, i) is { } m ? l.Closes[i] > m : null),
            Known("golden-cross", TrendIndicators.Ma50, true, (l, i) => l.At(TrendIndicators.Ma200, i) is { } m ? l.At(TrendIndicators.Ma50, i) > m : null),
            Under("rsi-low", TrendIndicators.Rsi, true, 30),
            Over("rsi-high", TrendIndicators.Rsi, false, 70),
            Known("macd-up", TrendIndicators.Macd, true, (l, i) => l.At(TrendIndicators.MacdSignal, i) is { } s ? l.At(TrendIndicators.Macd, i) > s : null),
            Under("band-low", TrendIndicators.BandPosition, true, 0),
            Over("band-high", TrendIndicators.BandPosition, false, 100),
            Over("momentum-up", TrendIndicators.Momentum, true, 0),
            Over("relative-up", TrendIndicators.Relative, true, 0),
        ];
    }

    /// <param name="split">Erstes Jahr des zweiten Zeitraums.</param>
    /// <param name="exact">Nennt als Beginn das erste Jahr, für das es den Indikator selbst gibt, statt des ersten Kurses.</param>
    public static IReadOnlyList<SignalRecord> Calculate(IReadOnlyList<TrendSignal> signals, IReadOnlyList<TrendLines> markets, int split, bool exact = false)
    {
        var data = markets.Select(m => (Lines: m, After: YearAfter(m))).ToArray();
        var years = data.SelectMany(d => d.After.Select((a, i) => a is null ? 0 : d.Lines.Days[i].Year)).Where(y => y > 0).DefaultIfEmpty(split).ToArray();
        return [.. signals.Select(s =>
        {
            SignalHalf[] halves = [Half(s, data, years.Min(), split - 1, exact), Half(s, data, split, Math.Max(split, years.Max()), exact)];
            return new SignalRecord(s.Id, s.Indicator, s.Up, s.Level, Judge(s.Up, halves), halves);
        })];
    }

    private static SignalHalf Half(TrendSignal signal, (TrendLines Lines, double?[] After)[] data, int from, int to, bool exact)
    {
        var known = int.MaxValue;
        var gains = new List<double>();
        var hits = new SortedSet<int>();
        foreach (var (lines, after) in data)
        {
            double with = 0, all = 0;
            int days = 0, usual = 0;
            var own = new List<int>();
            for (var i = 0; i < after.Length; i++)
            {
                if (after[i] is not { } gain || lines.Days[i].Year < from || lines.Days[i].Year > to || signal.Active(lines, i) is not { } active) continue;
                known = Math.Min(known, lines.Days[i].Year);
                all += gain;
                usual++;
                if (!active) continue;
                with += gain;
                days++;
                own.Add(lines.Days[i].DayNumber);
            }

            if (days < (lines.Monthly ? MinMonths : MinDays)) continue;
            gains.Add((with / days - all / usual) * 100);
            hits.UnionWith(own);
        }

        var (cases, free) = (0, int.MinValue);
        foreach (var day in hits)
            if (day >= free) (cases, free) = (cases + 1, day + Year);
        return new(exact && known <= to ? known : from, to, gains.Count, gains.Count(g => g > 0), gains.Count == 0 ? 0 : Math.Round(gains.Average(), 1), cases);
    }

    internal static SignalVerdict Judge(bool up, IReadOnlyList<SignalHalf> halves)
    {
        if (halves.Any(h => h.Markets < MinMarkets || h.Cases < MinCases)) return SignalVerdict.Thin;
        var good = halves.Count(h => up ? h.Gain >= MinGain && h.Better * 3 >= h.Markets * 2 : h.Gain <= -MinGain && (h.Markets - h.Better) * 3 >= h.Markets * 2);
        return good switch { 2 => SignalVerdict.Helped, 1 => SignalVerdict.Mixed, _ => SignalVerdict.Useless };
    }

    /// <summary>Veränderung im Jahr ab dem nächsten Kurs, logarithmisch; <c>null</c>, solange es nicht um ist.</summary>
    private static double?[] YearAfter(TrendLines lines)
    {
        var (days, closes) = (lines.Days, lines.Closes);
        var result = new double?[days.Count];
        var end = 0;
        for (var i = 0; i + 1 < days.Count; i++)
        {
            while (end < days.Count && days[end] < days[i + 1].AddDays(Year)) end++;
            if (end == days.Count) break;
            result[i] = Math.Log(closes[end] / closes[i + 1]);
        }

        return result;
    }

    private static TrendSignal Under(string id, string indicator, bool up, double level) => new(id, indicator, up, level, (l, i) => l.At(indicator, i) is { } v ? v < level : null);
    private static TrendSignal Over(string id, string indicator, bool up, double level) => new(id, indicator, up, level, (l, i) => l.At(indicator, i) is { } v ? v > level : null);
    private static TrendSignal Known(string id, string indicator, bool up, Func<TrendLines, int, bool?> active) => new(id, indicator, up, null, active);
}
