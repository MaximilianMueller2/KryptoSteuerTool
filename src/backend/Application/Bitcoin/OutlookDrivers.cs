using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Fasst Kennzahlen zu wenigen Einflüssen zusammen. Jede Kennzahl wird mit ihrer eigenen Vergangenheit verglichen (Abstand vom Mittel in Standardabweichungen, höchstens 2) und so
/// gedreht, dass „größer“ nach üblicher Lesart bullish ist.
/// </summary>
public static class OutlookDrivers
{
    public const string Valuation = "valuation", Trend = "trend", Money = "money", Risk = "risk", Investors = "investors", Attention = "attention", Mood = "mood", Halving = "halving", Signals = "signals", News = "news", Bitcoin = "bitcoin";

    /// <summary>Reihen aus dem Markt-Bereich, die in die Rechnung eingehen.</summary>
    public static readonly IReadOnlyList<string> Series =
    [
        MarketIds.Mvrv, MarketIds.FedAssets, MarketIds.FedTreasury, MarketIds.FedReverseRepo, MarketIds.Dollar, MarketIds.RealYield10, MarketSeries.FedRate, MarketIds.Cpi, MarketIds.MoneySupply,
        MarketIds.Nasdaq100, MarketIds.Vix, MarketIds.Leading, MarketIds.Unemployment, MarketIds.RecessionRisk, MarketIds.WhaleSupply, MarketIds.SmallSupply, MarketIds.Addresses, MarketIds.Attention, MarketSeries.FearGreed, MarketIds.NewsBalance,
        .. ClearSignals.Series.Where(s => s != MarketIds.Mvrv),
    ];

    /// <summary>So viele Tage mit Meldungen braucht die Nachrichtenlage, bevor sie eingeht; dieselbe Vorgeschichte wie bei den übrigen Kennzahlen.</summary>
    public const int NewsDays = Warmup;

    private const int Warmup = 365;
    private static readonly DateOnly Genesis = new(2009, 1, 3);

    /// <summary>Alle Einflüsse auf Bitcoin außer dem Halving-Rhythmus. Fehlen Marktdaten, bleiben Bewertung und Trend aus den Kursen.</summary>
    public static IReadOnlyList<Driver> ForBitcoin(IReadOnlyList<double> closes, DateOnly start, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        var count = closes.Count;
        double[] price = [.. closes];
        IReadOnlyList<SeriesPoint> Points(string id) => series.TryGetValue(id, out var p) ? p : [];
        double[] Of(IReadOnlyList<SeriesPoint> points, string id) => MarketMath.Align(points, start, count, MarketSignals.LagOf(id));
        double[] Daily(string id) => Of(Points(id), id);

        var (assets, account, repo) = (Daily(MarketIds.FedAssets), Daily(MarketIds.FedTreasury), Daily(MarketIds.FedReverseRepo));
        double[] liquidity = [.. assets.Select((a, i) => a - account[i] - (double.IsNaN(repo[i]) ? 0 : repo[i] * 1000))];
        var jobs = Daily(MarketIds.Unemployment);
        double[] jobless = [.. jobs.Select((v, i) => i < 365 ? double.NaN : v - jobs[(i - 364)..(i + 1)].Min())];
        var values = new (string Id, double[] Values)[]
        {
            (Valuation, Mean(Score(LongAverage(price), -1), Score([.. Daily(MarketIds.Mvrv).Select(v => Math.Log(v))], -1), GrowthLine(price, start))),
            (Trend, TrendOf(price)),
            (Money, Mean(Score(MarketMath.PercentChange(liquidity, 180), 1), Score(MarketMath.PercentChange(assets, 182), 1), Score(MarketMath.PercentChange(Daily(MarketIds.Dollar), 180), -1),
                Score(MarketMath.Change(Daily(MarketIds.RealYield10), 180), -1), Score(MarketMath.Change(Daily(MarketSeries.FedRate), 180), -1),
                Score(Of(MarketMath.YearOverYear(Points(MarketIds.Cpi)), MarketIds.Cpi), -1), Score(Of(MarketMath.YearOverYear(Points(MarketIds.MoneySupply)), MarketIds.MoneySupply), 1))),
            (Risk, Mean(Score(MarketMath.AboveAverage(Daily(MarketIds.Nasdaq100), 290), 1), Score(Daily(MarketIds.Vix), -1), Score(MarketMath.Change(Daily(MarketIds.Leading), 90), 1), Score(jobless, -1), Score(Daily(MarketIds.RecessionRisk), -1))),
            (Investors, Mean(Score(MarketMath.PercentChange(Daily(MarketIds.WhaleSupply), 90), 1), Score(MarketMath.PercentChange(Daily(MarketIds.SmallSupply), 90), 1), Score(MarketMath.PercentChange(Daily(MarketIds.Addresses), 90), 1))),
            (Attention, Mean(Score(Ratio(Daily(MarketIds.Attention), 7, 90), 1), Score(Ratio(Daily(MarketIds.Attention), 30, 365), 1))),
            (Mood, Score(Daily(MarketSeries.FearGreed), -1)),
            (Signals, ClearSignals.Score(price, start, series)),
            (News, NewsOf(Points(MarketIds.NewsBalance))),
        };
        return [.. values.Select(v => new Driver(v.Id, [v.Values]))];

        // Nachrichtenlage der letzten sieben Tage gegenüber früher. Zählt erst nach einem Jahr mit Meldungen und nur, wenn sie aktuell ist: Ob sie etwas bringt, lernt die Rechnung dann wie bei jedem Einfluss.
        double[] NewsOf(IReadOnlyList<SeriesPoint> points)
        {
            var today = start.AddDays(count - 1);
            if (points.Count < NewsDays || today.DayNumber - points[^1].Day.DayNumber > 7) return [.. Enumerable.Repeat(double.NaN, count)];
            var daily = Of(points, MarketIds.NewsBalance);
            var first = Array.FindIndex(daily, double.IsFinite);
            return Score([.. Enumerable.Repeat(double.NaN, first), .. BitcoinIndicators.Sma(daily[first..], 7).Select(v => v ?? double.NaN)], 1);
        }
    }

