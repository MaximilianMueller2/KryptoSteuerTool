using System.Collections.Concurrent;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Assets;

/// <param name="Extra">Bekommt eine Prognose und ein eigenes Zeugnis, prägt aber weder Verteilung noch Anstieg der Gruppe.</param>
/// <param name="Stocks">Wirkung der Lager auf diesen Wert; <c>null</c>, wo sie die Prognose nicht belegt besser macht.</param>
public sealed record OutlookMarket(string Id, IReadOnlyList<SeriesPoint> Points, bool Extra = false, StockEffects? Stocks = null);

/// <param name="Trend">Die Mitte steigt so, wie alle Märkte zusammen bisher stiegen; sonst bleibt sie beim heutigen Kurs.</param>
/// <param name="Pull">Weit über oder unter dem Schnitt von 200 Wochen zieht es den Kurs zurück, so stark wie bisher gemessen.</param>
/// <param name="Monthly">Die Quelle nennt nur Monatsdurchschnitte.</param>
public sealed record OutlookRules(bool Trend, bool Pull, bool Monthly = false)
{
    /// <summary>Bei Aktien half der Abstand zum Schnitt nur ab 2014, davor verschlechterte er die Prognose; deshalb zählt er nicht.</summary>
    public static readonly OutlookRules Stocks = new(true, false);
    /// <summary>Gold, Silber, Öl und Gas: Ein gemeinsamer Anstieg über Jahre ist nicht belegt, und der Abstand zum Schnitt half nicht.</summary>
    public static readonly OutlookRules Commodities = new(false, false);
    /// <summary>Metalle und Ernten, von denen es nur Monatsdurchschnitte gibt: Hier half der Abstand zum Schnitt in beiden Zeiträumen.</summary>
    public static readonly OutlookRules MonthlyCommodities = new(false, true, true);
}

public enum HorizonState
{
    /// <summary>Traf früher verlässlich und wird gezeigt.</summary>
    Shown,
    /// <summary>Genug Fälle, aber die Spanne traf zu selten oder war zu weit.</summary>
    Unsure,
    /// <summary>Zu wenig Geschichte.</summary>
    Thin,
}

/// <summary>Veränderung gegenüber heute, 0,1 = 10 % höher.</summary>
/// <param name="Up">Chance, dass der Kurs dann höher steht als heute.</param>
/// <param name="Rise">Chance auf mindestens 10 % mehr.</param>
/// <param name="Fall">Chance auf mindestens 10 % weniger.</param>
public sealed record OutlookRange(double Low, double LowMid, double Mid, double HighMid, double High, double Up, double Rise, double Fall);

/// <summary>Was dieselbe Rechnung früher geliefert hätte, jeweils nur mit den damals bekannten Kursen.</summary>
/// <param name="Inside">Anteil, bei dem der Kurs im weiten Bereich lag (80 % sind richtig).</param>
/// <param name="InsideAll">Dasselbe über alle Werte der Gruppe.</param>
/// <param name="Periods">Zeiträume, die sich nicht überschneiden; nur sie sind unabhängige Fälle.</param>
/// <param name="From">Jahr der ersten geprüften Prognose.</param>
/// <param name="Miss">So weit lag der Kurs in der Hälfte der Fälle höchstens neben der Mitte.</param>
/// <param name="PlainMiss">Dasselbe für die einfache Annahme „weiter wie im bisherigen Schnitt dieses Werts“.</param>
/// <param name="Width">Mittlere Breite: oberes Ende geteilt durch unteres, minus 1.</param>
public sealed record HorizonRecord(double Inside, double InsideAll, int Periods, int From, double Miss, double PlainMiss, double Width);

/// <param name="Range"><c>null</c>, solange der Zeitraum nicht verlässlich ist.</param>
public sealed record OutlookHorizon(int Months, HorizonState State, OutlookRange? Range, HorizonRecord? Record);

