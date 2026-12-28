using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Assets;

/// <summary>Rechnet die Fach-Indikatoren aus den gespeicherten Reihen. Jeder Wert nutzt nur, was an seinem Tag schon veröffentlicht war. Reine Funktionen.</summary>
public static class FactorMath
{
    /// <summary>So viele Jahre fasst der Durchschnitt von Gewinnen und realen Preisen zusammen.</summary>
    private const int Decade = 120;

    /// <summary>Handelstage für den Rang in der Stimmung: zehn Jahre, frühestens nach fünf.</summary>
    private const int MoodWindow = 2520, MoodLeast = 1260;

    /// <summary>Drei Jahre Rückblick, wie beim COT Index üblich.</summary>
    private const int PositionDays = 3 * 365;

    private const int Daily = 14, Weekly = 28, Monthly = 100, HalfYear = 182;

    /// <summary>Monatswerte werden erst Wochen später veröffentlicht, Bilanzen und Wirtschaftsleistung erst nach Monaten.</summary>
    private const int PriceLag = 1, OutputLag = 4, BalanceLag = 5, QuarterKeep = 6;

    /// <summary>Indikatoren, die für alle Aktienmärkte gelten: Die USA geben den Takt vor.</summary>
    /// <param name="shares">Tagesreihe des US-Markts für den Abstand zum 200-Day MA.</param>
    public static IReadOnlyList<Factor> OfStocks(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, TrendLines? shares, DateOnly today)
    {
        var m = new MonthGrid(series, MonthGrid.Index(today));
        var (cpi, yield10, bill) = (m.Of(Risk.RiskIds.Prices, PriceLag), m.Of(Risk.RiskIds.Yield10), m.Of(Risk.RiskIds.Bill));
        var price = m.Fill(MonthGrid.UsShares(series));
        var value = MarketValue(m, price);
        var buffett = Zip(value, m.Of(Risk.RiskIds.Output, OutputLag, QuarterKeep), (v, o) => v / o * 100);
        var (cape, premium) = Earnings(m, value, cpi, yield10);
        var spread = m.Minus(m.Of(Risk.RiskIds.Corporate), yield10);
        var inflation = Percent(m.Change(cpi, 12));
        return
        [
            Of(Factor.Buffett, buffett), Of(Factor.BuffettRank, Percent(m.Rank(buffett)), true),
            Of(Factor.Cape, cape), Of(Factor.CapeRank, Percent(m.Rank(cape)), true),
            Of(Factor.Premium, premium), Of(Factor.PremiumRank, Percent(m.Rank(premium)), true),
            new(Factor.Vix, Points(series, MarketIds.Vix), Daily),
            Of(Factor.Spread, spread), Of(Factor.SpreadJump, m.Difference(spread, 6), true),
            new(Factor.Mood, Mood(Points(series, MarketIds.Vix), spread, shares), Daily),
            Of(Factor.Curve, m.Minus(yield10, bill)),
            Of(Factor.Yield, yield10), Of(Factor.YieldChange, m.Difference(yield10, 6), true),
            Of(Factor.ShortRate, bill), Of(Factor.ShortRateChange, m.Difference(bill, 12), true),
            Of(Factor.Inflation, inflation), Of(Factor.Sahm, m.Of(Risk.RiskIds.Sahm, PriceLag)),
        ];

        Factor Of(string id, double?[] values, bool hidden = false) => new(id, Known(values, today), Monthly, hidden);
    }

    /// <summary>CAPE und Equity Risk Premium für das Risiko-Barometer.</summary>
    internal static (double?[] Cape, double?[] Premium) Earnings(MonthGrid m, double?[] price) => Earnings(m, MarketValue(m, price), m.Of(Risk.RiskIds.Prices, PriceLag), m.Of(Risk.RiskIds.Yield10));

