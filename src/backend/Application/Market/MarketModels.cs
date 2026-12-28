using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Market;

/// <summary>Namen der gespeicherten Marktreihen. FRED-Reihen heißen wie dort, mit <c>fred-</c> davor.</summary>
public static class MarketIds
{
    public const string IbitNav = "ibit-nav", IbitShares = "ibit-shares", IbitBitcoin = "ibit-btc";
    public const string WorldEtf = "urth-nav", TechEtf = "iyw-nav", LargeCapEtf = "ivv-nav";
    /// <summary>Gold, Silber und ein breiter Rohstoffkorb als Fonds; sie schütten nichts aus.</summary>
    public const string GoldTrust = "iau-nav", SilverTrust = "slv-nav", GoodsTrust = "gsg-nav";
    /// <summary>Fonds von iShares, der für einen Aktienmarkt steht, Ausschüttungen wieder angelegt; Kürzel in Kleinbuchstaben. Ohne sie fiele die Kurve an jedem Ausschüttungstag.</summary>
    public static string Fund(string ticker) => ticker + "-total";
    /// <summary>Verlauf eines Index, gemessen an einem deutschen Fonds von iShares, Ausschüttungen wieder angelegt, in US-Dollar.</summary>
    public static string Index(string id) => "index-" + id;
    /// <summary>Tagesschluss eines Terminkontrakts bei OKX, für Metalle ohne andere freie Tagesreihe.</summary>
    public static string Contract(string name) => "okx-" + name.ToLowerInvariant();
    /// <summary>US-Dollar je Euro, Referenzkurs der EZB.</summary>
    public const string UsdPerEur = "ecb-usd";
    /// <summary>Tägliche Veränderung in Prozent der OG-Coins und der übrigen großen Altcoins, nach Marktwert gewichtet.</summary>
    public const string OgReturn = "og-return", AltReturn = "alt-return";
    /// <summary>Tageskurs eines Coins in USD von Coin Metrics.</summary>
    public static string CoinPrice(string asset) => "coin-usd-" + asset;
    /// <summary>Nasdaq 100 am Monatsende seit 1986; der Tag ist der Monatserste.</summary>
    public const string Nasdaq100Monthly = "month-nasdaq100";
    public const string ExchangeSupply = "btc-exchange-supply", Mvrv = "btc-mvrv";
    public const string DominanceBitcoin = "dominance-btc", DominanceEther = "dominance-eth", DominanceStable = "dominance-stable", AltcoinSeason = "altcoin-season";
    /// <summary>Alle Bitcoin auf Adressen ab 1.000 BTC und auf Adressen unter 1 BTC.</summary>
    public const string WhaleSupply = "btc-held-whales", SmallSupply = "btc-held-small";
    /// <summary>Alle Adressen mit Guthaben.</summary>
    public const string Addresses = "btc-addresses";
    public const string Treasuries = "treasuries-btc";
    /// <summary>Wie stark gute oder schlechte Meldungen an einem Tag überwogen (<see cref="News.NewsBuilder.Days"/>), −1 bis 1; beginnt mit dem ersten Abruf der App.</summary>
    public const string NewsBalance = "news-balance";
    /// <summary>Tägliche Aufrufe des englischen Wikipedia-Artikels „Bitcoin“.</summary>
    public const string Attention = "wiki-bitcoin";
    /// <summary>Aus der Blockchain: Einnahmen der Miner zum Jahresschnitt, Gewinn langjähriger Halter beim Verkauf, Erschöpfung der Verkäufer, Vermögen in jungen zu alten Coins.</summary>
    public const string Puell = "btc-puell", HolderSopr = "btc-lth-sopr", SellerExhaustion = "btc-seller-exhaustion", Rhodl = "btc-rhodl";
    /// <summary>Um wie viel Prozent große Altcoins in 90 Tagen besser liefen als Bitcoin.</summary>
    public const string Rotation = "altcoin-rotation";

    public const string Growth = "fred-A191RL1Q225SBEA", Debt = "fred-GFDEGDQ188S", Cpi = "fred-CPIAUCSL", Unemployment = "fred-UNRATE", RecessionRisk = "fred-RECPROUSM156N",
        Leading = "fred-USALOLITOAASTSAM", Recession = "fred-USREC", MoneySupply = "fred-M2SL", Curve = "fred-T10Y2Y", Yield10 = "fred-DGS10", RealYield10 = "fred-DFII10",
        FedAssets = "fred-WALCL", FedTreasury = "fred-WTREGEN", FedReverseRepo = "fred-RRPONTSYD", Dollar = "fred-DTWEXBGS", Vix = "fred-VIXCLS", Nasdaq100 = "fred-NASDAQ100", Gas = "fred-DHHNGSP", Oil = "fred-DCOILBRENTEU";
}

