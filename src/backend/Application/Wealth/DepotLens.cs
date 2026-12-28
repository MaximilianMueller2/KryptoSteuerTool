using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Assets;
using AssetClass = KryptoSteuer.Domain.Ledger.AssetClass;

namespace KryptoSteuer.Application.Wealth;

/// <summary>Ein Wertpapier im Depot.</summary>
/// <param name="Kind"><c>null</c> bei eigenen Einträgen, deren Art die App nicht kennt.</param>
public sealed record DepotItem(string Name, string? Isin, AssetClass? Kind, decimal? ValueEur);

/// <summary>Warum sich eine Position nicht aufschlüsseln lässt.</summary>
public enum DepotGap { NoPrice, Metal, Coin, Bond, UnknownIndex, NoFile, Derivative }

public sealed record DepotOther(string Name, decimal? ValueEur, DepotGap Why);
/// <summary>Über welche Position eine Firma im Depot steckt.</summary>
public sealed record DepotVia(string Name, decimal ValueEur);
/// <param name="Weight">Anteil am aufgeschlüsselten Teil in Prozent.</param>
public sealed record DepotFirm(string Name, string Country, string Sector, decimal ValueEur, double Weight, IReadOnlyList<DepotVia> Via);
/// <param name="Percent">So viel Prozent der beiden Fonds stecken in denselben Firmen mit gleichem Gewicht.</param>
public sealed record DepotOverlap(string First, string Second, double Percent);
/// <param name="Index">Index, nach dem der Fonds aufgeschlüsselt ist.</param>
public sealed record DepotFund(string Name, string Index, bool Exact, DateOnly Day);
/// <summary>Der Weltmarkt samt Schwellenländern zum Vergleich.</summary>
public sealed record DepotWorld(double Effective, IReadOnlyList<Share> Countries, IReadOnlyList<Share> Sectors);

/// <summary>Was über alle Wertpapiere zusammen wirklich im Depot steckt.</summary>
/// <param name="ValueEur">Alle Wertpapiere mit Kurs.</param>
/// <param name="AnalysedEur">Davon Aktien und Fonds, deren Firmen bekannt sind.</param>
/// <param name="Count">Zahl der Firmen.</param>
/// <param name="Effective">So viele gleich große Firmen wären genauso gestreut.</param>
public sealed record DepotView(
    decimal ValueEur, decimal AnalysedEur, int Count, double Effective, IReadOnlyList<DepotFirm> Firms, IReadOnlyList<Share> Countries, IReadOnlyList<Share> Sectors, DepotWorld? World,
    IReadOnlyList<DepotOverlap> Overlaps, IReadOnlyList<DepotFund> Funds, IReadOnlyList<DepotOther> Others);

/// <summary>Blick durch die Fonds: rechnet Firmen, Länder und Branchen über alle Wertpapiere zusammen. Reine Anzeige.</summary>
public static partial class DepotLens
{
    private const int Shown = 15, Pairs = 5;
    /// <summary>Darunter ist eine Überschneidung nicht der Rede wert.</summary>
    private const double LeastOverlap = 25;
    private const string Unknown = "Unbekannt";

