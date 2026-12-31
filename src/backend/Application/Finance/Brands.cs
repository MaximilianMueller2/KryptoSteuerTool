using System.Collections.Frozen;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Marken mit ihrer Branche, erzeugt aus einer offenen Datenbank: rund 2.500 in Deutschland (<c>brands.txt</c>) und 15.000 in allen übrigen Ländern (<c>brands-world.txt</c>). So erkennt die App Läden, ohne einen Namen nach außen zu geben. Eigene Listen in <see cref="Categorizer"/> gehen vor.
/// </summary>
internal static class Brands
{
    private static readonly Lazy<FrozenDictionary<string, PaymentCategory>> Known = new(() => Read("brands.txt"));
    /// <summary>Marken anderer Länder; erst gelesen, wenn eine gebraucht wird.</summary>
    private static readonly Lazy<FrozenDictionary<string, PaymentCategory>> World = new(() => Read("brands-world.txt"));

    /// <summary>Marken, die auch Nachnamen, Vornamen oder gewöhnliche Wörter sind. Sie gelten nur, wenn sonst nichts dabeisteht: „Adler Reinigung“ ist kein Modehaus.</summary>
    private static readonly FrozenSet<string> NotAlone = new[]
    {
        "ADLER", "ADMIRAL", "AGATHA", "ALLIANCE", "ALPINE", "ARABICA", "ARMBRUSTER", "BACHMEIER", "BARBAROSSA", "BARNES", "BENCH", "BONITA", "BONJOUR", "BOSCO", "BUDGET", "CANALI", "CAPPUCCINO", "CASINO", "CATALONIA", "CECIL", "CELINE", "CHAMPION", "CHANGE",
        "CHRIST", "CLASSIC", "CLOSED", "COACH", "COLES", "COLUMBIA", "COMBI", "COMMA", "CONCORDIA", "COSTA", "CURVES", "DEFENDER", "DELTA", "DIESEL", "DISCOVERY", "DOLLAR", "DREISSIG", "ELECTRA", "ENTERPRISE", "ETERNA", "FINKBEINER", "GABOR", "GENESIS", "GIANT", "GOEING", "GRANIT",
        "HABITAT", "HAMMER", "HEINEMANN", "HELBING", "HELVETIA", "HERTZ", "HOYER", "IMMERGRUEN", "INFINITI", "JACKS", "JAGUAR", "JOKERS", "JUNGE", "KAISERS", "KIESER", "KOENIG", "KOHLER", "KOLLS", "LAWSON", "LEIFERT", "LINCOLN", "LOGIS", "LOTUS", "MANGO", "MARATHON",
        "MARTENS", "MELIA", "MIDAS", "MIKEL", "MILLENNIUM", "MUELLER", "MUSTANG", "NEUHAUS", "NOBIS", "NORMA", "NUERNBERGER", "OFFICE", "OMEGA", "ORCHESTRA", "ORION", "OSTERMANN", "OUTFIT", "PALMERS", "PANDORA", "PAPPERT", "PAPRIKA", "PERSONA", "PICARD", "PICTURE",
        "POLARIS", "PORTA", "PULLMAN", "PUSTET", "QUICKLY", "RAINBOW", "RELAY", "RENAISSANCE", "REPLAY", "RESERVED", "ROLLER", "ROOTS", "RUPPRECHT", "RUPRECHT", "SALAMANDER", "SALSA", "SATURN", "SCHAPER", "SELECTED", "SMART", "SONIC", "SPECIALIZED", "SPRINGFIELD", "SPRINT",
        "STADIUM", "STADLER", "STEISKAL", "STELLA", "STORCK", "TEUFEL", "TIFFANY", "TIGER", "TRIBE", "TUDOR", "UNBOUND", "VALENTINO", "VITALIA", "WATSONS", "WEEKDAY", "WESTFALEN", "WUENSCHE", "YOURS", "ZENITH", "ZURICH",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <param name="key">Kennung des Ladens ohne Filialnummer und Rechtsform.</param>
    /// <param name="business">Sicher ein Unternehmen, etwa eine Kartenzahlung. Sonst muss der ganze Name passen, denn dahinter kann ein Mensch stehen.</param>
    public static PaymentCategory? Find(string key, bool business)
    {
        if (Known.Value.TryGetValue(key, out var whole)) return whole;
        if (!business) return null;
        var names = Known.Value.GetAlternateLookup<ReadOnlySpan<char>>();
        // Der längste Anfang sagt am meisten; dahinter stehen Ort oder Straße.
        for (var end = key.LastIndexOf(' '); end > 0; end = key.LastIndexOf(' ', end - 1))
            if (names.TryGetValue(key.AsSpan(0, end), out var start) && (key.IndexOf(' ') < end || (end >= 5 && !NotAlone.Contains(key[..end])))) return start;
        // Unter so vielen Namen ist ein kurzer schnell ein Zufall: Mit Ort oder Straße dahinter zählen nur mehrere Wörter.
        if (World.Value.TryGetValue(key, out whole)) return whole;
        names = World.Value.GetAlternateLookup<ReadOnlySpan<char>>();
        for (var end = key.LastIndexOf(' '); end > 0 && key.IndexOf(' ') < end; end = key.LastIndexOf(' ', end - 1))
            if (names.TryGetValue(key.AsSpan(0, end), out var start)) return start;
        return null;
    }

    /// <summary>Alle Wörter der deutschen Liste, um unleserliche Umlaute zu ergänzen.</summary>
    public static IEnumerable<string> Words => Known.Value.Keys.SelectMany(k => k.Split(' '));

    private static FrozenDictionary<string, PaymentCategory> Read(string file)
    {
        using var reader = new StreamReader(typeof(Brands).Assembly.GetManifestResourceStream($"KryptoSteuer.Application.Finance.{file}")!);
        var all = new Dictionary<string, PaymentCategory>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var parts = line.Split('|');
            foreach (var name in parts.Skip(1).Where(n => n.Length > 0)) all.TryAdd(Merchants.KeyOf(name) ?? name, Enum.Parse<PaymentCategory>(parts[0]));
        }
        return all.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
