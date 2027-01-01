namespace KryptoSteuer.Application.Licensing;

/// <summary>Wer die Zahlen zu sehen bekommt.</summary>
public enum DataUse
{
    /// <summary>Nur der Nutzer selbst, auf dem eigenen Rechner.</summary>
    Private,
    /// <summary>Jeder, kostenlos und ohne Werbung.</summary>
    Public,
    /// <summary>Jeder, gegen Geld oder mit Werbung.</summary>
    Commercial,
}

/// <summary><see cref="Unclear"/> gilt beim Abrufen wie ein Nein: Nicht Gefundenes ist keine Erlaubnis.</summary>
public enum Permission { Yes, Unclear, No }

/// <param name="Id">Name für die Einstellung <c>Licences:Granted</c>.</param>
/// <param name="Data">Was die App von dort zeigt.</param>
/// <param name="Hosts">Adressen, von denen abgerufen wird; leer, wenn die Daten in der App liegen.</param>
/// <param name="Reason">Ein Satz, warum.</param>
/// <param name="Terms">Bedingungen zum Nachlesen.</param>
/// <param name="Credit">So will der Anbieter genannt werden.</param>
/// <param name="Basis">Worauf die Einordnung beruht.</param>
public sealed record DataLicence(string Id, string Name, string Data, Permission Public, Permission Commercial, string Reason, string? Terms, string? Credit, LicenceBasis Basis, params string[] Hosts)
{
    public Permission For(DataUse use) => use switch { DataUse.Private => Permission.Yes, DataUse.Public => Public, _ => Commercial };
}

/// <summary>Bedingungen selbst gelesen, nur Auszüge einer Suche, oder nicht gefunden.</summary>
public enum LicenceBasis { Read, Excerpt, Open }

/// <summary>
/// Was jede Quelle erlaubt, Stand 01.01.2027. Jede Adresse, von der Marktdaten kommen, steht hier; ohne Eintrag startet die App nicht. Keine Rechtsberatung, Einzelheiten in
/// <c>docs/32-konformitaet.md</c>, Abschnitt 5.
/// </summary>
public static class DataLicences
{
    private const Permission Yes = Permission.Yes, No = Permission.No, Unclear = Permission.Unclear;
    private const LicenceBasis Read = LicenceBasis.Read, Excerpt = LicenceBasis.Excerpt, Open = LicenceBasis.Open;

