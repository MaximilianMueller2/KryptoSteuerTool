using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Assets;

/// <summary>Lagerbestand, verglichen mit dem Üblichen.</summary>
/// <param name="Percent">Abstand zum Durchschnitt in Prozent.</param>
/// <param name="Years">So viele frühere Jahre stecken im Durchschnitt.</param>
public sealed record StockLevel(DateOnly Day, double Value, double Average, double Percent, int Years);

public static class StockLevels
{
    private const int Weeks = 5, Harvests = 10, Stale = 35;

    /// <summary>Wochenwert gegen dieselbe Jahreszeit der letzten fünf Jahre, wie es die US-Energiebehörde selbst tut.</summary>
    public static StockLevel? Weekly(IReadOnlyList<SeriesPoint> points, DateOnly today)
    {
        if (points.Count == 0 || today.DayNumber - points[^1].Day.DayNumber > Stale) return null;
        var last = points[^1];
        var before = Enumerable.Range(1, Weeks).Select(y => points.MinBy(p => Math.Abs(p.Day.DayNumber - last.Day.AddYears(-y).DayNumber))!).ToArray();
        return before.Where((p, i) => Math.Abs(p.Day.DayNumber - last.Day.AddYears(-i - 1).DayNumber) > 7).Any() ? null : Level(last, before);
    }

    /// <summary>Vorrat eines Erntejahrs gegen die zehn Ernten davor.</summary>
    public static StockLevel? Yearly(IReadOnlyList<SeriesPoint> points, DateOnly today) =>
        points.Count <= Harvests || points[^1].Day.Year < today.Year - 1 ? null : Level(points[^1], [.. points.Take(points.Count - 1).TakeLast(Harvests)]);

    private static StockLevel Level(SeriesPoint last, IReadOnlyList<SeriesPoint> before)
    {
        var average = before.Average(p => p.Value);
        return new(last.Day, (double)last.Value, Math.Round((double)average, 3), Math.Round((double)(last.Value / average - 1) * 100, 1), before.Count);
    }
}