/// <summary>Port: öffentliche Quelle für eine oder mehrere Tagesreihen. Anfragen enthalten keine Angaben des Nutzers.</summary>
public interface IMarketSource
{
    string Id { get; }
    string Provider { get; }
    string Website { get; }
    IReadOnlyList<string> Series { get; }
    TimeSpan MaxAge { get; }

    /// <param name="lastKnown">Letzter Tag, den alle Reihen der Quelle schon haben; ohne ihn die ganze Historie.</param>
    Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken);
}

/// <summary>Port: Quelle, die neben den Kursen eines Fonds auch sagt, was er hält.</summary>
public interface IFundSource : IMarketSource
{
    /// <summary>Zusammensetzung aus dem letzten Abruf; <c>null</c>, wenn die Datei keine enthielt.</summary>
    Assets.FundReport? Report { get; }
}

public sealed record NewsItem(string Title, string Url, string Source, DateTimeOffset AtUtc);

/// <summary>Port: Schlagzeilen zu Krypto und Weltwirtschaft.</summary>
public interface INewsSource
{
    string Provider { get; }
    string Website { get; }
    Task<IReadOnlyList<NewsItem>> GetAsync(CancellationToken cancellationToken);
}

public sealed record TreasuryHolder(string Name, string Country, double Bitcoin);
/// <param name="Total">Bestand aller gemeldeten Unternehmen, nicht nur der aufgeführten.</param>
public sealed record TreasuryList(double Total, IReadOnlyList<TreasuryHolder> Holders);

