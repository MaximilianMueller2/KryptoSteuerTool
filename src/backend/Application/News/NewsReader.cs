using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.News;

public enum NewsTopic { Rates, Conflict, Law, Funds, Security, Economy, Price, Other }

/// <summary>Übliche Lesart für Kurse. <see cref="Open"/>, wenn die Regeln nichts Eindeutiges finden; geraten wird nicht.</summary>
public enum NewsTone { Bad = -1, Open = 0, Good = 1 }

/// <param name="IsNews">Eine Meldung, keine Meinung und keine Werbung.</param>
/// <param name="Coins">Genannte Coins, Reihenfolge wie in <see cref="NewsReader"/>.</param>
/// <param name="IsAdvert">Werbung oder Einladung, nie eine Meldung.</param>
public sealed record NewsReading(string Title, bool IsNews, NewsTopic Topic, NewsTone Tone, IReadOnlyList<string> Coins, bool IsAdvert = false);

/// <summary>Ordnet englische Kurzmeldungen nach festen Wortregeln ein, auf dem eigenen Rechner und ohne KI: Telegram untersagt, Beiträge an eine KI zu geben.</summary>
public static partial class NewsReader
{
    /// <summary>Kürzel, Muster für den Namen und ob das Kürzel auch ohne „$“ eindeutig ist („NEAR“ oder „LINK“ sind gewöhnliche Wörter).</summary>
    private static readonly (string Symbol, Regex Pattern)[] Coins =
    [
        Coin("BTC", @"Bitcoin(?! Cash)|BITCOIN(?! CASH)"), Coin("ETH", "Ethereum|ETHEREUM|Ether"), Coin("SOL", "Solana|SOLANA"), Coin("XRP", "Ripple|RIPPLE"), Coin("BNB", "Binance Coin"), Coin("DOGE", "Dogecoin|DOGECOIN"),
        Coin("ADA", "Cardano|CARDANO"), Coin("LINK", "Chainlink|CHAINLINK", plain: false), Coin("AVAX", "Avalanche"), Coin("LTC", "Litecoin|LITECOIN"), Coin("DOT", "Polkadot|POLKADOT", plain: false), Coin("SUI", "Sui"),
        Coin("TRX", "Tron|TRON"), Coin("XLM", "Stellar"), Coin("BCH", "Bitcoin Cash|BITCOIN CASH"), Coin("HBAR", "Hedera|HEDERA"), Coin("NEAR", "NEAR Protocol|Near Protocol", plain: false), Coin("UNI", "Uniswap", plain: false),
        Coin("AAVE", "Aave"), Coin("SHIB", "Shiba Inu|SHIBA INU"), Coin("PEPE", "Pepe", plain: false),
    ];

    private static (string, Regex) Coin(string symbol, string name, bool plain = true) =>
        (symbol, new Regex($@"\${symbol}\b|\b(?:{name}{(plain ? "|" + symbol : "")})\b", RegexOptions.CultureInvariant));