    private static (double?[] Cape, double?[] Premium) Earnings(MonthGrid m, double?[] value, double?[] cpi, double?[] yield10)
    {
        var profits = m.Rolling(Zip(m.Of(FactorIds.Profits, BalanceLag, QuarterKeep), m.Of(Risk.RiskIds.Prices, BalanceLag, QuarterKeep), (p, c) => p / c), Decade, w => w.Average());
        var cape = m.Each(t => value[t] / (profits[t] * cpi[t]));
        var longInflation = m.Each(t => t < Decade ? null : cpi[t] / cpi[t - Decade] is { } c ? (Math.Pow(c, 0.1) - 1) * 100 : null);
        return (cape, m.Each(t => 100 / cape[t] - (yield10[t] - longInflation[t])));
    }

    /// <summary>Indikatoren, die für alle Rohstoffe gelten.</summary>
    public static IReadOnlyList<Factor> OfGoods(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today)
    {
        var m = new MonthGrid(series, MonthGrid.Index(today));
        var inflation = Percent(m.Change(m.Of(Risk.RiskIds.Prices, PriceLag), 12));
        var real = m.Minus(m.Of(Risk.RiskIds.Yield10), inflation);
        var dollar = Points(series, MarketIds.Dollar);
        return
        [
            Of(Factor.RealYield, real), Of(Factor.RealYieldChange, m.Difference(real, 6), true),
            new(Factor.Dollar, dollar, Daily), new(Factor.DollarChange, ChangeSince(dollar, HalfYear), Daily, true),
            Of(Factor.Inflation, inflation), Of(Factor.InflationChange, m.Difference(inflation, 12), true),
        ];

        Factor Of(string id, double?[] values, bool hidden = false) => new(id, Known(values, today), Monthly, hidden);
    }

    /// <summary>Indikatoren eines einzelnen Rohstoffs.</summary>
    public static IReadOnlyList<Factor> OfGood(string asset, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today)
    {
        var m = new MonthGrid(series, MonthGrid.Index(today));
        var result = new List<Factor>();
        var price = m.Mean(FactorIds.WorldBank(asset));
        var real = Zip(price, m.Of(Risk.RiskIds.Prices, PriceLag), (p, c) => p / c);
        Add(Factor.RealPrice, Percent(m.Ratio(real, m.Rolling(real, Decade, w => w.Average()))));
        if (asset is "gold" or "silver") Add(Factor.GoldSilver, Zip(m.Mean(FactorIds.WorldBank("gold")), m.Mean(FactorIds.WorldBank("silver")), (g, s) => g / s));
        // Kupfer steht je Tonne, Gold je Unze: üblich ist Unzen Gold je Tonne.
        if (asset == "copper") Add(Factor.CopperGold, Zip(price, m.Mean(FactorIds.WorldBank("gold")), (c, g) => c / g));
        // Stichtag ist der Dienstag, veröffentlicht wird am Freitagabend.
        var positions = Points(series, FactorIds.Positions(asset)).Select(p => p with { Day = p.Day.AddDays(4) }).ToArray();
        if (positions.Length > 0) result.AddRange([new(Factor.Positions, positions, Weekly), new(Factor.PositionIndex, PositionIndex(positions), Weekly, true)]);
        if (asset switch { "gold" => FactorIds.GoldVolatility, "oil" => FactorIds.OilVolatility, _ => null } is { } options && Points(series, options) is { Length: > 0 } swings) result.Add(new(Factor.OptionVolatility, swings, Daily));
        return result;

        void Add(string id, double?[] values)
        {
            if (values.Any(v => v is not null)) result.Add(new(id, Known(values, today), Monthly));
        }
    }

