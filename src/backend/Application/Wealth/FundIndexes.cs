using System.Net;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.Wealth;

/// <summary>Index eines Fonds und die Fondsdatei von iShares, die ihn abbildet.</summary>
/// <param name="Exact">Derselbe Index; sonst ein ähnlicher, dessen Zusammensetzung etwas abweicht.</param>
/// <param name="Sector">Der Fonds hält nur diese Branche des Index (Name wie in der Fondsdatei).</param>
public sealed record IndexMatch(string Fund, string Index, bool Exact, string? Sector = null);

/// <summary>Erkennt am Namen, welchem breiten Index ein Fonds folgt. Gewichtet er anders (Faktoren, Hebel, Themen), gibt es keinen Treffer: Eine falsche Aufschlüsselung wäre schlechter als keine.</summary>
public static partial class FundIndexes
{
    public const string AllWorld = "acwi", Nasdaq = "iqq", Eurozone = "ezu";

    /// <summary>Alle Fondsdateien, die ein Treffer nennen kann.</summary>
    public static readonly IReadOnlyList<string> Files;

    private sealed record Rule(Regex Name, string Fund, string Index, bool Exact);

    private static Rule On(string pattern, string fund, string index, bool exact = true) => new(new Regex($@"\b(?:{pattern})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), fund, index, exact);

    /// <summary>Der erste Treffer gilt: „All-World“ vor „World“, „Euro Stoxx“ vor „Stoxx Europe“.</summary>
    private static readonly Rule[] Rules =
    [
        On("msci (acwi|all country world)( imi)?", AllWorld, "MSCI ACWI"), On("ftse all[- ]world|global all cap|all[- ]country world", AllWorld, "FTSE All-World", false),
        On("msci world", "urth", "MSCI World"), On("ftse developed world|developed world|prime all country", "urth", "FTSE Developed World", false),
        On(@"s ?& ?p ?500", "ivv", "S&P 500"), On("msci (usa|us|north america)|ftse north america", "ivv", "MSCI USA", false),
        On("nasdaq[- ]?100", Nasdaq, "Nasdaq 100"), On("russell 2000", "iwm", "Russell 2000"),
        On("msci (em|emerging markets) imi", "eem", "MSCI Emerging Markets IMI", false), On("msci (em|emerging markets)", "eem", "MSCI Emerging Markets"), On("ftse emerging( markets)?", "eem", "FTSE Emerging Markets", false),
        On("msci (emu|eurozone)", Eurozone, "MSCI EMU"), On("euro stoxx 50", "eurostoxx50", "EURO STOXX 50"), On("euro stoxx", Eurozone, "EURO STOXX", false),
        On("dow jones industrial( average)?|djia", "dow", "Dow Jones"), On(@"s ?& ?p (mid ?cap )?400", "ijh", "S&P MidCap 400"),
        On("stoxx europe 600|stoxx 600", "stoxx600", "STOXX Europe 600"), On("msci europe|ftse developed europe", "stoxx600", "MSCI Europe", false),
        On("msci germany", "ewg", "MSCI Germany"), On("mdax", "mdax", "MDAX"), On("tecdax", "tecdax", "TecDAX"), On("dax( 40)?", "dax", "DAX"), On("msci france", "ewq", "MSCI France"), On("cac 40", "ewq", "CAC 40", false),
        On("msci (uk|united kingdom)", "ewu", "MSCI UK"), On("ftse 100", "ftse100", "FTSE 100"), On("ftse 250", "ftse250", "FTSE 250"), On("atx", "atx", "ATX"), On("msci switzerland|smi", "ewl", "SMI", false), On("msci netherlands|aex", "ewn", "AEX", false),
        On("msci italy|ftse mib", "ewi", "FTSE MIB", false), On("msci spain|ibex 35", "ewp", "IBEX 35", false), On("msci sweden|omx stockholm 30|omxs30", "ewd", "OMX Stockholm 30", false),
        On("msci japan( imi)?", "ewj", "MSCI Japan"), On("nikkei( 225)?", "nikkei", "Nikkei 225"), On("topix|ftse japan", "ewj", "TOPIX", false), On("msci china", "mchi", "MSCI China"), On("msci india|ftse india|nifty 50", "inda", "MSCI India", false),
        On("msci taiwan", "ewt", "MSCI Taiwan", false), On("msci (south )?korea|ftse korea", "ewy", "MSCI Korea", false), On("msci hong kong|hang seng", "ewh", "MSCI Hong Kong", false), On("msci australia|asx 200", "ewa", "MSCI Australia", false),
        On("msci canada", "ewc", "MSCI Canada", false), On("msci brazil|ftse brazil", "ewz", "MSCI Brazil", false), On("msci mexico", "eww", "MSCI Mexico", false), On("msci south africa", "eza", "MSCI South Africa", false),
    ];

    private static readonly (Regex Name, string Sector)[] Sectors =
    [
        (Word("information technology|technology|tech"), "Information Technology"), (Word("financials?"), "Financials"), (Word("health ?care"), "Health Care"), (Word("industrials?"), "Industrials"), (Word("energy"), "Energy"),
        (Word("consumer staples"), "Consumer Staples"), (Word("consumer discretionary"), "Consumer Discretionary"), (Word("communication( services)?"), "Communication"), (Word("utilities"), "Utilities"), (Word("materials"), "Materials"),
        (Word("real estate"), "Real Estate"),
    ];

    static FundIndexes() => Files = [.. Rules.Select(r => r.Fund).Distinct()];

    private static Regex Word(string pattern) => new($@"\b(?:{pattern})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Diese Zusätze ändern Auswahl oder Gewichte so stark, dass der breite Index nicht mehr passt.</summary>
    [GeneratedRegex(@"\b(short\w*|lev\w*|inverse|daily|[2-9]x|x[2-9]|covered|call|premium|income|yield|dividend\w*|aristocrats?|equal|ex|momentum|value|quality|growth|factor|multifactor|minimum|min|low|volatility|size|small|mid|islamic|sri|pab|paris|climate|leaders|select|top|a50|a shares|tech(?=.*hang seng)|latin|asia|bond\w*|treasury|government|corporate|swap based short)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex Reweighted();

    /// <summary>Ausschlüsse einzelner Firmen; die großen Gewichte bleiben ähnlich.</summary>
    [GeneratedRegex(@"\b(screened|enhanced|esg|ctb|sustainable)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Screened();

    public static IndexMatch? Of(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var text = WebUtility.HtmlDecode(name);
        if (Reweighted().IsMatch(text) || Rules.FirstOrDefault(r => r.Name.IsMatch(text)) is not { } rule) return null;
        var rest = rule.Name.Replace(text, " ");
        if (Sectors.FirstOrDefault(s => s.Name.IsMatch(rest)).Sector is not { } sector) return new(rule.Fund, rule.Index, rule.Exact && !Screened().IsMatch(text));
        // Nur bei den großen Indizes bleiben je Branche genug Firmen für ein Bild.
        return rule.Fund is "urth" or "ivv" ? new(rule.Fund, rule.Index, false, sector) : null;
    }
}