/// <summary>Tiefster Kurs bis dahin: So weit fällt er mit 50, 25 und 10 % Chance mindestens einmal; dahinter, wie oft das früher wirklich eintrat.</summary>
public sealed record AssetDip(int Months, double Half, double Quarter, double Tenth, double HitHalf, double HitQuarter, double HitTenth);

/// <param name="Distance">Abstand zum Schnitt von 200 Wochen, 0,2 = 20 % darüber.</param>
/// <param name="Shift">So viel verschiebt das die Mitte in einem Jahr.</param>
public sealed record OutlookPull(double Distance, double Shift);

/// <param name="Known">Seit diesem Tag ist der Stand bekannt.</param>
/// <param name="Percent">Abstand der Lager zum Üblichen der Jahreszeit.</param>
/// <param name="Shift">So viel verschiebt das die Mitte in sechs Monaten.</param>
public sealed record OutlookStocks(DateOnly Known, double Percent, double Shift);

/// <param name="Day">Tag des Kurses, von dem aus gerechnet wird.</param>
/// <param name="Growth">Angenommener Anstieg je Jahr, vor allen Einflüssen.</param>
/// <param name="Swing">Schwankung der letzten 60 Handelstage (bei Monatswerten zwölf Monate), aufs Jahr gerechnet.</param>
/// <param name="UsualSwing">Übliche Schwankung.</param>
public sealed record AssetForecast(DateOnly Day, double Growth, double? Swing, double? UsualSwing, OutlookPull? Pull, IReadOnlyList<OutlookHorizon> Horizons, IReadOnlyList<AssetDip> Dips)
{
    /// <summary>Stand der Lager und seine Wirkung; <c>null</c>, wenn er nicht zählt.</summary>
    public OutlookStocks? Stocks { get; init; }

    /// <summary>Chance, dass der Kurs bis dahin mindestens einmal so weit fällt; <c>null</c> ohne genug Geschichte.</summary>
    /// <param name="change">Veränderung gegenüber heute, −0,1 = 10 % tiefer.</param>
    public delegate double? Reached(double change, int months);

    [System.Text.Json.Serialization.JsonIgnore]
    public Reached Reach { get; init; } = (_, _) => null;

    /// <summary>Spanne eines Zeitraums mit verschobener Mitte (logarithmisch) und veränderter Breite, aus derselben Verteilung; <c>null</c> ohne Rechnung.</summary>
    public delegate OutlookRange? Correction(int months, double shift, double scale);

    [System.Text.Json.Serialization.JsonIgnore]
    public Correction Corrected { get; init; } = (_, _, _) => null;
}

/// <summary>Eine zurückgerechnete Prognose. Werte sind Logarithmen.</summary>
/// <param name="Month">Monat, in dem sie entstanden wäre (Jahr × 12 + Monat − 1).</param>
public sealed record OutlookCase(int Market, int Month, double Actual, double Low, double Mid, double High, double Plain);

/// <summary>
/// Kursspannen für Aktienmärkte und Rohstoffe. Kern: Um wie viele ihrer üblichen Schwankungen bewegten sich alle Werte der Gruppe früher in so langer Zeit? Diese Verteilung, mit der heutigen Schwankung des Werts
/// malgenommen, ergibt seine Spanne. Gerechnet wird von Monat zu Monat. Reine Funktion, nur Anzeige, keine Empfehlung.
/// </summary>
public static class AssetOutlook
{
    public static readonly IReadOnlyList<int> Horizons = [1, 3, 6, 12, 24, 36, 60];
    public static readonly IReadOnlyList<int> DipMonths = [3, 12];

    /// <summary>So viele getrennte Zeiträume braucht das Zeugnis; mit weniger wäre ein guter Wert Zufall.</summary>
    public const int MinPeriods = 4;
    private const double LeastInside = 0.72, MostInside = 0.88;

    private const int FastDays = 60, SlowDays = 2520, MinDays = 500, DaysPerYear = 252, FastMonths = 12, MinMonths = 24;