/// <summary>Port: börsennotierte Unternehmen mit Bitcoin in der Bilanz.</summary>
public interface ITreasurySource
{
    string Provider { get; }
    string Website { get; }
    Task<TreasuryList> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Werte einer Reihe; <paramref name="Days"/> sind Tage seit <see cref="MarketView.Start"/>.</summary>
public sealed record SeriesView(IReadOnlyList<int> Days, IReadOnlyList<double> Values);

/// <summary>Was früher nach einer ähnlichen Lage geschah.</summary>
/// <param name="Days">Betrachteter Zeitraum danach.</param>
/// <param name="UpShare">Anteil der Tage in ähnlicher Lage, nach denen Bitcoin höher stand.</param>
/// <param name="UsualShare">Derselbe Anteil über alle Tage.</param>
/// <param name="Episodes">Zusammenhängende Phasen in ähnlicher Lage. Nur sie sind voneinander unabhängig, nicht die einzelnen Tage.</param>
/// <param name="Stable">Wich der Anteil in der ersten und zweiten Hälfte der Zeit in dieselbe Richtung vom Üblichen ab?</param>
public sealed record Evidence(int Days, double UpShare, double UsualShare, int Episodes, bool Stable);

/// <summary>Lage eines Werts zwischen „bearish“ und „bullish“.</summary>
/// <param name="Position">-1 bis 1; unter -1/3 bearish, über 1/3 bullish, dazwischen neutral.</param>
/// <param name="Bad">Ab diesem Wert gilt es als bearish; <c>null</c>, wenn sich das nicht an einer Zahl festmacht.</param>
/// <param name="Good">Ab diesem Wert gilt es als bullish.</param>
public sealed record SignalScale(double Position, string? Bad, string? Good);

/// <param name="Value">Der heutige Wert in Kurzform; <c>null</c>, wenn er gerade nicht aussagekräftig ist.</param>
/// <param name="Tone">Übliche Lesart für Bitcoin: 1 bullish, 0 neutral, -1 bearish; <c>null</c> nur zur Einordnung.</param>
/// <param name="Scale">Nur mit <paramref name="Tone"/>.</param>
public sealed record MarketSignal(string Id, string Area, string Name, string? Value, string Reading, int? Tone, SignalScale? Scale, string Why, Evidence? Evidence);

/// <summary>Adressen einer Größenklasse und was sie zusammen halten, heute und vor 30 Tagen.</summary>
/// <param name="From">Untergrenze in BTC.</param>
/// <param name="To">Obergrenze in BTC; <c>null</c> nach oben offen.</param>
/// <param name="Bitcoin"><c>null</c>, wenn der Bestand nicht bekannt ist.</param>
public sealed record HolderClass(decimal From, decimal? To, int Addresses, int AddressesBefore, decimal? Bitcoin, decimal? BitcoinBefore);

/// <summary>Kurs eines Markts, Fonds, Rohstoffs oder Coins mit Trend und Veränderung in Prozent.</summary>
/// <param name="Note">Woran gemessen wird, etwa der Name des Fonds.</param>
/// <param name="Symbol">Kürzel, wenn es ein Coin ist.</param>
/// <param name="Series">Reihe in <see cref="MarketView.Series"/>, wenn sie mitgeliefert wird.</param>
/// <param name="Average">Abstand zum Durchschnitt der letzten 200 Tage, bei Monatswerten der letzten zehn Monate.</param>
/// <param name="Spark">Ein Wert je Woche des letzten Jahres, bei Monatswerten je Monat.</param>
public sealed record MarketAsset(
    string Id, string Name, string Note, string? Symbol, string? Series, DateOnly Day, double? Month, double? Quarter, double? Year, double Average, int Tone, SignalScale Scale, IReadOnlyList<double> Spark)
{
    /// <summary>Teil des Markts, etwa „Europa“ oder „Energie“; <c>null</c> bei Coins.</summary>
    public string? Group { get; init; }
    /// <summary>Überschneidet sich mit anderen Werten oder kam später dazu; zählt nicht in gemeinsamen Zahlen wie „8 von 24“.</summary>
    public bool Extra { get; init; }
    /// <summary>Die Quelle nennt nur Monatsdurchschnitte; <see cref="Day"/> ist dann der Monatserste.</summary>
    public bool Monthly { get; init; }
    /// <summary>In dieser Währung sind Veränderung und Preis gerechnet.</summary>
    public string Currency { get; init; } = "USD";
    /// <summary>Preis je <see cref="Unit"/>, soweit die Reihe einer ist.</summary>
    public double? Price { get; init; }
    public string? Unit { get; init; }
    /// <summary>Abstand zum höchsten Stand der letzten 365 Tage in Prozent, 0 am Hoch; bei Monatswerten der letzten zwölf Monate; <c>null</c>, wenn die Reihe kürzer ist.</summary>
    public double? High { get; init; }
    /// <summary>Veränderung in Euro, damit sich Coins, Aktien und Rohstoffe vergleichen lassen; <c>null</c> ohne Kurse der EZB.</summary>
    public AssetChange? Euro { get; init; }
}

public sealed record AssetChange(double? Month, double? Quarter, double? Year);

/// <summary>Ein Markt der Übersicht: Bitcoin, OG-Coins, Altcoins, Aktien oder Rohstoffe.</summary>
/// <param name="Score">Lage von -1 bis 1; <c>null</c> ohne Kurse.</param>
/// <param name="Index">Der Markt in einer Kurve.</param>
/// <param name="Signals">Was von außen auf den Markt wirkt; bei Bitcoin leer, dessen Aussagen stehen in <see cref="MarketView.Signals"/>.</param>
public sealed record MarketWorld(string Id, double? Score, MarketAsset? Index, IReadOnlyList<MarketAsset> Assets, IReadOnlyList<MarketSignal> Signals)
{
    /// <summary>Namen der Märkte oder Rohstoffe, zu denen gerade Kurse fehlen.</summary>
    public IReadOnlyList<string> Missing { get; init; } = [];
    /// <summary>„Was treibt?“ in vier Bereichen; leer bei Krypto.</summary>
    public IReadOnlyList<MarketDriver> Drivers { get; init; } = [];
}

public sealed record WorldsView(IReadOnlyList<MarketWorld> Worlds, bool Refreshing);

public enum CyclePhase { Recovery, Expansion, Slowdown, Contraction }

/// <param name="Phase">Konjunkturphase der USA nach dem OECD-Frühindikator; <c>null</c> ohne Daten.</param>
public sealed record MarketView(
    DateOnly Start, IReadOnlyDictionary<string, SeriesView> Series, IReadOnlyList<MarketSignal> Signals, CyclePhase? Phase,
    TreasuryList? Treasuries, IReadOnlyList<NewsItem> News, IReadOnlyList<SourceStatus> Sources, bool Refreshing,
    IReadOnlyList<HolderClass> Holders, IReadOnlyList<CycleExtreme> Extremes, IReadOnlyList<DateOnly> Halvings, IReadOnlyList<MarketWorld> Worlds);
