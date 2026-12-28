using KryptoSteuer.Application.Assets;

namespace KryptoSteuer.Application.Market;

/// <param name="Day">Tag in Deutschland.</param>
/// <param name="AtUtc">Zeitpunkt der Veröffentlichung; <c>null</c>, wenn nur der Tag feststeht.</param>
public sealed record CalendarDate(DateOnly Day, DateTime? AtUtc);

/// <summary>Eine Art von Termin mit den nächsten Tagen.</summary>
/// <param name="About">Warum der Termin Kurse bewegen kann.</param>
/// <param name="Assets">Kennungen der Aktienmärkte und Rohstoffe, die er betrifft.</param>
/// <param name="Source">Wer die Termine veröffentlicht.</param>
public sealed record EventKind(string Id, string Name, string About, IReadOnlyList<CalendarDate> Next, IReadOnlyList<string> Assets, string Source, string Url);

/// <param name="Ended">Termine, für die die App keine künftigen Tage mehr kennt.</param>
/// <param name="AsOf">Stand der eingetragenen Termine.</param>
public sealed record CalendarView(IReadOnlyList<EventKind> Kinds, IReadOnlyList<EventKind> Ended, DateOnly AsOf);

/// <summary>
/// Feste Termine, an denen sich Kurse oft bewegen. Die Tage sind von den Seiten der Behörden und Notenbanken abgeschrieben (docs/11-markt.md) und einmal im Jahr zu erneuern;
/// nach dem letzten bekannten Tag nennt die App keinen geschätzten.
/// </summary>
public static class MarketCalendar
{
    private const int Shown = 4;
    private static readonly DateOnly Checked = new(2026, 12, 28);
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"), NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly TimeOnly Morning = new(8, 30), Report = new(10, 30), Noon = new(12, 0);

    private sealed record Entry(string Id, string Name, string About, Func<Asset, bool> Touches, string Source, string Url, IReadOnlyList<CalendarDate> Dates);

    private static readonly string[] Metals = ["gold", "silver", "platinum", "palladium"], Crops = ["wheat", "corn", "soy"];

    private static readonly IReadOnlyList<Entry> Entries =
    [
        new("fed", "Zinsentscheid der US-Notenbank", "Die Fed legt fest, was Geld in Dollar kostet. Überrascht sie, bewegen sich Aktien, Dollar und Edelmetalle weltweit.",
            a => a.Class == AssetClass.Stocks || Metals.Contains(a.Id) || a.Id is "goods" or "oil" or "copper" or "aluminium", "Federal Reserve", "https://www.federalreserve.gov/monetarypolicy/fomccalendars.htm",
            // Die Sitzung am 26. und 27.10.2027 fehlt mit Absicht: Dort geht es nur um die Strategie, ein Zinsentscheid ist nicht vorgesehen.
            Dates(NewYork, new(14, 0), "2027-01-27", "2027-03-17", "2027-04-28", "2027-06-09", "2027-07-28", "2027-09-15", "2027-11-17", "2028-01-26")),
        new("ecb", "Zinsentscheid der EZB", "Die Europäische Zentralbank legt die Zinsen im Euroraum fest. Das bewegt den Euro, Banken und Firmen mit vielen Schulden.",
            a => a.Group == AssetCatalog.Europe, "Europäische Zentralbank", "https://www.ecb.europa.eu/press/calendars/mgcgc/html/index.en.html",
            Dates(Berlin, new(14, 15), "2027-02-04", "2027-03-18", "2027-04-29", "2027-06-10", "2027-07-22", "2027-09-09", "2027-10-28", "2027-12-16")),
        new("inflation", "Inflation in den USA", "Steigen die Preise schneller als erwartet, werden höhere Zinsen wahrscheinlicher, und Aktien geben oft nach.",
            a => a.Class == AssetClass.Stocks || Metals.Contains(a.Id), "Bureau of Labor Statistics", "https://www.bls.gov/schedule/news_release/cpi.htm",
            Dates(NewYork, Morning, "2027-01-13", "2027-02-11", "2027-03-10", "2027-04-13", "2027-05-12", "2027-06-10", "2027-07-14", "2027-08-11", "2027-09-14", "2027-10-14", "2027-11-10", "2027-12-10")),
        new("jobs", "Arbeitsmarkt in den USA", "Zeigt, wie viele Stellen dazukamen und wie hoch die Arbeitslosigkeit ist. Schwache Zahlen wecken Sorgen um die Wirtschaft, starke um höhere Zinsen.",
            a => a.Class == AssetClass.Stocks || Metals.Contains(a.Id), "Bureau of Labor Statistics", "https://www.bls.gov/schedule/news_release/empsit.htm",
            Dates(NewYork, Morning, "2027-01-08", "2027-02-05", "2027-03-05", "2027-04-02", "2027-05-07", "2027-06-04", "2027-07-02", "2027-08-06", "2027-09-03", "2027-10-08", "2027-11-05", "2027-12-03")),
        new("opec", "Treffen der OPEC+", "Die großen Ölländer entscheiden, wie viel sie fördern. Das Treffen kann vorgezogen werden; einzelne Länder beraten auch zwischendurch.",
            a => a.Id is "goods" or "oil", "OPEC", "https://www.opec.org/pr-detail/628-29-november-2026.html", [new(new(2027, 6, 6), null)]),
        new("oilstock", "Öllager in den USA", "Der Wochenbericht zeigt, ob mehr Öl verbraucht oder eingelagert wurde. Schrumpfende Lager stützen den Preis.",
            a => a.Id == "oil", "EIA", "https://www.eia.gov/petroleum/supply/weekly/schedule.php",
            Weekly(DayOfWeek.Wednesday, ("2027-01-20", "2027-01-21"), ("2027-02-17", "2027-02-18"), ("2027-06-02", "2027-06-03"), ("2027-07-07", "2027-07-08"), ("2027-09-08", "2027-09-09"), ("2027-10-13", "2027-10-14"))),
        new("gasstock", "Gaslager in den USA", "Der Wochenbericht zeigt, wie voll die Speicher sind. Vor und im Winter bewegt er den Preis am stärksten.",
            a => a.Id == "gas", "EIA", "https://ir.eia.gov/ngs/schedule.html", Weekly(DayOfWeek.Thursday, ("2027-11-11", "2027-11-10"), ("2027-11-25", "2027-11-24"))),
        new("harvest", "Ernteschätzung aus den USA", "Das US-Agrarministerium schätzt Ernten, Verbrauch und Vorräte weltweit. Weicht die Zahl ab, springen die Preise.",
            a => Crops.Contains(a.Id), "USDA", "https://www.usda.gov/about-usda/general-information/staff-offices/office-chief-economist/commodity-markets/wasde-report",
            Dates(NewYork, Noon, "2027-01-12", "2027-02-10", "2027-03-10", "2027-04-09", "2027-05-12", "2027-06-11", "2027-07-09", "2027-08-12", "2027-09-10", "2027-10-08", "2027-11-10", "2027-12-10")),
    ];