    /// <summary>So viele Monate braucht ein Wert, bevor sein Anstieg in den gemeinsamen zählt.</summary>
    private const int GrowthMonths = 36;
    private const int MarkMonths = 46, MinMarkMonths = 36;

    /// <summary>So viele frühere Ausgänge braucht eine Verteilung, und so viele den Zug zum Schnitt.</summary>
    private const int MinOutcomes = 60, MinPullOutcomes = 100;

    /// <summary>Der gemessene Zug zählt nur zur Hälfte: Wenige unabhängige Fälle lassen ihn stärker aussehen, als er ist.</summary>
    private const double PullShare = 0.5;
    private const double PullCap = 3;

    /// <returns>Je Wert mit Kursen eine Prognose; ein Zeitraum ohne genug Geschichte ist als solcher gekennzeichnet.</returns>
    public static IReadOnlyDictionary<string, AssetForecast> Calculate(IReadOnlyList<OutlookMarket> markets, OutlookRules rules)
    {
        if (Grid.Of(markets, rules) is not { } grid) return new Dictionary<string, AssetForecast>();
        var results = new ConcurrentDictionary<int, (Model? Now, ILookup<int, OutlookCase> Cases, double InsideAll)>();
        Parallel.ForEach(Horizons, Cores.Options, months =>
        {
            var cases = Cases(grid, months);
            results[months] = (grid.ModelAt(grid.Last, months), cases.ToLookup(c => c.Market), Math.Round(Inside([.. cases.Where(c => !grid.Markets[c.Market].Extra)]), 3));
        });
        var dips = DipMonths.Spread().Select(months => (Months: months, Lows: grid.LowsAt(grid.Last, months), Cases: DipCases(grid, months))).ToArray();
        var lows = DipMonths.ToDictionary(months => months, months => grid.Lows(grid.Last, months));
        var growth = grid.GrowthAt(grid.Last);

        var found = new Dictionary<string, AssetForecast>();
        for (var i = 0; i < grid.Markets.Count; i++)
        {
            var k = i;
            var market = grid.Markets[k];
            var horizons = new List<OutlookHorizon>();
            foreach (var months in Horizons)
            {
                var (now, cases, insideAll) = results[months];
                var record = RecordOf(months, [.. cases[k]], insideAll);
                var state = record is not { Periods: >= MinPeriods } ? HorizonState.Thin : record.Inside is >= LeastInside and <= MostInside && record.InsideAll is >= LeastInside and <= MostInside ? HorizonState.Shown : HorizonState.Unsure;
                var range = state == HorizonState.Shown ? now?.RangeOf(k) : null;
                horizons.Add(new(months, range is null && state == HorizonState.Shown ? HorizonState.Thin : state, range, record));
            }

            var year = results[12].Now;
            var pull = rules.Pull && market.Mark(grid.Last) is { } distance && year?.ShiftOf(k) is { } shift ? new OutlookPull(Change(distance), Change(shift)) : null;
            found[market.Id] = new(market.Day, Change(growth), market.FastAt(grid.Last), market.SlowAt(grid.Last), pull, horizons, [.. dips.Select(d => DipOf(grid, k, d.Months, d.Lows, d.Cases)).OfType<AssetDip>()])
            {
                Stocks = market.Stocks?.Latest(market.Day) is { } stock && market.Stocks.ShiftAt(market.Day, StockEffects.FromMonths) is { } moved ? new(stock.Known, Math.Round(stock.Percent, 1), Change(moved)) : null,
                Reach = (change, months) => change >= 0 ? 1 : lows.TryGetValue(months, out var past) && past.Length >= MinOutcomes && market.Spread(grid.Last, months) is { } spread
                    ? Math.Round(past.Count(l => l * spread <= Math.Log(1 + change)) / (double)past.Length, 3) : null,
                Corrected = (months, shift, scale) => results.TryGetValue(months, out var r) ? r.Now?.RangeOf(k, shift, scale) : null,
            };
        }

        return found;
    }

