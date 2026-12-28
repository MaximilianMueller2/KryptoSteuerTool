using System.Globalization;
using System.Text;
using KryptoSteuer.Application.Assets;

namespace KryptoSteuer.Application.Equities;

/// <summary>Eine Aktie aus den Fondsdateien.</summary>
/// <param name="Id">Teil der Adresse, z. B. <c>apple</c> oder <c>sap-deutschland</c>.</param>
/// <param name="FullName">Name wie in der Fondsdatei.</param>
/// <param name="American">Das Kürzel gilt an einer US-Börse.</param>
/// <param name="Weight">Anteil am Weltindex in Prozent, <c>null</c>, wenn die Aktie dort fehlt.</param>
public sealed record EquityRef(string Id, string Name, string FullName, string Ticker, bool American, string Country, string Sector, double? Weight, decimal? PriceUsd, DateOnly Day);

/// <summary>Alle Aktien, die in einer der Fondsdateien stehen. Reine Funktion.</summary>
public static class EquityDirectory
{
    /// <summary>Fonds, die nur an US-Börsen gehandelte Aktien halten.</summary>
    private static readonly string[] AmericanFunds = ["ivv", "iwm", "iqq"];
    private const string World = Wealth.FundIndexes.AllWorld;

    public static string IdOf(string name, string country)
    {
        var id = Slug(CompanyNames.Nice(CompanyNames.Issuer(name)));
        return country == "USA" ? id : $"{id}-{Slug(country)}";
    }

    private static string Slug(string text)
    {
        var plain = text.ToLowerInvariant().Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss").Normalize(NormalizationForm.FormD);
        var slug = new StringBuilder(plain.Length);
        foreach (var c in plain)
            if (char.IsAsciiLetterOrDigit(c)) slug.Append(c);
            else if (c is not ('\'' or '’') && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        return slug.ToString().TrimEnd('-');
    }

    /// <returns>Größte zuerst.</returns>
    public static IReadOnlyList<EquityRef> Build(IEnumerable<FundReport> reports) =>
    [
        .. reports.SelectMany(r => r.Holdings.Where(h => h.Weight > 0).Select(h => (r.Fund, r.Day, Holding: h, Id: IdOf(h.Name, GermanNames.Country(h.Location))))).Where(x => x.Id.Length > 0).GroupBy(x => x.Id).Select(g =>
        {
            // Bei mehreren Aktiengattungen steht die größte für das Unternehmen; ein US-Kürzel findet die Pflichtmeldungen am sichersten.
            var main = g.OrderByDescending(x => AmericanFunds.Contains(x.Fund)).ThenByDescending(x => x.Fund == World).ThenByDescending(x => x.Holding.Weight).First();
            var world = g.Where(x => x.Fund == World).ToArray();
            return new EquityRef(g.Key, CompanyNames.Nice(CompanyNames.Issuer(main.Holding.Name)), main.Holding.Name, main.Holding.Ticker, AmericanFunds.Contains(main.Fund), GermanNames.Country(main.Holding.Location), GermanNames.Sector(main.Holding.Sector),
                world.Length == 0 ? null : (double)world.Sum(x => x.Holding.Weight), main.Holding.Price, main.Day);
        }).OrderByDescending(e => e.Weight ?? 0).ThenBy(e => e.Name, StringComparer.Ordinal),
    ];

    /// <summary>Tageskurse eines Fonds je Aktie, um sie aufzuzeichnen.</summary>
    public static IReadOnlyDictionary<string, decimal> ClosesOf(FundReport report) =>
        report.Holdings.Where(h => h is { Weight: > 0, Price: > 0 }).GroupBy(h => IdOf(h.Name, GermanNames.Country(h.Location))).Where(g => g.Key.Length > 0).ToDictionary(g => g.Key, g => g.MaxBy(h => h.Weight)!.Price!.Value);

    /// <summary>Kürzel genau, dann Anfang des Namens, dann irgendwo im Namen; bei Gleichstand die größere.</summary>
    public static IReadOnlyList<EquityRef> Search(IReadOnlyList<EquityRef> all, string? query, int limit)
    {
        var (text, slug) = (query?.Trim() ?? "", Slug(query ?? ""));
        if (slug.Length == 0) return [.. all.Take(limit)];
        int Rank(EquityRef e) => e.Ticker.Equals(text, StringComparison.OrdinalIgnoreCase) ? 0 : e.Id.StartsWith(slug, StringComparison.Ordinal) ? 1 : $"-{e.Id}".Contains($"-{slug}", StringComparison.Ordinal) ? 2 : e.Id.Contains(slug, StringComparison.Ordinal) ? 3 : 4;
        return [.. all.Select(e => (Equity: e, Rank: Rank(e))).Where(x => x.Rank < 4).OrderBy(x => x.Rank).Select(x => x.Equity).Take(limit)];
    }
}