    /// <summary>Reihenfolge = Vorrang: Die Ursache zählt mehr als der Kurs, der ihr folgt.</summary>
    private static readonly (NewsTopic Topic, Regex Pattern, bool OnlyCrypto, Regex? Good, Regex? Bad)[] Rules =
    [
        (NewsTopic.Security, Words("hack(?:ed|er|ers|s)?|cyber ?attacks?|exploit(?:ed)?|breach(?:ed)?|stolen|drained"), true, null, Words("hack(?:ed|s)?|cyber ?attacks?|exploited|breach(?:ed)?|stolen|drained")),
        (NewsTopic.Conflict, Words("wars?|military|missiles?|airstrikes?|invasion|invades?|troops|nuclear weapons?|tariffs?|sanctions?|cease-?fire|peace (?:deal|agreement|talks)"), false,
            Words("cease-?fire|peace (?:deal|agreement)|(?:removes?|lifts?|cuts?|lowers?|suspends?) (?:all )?(?:tariffs|sanctions)"),
            Words("war|military strikes?|missiles?|airstrikes?|invasion|invades?|(?:announces?|imposes?|raises?|new|\\d+%) .{0,20}(?:tariffs?|sanctions)")),
        (NewsTopic.Rates, Words("fed|federal reserve|federal open market committee|fomc|ecb|monetary policy|discount rate|interest rates?|rate (?:cuts?|hikes?)|cpi|ppi|pce|inflation|money supply|quantitative (?:easing|tightening)"), false,
            Words("(?:cuts?|lowers?|slashes) (?:interest )?rates?|rate cuts?|(?:cpi|ppi|pce|inflation) (?:falls|drops|cools|slows)|lower than expect(?:ed|ations)|ends? quantitative tightening|quantitative easing"),
            Words("(?:raises?|hikes?) (?:interest )?rates?|rate hikes?|(?:cpi|ppi|pce|inflation) (?:rises|jumps|climbs|surges)|higher than expect(?:ed|ations)|quantitative tightening")),
        (NewsTopic.Law, Words("sec|cftc|senate|congress|bill|laws?|regulat(?:ion|ions|or|ors)|bans?|banned|approv(?:es|ed|al)|lawsuit|sues|court|licen[cs]e|executive order|mica|legal tender"), true,
            Words("approv(?:es|ed)|pass(?:es|ed)|legal(?:izes|ized| tender)|drops? (?:the )?(?:lawsuit|case|charges)|grants?"), Words("bans?|banned|sues|sued|charges|rejects?|restricts?|prohibits?|delists?")),
        (NewsTopic.Funds, Words("etfs?|blackrock|fidelity|grayscale|microstrategy|saylor|inflows?|outflows?|whales?|reserves?|(?:buys|bought|acquires|acquired|purchases|purchased|sells|sold)"), true,
            Words("inflows?|buys|bought|acquires|acquired|purchases|purchased|adds"), Words("outflows?|sells|sold|dumps")),
        (NewsTopic.Economy, Words("s&p(?: 500)?|nasdaq|dow jones|stocks?|stock market|recession|gdp|unemployment|jobs|layoffs|earnings|gold|silver|oil|banks?|economy|debt"), false,
            Words("all[- ]time highs?|record highs?|rall(?:y|ies)|surges|soars"), Words("crash(?:es)?|plunges|plummets|recession|layoffs|bankruptcy|collapses|defaults?")),
        (NewsTopic.Price, Words(@"reclaims|falls|drops|dropped|dips|surges|soars|hits|breaks|broke|crosses|liquidated|wiped|added|up|down|\$\d[\d,.]*"), true, null, null),
    ];