    /// <summary>Alle früheren Prognosen über diesen Zeitraum, jede nur aus damals bekannten Kursen.</summary>
    public static IReadOnlyList<OutlookCase> Backtest(IReadOnlyList<OutlookMarket> markets, OutlookRules rules, int months) => Grid.Of(markets, rules) is { } grid ? Cases(grid, months) : [];

    private static OutlookCase[] Cases(Grid grid, int months)
    {
        var found = new List<OutlookCase>();
        // Ein Feld für alle Monate: Jede Rechnung überschreibt die vorige.
        var scores = new double[grid.PastOf(months).Count];
        for (var t = 0; t + months <= grid.Complete; t++)
        {
            if (grid.ModelAt(t, months, scores) is not { } model) continue;
            for (var k = 0; k < grid.Markets.Count; k++)
                if (grid.Markets[k].Outcome(t, months) is { } actual && model.BandOf(k) is { } b)
                    found.Add(new(k, grid.First + t, actual, b.Low, b.Mid, b.High, grid.Markets[k].GrowthAt(t) * months / 12));
        }

        return [.. found];
    }

    private static double Inside(OutlookCase[] cases) => cases.Count(c => c.Actual >= c.Low && c.Actual <= c.High) / (double)cases.Length;

    private static HorizonRecord? RecordOf(int months, OutlookCase[] own, double insideAll)
    {
        if (own.Length == 0) return null;
        double Middle(Func<OutlookCase, double> value) => Math.Round(Quantile([.. own.Select(value).Order()], 0.5), 4);
        return new(
            Math.Round(Inside(own), 3), insideAll, (own[^1].Month - own[0].Month) / months + 1, own[0].Month / 12,
            Middle(c => Math.Abs(Math.Exp(c.Actual - c.Mid) - 1)), Middle(c => Math.Abs(Math.Exp(c.Actual - c.Plain) - 1)), Middle(c => Math.Exp(c.High - c.Low) - 1));
    }

    private readonly record struct DipCase(int Market, bool Half, bool Quarter, bool Tenth);

    private static DipCase[] DipCases(Grid grid, int months)
    {
        var found = new List<DipCase>();
        var buffer = new double[grid.PastOf(months).Count];
        for (var t = 0; t + months <= grid.Complete; t++)
        {
            if (grid.LowsAt(t, months, buffer) is not { } lows) continue;
            for (var k = 0; k < grid.Markets.Count; k++)
                if (grid.Markets[k].Lowest(t, months) is { } low && grid.Markets[k].Spread(t, months) is { } spread)
                    found.Add(new(k, low <= lows.Half * spread, low <= lows.Quarter * spread, low <= lows.Tenth * spread));
        }

        return [.. found];
    }

    /// <summary>Trefferquote über alle Werte der Gruppe: Einzeln sind es zu wenige getrennte Fälle.</summary>
    private static AssetDip? DipOf(Grid grid, int market, int months, (double Half, double Quarter, double Tenth)? past, DipCase[] cases)
    {
        if (cases.Length == 0 || !cases.Any(c => c.Market == market) || past is not { } lows || grid.Markets[market].Spread(grid.Last, months) is not { } spread) return null;
        DipCase[] counted = [.. cases.Where(c => !grid.Markets[c.Market].Extra)];
        double Share(Func<DipCase, bool> hit) => Math.Round(counted.Count(hit) / (double)counted.Length, 3);
        return new(months, Change(lows.Half * spread), Change(lows.Quarter * spread), Change(lows.Tenth * spread), Share(c => c.Half), Share(c => c.Quarter), Share(c => c.Tenth));
    }

    private static double Change(double log) => Math.Round(Math.Exp(log) - 1, 4);