    private static readonly Dictionary<string, IReadOnlyList<string>> Touched = Entries.ToDictionary(e => e.Id, e => (IReadOnlyList<string>)[.. AssetCatalog.All.Where(e.Touches).Select(a => a.Id)]);

    /// <summary>Alle eingetragenen Tage einer Art, auch vergangene.</summary>
    public static IReadOnlyList<CalendarDate> All(string id) => Entries.Single(e => e.Id == id).Dates;

    /// <summary>Die nächsten Termine, der früheste zuerst. Ein Termin von heute bleibt bis Mitternacht deutscher Zeit stehen.</summary>
    public static CalendarView Upcoming(DateTime utcNow)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, Berlin));
        var open = Entries.Select(e => (Entry: e, Next: e.Dates.Where(d => d.Day >= today).Take(Shown).ToList())).ToList();
        return new(
            [.. open.Where(o => o.Next.Count > 0).OrderBy(o => o.Next[0].Day).ThenBy(o => o.Next[0].AtUtc).Select(o => View(o.Entry, o.Next))],
            [.. open.Where(o => o.Next.Count == 0).Select(o => View(o.Entry, o.Next))], Checked);
    }

    private static EventKind View(Entry e, IReadOnlyList<CalendarDate> next) => new(e.Id, e.Name, e.About, next, Touched[e.Id], e.Source, e.Url);

    private static List<CalendarDate> Dates(TimeZoneInfo zone, TimeOnly time, params string[] days) => [.. days.Select(d => At(zone, DateOnly.Parse(d, System.Globalization.CultureInfo.InvariantCulture), time))];

    /// <summary>Wochenberichte des Jahres 2027. In Wochen mit Feiertag erscheinen sie an einem anderen Tag, dann mittags statt morgens.</summary>
    private static List<CalendarDate> Weekly(DayOfWeek usual, params (string Usual, string Moved)[] holidays)
    {
        var moved = holidays.ToDictionary(h => DateOnly.Parse(h.Usual, System.Globalization.CultureInfo.InvariantCulture), h => DateOnly.Parse(h.Moved, System.Globalization.CultureInfo.InvariantCulture));
        var first = new DateOnly(2027, 1, 1);
        while (first.DayOfWeek != usual) first = first.AddDays(1);
        var days = new List<CalendarDate>();
        for (var day = first; day.Year == first.Year; day = day.AddDays(7)) days.Add(moved.TryGetValue(day, out var other) ? At(NewYork, other, Noon) : At(NewYork, day, Report));
        return days;
    }

    private static CalendarDate At(TimeZoneInfo zone, DateOnly day, TimeOnly time)
    {
        var utc = TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(time), zone);
        return new(DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, Berlin)), utc);
    }
}
