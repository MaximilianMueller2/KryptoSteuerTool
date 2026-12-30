using System.Collections.Frozen;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Rund 2.500 Marken mit ihrer Branche, mitgeliefert in <c>brands.txt</c>: So erkennt die App Läden, ohne einen Namen nach außen zu geben. Eigene Listen in <see cref="Categorizer"/> gehen vor.
/// </summary>
internal static class Brands
{
    private static readonly Lazy<FrozenDictionary<string, PaymentCategory>> Known = new(Read);

    /// <summary>Marken, die auch Nachnamen, Vornamen oder gewöhnliche Wörter sind. Sie gelten nur, wenn sonst nichts dabeisteht: „Adler Reinigung“ ist kein Modehaus.</summary>
    private static readonly FrozenSet<string> NotAlone = new[]
    {
        "ADLER", "ADMIRAL", "AGATHA", "ALLIANCE", "ALPINE", "ARABICA", "ARMBRUSTER", "BACHMEIER", "BARBAROSSA", "BARNES", "BENCH", "BONITA", "BONJOUR", "BOSCO", "BUDGET", "CANALI", "CAPPUCCINO", "CASINO", "CATALONIA", "CECIL", "CELINE", "CHAMPION", "CHANGE",
        "CHRIST", "CLASSIC", "CLOSED", "COACH", "COLES", "COLUMBIA", "COMBI", "COMMA", "CONCORDIA", "COSTA", "CURVES", "DEFENDER", "DELTA", "DIESEL", "DISCOVERY", "DOLLAR", "DREISSIG", "ELECTRA", "ENTERPRISE", "ETERNA", "GABOR", "GENESIS", "GIANT", "GRANIT",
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
        return null;
    }

    private static FrozenDictionary<string, PaymentCategory> Read()
    {
        using var reader = new StreamReader(typeof(Brands).Assembly.GetManifestResourceStream("KryptoSteuer.Application.Finance.brands.txt")!);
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