    public static readonly IReadOnlyList<DataLicence> All =
    [
        new("ishares", "iShares (BlackRock)", "Aktienmärkte, MSCI World, DAX und andere Indizes, Fonds auf Gold und Silber", No, No,
            "BlackRock untersagt Kopieren und Anzeigen, und die Indizes gehören MSCI, S&P, STOXX oder FTSE Russell.", "https://www.ishares.com/uk/individual/en/compliance/terms-and-conditions", null, Read, "www.ishares.com"),
        new("okx", "OKX", "Laufende Kurse und Kerzen für Aktien, Rohstoffe und Coins", No, No,
            "Anzeigen und Weitergeben nur mit schriftlicher Zustimmung.", "https://www.okx.com/en-eu/help/okx-api-agreement", null, Read, "www.okx.com"),
        new("binance", "Binance", "Kurse und Kerzen von Coins", Unclear, No,
            "Nicht gewerblich unter CC BY-NC-SA 4.0. Die Bedingungen zählen dafür aber enge Zwecke auf, eine Webseite ist nicht dabei.", "https://data.binance.vision/Binance_Vision-Terms_of_Use.pdf", "Binance Vision (CC BY-NC-SA 4.0)", Read, "data-api.binance.vision"),
        new("bitvavo", "Bitvavo", "Kurse von Coins", Unclear, Unclear, "Zur öffentlichen Anzeige nichts gefunden.", "https://www.bitvavo.com/de/developer-agreement", null, Excerpt, "api.bitvavo.com"),
        new("bitget", "Bitget", "Kurse von Coins", Unclear, Unclear, "Zur öffentlichen Anzeige nichts gefunden.", null, null, Open, "api.bitget.com"),
        new("bybit", "Bybit", "Kurse von Coins", Unclear, Unclear, "Zur öffentlichen Anzeige nichts gefunden.", null, null, Open, "api.bybit.com", "api.bybit.eu"),
        new("coingecko", "CoinGecko", "Kurse und Angaben zu Coins, die keine andere Quelle kennt", No, No,
            "Der kostenlose Zugang ist für die eigene Nutzung. Bezahlte Tarife erlauben das Anzeigen.", "https://www.coingecko.com/en/api/pricing", "Powered by CoinGecko", Excerpt, "api.coingecko.com"),
        new("coinmetrics", "Coin Metrics", "Lange Kursreihen und Blockchain-Werte von Coins", Yes, No,
            "CC BY-NC 4.0, mit Nennung.", "https://coinmetrics.io/community-network-data/", "Coin Metrics (CC BY-NC 4.0)", Excerpt, "community-api.coinmetrics.io"),
        new("bitview", "Bitview", "Bitcoin-Kurs und Werte aus der Blockchain", Yes, Yes,
            "CC BY 4.0, auch gewerblich, mit Nennung.", "https://bitview.space/", "Bitview (bitview.space), CC BY 4.0", Read, "bitview.space"),
        new("alternative", "alternative.me", "Fear & Greed Index", Yes, Yes, "Erlaubt, wenn die Quelle direkt am Wert steht.", "https://alternative.me/crypto/fear-and-greed-index/", "alternative.me", Excerpt, "api.alternative.me"),
        new("worldbank", "Weltbank", "Rohstoffpreise je Monat", Yes, Yes, "CC BY 4.0, auch gewerblich, mit Nennung.", "https://www.worldbank.org/ext/en/legal/terms-conditions/datasets", "The World Bank: Commodity Price Data (The Pink Sheet)", Read, "www.worldbank.org"),
        new("eia", "US-Energiebehörde (EIA)", "Lager an Öl und Gas", Yes, Yes, "Gemeinfrei, mit Nennung.", "https://www.eia.gov/about/copyrights_reuse.php", "U.S. Energy Information Administration", Read, "www.eia.gov"),
        new("fred", "FRED (Federal Reserve Bank of St. Louis)", "Zinsen, Inflation, Arbeitsmarkt, Öl- und Gaspreis", Yes, Yes,
            "Nur mit eigenem Schlüssel und nur Reihen von US-Behörden. Andere Reihen gehören Cboe, Nasdaq, Moody’s oder dem Währungsfonds und bleiben gesperrt.", "https://fred.stlouisfed.org/docs/api/terms_of_use.html",
            "This product uses the FRED® API but is not endorsed or certified by the Federal Reserve Bank of St. Louis.", Read, "api.stlouisfed.org"),
        new("fredcsv", "FRED ohne Schlüssel", "Dieselben Reihen, von der Website geladen", No, No, "Die Website schränkt automatisches Auslesen und Speichern ein.", "https://fred.stlouisfed.org/legal/terms/", null, Excerpt, "fred.stlouisfed.org"),
        new("ecb", "Europäische Zentralbank", "Wechselkurse, Stress im Finanzsystem, Mitteilungen", Yes, Yes, "Erlaubt mit Nennung und unverändert.", "https://www.ecb.europa.eu/services/using-our-site/disclaimer/html/index.en.html", "Source: ECB", Read, "data-api.ecb.europa.eu", "www.ecb.europa.eu"),
        new("fed", "US-Notenbank", "Risikoaufschlag bei Anleihen, Mitteilungen", Yes, Yes, "Gemeinfrei, mit Nennung.", "https://www.federalreserve.gov/disclaimer.htm", "Board of Governors of the Federal Reserve System", Read, "www.federalreserve.gov"),
        new("oecd", "OECD", "Konjunktur, Inflation und Zinsen der Länder", Yes, Yes, "CC BY 4.0 als Regel, auch gewerblich, mit Nennung. Rechte Dritter an einzelnen Reihen bleiben möglich.", "https://www.oecd.org/en/about/terms-conditions.html", "OECD, Key economic indicators", Excerpt, "sdmx.oecd.org"),
        new("usgov", "US-Behörden (SEC, CFTC, Finanzministerium, USDA)", "Zahlen einzelner Firmen, Terminmarkt, Auktionen, Ernten", Yes, Yes, "Werke von US-Bundesbehörden sind dort gemeinfrei. Die Seiten selbst wurden nicht einzeln gelesen.", null, "Name der Behörde", Open,
            "data.sec.gov", "www.sec.gov", "publicreporting.cftc.gov", "api.fiscaldata.treasury.gov", "apps.fas.usda.gov"),
        new("wikimedia", "Wikimedia", "Aufrufe des Artikels „Bitcoin“", Yes, Yes, "CC0, ohne Auflagen.", "https://wikimedia.org/api/rest_v1/", null, Excerpt, "wikimedia.org"),
        new("gpr", "Index für geopolitische Risiken (Caldara und Iacoviello)", "Kriegsdrohungen in Zeitungen", Unclear, Unclear, "Zur öffentlichen Anzeige nichts gefunden.", "https://www.matteoiacoviello.com/gpr.htm", "Dario Caldara und Matteo Iacoviello", Open, "www.matteoiacoviello.com"),
        new("gdelt", "GDELT", "Schlagzeilen", Unclear, Unclear, "Die Schlagzeilen gehören den Zeitungen.", "https://www.gdeltproject.org/about.html", "The GDELT Project", Open, "api.gdeltproject.org"),
        new("telegram", "Telegram", "Beiträge öffentlicher Kanäle", Unclear, Unclear, "Die Beiträge gehören den Kanälen.", null, null, Open, "t.me"),
        new("x", "X", "Beiträge ausgewählter Konten", No, No, "Nur mit dem eigenen Zugang für die eigene Ansicht.", null, null, Open, "api.x.com"),
        new("osm", "OpenStreetMap (name-suggestion-index)", "Namen von Läden im Finanzplan, liegen in der App", Yes, Yes, "BSD-Lizenz, der Hinweis liegt bei.", "https://github.com/osmlab/name-suggestion-index", "name-suggestion-index, BSD-3-Clause", Read),
    ];

