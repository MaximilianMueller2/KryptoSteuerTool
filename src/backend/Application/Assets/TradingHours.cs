namespace KryptoSteuer.Application.Assets;

/// <summary>
/// Wann die Börsen in New York handeln, nach deren Kursen sich Fonds, Aktien und Terminkontrakte richten. Kontrakte bei OKX laufen auch sonst weiter, dann aber mit wenig Umsatz und ohne Vorbild.
/// Feiertage folgen festen Regeln und werden gerechnet; außerordentliche Schließungen kennt die App nicht.
/// </summary>
public static class TradingHours
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly TimeOnly Open = new(9, 30), Close = new(16, 0), EarlyClose = new(13, 0);

    /// <summary>Der Terminhandel eines Tages beginnt am Vorabend um 18 Uhr und endet um 17 Uhr.</summary>
    private const int EveningHours = 6, PauseHour = 17;

    public static DateTime Local(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, NewYork).DateTime;

    /// <summary>Handelstag, zu dem ein Zeitpunkt gehört: bei Rohstoffen ab 18 Uhr schon der nächste.</summary>
    public static DateOnly DayOf(AssetClass kind, DateTimeOffset at) => DateOnly.FromDateTime(kind == AssetClass.Commodities ? Local(at).AddHours(EveningHours) : Local(at));

    public static bool IsOpen(AssetClass kind, DateTimeOffset at)
    {
        var day = DayOf(kind, at);
        if (!IsDay(kind, day)) return false;
        var time = TimeOnly.FromDateTime(Local(at));
        return kind == AssetClass.Commodities ? time.Hour != PauseHour : time >= Open && time < (IsShort(day) ? EarlyClose : Close);
    }

    /// <summary>Wird an diesem Tag gehandelt?</summary>
    public static bool IsDay(AssetClass kind, DateOnly day)
    {
        if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return false;
        if (day == Easter(day.Year).AddDays(-2) || day == Observed(new(day.Year, 12, 25)) || IsNewYear(day)) return false;
        return kind == AssetClass.Commodities || !IsStockHoliday(day);
    }

    /// <summary>Fällt Neujahr auf einen Samstag, wird es nicht vorgezogen.</summary>
    private static bool IsNewYear(DateOnly day) => day == new DateOnly(day.Year, 1, 1) || day is { Month: 1, Day: 2, DayOfWeek: DayOfWeek.Monday };

    private static bool IsStockHoliday(DateOnly day)
    {
        var y = day.Year;
        return day == Nth(y, 1, DayOfWeek.Monday, 3) || day == Nth(y, 2, DayOfWeek.Monday, 3) || day == Nth(y, 6, DayOfWeek.Monday, 1).AddDays(-7) || day == Observed(new(y, 6, 19)) || day == Observed(new(y, 7, 4))
            || day == Nth(y, 9, DayOfWeek.Monday, 1) || day == Nth(y, 11, DayOfWeek.Thursday, 4);
    }

    /// <summary>Tag nach Thanksgiving, Heiligabend und der Tag vor dem 4. Juli enden um 13 Uhr.</summary>
    private static bool IsShort(DateOnly day) => day == Nth(day.Year, 11, DayOfWeek.Thursday, 4).AddDays(1) || day is { Month: 12, Day: 24 } or { Month: 7, Day: 3 };

    private static DateOnly Nth(int year, int month, DayOfWeek weekday, int n)
    {
        var first = new DateOnly(year, month, 1);
        return first.AddDays((weekday - first.DayOfWeek + 7) % 7 + 7 * (n - 1));
    }

    private static DateOnly Observed(DateOnly day) => day.DayOfWeek switch { DayOfWeek.Saturday => day.AddDays(-1), DayOfWeek.Sunday => day.AddDays(1), _ => day };

    /// <summary>Ostersonntag nach dem gregorianischen Kalender (Verfahren von Meeus, Jones und Butcher).</summary>
    private static DateOnly Easter(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4, g = (b - (b + 8) / 25 + 1) / 3, h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
        var n = h + l - 7 * m + 114;
        return new(year, n / 31, n % 31 + 1);
    }
}
