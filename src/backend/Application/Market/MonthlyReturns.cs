using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Market;

/// <param name="Change">Veränderung zum Ende des Vormonats, 0,1 = 10 %.</param>
/// <param name="Running">Der Monat ist noch nicht vorbei.</param>
public sealed record MonthReturn(int Year, int Month, double Change, bool Running);

public sealed record ReturnTable(string Id, string Name, string Provider, string Website, IReadOnlyList<MonthReturn> Months);
public sealed record ReturnsView(IReadOnlyList<ReturnTable> Tables, bool Refreshing);

/// <summary>Veränderung je Kalendermonat, von Monatsende zu Monatsende. Bei Fonds ohne Ausschüttungen.</summary>
public static class MonthlyReturns
{
    /// <summary>Reihen neben Bitcoin, in der Reihenfolge der Auswahl.</summary>
    public static readonly IReadOnlyList<(string Id, string Name)> Assets =
        [(MarketIds.Nasdaq100Monthly, "Nasdaq 100"), (MarketIds.LargeCapEtf, "S&P 500 (IVV)"), (MarketIds.WorldEtf, "MSCI World (URTH)"), (MarketIds.TechEtf, "US Tech (IYW)")];

    public static IReadOnlyList<MonthReturn> Calculate(IReadOnlyList<SeriesPoint> points, DateOnly today)
    {
        var result = new List<MonthReturn>();
        (int Month, decimal Close)? before = null;
        foreach (var month in points.Where(p => p.Value > 0).GroupBy(p => p.Day.Year * 12 + p.Day.Month - 1))
        {
            var close = month.Last().Value;
            // Fehlt ein ganzer Monat, gibt es für den nächsten keinen Wert statt eines falschen.
            if (before is { } b && b.Month == month.Key - 1)
                result.Add(new(month.Key / 12, month.Key % 12 + 1, Math.Round((double)(close / b.Close) - 1, 4), month.Key == today.Year * 12 + today.Month - 1));
            before = (month.Key, close);
        }

        return result;
    }
}