    /// <summary>Reihen bei FRED, die von US-Behörden stammen. Nach dem Herausgeber eingeordnet, nicht je Reihe nachgelesen; was hier fehlt, gilt als geschützt.</summary>
    private static readonly HashSet<string> Official =
    [
        "A191RL1Q225SBEA", "GDP", "CP", "GFDEGDQ188S", "CPIAUCSL", "UNRATE", "PERMIT", "INDPRO", "M2SL", "WALCL", "WTREGEN", "RRPONTSYD", "DFEDTARU", "DTWEXBGS", "DEXTAUS", "DGS10", "GS10", "TB3MS", "DFII10",
        "DCOILBRENTEU", "DHHNGSP", "DRALACBS", "CORBLACBS", "DPSACBW027SBOG", "DRTSCILM", "NCBEILQ027S", "BOGZ1FL663067003Q", "BCNSDODNS", "CPF3M",
    ];

    private static readonly Dictionary<string, DataLicence> ByHost = All.SelectMany(l => l.Hosts.Select(h => (Host: h, Licence: l))).ToDictionary(x => x.Host, x => x.Licence, StringComparer.OrdinalIgnoreCase);

    /// <exception cref="InvalidOperationException">Die Quelle ist neu und ihre Bedingungen sind noch nicht eingetragen.</exception>
    public static DataLicence Of(Uri url) => ByHost.GetValueOrDefault(url.Host)
        ?? throw new InvalidOperationException($"Für {url.Host} fehlen die Bedingungen in DataLicences. Erst lesen, dann eintragen.");

    public static bool IsOfficial(string fredCode) => Official.Contains(fredCode);
}

/// <summary>Die Einstellung dieser Installation.</summary>
/// <param name="Granted">Quellen, für die der Betreiber einen eigenen Vertrag oder bezahlten Tarif hat.</param>
public sealed record LicencePolicy(DataUse Use, IReadOnlyCollection<string> Granted)
{
    public static readonly LicencePolicy Own = new(DataUse.Private, []);

    public bool Allows(DataLicence licence) => licence.For(Use) == Permission.Yes || Granted.Contains(licence.Id, StringComparer.OrdinalIgnoreCase);
    public bool AllowsFred(string code) => Use == DataUse.Private || DataLicences.IsOfficial(code);

    /// <exception cref="InvalidOperationException">Ein Tippfehler darf nie still als „privat“ oder „erlaubt“ durchgehen.</exception>
    public static LicencePolicy Parse(string? use, string? granted)
    {
        var parsed = string.IsNullOrWhiteSpace(use) ? DataUse.Private
            : Enum.TryParse<DataUse>(use, ignoreCase: true, out var u) && Enum.IsDefined(u) ? u
            : throw new InvalidOperationException($"Licences:Use kennt nur Private, Public und Commercial, nicht „{use}“.");
        string[] ids = [.. (granted ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
        if (ids.FirstOrDefault(i => !DataLicences.All.Any(l => l.Id.Equals(i, StringComparison.OrdinalIgnoreCase))) is { } unknown)
            throw new InvalidOperationException($"Licences:Granted nennt „{unknown}“, diese Quelle gibt es nicht.");
        return new(parsed, ids);
    }
}

/// <summary>Die Quelle erlaubt diese Art der Nutzung nicht. Für alle Aufrufer ein gewöhnlicher Ausfall, deshalb bleibt jede Seite benutzbar.</summary>
public sealed class LicenceException(DataLicence licence) : HttpRequestException($"{licence.Name} darf hier nicht öffentlich gezeigt werden.");
