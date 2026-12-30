namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Abgabefristen ohne Steuerberatung: Pflichtabgabe § 149 AO, freiwillige Abgabe § 46 Abs. 2 Nr. 8 EStG mit § 169 AO.</summary>
public static class ReturnDeadlines
{
    public static ReturnDeadline For(int year, DateOnly today, bool likelyMandatory, string reason)
    {
        // Bis 2023 galten verlängerte Fristen (Corona); danach der 31. Juli, am Wochenende der folgende Montag.
        var mandatory = year switch
        {
            2021 => new DateOnly(2022, 10, 31),
            2022 => new DateOnly(2023, 10, 2),
            2023 => new DateOnly(2024, 9, 2),
            _ => NextWorkday(new DateOnly(year + 1, 7, 31)),
        };
        return new ReturnDeadline(mandatory, new DateOnly(year + 4, 12, 31), likelyMandatory, likelyMandatory && today > mandatory, reason);
    }

    /// <summary>Am Wochenende der folgende Montag (§ 108 Abs. 3 AO).</summary>
    public static DateOnly NextWorkday(DateOnly d) => d.DayOfWeek switch
    {
        DayOfWeek.Saturday => d.AddDays(2),
        DayOfWeek.Sunday => d.AddDays(1),
        _ => d,
    };
}
