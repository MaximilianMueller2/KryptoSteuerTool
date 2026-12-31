namespace KryptoSteuer.Application.Social;

/// <param name="Id">Kurzname, zugleich Anfang jeder Kennung; nie ändern, gespeicherte Mitteilungen hängen daran.</param>
/// <param name="Url">Adresse der Liste (RSS).</param>
/// <param name="Only">Nur Mitteilungen, deren Adresse einen dieser Teile enthält; leer heißt alle.</param>
public sealed record OfficialFeed(string Id, string Name, string About, string Site, string Url, params string[] Only);

/// <summary>
/// Amtliche Quellen, die ihre Mitteilungen selbst als Liste veröffentlichen und das Weiterverwenden mit Quellenangabe erlauben (Bedingungen: docs/32, Abschnitt 5).
/// Eine neue Quelle kommt nur dazu, wenn beides nachgelesen ist.
/// </summary>
public static class OfficialFeeds
{
    public static readonly IReadOnlyList<OfficialFeed> All =
    [
        new("fed", "US-Notenbank (Fed)", "Zinsentscheide, Protokolle und Prognosen", "https://www.federalreserve.gov/newsevents/pressreleases.htm", "https://www.federalreserve.gov/feeds/press_monetary.xml"),
        // Reden und Interviews einzelner Mitglieder sind Meinungen und bleiben draußen.
        new("ecb", "Europäische Zentralbank", "Zinsentscheide und Pressemitteilungen", "https://www.ecb.europa.eu/press/pr/html/index.en.html", "https://www.ecb.europa.eu/rss/press.html", "/press/pr/", "/press/press_conference/"),
    ];

    public static OfficialFeed? Of(string? id) => All.FirstOrDefault(f => f.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}