    [GeneratedRegex(@"\b(physical|xetra-gold|euwax|etc)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Bars();
    [GeneratedRegex(@"\b(gold|silver|silber|platinum|platin|palladium|precious metals)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Metals();
    [GeneratedRegex(@"\b(bonds?|treasury|treasuries|government|govt|corporate|aggregate|overnight|money market|geldmarkt|anleihen?|€str|floating rate)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Bonds();

    private readonly record struct FirmKey(string Name, string Country);
    private sealed record Firm(string Name, string Country, string Sector);

    /// <returns><c>null</c>, wenn es keine Wertpapiere gibt.</returns>
    public static DepotView? Look(IReadOnlyList<DepotItem> items, IReadOnlyDictionary<string, FundReport> reports)
    {
        if (items.Count == 0) return null;
        // Dasselbe Papier in mehreren Depots ist eine Position.
        var positions = items.GroupBy(i => i.Isin ?? i.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First() with { ValueEur = g.Any(i => i.ValueEur is null) ? null : g.Sum(i => i.ValueEur) }).OrderByDescending(i => i.ValueEur ?? decimal.MaxValue).ToArray();
        var firms = new Dictionary<FirmKey, (Firm Firm, List<DepotVia> Via)>();
        var (funds, others) = (new List<DepotFund>(), new List<DepotOther>());
        var inside = new List<(string Name, Dictionary<FirmKey, double> Parts)>();
        var known = new Lazy<ILookup<string, (FirmKey Key, Firm Firm)>>(() => KnownFirms(reports.Values));

        void Put(FirmKey key, Firm firm, string via, decimal value)
        {
            if (!firms.TryGetValue(key, out var entry)) firms[key] = entry = (firm, []);
            entry.Via.Add(new(via, value));
        }

        foreach (var p in positions)
        {
            if (GapOf(p) is { } gap) others.Add(new(p.Name, p.ValueEur, gap));
            else if (p.Kind is not AssetClass.Stock && FundIndexes.Of(p.Name) is { } match)
            {
                var rows = reports.GetValueOrDefault(match.Fund)?.Holdings.Where(h => h.Weight > 0 && (match.Sector is null || h.Sector == match.Sector)).ToArray() ?? [];
                if (rows.Length == 0)
                {
                    others.Add(new(p.Name, p.ValueEur, DepotGap.NoFile));
                    continue;
                }

                funds.Add(new(p.Name, match.Sector is null ? match.Index : $"{match.Index}, nur {GermanNames.Sector(match.Sector)}", match.Exact, reports[match.Fund].Day));
                var (sum, parts) = (rows.Sum(h => h.Weight), new Dictionary<FirmKey, double>());
                foreach (var g in rows.GroupBy(KeyOf))
                {
                    var share = g.Sum(h => h.Weight) / sum;
                    parts[g.Key] = (double)share;
                    Put(g.Key, FirmOf(g.First()), p.Name, share * p.ValueEur!.Value);
                }

                inside.Add((p.Name, parts));
            }
            else if (p.Kind is AssetClass.Stock || p.Kind is null && Find(p, known.Value) is not null)
            {
                var (key, firm) = Find(p, known.Value) ?? (new FirmKey(Normal(p.Name), LandOf(p.Isin)), new Firm(p.Name, LandOf(p.Isin), Unknown));
                Put(key, firm, p.Name, p.ValueEur!.Value);
            }
            else others.Add(new(p.Name, p.ValueEur, DepotGap.UnknownIndex));
        }

        var total = firms.Values.Sum(f => f.Via.Sum(v => v.ValueEur));
        var all = firms.Values.Select(f => (f.Firm, Value: f.Via.Sum(v => v.ValueEur), f.Via)).OrderByDescending(f => f.Value).ToArray();
        double Part(decimal value) => total == 0 ? 0 : (double)(value / total) * 100;
        Share[] Groups(Func<Firm, string> of) => [.. all.GroupBy(f => of(f.Firm)).Select(g => new Share(g.Key, Math.Round(Part(g.Sum(f => f.Value)), 1))).OrderByDescending(s => s.Weight)];
        return new(
            positions.Sum(p => p.ValueEur ?? 0), total, all.Length, EffectiveOf(all.Select(f => Part(f.Value))),
            [.. all.Take(Shown).Select(f => new DepotFirm(f.Firm.Name, f.Firm.Country, f.Firm.Sector, Math.Round(f.Value, 2), Math.Round(Part(f.Value), 1), [.. f.Via.OrderByDescending(v => v.ValueEur).Select(v => v with { ValueEur = Math.Round(v.ValueEur, 2) })]))],
            Groups(f => f.Country), Groups(f => f.Sector), WorldOf(reports.GetValueOrDefault(FundIndexes.AllWorld)), OverlapsOf(inside), funds, others);
    }

    private static DepotGap? GapOf(DepotItem p) =>
        p.ValueEur is null ? DepotGap.NoPrice
        : p.Kind is AssetClass.Derivative ? DepotGap.Derivative
        : p.Kind is AssetClass.Stock ? null
        : CoinProducts.CoinOf(p.Name) is not null ? DepotGap.Coin
        : Metals().IsMatch(p.Name) && Bars().IsMatch(p.Name) ? DepotGap.Metal
        : Bonds().IsMatch(p.Name) ? DepotGap.Bond : null;

    private static double EffectiveOf(IEnumerable<double> percents) => percents.Sum(p => p / 100 * (p / 100)) is > 0 and var sum ? Math.Round(1 / sum, 1) : 0;

    private static DepotWorld? WorldOf(FundReport? report)
    {
        var rows = report?.Holdings.Where(h => h.Weight > 0).ToArray() ?? [];
        if (rows.Length == 0) return null;
        var sum = rows.Sum(h => h.Weight);
        double Part(IEnumerable<FundHolding> of) => (double)(of.Sum(h => h.Weight) / sum) * 100;
        Share[] Groups(Func<FundHolding, string> of) => [.. rows.GroupBy(of).Select(g => new Share(g.Key, Math.Round(Part(g), 1))).OrderByDescending(s => s.Weight)];
        return new(EffectiveOf(rows.GroupBy(KeyOf).Select(Part)), Groups(h => GermanNames.Country(h.Location)), Groups(h => GermanNames.Sector(h.Sector)));
    }

    private static DepotOverlap[] OverlapsOf(List<(string Name, Dictionary<FirmKey, double> Parts)> funds) =>
        [.. funds.SelectMany((a, i) => funds.Skip(i + 1).Select(b => new DepotOverlap(a.Name, b.Name, Math.Round(a.Parts.Sum(p => Math.Min(p.Value, b.Parts.GetValueOrDefault(p.Key))) * 100))))
            .Where(o => o.Percent >= LeastOverlap).OrderByDescending(o => o.Percent).Take(Pairs)];

    private static FirmKey KeyOf(FundHolding h) => new(Normal(h.Name), GermanNames.Country(h.Location));
    private static Firm FirmOf(FundHolding h) => new(CompanyNames.Nice(CompanyNames.Issuer(h.Name)), GermanNames.Country(h.Location), GermanNames.Sector(h.Sector));

    private static ILookup<string, (FirmKey Key, Firm Firm)> KnownFirms(IEnumerable<FundReport> reports) =>
        reports.SelectMany(r => r.Holdings).DistinctBy(KeyOf).Select(h => (Key: KeyOf(h), Firm: FirmOf(h))).ToLookup(f => f.Key.Name, StringComparer.Ordinal);

    /// <summary>Sucht eine Einzelaktie unter allen Firmen der Fondsdateien; bei gleichen Namen entscheidet das Land der ISIN.</summary>
    private static (FirmKey Key, Firm Firm)? Find(DepotItem p, ILookup<string, (FirmKey Key, Firm Firm)> known)
    {
        var name = Normal(p.Name);
        if (name.Length == 0) return null;
        var hits = known[Short.GetValueOrDefault(name, name)].ToArray();
        // „LVMH“ heißt in der Datei „LVMH MOET HENNESSY …“; nur eindeutige Anfänge zählen.
        if (hits.Length == 0) hits = [.. known.Where(g => g.Key.StartsWith(name + " ", StringComparison.Ordinal)).SelectMany(g => g).Take(2)];
        if (hits.Length == 1) return hits[0];
        return hits.Where(h => h.Key.Country == LandOf(p.Isin)).Take(2).ToArray() is [var only] ? only : null;
    }

    /// <summary>Gebräuchliche Namen, die in den Fondsdateien ausgeschrieben sind.</summary>
    private static readonly Dictionary<string, string> Short = new()
    {
        ["TSMC"] = "TAIWAN SEMICONDUCTOR MANUFACTURING", ["BMW"] = "BAYERISCHE MOTOREN WERKE", ["MUENCHENER RUECK"] = "MUENCHENER RUECKVERSICHERUNGS GESE", ["MUNICH RE"] = "MUENCHENER RUECKVERSICHERUNGS GESE", ["GOOGLE"] = "ALPHABET", ["FACEBOOK"] = "META PLATFORMS",
    };

    private static readonly HashSet<string> Tail =
        ["COM", "KGAA", "CO", "INC", "CORP", "CORPORATION", "COMPANY", "LTD", "LIMITED", "PLC", "AG", "SA", "NV", "SE", "SPA", "AB", "ASA", "ADR", "ADS", "GDR", "REG", "SHS", "CLASS", "A", "B", "C", "N", "VZ", "ST", "PREF", "PRF", "PS", "PAR", "ORD", "HOLDING", "HOLDINGS", "GROUP", "THE"];

    /// <summary>Name in Großbuchstaben ohne Zeichen, Umlaute und Rechtsform.</summary>
    private static string Normal(string name)
    {
        var text = name.ToUpperInvariant().Replace("Ä", "AE").Replace("Ö", "OE").Replace("Ü", "UE").Normalize(NormalizationForm.FormD);
        var clean = new StringBuilder(text.Length);
        foreach (var c in text)
            if (char.IsLetterOrDigit(c)) clean.Append(c);
            else if (c is not '\'' && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) clean.Append(' ');
        var words = clean.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && Tail.Contains(words[^1])) words.RemoveAt(words.Count - 1);
        return string.Join(' ', words);
    }

    /// <summary>Land der ISIN. Steueroasen und Irland fehlen mit Absicht: Dort sitzen viele Firmen nur auf dem Papier.</summary>
    private static readonly Dictionary<string, string> Lands = new()
    {
        ["US"] = "USA", ["DE"] = "Deutschland", ["FR"] = "Frankreich", ["GB"] = "Großbritannien", ["CH"] = "Schweiz", ["NL"] = "Niederlande", ["IT"] = "Italien", ["ES"] = "Spanien", ["SE"] = "Schweden", ["DK"] = "Dänemark", ["NO"] = "Norwegen",
        ["FI"] = "Finnland", ["BE"] = "Belgien", ["AT"] = "Österreich", ["PT"] = "Portugal", ["PL"] = "Polen", ["JP"] = "Japan", ["CN"] = "China", ["TW"] = "Taiwan", ["KR"] = "Südkorea", ["HK"] = "Hongkong", ["AU"] = "Australien", ["CA"] = "Kanada",
        ["BR"] = "Brasilien", ["ZA"] = "Südafrika", ["IL"] = "Israel", ["SG"] = "Singapur", ["IN"] = "Indien", ["MX"] = "Mexiko",
    };

    private static string LandOf(string? isin) => isin is { Length: >= 2 } ? Lands.GetValueOrDefault(isin[..2].ToUpperInvariant(), Unknown) : Unknown;
}
