using System.Collections.Frozen;
using System.Text.RegularExpressions;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// Manche Kassen senden statt eines Umlauts einen Punkt („B.ckerei“). Ergänzt wird nur, was danach ein bekanntes Wort ergibt; alles andere bleibt, wie die Bank es schreibt.
/// </summary>
internal static partial class Umlauts
{
    private static readonly (char Letter, string Plain)[] Letters = [('ä', "AE"), ('ö', "OE"), ('ü', "UE"), ('ß', "SS")];

    /// <summary>Wortenden, die das Geschäft allein verraten: „Dorfbäckerei“, „Marktapotheke“. Lang genug, um in keinem Nachnamen vorzukommen.</summary>
    private static readonly (string End, C Category)[] Stems =
    [
        ("BAECKEREI", C.Groceries), ("METZGEREI", C.Groceries), ("FLEISCHEREI", C.Groceries), ("KONDITOREI", C.Groceries), ("GETRAENKEMARKT", C.Groceries), ("SUPERMARKT", C.Groceries), ("LEBENSMITTELMARKT", C.Groceries),
        ("GASTHOF", C.EatingOut), ("GASTHAUS", C.EatingOut), ("WIRTSHAUS", C.EatingOut), ("RESTAURANT", C.EatingOut), ("PIZZERIA", C.EatingOut), ("BIERGARTEN", C.EatingOut), ("BRAUHAUS", C.EatingOut), ("GASTSTAETTE", C.EatingOut), ("GASTRONOMIE", C.EatingOut),
        ("TANKSTELLE", C.Transport), ("TANKSTELLEN", C.Transport), ("PARKHAUS", C.Transport), ("TIEFGARAGE", C.Transport), ("RASTSTAETTE", C.Transport), ("AUTOWERKSTATT", C.Transport), ("FAHRSCHULE", C.Transport), ("VERKEHRSBETRIEBE", C.Transport), ("WASCHANLAGE", C.Transport),
        ("APOTHEKE", C.Health), ("ARZTPRAXIS", C.Health), ("FRISEURSALON", C.Health), ("BUCHHANDLUNG", C.Leisure), ("SCHWIMMBAD", C.Leisure), ("FITNESSSTUDIO", C.Leisure), ("HAUSVERWALTUNG", C.Housing), ("GAERTNEREI", C.Housing), ("BAUMARKT", C.Housing), ("TIERARZTPRAXIS", C.Pets),
        ("VERSICHERUNG", C.Insurance), ("VERSICHERUNGEN", C.Insurance), ("VERSICHERUNGSVEREIN", C.Insurance), ("KRANKENKASSE", C.Insurance),
        ("VERKEHRSGESELLSCHAFT", C.Transport), ("VERKEHRSBETRIEB", C.Transport), ("VERKEHRSVERBUND", C.Transport), ("VERKEHRSAKTIENGESELLSCHAFT", C.Transport), ("BUSGESELLSCHAFT", C.Transport), ("STRASSENBAHN", C.Transport), ("NAHVERKEHR", C.Transport),
        ("STADTWERKE", C.Housing), ("GEMEINDEWERKE", C.Housing), ("ENERGIEVERSORGUNG", C.Housing), ("WASSERVERSORGUNG", C.Housing), ("WOHNUNGSBAU", C.Housing), ("WOHNUNGSGESELLSCHAFT", C.Housing), ("WOHNUNGSGENOSSENSCHAFT", C.Housing), ("WOHNUNGSBAUGESELLSCHAFT", C.Housing),
        ("SPORTVEREIN", C.Leisure), ("TURNVEREIN", C.Leisure), ("MUSIKVEREIN", C.Leisure), ("SCHUETZENVEREIN", C.Leisure),
        ("KAUFHAUS", C.Shopping), ("MODEHAUS", C.Shopping), ("SCHUHHAUS", C.Shopping),
    ];

    public static IEnumerable<(string Word, C Category)> Endings => Stems;

    private static readonly string[] Towns = ["MUENCHEN", "KOELN", "DUESSELDORF", "NUERNBERG", "WUERZBURG", "LUEBECK", "GOETTINGEN", "OSNABRUECK", "SAARBRUECKEN", "TUEBINGEN", "FUERTH", "MUENSTER", "MOENCHENGLADBACH", "MUELHEIM", "GUETERSLOH", "LUENEBURG", "GOERLITZ", "KOENIGSTEIN", "ZUERICH", "OESTERREICH"];
    private static readonly string[] Common = ["MUELLER", "KOENIG", "BRAEU", "BUERO", "FUER", "SUED", "GRUEN", "SCHOEN", "STUEBERL", "MUEHLE", "KUECHE", "BUECHEREI", "GEBUEHR", "UEBERWEISUNG", "STRASSE", "GROSS", "SUESS", "MOEBEL", "BLUETE", "KRAEUTER", "GAERTEN", "HAEUSER"];

    private static readonly Lazy<FrozenSet<string>> Known = new(() => Stems.Select(s => s.End).Concat(Towns).Concat(Common).Concat(Categorizer.Words).Concat(Brands.Words).Where(w => Letters.Any(l => w.Contains(l.Plain, StringComparison.Ordinal))).ToFrozenSet(StringComparer.Ordinal));

    public static string Restore(string name) => name.IndexOfAny(['.', '?', '\uFFFD']) < 0 ? name : Broken().Replace(name, m => Mended(m.Value) ?? m.Value);

    /// <summary>Probiert jede Lücke mit jedem Umlaut; mehr als zwei Lücken im Wort sind keine Umlaute.</summary>
    private static string? Mended(string word)
    {
        var at = word.IndexOfAny(['.', '?', '\uFFFD']);
        if (at < 0) return IsKnown(Merchants.Plain(word)) ? word : null;
        if (word.Count(c => c is '.' or '?' or '\uFFFD') > 2) return null;
        var capital = at == 0 || (at > 0 && char.IsUpper(word[at - 1]) && at + 1 < word.Length && char.IsUpper(word[at + 1]));
        foreach (var (letter, _) in Letters)
            if (Mended(string.Concat(word.AsSpan(0, at), capital && letter != 'ß' ? char.ToUpperInvariant(letter).ToString() : letter.ToString(), word.AsSpan(at + 1))) is { } found) return found;
        return null;
    }

    private static bool IsKnown(string plain) => Known.Value.Contains(plain) || StemOf(plain) is not null;

    /// <summary>Kategorie, die ein Wort des Namens schon durch sein Ende verrät.</summary>
    public static C? StemOf(string name)
    {
        foreach (var word in Merchants.Plain(name).Split(' '))
            if (word.Length >= 8)
                foreach (var (end, category) in Stems)
                    if (word.EndsWith(end, StringComparison.Ordinal)) return category;
        return null;
    }

    /// <summary>Wort mit einem Zeichen, das für einen Umlaut stehen könnte. „booking.com“ passt auch, ergibt aber nie ein bekanntes Wort.</summary>
    [GeneratedRegex(@"[\p{L}.?\uFFFD]*\p{L}[.?\uFFFD]\p{L}[\p{L}.?\uFFFD]*", RegexOptions.CultureInvariant)]
    private static partial Regex Broken();
}