    private static double Quantile(ReadOnlySpan<double> sorted, double q)
    {
        var at = (sorted.Length - 1) * q;
        var low = (int)at;
        return low + 1 < sorted.Length ? sorted[low] + (at - low) * (sorted[low + 1] - sorted[low]) : sorted[low];
    }

    /// <summary>Ordnet nur so weit, dass <see cref="Quantile"/> für diese Anteile stimmt.</summary>
    /// <param name="quantiles">Aufsteigend.</param>
    private static void Arrange(Span<double> values, params ReadOnlySpan<double> quantiles)
    {
        Span<int> ranks = stackalloc int[quantiles.Length * 2];
        for (var i = 0; i < quantiles.Length; i++)
        {
            ranks[2 * i] = (int)((values.Length - 1) * quantiles[i]);
            ranks[2 * i + 1] = Math.Min(ranks[2 * i] + 1, values.Length - 1);
        }

        Ranks.Place(values, ranks);
    }

    /// <summary>Verteilung und Mitte an einem Monat für alle Werte.</summary>
    /// <param name="Scores">Nur für die Anteile 10, 25, 50, 75 und 90 % geordnet.</param>
    private sealed record Model(Grid Grid, int Month, int Months, double Growth, ArraySegment<double> Scores, double Slope, double SlopeAt)
    {
        private double Shift(int k) => Grid.Markets[k].Stretch(Month) is { } x ? Slope * (x - SlopeAt) : 0;

        public double? ShiftOf(int k) => Grid.Markets[k].Spread(Month, Months) is { } s ? Shift(k) * s : null;

        public (double Low, double Mid, double High)? BandOf(int k)
        {
            if (Grid.Markets[k].Spread(Month, Months) is not { } spread) return null;
            var stocks = Grid.Markets[k].StockShift(Month, Months);
            double At(double q) => Growth * Months / 12 + (Quantile(Scores, q) + Shift(k)) * spread + stocks;
            return (At(0.1), At(0.5), At(0.9));
        }

        /// <param name="move">Verschiebt die Mitte, logarithmisch.</param>
        /// <param name="scale">Streckt oder staucht die Verteilung um ihre Mitte.</param>
        public OutlookRange? RangeOf(int k, double move = 0, double scale = 1)
        {
            if (Grid.Markets[k].Spread(Month, Months) is not { } spread) return null;
            var stocks = Grid.Markets[k].StockShift(Month, Months);
            double Plain(double score) => Growth * Months / 12 + (score + Shift(k)) * spread + stocks;
            var middle = Plain(Quantile(Scores, 0.5));
            double Log(double score) => scale == 1 ? Plain(score) + move : middle + move + (Plain(score) - middle) * scale;
            double Share(Func<double, bool> hit) => Math.Round(Scores.Count(s => hit(Log(s))) / (double)Scores.Count, 3);
            double At(double q) => Change(Log(Quantile(Scores, q)));
            return new(At(0.1), At(0.25), At(0.5), At(0.75), At(0.9), Share(l => l > 0), Share(l => l >= Math.Log(1.1)), Share(l => l <= Math.Log(0.9)));
        }
    }

    /// <summary>Alle Werte auf gemeinsamen Monaten; <see cref="Last"/> ist der laufende, <see cref="Complete"/> der letzte abgeschlossene.</summary>
    private sealed record Grid(IReadOnlyList<Row> Markets, int First, int Last, int Complete, OutlookRules Rules)
    {
        public static Grid? Of(IReadOnlyList<OutlookMarket> markets, OutlookRules rules)
        {
            OutlookMarket[] known = [.. markets.Where(m => m.Points.Any(p => p.Value > 0))];
            if (known.Length == 0) return null;
            var (first, day) = (known.Min(m => Month(m.Points[0].Day)), known.Max(m => m.Points[^1].Day));
            var last = Month(day) - first;
            return new([.. known.Select(m => new Row(m, first, last, rules.Monthly))], first, last, rules.Monthly || day.AddDays(3).Month != day.Month ? last : last - 1, rules);
        }

