using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Application.Market;

/// <summary>Reihen je Monat seit Januar 1957. Jeder Wert steht in dem Monat, an dessen Ende er bekannt war; Lücken sind <c>null</c>.</summary>
internal class MonthGrid(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, int last)
{
    public static readonly DateOnly First = new(1957, 1, 1);

    /// <summary>Monatswerte dürfen so viele Monate alt sein, Quartalswerte drei mehr.</summary>
    public const int Stale = 3;

    /// <summary>Letzter Monat, für den gerechnet wird.</summary>
    public int Last => last;

    public static int Index(DateOnly day) => (day.Year - First.Year) * 12 + day.Month - 1;

    /// <summary>Letzter Wert je Monat; Lücken gelten bis zu <paramref name="keep"/> Monate mit dem Wert davor.</summary>
    /// <param name="lag">So viele Monate nach dem Berichtsmonat wird er veröffentlicht.</param>
    public double?[] Of(string id, int lag = 0, int keep = Stale) => Of(Points(id), lag, keep);

    /// <summary>Letzter Wert je Berichtsmonat, ohne Lücken zu füllen.</summary>
    public SortedDictionary<int, double> Points(string id) => Group(series, id, g => g.Last());

    /// <summary>Alle Tageswerte, ältester zuerst.</summary>
    public IReadOnlyList<SeriesPoint> Daily(string id) => [.. series.GetValueOrDefault(id, []).OrderBy(p => p.Day)];

    public double?[] Of(SortedDictionary<int, double> values, int lag = 0, int keep = Stale) =>
        Each(t => Enumerable.Range(0, keep + 1).Select(back => values.TryGetValue(t - lag - back, out var v) ? v : (double?)null).FirstOrDefault(v => v is not null));

    public double?[] Mean(string id) => Fill(Group(series, id, g => g.Average()));

    /// <summary>US-Aktien, Monatsdurchschnitt. Der Index erscheint mit Verzug; ein Fonds auf den S&amp;P 500 setzt ihn über den letzten gemeinsamen Monat bis heute fort.</summary>
    public static SortedDictionary<int, double> UsShares(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        var prices = Group(series, RiskIds.Shares, g => g.Average());
        if (prices.Count == 0) return prices;
        var fund = Group(series, MarketIds.LargeCapEtf, g => g.Average());
        var end = prices.Keys.Last();
        if (!fund.TryGetValue(end, out var same) || same <= 0) return prices;
        var level = prices[end];
        foreach (var (month, value) in fund.Where(f => f.Key > end)) prices[month] = level * value / same;
        return prices;
    }

    public double?[] Fill(SortedDictionary<int, double> values) => Each(t => values.TryGetValue(t, out var v) ? v : (double?)null);
    public double?[] Each(Func<int, double?> of) => [.. Enumerable.Range(0, last + 1).Select(of)];

    public double?[] Minus(double?[] a, double?[] b) => [.. a.Zip(b, (x, y) => x - y)];
    public double?[] Ratio(double?[] a, double?[] b) => [.. a.Zip(b, (x, y) => x / y - 1)];
    public double?[] Change(double?[] a, int months) => [.. a.Select((x, t) => t < months ? null : x / a[t - months] - 1)];
    public double?[] Difference(double?[] a, int months) => [.. a.Select((x, t) => t < months ? null : x - a[t - months])];

    public double?[] Rolling(double?[] a, int months, Func<IEnumerable<double>, double> of) =>
        [.. a.Select((_, t) => t + 1 >= months && a[(t + 1 - months)..(t + 1)] is var w && w.All(v => v is not null) ? of(w.Select(v => v!.Value)) : (double?)null)];

    /// <summary>Anteil der bisherigen Monate mit kleinerem oder gleichem Wert, frühestens nach zwanzig Jahren.</summary>
    public double?[] Rank(double?[] a, int least = 240)
    {
        var before = new List<double>();
        var result = new double?[a.Length];
        for (var t = 0; t < a.Length; t++)
        {
            if (a[t] is not { } v) continue;
            before.Add(v);
            if (before.Count >= least) result[t] = before.Count(x => x <= v) / (double)before.Count;
        }

        return result;
    }

    private static SortedDictionary<int, double> Group(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, string id, Func<IEnumerable<double>, double> of) =>
        new(series.GetValueOrDefault(id, []).GroupBy(p => Index(p.Day)).ToDictionary(g => g.Key, g => of(g.OrderBy(p => p.Day).Select(p => (double)p.Value))));
}
