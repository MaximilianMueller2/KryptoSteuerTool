namespace KryptoSteuer.Application.Assets;

/// <summary>Land und Währung hinter einem Aktienmarkt; fest zugeordnet, nie erraten.</summary>
/// <param name="Code">Länderkürzel der OECD; <c>null</c>, wenn sie für den Markt keine Zahlen führt.</param>
/// <param name="CodeName">Worauf sich die Zahlen beziehen, falls es nicht der Markt selbst ist.</param>
/// <param name="Currency"><c>null</c> bei Märkten mit mehreren Währungen.</param>
public sealed record Country(string? Code, string? Currency, string? CodeName = null);

public static class Countries
{
    private const string Usa = "USA", EuroArea = "EA20";

    private static readonly Dictionary<string, Country> ByAsset = new()
    {
        ["us"] = new(Usa, "USD"), ["nasdaq"] = new(Usa, "USD", "die USA"), ["small"] = new(Usa, "USD", "die USA"), ["canada"] = new("CAN", "CAD"),
        ["europe"] = new(EuroArea, null, "den Euroraum"), ["germany"] = new("DEU", "EUR"), ["france"] = new("FRA", "EUR"), ["uk"] = new("GBR", "GBP"), ["switzerland"] = new("CHE", "CHF"),
        ["netherlands"] = new("NLD", "EUR"), ["italy"] = new("ITA", "EUR"), ["spain"] = new("ESP", "EUR"), ["sweden"] = new("SWE", "SEK"),
        ["japan"] = new("JPN", "JPY"), ["china"] = new("CHN", "CNY"), ["india"] = new("IND", "INR"), ["taiwan"] = new(null, "TWD"), ["korea"] = new("KOR", "KRW"), ["hongkong"] = new(null, "HKD"), ["australia"] = new("AUS", "AUD"),
        ["brazil"] = new("BRA", "BRL"), ["mexico"] = new("MEX", "MXN"), ["southafrica"] = new("ZAF", "ZAR"),
    };

    /// <summary>Welt und Schwellenländer stehen für viele Länder und Währungen.</summary>
    public static Country Of(string asset) => ByAsset.GetValueOrDefault(asset, new(null, null));

    public static readonly IReadOnlyList<string> Codes = [.. ByAsset.Values.Select(c => c.Code).OfType<string>().Distinct()];

    /// <summary>Währungen ohne eigenen Markt hier, in denen aber große Unternehmen berichten.</summary>
    private static readonly string[] ReportCurrencies = ["DKK", "NOK", "ILS", "SGD"];

    /// <summary>Währungen, zu denen die EZB Kurse nennt, außer US-Dollar und Euro.</summary>
    public static readonly IReadOnlyList<string> EcbCurrencies = [.. ByAsset.Values.Select(c => c.Currency).OfType<string>().Distinct().Where(c => c is not ("USD" or "EUR" or "TWD")), .. ReportCurrencies];
}

/// <summary>Reihen, die nur die Seite eines einzelnen Markts oder Rohstoffs braucht.</summary>
public static class StoryIds
{
    /// <summary>Einheiten der Währung je Euro (EZB).</summary>
    public static string PerEuro(string currency) => "ecb-" + currency.ToLowerInvariant();
    /// <summary>Taiwan-Dollar je US-Dollar; die EZB nennt keinen Kurs.</summary>
    public const string TaiwanPerDollar = "fred-DEXTAUS";

    /// <summary>Frühindikator, Inflation zum Vorjahr, Zins für zehn Jahre, Tagesgeldzins und Arbeitslosenquote der OECD.</summary>
    public const string Leading = "li", Prices = "cp", LongRate = "irlt", ShortRate = "irstci", Unemployment = "unemp";
    public static readonly IReadOnlyList<string> Measures = [Leading, Prices, LongRate, ShortRate, Unemployment];
    public static string Oecd(string measure, string country) => $"oecd-{measure}-{country.ToLowerInvariant()}";

    /// <summary>Lager an Rohöl (ohne strategische Reserve, in 1.000 Fass) und an Erdgas (in Milliarden Kubikfuß) in den USA, je Woche; der Tag ist der Stichtag.</summary>
    public const string OilStocks = "eia-oil", GasStocks = "eia-gas";
    /// <summary>Vorrat am Ende des Erntejahrs in Prozent des Jahresverbrauchs, weltweit (USDA); der Tag ist der 1. Januar des Erntejahrs.</summary>
    public static string Reserves(string asset) => "usda-" + asset;
    public static readonly IReadOnlyList<string> Crops = ["wheat", "corn", "soy", "coffee", "sugar"];

    /// <summary>Lagerreihe eines Rohstoffs; <c>null</c>, wenn die App keine kennt.</summary>
    public static string? Stocks(string asset) => asset switch { "oil" => OilStocks, "gas" => GasStocks, _ => Crops.Contains(asset) ? Reserves(asset) : null };
}
