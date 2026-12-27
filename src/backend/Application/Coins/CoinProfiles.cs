using System.Text.Json;
using System.Text.Json.Serialization;

namespace KryptoSteuer.Application.Coins;

/// <summary>Wofür ein Coin da ist.</summary>
public enum CoinGroup { Money, Platform, Finance, Infrastructure, Meme, Stable }

/// <summary>Was die Steckbriefe einstufen, in der Reihenfolge der Anzeige; der Maßstab steht in <c>docs/15-coins.md</c>.</summary>
public enum CoinAspect { Use, Economy, Speed, Security, Uptime, Quantum, Established }

/// <param name="Value">1 (schwach) bis 5 (stark); <c>null</c>, wenn dazu keine belastbare Quelle vorliegt.</param>
public sealed record CoinScore(CoinAspect Aspect, int? Value, string Why);

public sealed record CoinSource(string Title, string Url);

/// <summary>Von Hand geschriebener Steckbrief eines Coins. Zahlen, die sich laufend ändern (Kurs, Größe, Menge), stehen in <see cref="CoinFacts"/>.</summary>
/// <param name="Id">Name des Coins bei CoinGecko.</param>
/// <param name="Aliases">Frühere Kürzel, z. B. FTM für S.</param>
/// <param name="Improve">Was besser werden müsste.</param>
/// <param name="AsOf">Stand der Recherche.</param>
public sealed record CoinProfile(
    string Symbol, string Id, string Name, IReadOnlyList<string> Aliases, CoinGroup Group, int Since, string Summary, string What, string Who, string Vision, string World,
    string Now, string Next, string Improve, IReadOnlyList<string> Strengths, IReadOnlyList<string> Risks, IReadOnlyList<CoinScore> Scores, IReadOnlyList<CoinSource> Sources, DateOnly AsOf);

/// <summary>Alle Steckbriefe; sie liegen als JSON je Gruppe in <c>Coins/Profiles</c> und werden mit der App ausgeliefert.</summary>
public static class CoinProfiles
{
    private const string Folder = "KryptoSteuer.Application.Coins.Profiles.";
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private static readonly Lazy<IReadOnlyList<CoinProfile>> Stored = new(() =>
    {
        var assembly = typeof(CoinProfiles).Assembly;
        return [.. assembly.GetManifestResourceNames().Where(n => n.StartsWith(Folder, StringComparison.Ordinal)).Order(StringComparer.Ordinal).SelectMany(name =>
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            return JsonSerializer.Deserialize<CoinProfile[]>(stream, Format)!;
        })];
    });

    private static readonly Lazy<Dictionary<string, CoinProfile>> BySymbol = new(() =>
        Stored.Value.SelectMany(p => p.Aliases.Append(p.Symbol).Select(s => (s, p))).ToDictionary(x => x.s, x => x.p, StringComparer.OrdinalIgnoreCase));

    public static IReadOnlyList<CoinProfile> All => Stored.Value;

    public static CoinProfile? Of(string symbol) => BySymbol.Value.GetValueOrDefault(symbol);
}
