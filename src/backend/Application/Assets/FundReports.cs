using System.Globalization;

namespace KryptoSteuer.Application.Assets;

/// <summary>Eine Aktie in einem Fonds.</summary>
/// <param name="Weight">Anteil am Fonds in Prozent.</param>
/// <param name="Price">Kurs in US-Dollar laut Fondsdatei.</param>
public sealed record FundHolding(string Ticker, string Name, string Sector, string Location, decimal Weight, decimal? Price);

/// <summary>Was ein Fonds an einem Tag hält, größter Wert zuerst; nur Aktien, ohne Bargeld und Terminkontrakte.</summary>
public sealed record FundReport(string Fund, DateOnly Day, IReadOnlyList<FundHolding> Holdings);

/// <summary>Port: jeweils letzte bekannte Zusammensetzung der Fonds.</summary>
public interface IFundReportStore
{
    Task<FundReport?> LoadAsync(string fund, CancellationToken cancellationToken);

    /// <summary>Mehrere Fonds mit einer Abfrage, in der gefragten Reihenfolge; nicht gespeicherte fehlen.</summary>
    Task<IReadOnlyList<FundReport>> LoadAsync(IReadOnlyCollection<string> all, CancellationToken cancellationToken);

    Task SaveAsync(FundReport report, CancellationToken cancellationToken);
}

/// <param name="Weight">Anteil in Prozent.</param>
public sealed record Share(string Name, double Weight);

/// <summary>Zusammensetzung eines Markts zum Anzeigen.</summary>
/// <param name="Count">Zahl der Aktien.</param>
/// <param name="Effective">So viele gleich große Aktien würden sich nach Gewichten genauso verhalten.</param>
/// <param name="Top">Anteil der zehn größten in Prozent.</param>
/// <param name="Countries">Leer, wenn alle aus einem Land kommen.</param>
public sealed record Composition(DateOnly Day, int Count, double Effective, double Top, IReadOnlyList<Share> Largest, IReadOnlyList<Share> Sectors, IReadOnlyList<Share> Countries);

public static class Compositions
{
    private const int Shown = 10;

    /// <summary>Ab so viel Prozent gehört ein zweites Land zum Bild; einzelne Firmen mit Sitz im Ausland zählen nicht.</summary>
    private const double Foreign = 15;

    public static Composition? Of(FundReport? report)
    {
        var rows = report?.Holdings.Where(h => h.Weight > 0).ToArray() ?? [];
        var sum = (double)rows.Sum(h => h.Weight);
        if (sum <= 0) return null;
        double Part(decimal weight) => (double)weight / sum * 100;
        // Mehrere Aktiengattungen gehören zu einem Unternehmen, etwa die beiden von Alphabet.
        var firms = rows.GroupBy(h => CompanyNames.Issuer(h.Name)).Select(g => (Name: CompanyNames.Nice(g.Key), Weight: Part(g.Sum(h => h.Weight)))).OrderByDescending(f => f.Weight).ToArray();
        Share[] Groups(Func<FundHolding, string> of) => [.. rows.GroupBy(of).Select(g => new Share(g.Key, Math.Round(Part(g.Sum(h => h.Weight)), 1))).OrderByDescending(s => s.Weight)];
        var countries = Groups(h => GermanNames.Country(h.Location));
        return new(report!.Day, firms.Length, Math.Round(1 / firms.Sum(f => f.Weight / 100 * (f.Weight / 100)), 1), Math.Round(firms.Take(Shown).Sum(f => f.Weight), 1),
            [.. firms.Take(Shown).Select(f => new Share(f.Name, Math.Round(f.Weight, 1)))], Groups(h => GermanNames.Sector(h.Sector)), countries.Skip(1).Sum(c => c.Weight) >= Foreign ? countries : []);
    }
}

/// <summary>Macht aus „BANK OF AMERICA CORP“ einen lesbaren Namen.</summary>
public static class CompanyNames
{
    private static readonly HashSet<string> Short = ["BASF", "ASML", "HSBC", "LVMH", "TSMC", "ENEL"];
    private static readonly HashSet<string> Words = ["AND", "THE", "OF", "NEW", "AIR", "OIL", "GAS", "DE", "LA", "DI", "BAY", "RED", "SUN", "ONE", "ELI", "SEA", "FOR", "CAR", "HON", "HAI", "AN", "CO"];
    /// <summary>Angaben zu Aktiengattung und Rechtsform am Ende des Namens.</summary>
    private static readonly HashSet<string> Kinds =
        ["N", "REG", "PRF", "PREF", "PRE", "PS", "PAR", "A", "B", "C", "H", "SHS", "ADR", "ADS", "GDR", "LTD", "CORP", "INC", "PLC", "AG", "SA", "NV", "SE", "SPA", "AB", "CO", "SER", "CLASS", "ORD", "NON", "VOTING", "PREFERENCE"];