    private static Regex Words(string alternatives) => new($@"(?<!\w)(?:{alternatives})(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(@"^\W*(?:just in|breaking(?: news)?|new|update|alert|latest)\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex Prefix { get; }

    [GeneratedRegex(@"#ad\b|#sponsored|\bsponsored\b|\bpromo(?:tion)?\b|sign up|referral|giveaway|\bairdrop is live|\blive now\b|join (?:now|our)", RegexOptions.IgnoreCase)]
    private static partial Regex Advert { get; }

    [GeneratedRegex(@"\bnot\b|\bno\b|\bnever\b|n['’]t\b|\bdenies\b|\bunlikely\b|\bwithout\b|\bwarns?\b|\bcould\b|\bmay\b|\?", RegexOptions.IgnoreCase)]
    private static partial Regex Doubt { get; }

    [GeneratedRegex(@"\bcrypto\w*|\bstablecoins?\b|\bblockchain\b|\btoken(?:s|ized)?\b|\bcoinbase\b|\bbinance\b|\bkraken\b|\btether\b|\busd[ct]\b|\bdefi\b|\bdigital assets?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Crypto { get; }

    [GeneratedRegex(@"\d[\d,.]*\d|\w{3,}")]
    private static partial Regex Token { get; }

    [GeneratedRegex(@"^[^\p{L}\p{N}$]*source\b|^@\w+$", RegexOptions.IgnoreCase)]
    private static partial Regex Footer { get; }

    private static readonly HashSet<string> Filler = new(StringComparer.OrdinalIgnoreCase) { "the", "and", "for", "after", "just", "says", "with", "from", "has", "have", "hit", "that", "its", "was", "are", "over", "under", "below", "above" };

    /// <summary>Gelesenes bleibt im Speicher: Jede offene Seite fragt dieselben Beiträge immer wieder ab, und eine Einordnung braucht gut 40 Muster.</summary>
    private static readonly ConcurrentDictionary<string, NewsReading> Readings = new();
    private static readonly ConcurrentDictionary<string, HashSet<string>> Keys = new();
    private const int Remembered = 5000;

    /// <param name="newsroom">Beitrag einer Redaktion oder Behörde: zählt auch ohne „JUST IN“ als Nachricht.</param>
    public static NewsReading Read(string text, bool newsroom = false) => Known(Readings, text, Interpret) is var r && newsroom && !r.IsNews && !r.IsAdvert ? r with { IsNews = true } : r;

    private static T Known<T>(ConcurrentDictionary<string, T> known, string text, Func<string, T> make)
    {
        // Beiträge werden nach 30 Tagen gelöscht; hin und wieder von vorn zu beginnen hält auch den Speicher klein.
        if (known.Count > Remembered) known.Clear();
        return known.GetOrAdd(text, make);
    }

    private static NewsReading Interpret(string text)
    {
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !Footer.IsMatch(l)).ToArray();
        var first = lines.FirstOrDefault() ?? "";
        var prefix = Prefix.Match(first);
        var title = prefix.Success ? first[prefix.Length..].Replace("🚨", "", StringComparison.Ordinal).TrimStart() : first;
        // „… getroffen:“ mit Aufzählung darunter ergibt sonst keinen Sinn.
        if (title.EndsWith(':')) title += " " + string.Join(", ", lines.Skip(1).TakeWhile(l => l.StartsWith('•')).Take(4).Select(l => l.TrimStart('•', ' ')));
        string[] coins = [.. Coins.Where(c => c.Pattern.IsMatch(text)).Select(c => c.Symbol)];
        var crypto = coins.Length > 0 || Crypto.IsMatch(text);
        var advert = Advert.IsMatch(text);
        var isNews = prefix.Success && !advert;
        foreach (var (topic, pattern, onlyCrypto, good, bad) in Rules)
        {
            if (!pattern.IsMatch(title) || topic == NewsTopic.Price && !crypto) continue;
            var (up, down) = (good?.IsMatch(title) == true, bad?.IsMatch(title) == true);
            var tone = up == down || onlyCrypto && !crypto || Doubt.IsMatch(title) ? NewsTone.Open : up ? NewsTone.Good : NewsTone.Bad;
            return new(title, isNews, topic, tone, coins, advert);
        }

        return new(title, isNews, NewsTopic.Other, NewsTone.Open, coins, advert);
    }

    /// <summary>Zwei Kanäle melden dasselbe: Mindestens vier bedeutsame Wörter oder Zahlen und zwei Drittel der kürzeren Meldung stimmen überein.</summary>
    public static bool Same(string a, string b) => Shared(a, b) is var (shared, shorter) && shared >= 4 && shared * 3 >= shorter * 2;

    /// <summary>Ein Kanal wiederholt sich: Die kürzere Meldung steckt ganz in der längeren. Strenger als <see cref="Same"/>, weil Zahlenreihen desselben Kanals („Rohöl …“, „Benzin …“) fast gleich klingen.</summary>
    public static bool Repeats(string a, string b) => Shared(a, b) is var (shared, shorter) && shared >= 4 && shared == shorter;

    /// <summary>Zwei Kanäle berichten über denselben Vorgang, nicht unbedingt dasselbe: mindestens drei gemeinsame Wörter und die Hälfte der kürzeren Meldung. An rund 400 echten Beiträgen geprüft, siehe docs/11.</summary>
    public static bool SameStory(string a, string b) => Shared(a, b) is var (shared, shorter) && shared >= 3 && shared * 2 >= shorter;

    private static (int Shared, int Shorter) Shared(string a, string b)
    {
        var (x, y) = (Known(Keys, a, Key), Known(Keys, b, Key));
        var shared = 0;
        foreach (var word in x)
            if (y.Contains(word)) shared++;
        return (shared, Math.Min(x.Count, y.Count));

        // „announces“ und „announced“ sollen gleich zählen: Es genügen die ersten fünf Zeichen.
        static HashSet<string> Key(string text) => [.. Token.Matches(text).Select(m => m.Value.ToUpperInvariant()).Where(w => !Filler.Contains(w)).Select(w => char.IsDigit(w[0]) || w.Length <= 5 ? w : w[..5])];
    }
}