    /// <summary>Ausschüttungen eines Fonds in den letzten zwölf Monaten in Prozent seines Werts.</summary>
    /// <param name="total">Wert samt wieder angelegter Ausschüttungen.</param>
    /// <param name="value">Wert ohne sie.</param>
    public static IReadOnlyList<Factor> OfFund(IReadOnlyList<SeriesPoint> total, IReadOnlyList<SeriesPoint> value)
    {
        var values = value.Where(p => p.Value > 0).ToDictionary(p => p.Day, p => (double)p.Value);
        // Das Verhältnis beider Reihen steigt genau um das, was ausgeschüttet wurde.
        FactorPoint[] paid = [.. total.Where(p => values.ContainsKey(p.Day)).Select(p => new FactorPoint(p.Day, (double)p.Value / values[p.Day]))];
        // Rutscht ein Termin um ein paar Tage, fehlt eine Ausschüttung kurz oder zählt doppelt. Der mittlere Wert der letzten Wochen gleicht das aus.
        var yields = Steady(ChangeSince(paid, 365), 31);
        return yields.Length == 0 ? [] : [new(Factor.Dividend, yields, Daily), new(Factor.DividendRank, Rank(yields, int.MaxValue, 5 * 250), Daily, true)];
    }

    /// <summary>Schreibt Werte als neue Spalten neben die Kurse eines Markts; an jedem Tag gilt der letzte damals bekannte.</summary>
    public static TrendLines Beside(TrendLines lines, IEnumerable<Factor> factors) => lines with { Values = factors.ToDictionary(f => f.Id, f => Beside(lines, f)) };

    private static double?[] Beside(TrendLines lines, Factor factor)
    {
        var result = new double?[lines.Days.Count];
        var next = 0;
        for (var i = 0; i < result.Length; i++)
        {
            // Ein Monatsmittel steht unter dem Monatsersten, bekannt ist es am Monatsende.
            var day = lines.Monthly ? EndOf(lines.Days[i]) : lines.Days[i];
            while (next < factor.Points.Count && factor.Points[next].Day <= day) next++;
            if (next > 0 && factor.Points[next - 1] is var p && day.DayNumber - p.Day.DayNumber <= factor.Keep) result[i] = p.Value;
        }

        return result;
    }

    /// <summary>
    /// Marktwert aller US-Aktien in Milliarden US-Dollar. Die Bilanz des Quartals erscheint erst Monate später; bis dahin schreibt der Kursindex sie fort.
    /// </summary>
    private static double?[] MarketValue(MonthGrid m, double?[] price)
    {
        // Der Wert gilt zum Ende des Quartals, geführt wird er unter dessen erstem Monat.
        var end = m.Of(Risk.RiskIds.Equities, 2, 0);
        return m.Each(t => Enumerable.Range(0, QuarterKeep + 1).Select(back => t - BalanceLag + 2 - back).Where(q => q >= 0 && end[q] is not null).Select(q => end[q] / 1000 * price[t] / price[q]).FirstOrDefault());
    }

    /// <summary>
    /// Stimmung von 0 (Angst) bis 100 (Gier): Mittel aus drei Rängen in den letzten zehn Jahren, nämlich erwartete Schwankung und Kreditaufschlag (beide umgekehrt) sowie Abstand der US-Aktien zum 200-Day MA.
    /// </summary>
    private static List<FactorPoint> Mood(IReadOnlyList<FactorPoint> vix, double?[] spread, TrendLines? shares)
    {
        if (shares is null || vix.Count == 0) return [];
        var calm = Rank(vix, MoodWindow, MoodLeast).ToDictionary(p => p.Day, p => 100 - p.Value);
        FactorPoint[] distance = [.. shares.Days.Select((d, i) => (d, v: shares.At(TrendIndicators.Mayer, i))).Where(x => x.v is not null).Select(x => new FactorPoint(x.d, x.v!.Value))];
        var credit = Rank(Known(spread, shares.Days[^1]), Decade, Decade / 2);
        var result = new List<FactorPoint>();
        var next = 0;
        foreach (var p in Rank(distance, MoodWindow, MoodLeast))
        {
            while (next < credit.Count && credit[next].Day <= p.Day) next++;
            if (next > 0 && p.Day.DayNumber - credit[next - 1].Day.DayNumber <= Monthly && calm.TryGetValue(p.Day, out var quiet)) result.Add(new(p.Day, (quiet + p.Value + 100 - credit[next - 1].Value) / 3));
        }

        return result;
    }