        public static int Month(DateOnly day) => day.Year * 12 + day.Month - 1;

        public double GrowthAt(int t)
        {
            if (!Rules.Trend) return 0;
            double[] known = [.. Markets.Where(m => !m.Extra && m.MonthsAt(t) >= GrowthMonths).Select(m => m.GrowthAt(t))];
            return known.Length == 0 ? 0 : known.Average();
        }

        private readonly ConcurrentDictionary<int, Past> _past = new();
        public Past PastOf(int months) => _past.GetOrAdd(months, m => new(this, m));

        /// <summary>Nur Ausgänge, die bis zu diesem Monat bekannt waren.</summary>
        /// <param name="buffer">Platz für die Verteilung; ohne ihn bekommt sie ein eigenes Feld.</param>
        public Model? ModelAt(int t, int months, double[]? buffer = null)
        {
            var until = Math.Min(t, Complete) - months;
            if (until < MinMonths) return null;
            var growth = GrowthAt(t);
            var past = PastOf(months);
            var scores = buffer ?? new double[past.Count];
            Span<double> stretches = Rules.Pull ? new double[past.Count] : [];
            var (count, usual) = (0, growth * months / 12);
            foreach (var (from, to) in past.Markets)
                for (var i = from; i < to && past.Month[i] <= until; i++)
                {
                    if (Rules.Pull) stretches[count] = past.Stretch[i];
                    scores[count++] = (past.Outcome[i] - usual) / past.Spread[i];
                }

            if (count < MinOutcomes) return null;
            var known = new ArraySegment<double>(scores, 0, count);
            var (slope, at) = Rules.Pull ? Slope(known, stretches[..count]) : (0, 0);
            if (slope != 0)
                for (var i = 0; i < count; i++)
                    if (!double.IsNaN(stretches[i])) scores[i] -= slope * (stretches[i] - at);
            Arrange(known, 0.1, 0.25, 0.5, 0.75, 0.9);
            return new(this, t, months, growth, known, slope, at);
        }

        /// <param name="stretches"><c>NaN</c>, wo der Abstand zum Schnitt noch nicht bekannt war.</param>
        private static (double Slope, double At) Slope(ReadOnlySpan<double> scores, ReadOnlySpan<double> stretches)
        {
            var (count, x, y) = (0, 0.0, 0.0);
            for (var i = 0; i < scores.Length; i++)
                if (!double.IsNaN(stretches[i])) (count, x, y) = (count + 1, x + stretches[i], y + scores[i]);
            if (count < MinPullOutcomes) return (0, 0);
            (x, y) = (x / count, y / count);
            var (spread, both) = (0.0, 0.0);
            for (var i = 0; i < scores.Length; i++)
                if (!double.IsNaN(stretches[i])) (spread, both) = (spread + (stretches[i] - x) * (stretches[i] - x), both + (stretches[i] - x) * (scores[i] - y));
            return spread <= 0 ? (0, x) : (Math.Min(0, both / spread * PullShare), x);
        }

        public (double Half, double Quarter, double Tenth)? LowsAt(int t, int months, double[]? buffer = null)
        {
            var lows = LowsUntil(t, months, buffer ?? new double[PastOf(months).Count]);
            if (lows.Length < MinOutcomes) return null;
            Arrange(lows, 0.1, 0.25, 0.5);
            return (Quantile(lows, 0.5), Quantile(lows, 0.25), Quantile(lows, 0.1));
        }

        /// <summary>Tiefste Kurse nach allen bis dahin bekannten Monaten, in erwarteten Schwankungen, ungeordnet.</summary>
        public double[] Lows(int t, int months) => LowsUntil(t, months, new double[PastOf(months).Count]).ToArray();

