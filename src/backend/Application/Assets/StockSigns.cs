using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Assets;

/// <summary>Stand der Lager zu einem Zeitpunkt.</summary>
/// <param name="Known">Ab diesem Tag war der Stand veröffentlicht.</param>
/// <param name="Percent">Abstand zum Schnitt derselben Jahreszeit in den fünf Jahren davor.</param>
public readonly record struct StockSign(DateOnly Known, double Percent)
{
    /// <summary>Ab so viel Prozent Abstand gelten Lager als knapp oder voll. Vorher festgelegt; 3 und 8 % ergaben dasselbe Bild.</summary>
    public const double Limit = 5;

    /// <summary>−1 knapp, 0 üblich, 1 voll.</summary>
    public int State => Percent > Limit ? 1 : Percent < -Limit ? -1 : 0;
}

/// <summary>
/// Wie voll die Lager für Öl und Gas in den USA früher waren, jeweils nur mit dem damals Veröffentlichten. Was daraus für die Kursprognose folgt, rechnet <see cref="StockEffects"/>. Reine Funktionen.
/// </summary>
public static class StockSigns
{
    /// <summary>Wochenwerte gelten für den Freitag und erscheinen in der Woche danach. Monatswerte erscheinen zwei Monate später.</summary>
    private const int WeekLag = 6, MonthLag = 3;
    private const int Years = 5, Near = 7;

    /// <summary>Alles, was <see cref="StockEffects"/> braucht, samt der langen Preise.</summary>
    public static readonly IReadOnlyList<string> Series = [StoryIds.OilStocks, StoryIds.DieselStocks, StoryIds.PetrolStocks, StoryIds.GasStocks, StoryIds.GasStorage, FactorIds.WorldBank("oil"), FactorIds.WorldBank("gas")];

    /// <returns>Aufsteigend nach Tag; leer für andere Rohstoffe oder ohne Daten.</returns>
    public static IReadOnlyList<StockSign> Of(string asset, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        IReadOnlyList<SeriesPoint> Get(string id) => series.GetValueOrDefault(id, []);
        DateOnly Week(DateOnly day) => day.AddDays(WeekLag);
        DateOnly Month(DateOnly day) => day.AddMonths(MonthLag);
        return asset switch
        {
            // Benzin gibt es erst seit 1990; bis daraus fünf Jahre geworden sind, zählen Rohöl und Diesel.
            "oil" => Joined(Against(Sum(Get(StoryIds.OilStocks), Get(StoryIds.DieselStocks)), Week), Against(Sum(Get(StoryIds.OilStocks), Get(StoryIds.DieselStocks), Get(StoryIds.PetrolStocks)), Week)),
            "gas" => Joined(Against(Get(StoryIds.GasStorage), Month), Against(Get(StoryIds.GasStocks), Week)),
            _ => [],
        };
    }

    /// <summary>Die genauere Reihe ersetzt die ältere ab ihrem ersten Tag.</summary>
    private static IReadOnlyList<StockSign> Joined(IReadOnlyList<StockSign> older, IReadOnlyList<StockSign> newer) => newer.Count == 0 ? older : [.. older.TakeWhile(s => s.Known < newer[0].Known), .. newer];

    /// <summary>Nur Tage, an denen jede Reihe einen Wert hat.</summary>
    private static List<SeriesPoint> Sum(params IReadOnlyList<SeriesPoint>[] parts)
    {
        var others = parts.Skip(1).Select(p => p.ToDictionary(x => x.Day, x => x.Value)).ToArray();
        return [.. parts[0].Where(p => others.All(o => o.ContainsKey(p.Day))).Select(p => p with { Value = p.Value + others.Sum(o => o[p.Day]) })];
    }

    private static List<StockSign> Against(IReadOnlyList<SeriesPoint> points, Func<DateOnly, DateOnly> known)
    {
        var result = new List<StockSign>();
        // Für jedes Jahr zurück wandert ein eigener Zeiger mit, statt jedes Mal zu suchen.
        var at = new int[Years];
        foreach (var p in points)
        {
            var (sum, count) = (0m, 0);
            for (var y = 0; y < Years; y++)
            {
                var day = p.Day.AddYears(-y - 1).DayNumber;
                while (at[y] + 1 < points.Count && Math.Abs(points[at[y] + 1].Day.DayNumber - day) <= Math.Abs(points[at[y]].Day.DayNumber - day)) at[y]++;
                if (Math.Abs(points[at[y]].Day.DayNumber - day) <= Near) (sum, count) = (sum + points[at[y]].Value, count + 1);
            }

            if (count == Years && sum > 0) result.Add(new(known(p.Day), (double)(p.Value * Years / sum - 1) * 100));
        }

        return result;
    }
}

/// <summary>
/// Um wie viel volle oder knappe Lager den Ölpreis früher verschoben. Gelernt wird aus den langen Monatspreisen von Öl und Gas, denn die Tageskurse in Euro beginnen erst 1999: Damit allein half es nur in einer Hälfte.
/// Für Gas half es nicht in beiden Hälften, unter sechs Monaten auch nicht für Öl; dort zählt es deshalb nicht. Reine Funktion.
/// </summary>
public sealed class StockEffects
{
    /// <summary>Nur zur Hälfte, weil es wenige getrennte Fälle gibt.</summary>
    private const double Share = 0.5;
    public const int FromMonths = 6, ToMonths = 24;
    private const int MinOutcomes = 36, MinStateOutcomes = 24, Keep = 45, FastMonths = 12, SlowMonths = 120, MinFast = 12, MinSlow = 24;