    /// <summary>Mittlerer (nicht durchschnittlicher) Wert der letzten <paramref name="count"/> Werte.</summary>
    private static FactorPoint[] Steady(IReadOnlyList<FactorPoint> points, int count) =>
        [.. points.Select((p, i) => p with { Value = Math.Round(points.Skip(Math.Max(0, i + 1 - count)).Take(Math.Min(i + 1, count)).Select(x => x.Value).Order().ElementAt(Math.Min(i + 1, count) / 2), 4) })];

    /// <summary>COT Index: Lage zwischen dem tiefsten (0) und höchsten Stand (100) der letzten drei Jahre.</summary>
    internal static List<FactorPoint> PositionIndex(FactorPoint[] positions)
    {
        var result = new List<FactorPoint>();
        var from = 0;
        for (var i = 0; i < positions.Length; i++)
        {
            while (positions[i].Day.DayNumber - positions[from].Day.DayNumber > PositionDays) from++;
            if (positions[i].Day.DayNumber - positions[0].Day.DayNumber < PositionDays - 31) continue;
            var window = positions[from..(i + 1)];
            var (low, high) = (window.Min(p => p.Value), window.Max(p => p.Value));
            if (high > low) result.Add(new(positions[i].Day, (positions[i].Value - low) / (high - low) * 100));
        }

        return result;
    }

    /// <summary>Anteil der Werte im Fenster, die kleiner sind, 0 bis 100.</summary>
    private static List<FactorPoint> Rank(IReadOnlyList<FactorPoint> points, int window, int least)
    {
        var result = new List<FactorPoint>();
        var sorted = new List<double>();
        for (var i = 0; i < points.Count; i++)
        {
            var at = sorted.BinarySearch(points[i].Value);
            sorted.Insert(at < 0 ? ~at : at, points[i].Value);
            if (sorted.Count > window) sorted.RemoveAt(sorted.BinarySearch(points[i - window].Value));
            if (sorted.Count < Math.Max(least, 2)) continue;
            var lower = sorted.BinarySearch(points[i].Value);
            while (lower > 0 && sorted[lower - 1] == points[i].Value) lower--;
            result.Add(new(points[i].Day, lower * 100d / (sorted.Count - 1)));
        }

        return result;
    }

    private static List<FactorPoint> ChangeSince(IReadOnlyList<FactorPoint> points, int days)
    {
        var result = new List<FactorPoint>();
        var before = 0;
        foreach (var p in points)
        {
            while (before + 1 < points.Count && points[before + 1].Day.DayNumber <= p.Day.DayNumber - days) before++;
            if (points[before].Day.DayNumber <= p.Day.DayNumber - days) result.Add(new(p.Day, (p.Value / points[before].Value - 1) * 100));
        }

        return result;
    }

    /// <summary>Ein Monatswert ist am Monatsende bekannt, der des laufenden Monats heute.</summary>
    private static FactorPoint[] Known(double?[] values, DateOnly today) =>
        [.. values.Select((v, t) => (v, t)).Where(x => x.v is not null).Select(x => new FactorPoint(EndOf(MonthGrid.First.AddMonths(x.t)) is var end && end > today ? today : end, x.v!.Value))];

    internal static DateOnly EndOf(DateOnly day) => new DateOnly(day.Year, day.Month, 1).AddMonths(1).AddDays(-1);

    private static FactorPoint[] Points(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, string id) => [.. series.GetValueOrDefault(id, []).Select(p => new FactorPoint(p.Day, (double)p.Value))];
    private static double?[] Percent(double?[] values) => [.. values.Select(v => v * 100)];
    private static double?[] Zip(double?[] a, double?[] b, Func<double, double, double> of) => [.. a.Zip(b, (x, y) => x is { } v && y is { } w ? of(v, w) : (double?)null)];
}
