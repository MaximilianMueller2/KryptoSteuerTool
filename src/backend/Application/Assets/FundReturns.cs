using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Assets;

/// <param name="Paid">Ausschüttung je Anteil, die an diesem Tag vom Wert abging.</param>
public sealed record FundDay(DateOnly Day, decimal Value, decimal Paid);

public static class FundReturns
{
    /// <summary>
    /// Wert eines Fonds, dessen Ausschüttungen sofort wieder angelegt werden. Beginnt beim ersten bekannten Wert und läuft vorwärts; so ändern spätere Ausschüttungen die
    /// Vergangenheit nicht, und gespeicherte Tage bleiben gültig.
    /// </summary>
    public static IReadOnlyList<SeriesPoint> Total(IEnumerable<FundDay> days)
    {
        var result = new List<SeriesPoint>();
        FundDay? before = null;
        var level = 0m;
        foreach (var day in days.OrderBy(d => d.Day))
        {
            level = before is null ? day.Value : level * (day.Value + day.Paid) / before.Value;
            result.Add(new(day.Day, Math.Round(level, 6)));
            before = day;
        }

        return result;
    }
}