        private Span<double> LowsUntil(int t, int months, double[] buffer)
        {
            var until = Math.Min(t, Complete) - months;
            if (until < MinMonths) return [];
            var (past, count) = (PastOf(months), 0);
            foreach (var (from, to) in past.Markets)
                for (var i = from; i < to && past.Month[i] <= until; i++) buffer[count++] = past.Low[i];
            return buffer.AsSpan(0, count);
        }
    }

    /// <summary>
    /// Alle bekannten Ausgänge über einen Zeitraum, Wert für Wert und darin nach Monaten, ohne die Werte außer der Reihe. Jede Rückrechnung geht sie hunderte Male durch; nebeneinander im Speicher kostet das
    /// einen Bruchteil.
    /// </summary>
    private sealed class Past
    {
        public Past(Grid grid, int months)
        {
            var (at, outcomes, spreads, stretches, lows, markets) = (new List<int>(), new List<double>(), new List<double>(), new List<double>(), new List<double>(), new List<(int, int)>());
            foreach (var m in grid.Markets.Where(m => !m.Extra))
            {
                var from = at.Count;
                for (var o = 0; o <= grid.Complete - months; o++)
                    if (m.Outcome(o, months) is { } y && m.Spread(o, months) is { } spread && m.Lowest(o, months) is { } low)
                    {
                        at.Add(o);
                        outcomes.Add(y);
                        spreads.Add(spread);
                        stretches.Add(m.Stretch(o) ?? double.NaN);
                        lows.Add(low / spread);
                    }

                markets.Add((from, at.Count));
            }

            (Month, Outcome, Spread, Stretch, Low, Markets) = ([.. at], [.. outcomes], [.. spreads], [.. stretches], [.. lows], [.. markets]);
        }

        public int Count => Month.Length;
        public int[] Month { get; }
        public double[] Outcome { get; }
        public double[] Spread { get; }

        /// <summary>Abstand zum Schnitt; <c>NaN</c>, solange er nicht bekannt war.</summary>
        public double[] Stretch { get; }

        /// <summary>Tiefster Kurs in erwarteten Schwankungen.</summary>
        public double[] Low { get; }

        /// <summary>Je Wert sein Abschnitt in den Feldern.</summary>
        public (int From, int To)[] Markets { get; }
    }

    /// <summary>Ein Wert je Monat: letzter Kurs, tiefster Kurs und Schwankung bis dahin.</summary>
    private sealed class Row
    {
        private readonly double?[] _close, _low, _fast, _slow, _mark;
        private readonly int _first, _start;
        private readonly ConcurrentDictionary<int, (double?[] Lowest, double?[] Spread)> _spans = new();

        public Row(OutlookMarket market, int first, int last, bool monthly)
        {
            SeriesPoint[] points = [.. market.Points.Where(p => p.Value > 0)];
            double[] logs = [.. points.Select(p => Math.Log((double)p.Value))];
            // Summen der Tagesveränderungen und ihrer Quadrate, damit jede Schwankung nur zwei Zugriffe kostet.
            var (sum, squares) = (new double[logs.Length], new double[logs.Length]);
            for (var i = 1; i < logs.Length; i++) (sum[i], squares[i]) = (sum[i - 1] + logs[i] - logs[i - 1], squares[i - 1] + Math.Pow(logs[i] - logs[i - 1], 2));
            double Swing(int i, int count)
            {
                count = Math.Min(count, i);
                var mean = (sum[i] - sum[i - count]) / count;
                return Math.Sqrt(Math.Max(0, (squares[i] - squares[i - count]) / count - mean * mean) * (monthly ? 12 : DaysPerYear));
            }

            (Id, Day, Extra, Stocks, _start) = (market.Id, points[^1].Day, market.Extra, market.Stocks, first);
            (_close, _low, _fast, _slow, _mark) = (new double?[last + 1], new double?[last + 1], new double?[last + 1], new double?[last + 1], new double?[last + 1]);
            _first = Grid.Month(points[0].Day) - first;
            for (var i = 0; i < points.Length; i++)
            {
                var m = Grid.Month(points[i].Day) - first;
                (_close[m], _low[m]) = (logs[i], Math.Min(_low[m] ?? logs[i], logs[i]));
                if (i >= (monthly ? MinMonths : MinDays)) (_fast[m], _slow[m]) = (Swing(i, monthly ? FastMonths : FastDays), Swing(i, monthly ? i : SlowDays));
            }

            for (var m = 0; m <= last; m++)
            {
                double[] window = [.. Enumerable.Range(Math.Max(0, m - MarkMonths + 1), Math.Min(m + 1, MarkMonths)).Select(x => _close[x]).OfType<double>().Select(Math.Exp)];
                if (_close[m] is { } close && window.Length >= MinMarkMonths) _mark[m] = close - Math.Log(window.Average());
            }
        }