    /// <summary>Andere Coins folgten im Rückblick eher der Bewertung von Bitcoin als ihrer eigenen.</summary>
    /// <param name="start">Erster Tag des Coins; <paramref name="count"/> Tage lang.</param>
    public static IReadOnlyList<Driver> ForCoin(DateOnly start, int count, IReadOnlyList<double> bitcoin, DateOnly bitcoinStart, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        if (bitcoin.Count == 0) return [];
        var shift = start.DayNumber - bitcoinStart.DayNumber;
        return [.. ForBitcoin(bitcoin, bitcoinStart, series).Where(d => d.Id is Valuation or Attention)
            .Select(d => new Driver(d.Id == Valuation ? Bitcoin : d.Id, [[.. Enumerable.Range(shift, count).Select(i => i < 0 ? double.NaN : d.Columns[0][Math.Min(i, bitcoin.Count - 1)])]]))];
    }

    /// <summary>Stand zwischen zwei Halvings als Kreis; der günstigste Zeitpunkt ist nicht vorgegeben, sondern wird gelernt.</summary>
    public static Driver HalvingRhythm(DateOnly start, int count)
    {
        double Angle(int i)
        {
            var day = start.AddDays(i);
            var last = BitcoinCycles.Halvings.LastOrDefault(h => h <= day);
            return last == default ? double.NaN : 2 * Math.PI * (day.DayNumber - last.DayNumber) / (4 * 365.25);
        }

        var angles = Enumerable.Range(0, count).Select(Angle).ToArray();
        return new(Halving, [[.. angles.Select(a => Math.Cos(a))], [.. angles.Select(a => -Math.Cos(a))], [.. angles.Select(a => Math.Sin(a))], [.. angles.Select(a => -Math.Sin(a))]]);
    }