    private readonly Line[] _lines;

    private StockEffects(IEnumerable<(IReadOnlyList<SeriesPoint> Prices, IReadOnlyList<StockSign> Signs)> goods) => _lines = [.. goods.Select(g => new Line(g.Prices, g.Signs))];

    /// <returns><c>null</c> ohne Lagerdaten oder lange Preise für Öl.</returns>
    public static StockEffects? Of(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        (IReadOnlyList<SeriesPoint> Prices, IReadOnlyList<StockSign> Signs)[] goods = [.. new[] { "oil", "gas" }.Select(a => (series.GetValueOrDefault(FactorIds.WorldBank(a), []), StockSigns.Of(a, series)))];
        return goods[0].Prices.Count == 0 || goods[0].Signs.Count == 0 ? null : new(goods);
    }

    /// <summary>Heutiger Stand der Öllager; <c>null</c>, wenn er veraltet ist.</summary>
    public StockSign? Latest(DateOnly day) => _lines[0].SignAt(day);

    /// <summary>Verschiebung der Mitte für Öl, logarithmisch, nur aus bis zu diesem Tag Bekanntem; <c>null</c>, wenn sie nicht zählt.</summary>
    public double? ShiftAt(DateOnly day, int months)
    {
        if (months is < FromMonths or > ToMonths || _lines[0].SignAt(day) is not { } now) return null;
        var until = Line.Month(day) - months;
        List<double>[] groups = [[], [], []];
        foreach (var line in _lines) line.Collect(groups, until, months);
        double[] all = [.. groups.SelectMany(g => g)];
        var same = groups[now.State + 1];
        return all.Length < MinOutcomes || same.Count < MinStateOutcomes || _lines[0].SpreadAt(Line.Month(day), months) is not { } spread ? null : (Median([.. same]) - Median(all)) * Share * spread;
    }

    private static double Median(double[] values)
    {
        Array.Sort(values);
        return (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
    }

    private sealed class Line
    {
        private readonly int _first;
        private readonly double[] _logs;
        private readonly double?[] _fast, _slow;
        private readonly int?[] _states;
        private readonly IReadOnlyList<StockSign> _signs;

        public Line(IReadOnlyList<SeriesPoint> prices, IReadOnlyList<StockSign> signs)
        {
            _signs = signs;
            _first = prices.Count == 0 ? 0 : Month(prices[0].Day);
            _logs = new double[prices.Count == 0 ? 0 : Month(prices[^1].Day) - _first + 1];
            Array.Fill(_logs, double.NaN);
            foreach (var p in prices) if (p.Value > 0) _logs[Month(p.Day) - _first] = Math.Log((double)p.Value);
            (_fast, _slow) = (new double?[_logs.Length], new double?[_logs.Length]);
            _states = new int?[_logs.Length];
            for (var m = 0; m < _logs.Length; m++)
            {
                (_fast[m], _slow[m]) = (Swing(m, FastMonths, MinFast), Swing(m, SlowMonths, MinSlow));
                _states[m] = SignAt(EndOf(_first + m))?.State;
            }
        }

        public static int Month(DateOnly day) => day.Year * 12 + day.Month - 1;
        private static DateOnly EndOf(int month) => new DateOnly(month / 12, month % 12 + 1, 1).AddMonths(1).AddDays(-1);

        public StockSign? SignAt(DateOnly day)
        {
            var (low, high) = (0, _signs.Count);
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (_signs[middle].Known <= day) low = middle + 1;
                else high = middle;
            }

            return low > 0 && day.DayNumber - _signs[low - 1].Known.DayNumber <= Keep ? _signs[low - 1] : null;
        }

        /// <summary>Ausgänge in erwarteten Schwankungen, getrennt nach dem Stand der Lager am Beginn.</summary>
        public void Collect(List<double>[] groups, int until, int months)
        {
            for (var m = 0; m <= Math.Min(until - _first, _logs.Length - 1 - months); m++)
                if (_states[m] is { } state && Spread(m, months) is { } spread && _logs[m + months] - _logs[m] is var move && !double.IsNaN(move)) groups[state + 1].Add(move / spread);
        }

        /// <summary>Der laufende Monat hat noch kein Mittel; dann gilt die letzte bekannte Schwankung.</summary>
        public double? SpreadAt(int month, int months) => Math.Min(month - _first, _logs.Length - 1) is >= 0 and var m ? Spread(m, months) : null;

        private double? Spread(int m, int months)
        {
            if (_fast[m] is not { } fast || _slow[m] is not { } slow) return null;
            var now = Math.Exp(-months / 12.0);
            return Math.Max(now * fast + (1 - now) * slow, 1e-4) * Math.Sqrt(months);
        }

        private double? Swing(int m, int count, int least)
        {
            double[] moves = [.. Enumerable.Range(Math.Max(1, m - count + 1), Math.Max(0, m - Math.Max(1, m - count + 1) + 1)).Select(i => _logs[i] - _logs[i - 1]).Where(x => !double.IsNaN(x))];
            if (moves.Length < least) return null;
            var mean = moves.Average();
            return Math.Sqrt(moves.Average(x => (x - mean) * (x - mean)));
        }
    }
}