    /// <summary>Große Werte, deren Name in den Dateien abgeschnitten oder ohne Umlaute steht.</summary>
    private static readonly Dictionary<string, string> Known = new()
    {
        ["MUENCHENER RUECKVERSICHERUNGS-GESE"] = "Münchener Rück", ["DEUTSCHE BOERSE"] = "Deutsche Börse", ["NESTLE"] = "Nestlé", ["TAIWAN SEMICONDUCTOR MANUFACTURING"] = "TSMC", ["INDUSTRIAL AND COMMERCIAL BANK OF"] = "ICBC",
        ["PING AN INSURANCE (GROUP) CO OF CH"] = "Ping An", ["ASTRAZENECA"] = "AstraZeneca", ["AIRBUS GROUP"] = "Airbus", ["SOFTBANK GROUP"] = "SoftBank Group", ["MEDIATEK"] = "MediaTek", ["ICICI BANK"] = "ICICI Bank", ["NETEASE"] = "NetEase", ["JPMORGAN CHASE &"] = "JPMorgan Chase",
    };

    /// <summary>Name ohne Aktiengattung und Rechtsform.</summary>
    public static string Issuer(string name)
    {
        var words = name.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && Kinds.Contains(words[^1])) words.RemoveAt(words.Count - 1);
        return string.Join(' ', words);
    }

    public static string Nice(string issuer) => Known.GetValueOrDefault(issuer) ?? string.Join(' ', issuer.Split(' ').Select((w, i) => Word(w, i == 0))).Replace(".Com", ".com", StringComparison.Ordinal).TrimEnd(' ', '&');

    private static string Word(string word, bool first)
    {
        if (Short.Contains(word) || !word.Any(c => "AEIOUY".Contains(c)) || word.Length <= 3 && !Words.Contains(word)) return word;
        if (!first && word is ("AND" or "OF" or "DE" or "LA" or "DI" or "THE" or "FOR")) return word.ToLowerInvariant();
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(word.ToLowerInvariant());
    }
}

/// <summary>Deutsche Namen für Branchen und Länder der Fondsdateien; Unbekanntes bleibt, wie es dort steht.</summary>
public static class GermanNames
{
    private static readonly Dictionary<string, string> Sectors = new()
    {
        ["Information Technology"] = "Technologie", ["Financials"] = "Banken und Versicherer", ["Industrials"] = "Industrie", ["Communication"] = "Medien und Telefon", ["Communication Services"] = "Medien und Telefon",
        ["Consumer Discretionary"] = "Autos, Handel, Freizeit", ["Consumer Staples"] = "Lebensmittel und Alltag", ["Health Care"] = "Gesundheit", ["Materials"] = "Rohstoffe und Chemie", ["Energy"] = "Energie", ["Utilities"] = "Strom und Wasser",
        ["Real Estate"] = "Immobilien",
    };

    private static readonly Dictionary<string, string> CountryNames = new()
    {
        ["United States"] = "USA", ["Canada"] = "Kanada", ["Germany"] = "Deutschland", ["France"] = "Frankreich", ["United Kingdom"] = "Großbritannien", ["Switzerland"] = "Schweiz", ["Netherlands"] = "Niederlande", ["Italy"] = "Italien",
        ["Spain"] = "Spanien", ["Sweden"] = "Schweden", ["Denmark"] = "Dänemark", ["Norway"] = "Norwegen", ["Finland"] = "Finnland", ["Belgium"] = "Belgien", ["Austria"] = "Österreich", ["Ireland"] = "Irland", ["Portugal"] = "Portugal",
        ["Poland"] = "Polen", ["Greece"] = "Griechenland", ["Turkey"] = "Türkei", ["Hungary"] = "Ungarn", ["Czech Republic"] = "Tschechien", ["Israel"] = "Israel", ["Japan"] = "Japan", ["China"] = "China", ["India"] = "Indien",
        ["Taiwan"] = "Taiwan", ["Korea (South)"] = "Südkorea", ["South Korea"] = "Südkorea", ["Hong Kong"] = "Hongkong", ["Singapore"] = "Singapur", ["Australia"] = "Australien", ["New Zealand"] = "Neuseeland", ["Brazil"] = "Brasilien",
        ["Mexico"] = "Mexiko", ["South Africa"] = "Südafrika", ["Saudi Arabia"] = "Saudi-Arabien", ["United Arab Emirates"] = "Vereinigte Arabische Emirate", ["Kuwait"] = "Kuwait", ["Qatar"] = "Katar", ["Indonesia"] = "Indonesien",
        ["Thailand"] = "Thailand", ["Malaysia"] = "Malaysia", ["Philippines"] = "Philippinen", ["Chile"] = "Chile", ["Colombia"] = "Kolumbien", ["Peru"] = "Peru", ["Egypt"] = "Ägypten",
    };

    public static string Sector(string name) => Sectors.GetValueOrDefault(name, "Sonstiges");
    public static string Country(string name) => CountryNames.GetValueOrDefault(name, name);
}
