using System.Text.Json;

namespace KryptoSteuer.Application.Assets;

public sealed record ProfileSource(string Title, string Url);

/// <summary>Von Hand geschriebener Steckbrief eines Aktienmarkts oder Rohstoffs. Laufende Zahlen stehen in <see cref="AssetStory"/>.</summary>
/// <param name="What">Was man kauft oder wofür der Rohstoff gebraucht wird.</param>
/// <param name="Now">Was gerade wichtig ist, mit Zahlen aus den Quellen.</param>
/// <param name="Helps">Was den Kurs meist stützt.</param>
/// <param name="Hurts">Was ihn meist drückt.</param>
/// <param name="Hold">Nur bei Rohstoffen: wie man sie halten kann.</param>
/// <param name="AsOf">Stand der Recherche.</param>
public sealed record AssetProfile(string Id, string What, string Now, IReadOnlyList<string> Helps, IReadOnlyList<string> Hurts, string? Hold, IReadOnlyList<ProfileSource> Sources, DateOnly AsOf);

/// <summary>Alle Steckbriefe; sie liegen als JSON in <c>Assets/Profiles</c> und sind einmal im Jahr zu prüfen.</summary>
public static class AssetProfiles
{
    private const string Folder = "KryptoSteuer.Application.Assets.Profiles.";
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web);

    private static readonly Lazy<Dictionary<string, AssetProfile>> Stored = new(() =>
    {
        var assembly = typeof(AssetProfiles).Assembly;
        return assembly.GetManifestResourceNames().Where(n => n.StartsWith(Folder, StringComparison.Ordinal)).SelectMany(name =>
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            return JsonSerializer.Deserialize<AssetProfile[]>(stream, Format)!;
        }).ToDictionary(p => p.Id, StringComparer.Ordinal);
    });

    public static IReadOnlyCollection<AssetProfile> All => Stored.Value.Values;

    public static AssetProfile? Of(string id) => Stored.Value.GetValueOrDefault(id);
}