    private static double[] TrendOf(double[] price)
    {
        var (fast, slow) = (BitcoinIndicators.Sma(price, 50), BitcoinIndicators.Sma(price, 200));
        double[] cross = [.. fast.Zip(slow, (f, s) => f is { } a && s is { } b ? Math.Log(a / b) : double.NaN)];
        return Mean(Score([.. price.Zip(fast, (p, f) => f is { } a ? Math.Log(p / a) : double.NaN)], 1), Score([.. price.Select((p, i) => i < 90 ? double.NaN : Math.Log(p / price[i - 90]))], 1), Score(cross, 1));
    }

    /// <summary>Mittel der letzten Tage gegenüber einem längeren Mittel, logarithmisch.</summary>
    internal static double[] Ratio(double[] x, int days, int over)
    {
        var first = Array.FindIndex(x, double.IsFinite);
        if (first < 0) return x;
        var (fast, slow) = (BitcoinIndicators.Sma(x[first..], days), BitcoinIndicators.Sma(x[first..], over));
        return [.. Enumerable.Repeat(double.NaN, first), .. fast.Zip(slow, (f, s) => f > 0 && s > 0 ? Math.Log(f.Value / s.Value) : double.NaN)];
    }

    /// <summary>Kurs zum 200-Week MA, logarithmisch; ab 700 Tagen auch mit kürzerer Geschichte.</summary>
    private static double[] LongAverage(double[] price)
    {
        const int window = 1400, least = 700;
        var result = new double[price.Length];
        double sum = 0;
        for (var i = 0; i < price.Length; i++)
        {
            sum += price[i] - (i >= window ? price[i - window] : 0);
            result[i] = i + 1 < least ? double.NaN : Math.Log(price[i] / (sum / Math.Min(i + 1, window)));
        }

        return result;
    }

    /// <summary>
    /// Abstand vom langfristigen Wachstum (Potenzgesetz: Kurs gegen Alter von Bitcoin, beides logarithmisch), je Tag nur an die Kurse bis dahin angepasst. Positiv, wenn der Kurs darunter liegt.
    /// </summary>
    private static double[] GrowthLine(double[] price, DateOnly start)
    {
        const int least = 700;
        var result = Enumerable.Repeat(double.NaN, price.Length).ToArray();
        double sx = 0, sy = 0, sxx = 0, sxy = 0, r = 0, rr = 0;
        for (var i = 0; i < price.Length; i++)
        {
            var (x, y, n) = (Math.Log(Math.Max(1, start.DayNumber + i - Genesis.DayNumber)), Math.Log(price[i]), i + 1);
            (sx, sy, sxx, sxy) = (sx + x, sy + y, sxx + x * x, sxy + x * y);
            if (n < least) continue;
            var slope = (n * sxy - sx * sy) / Math.Max(n * sxx - sx * sx, 1e-9);
            var rest = y - (sy - slope * sx) / n - slope * x;
            (r, rr) = (r + rest, rr + rest * rest);
            var m = n - least + 1;
            if (m >= Warmup) result[i] = Math.Clamp(-rest / Math.Sqrt(Math.Max(rr / m - r / m * (r / m), 1e-9)), -2, 2);
        }

        return result;
    }

    /// <summary>Abstand vom bisherigen Mittel in bisherigen Standardabweichungen, ab einem Jahr Vorgeschichte.</summary>
    internal static double[] Score(double[] x, int sign)
    {
        var result = Enumerable.Repeat(double.NaN, x.Length).ToArray();
        double sum = 0, squares = 0;
        var n = 0;
        for (var i = 0; i < x.Length; i++)
        {
            if (!double.IsFinite(x[i])) continue;
            (sum, squares, n) = (sum + x[i], squares + x[i] * x[i], n + 1);
            var deviation = Math.Sqrt(Math.Max(squares / n - sum / n * (sum / n), 0));
            if (n >= Warmup) result[i] = deviation < 1e-9 ? 0 : Math.Clamp(sign * (x[i] - sum / n) / deviation, -2, 2);
        }

        return result;
    }

    /// <summary>Mittel der vorhandenen Werte je Tag.</summary>
    private static double[] Mean(params double[][] parts) => [.. Enumerable.Range(0, parts[0].Length).Select(i => parts.Select(p => p[i]).Where(double.IsFinite).DefaultIfEmpty(double.NaN).Average())];
}
