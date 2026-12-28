using KryptoSteuer.Application.Assets;

namespace KryptoSteuer.Application.Charting;

/// <summary>
/// Baut aus den Kerzen eines Kontrakts, der rund um die Uhr läuft, die Kerzen der Börse, nach der er sich richtet. Was außerhalb der Handelszeiten geschah, fällt weg und kann kein Muster auslösen;
/// ein Kurssprung über Nacht oder über das Wochenende bleibt als Lücke zwischen zwei Kerzen stehen. Reine Funktion.
/// </summary>
public static class AssetFrames
{
    private const int BlockHours = 4;

    /// <summary>Stunden der Sitzung in New York: Aktien ab 9 Uhr (die Stunde mit der Eröffnung um 9.30 Uhr), Rohstoffe ab 18 Uhr am Vorabend.</summary>
    private static int FirstHour(AssetClass kind) => kind == AssetClass.Commodities ? 18 : 9;

    /// <summary>Aus welchen Rohkerzen eine Zeitebene entsteht.</summary>
    public static bool IsHourly(Timeframe frame) => frame.Length < TimeSpan.FromDays(1);

    /// <param name="raw">Stundenkerzen für 1h und 4h, Tageskerzen in UTC für 1d und 1w, älteste zuerst.</param>
    public static IReadOnlyList<Candle> Build(AssetClass kind, Timeframe frame, IReadOnlyList<Candle> raw)
    {
        // Eine Stunde zählt, wenn ihre Mitte in der Handelszeit liegt.
        var open = IsHourly(frame) ? raw.Where(c => TradingHours.IsOpen(kind, c.At.AddMinutes(30))) : raw.Where(c => TradingHours.IsDay(kind, DateOnly.FromDateTime(c.At.UtcDateTime)));
        return frame.Id switch
        {
            "4h" => [.. open.GroupBy(c => (TradingHours.DayOf(kind, c.At), (TradingHours.Local(c.At).Hour - FirstHour(kind) + 24) % 24 / BlockHours)).Select(g => Join(g, g.First().At))],
            "1w" => [.. open.GroupBy(c => Monday(c.At)).Select(g => Join(g, g.Key))],
            _ => [.. open],
        };
    }

    private static DateTimeOffset Monday(DateTimeOffset at) => new(at.UtcDateTime.Date.AddDays(-(((int)at.UtcDateTime.DayOfWeek + 6) % 7)), TimeSpan.Zero);

    private static Candle Join(IEnumerable<Candle> part, DateTimeOffset at)
    {
        var list = part.ToArray();
        return new(at, list[0].Open, list.Max(c => c.High), list.Min(c => c.Low), list[^1].Close, list.Sum(c => c.Volume));
    }
}