        public string Id { get; }
        public DateOnly Day { get; }
        public bool Extra { get; }
        public StockEffects? Stocks { get; }

        /// <summary>Bis zu diesem Tag war in diesem Monat etwas bekannt: im laufenden der letzte Kurs, sonst das Monatsende.</summary>
        public DateOnly DayAt(int t) => new DateOnly((_start + t) / 12, (_start + t) % 12 + 1, 1).AddMonths(1).AddDays(-1) is var end && end < Day ? end : Day;

        /// <summary>Wirkung der Lager auf die Mitte, logarithmisch; 0, wenn sie nicht zählt.</summary>
        public double StockShift(int t, int months) => Stocks?.ShiftAt(DayAt(t), months) ?? 0;
        public double? FastAt(int t) => _fast[t];
        public double? SlowAt(int t) => _slow[t];

        /// <summary>Abstand zum Schnitt von 200 Wochen.</summary>
        public double? Mark(int t) => _mark[t];

        /// <summary>Derselbe Abstand in üblichen Jahresschwankungen, damit Gold und Erdgas vergleichbar sind.</summary>
        public double? Stretch(int t) => _slow[t] is > 0 and { } slow && _mark[t] is { } mark ? Math.Clamp(mark / slow, -PullCap, PullCap) : null;

        public double? Outcome(int t, int months) => t + months < _close.Length ? _close[t + months] - _close[t] : null;

        /// <summary>Tiefster Kurs in diesen Monaten.</summary>
        public double? Lowest(int t, int months) => Of(months).Lowest[t];

        /// <summary>Erwartete Schwankung: Auf kurze Sicht zählt die aktuelle, auf lange die übliche.</summary>
        public double? Spread(int t, int months) => Of(months).Spread[t];

        /// <summary>Jede Rückrechnung fragt dieselben Monate hunderte Male; einmal gerechnet, dauert sie einen Bruchteil.</summary>
        private (double?[] Lowest, double?[] Spread) Of(int months) => _spans.GetOrAdd(months, m => ([.. Enumerable.Range(0, _close.Length).Select(t => LowestOf(t, m))], [.. Enumerable.Range(0, _close.Length).Select(t => SpreadOf(t, m))]));

        private double? LowestOf(int t, int months)
        {
            if (t + months >= _close.Length || _close[t] is not { } from) return null;
            var low = 0.0;
            for (var m = t + 1; m <= t + months; m++) if (_low[m] is { } l) low = Math.Min(low, l - from);
            return low;
        }

        private double? SpreadOf(int t, int months)
        {
            if (_close[t] is null || _fast[t] is not { } fast || _slow[t] is not { } slow) return null;
            var now = Math.Exp(-months / 12.0);
            var spread = Math.Sqrt((now * fast * fast + (1 - now) * slow * slow) * months / 12);
            return spread > 0 ? spread : null;
        }

        public int MonthsAt(int t) => _close[t] is null ? 0 : t - _first;
        public double GrowthAt(int t) => MonthsAt(t) is > 0 and { } months ? (_close[t]!.Value - _close[_first]!.Value) / months * 12 : 0;
    }
}
