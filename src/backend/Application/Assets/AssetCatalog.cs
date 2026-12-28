using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Assets;

public enum AssetClass { Crypto, Stocks, Commodities }

/// <summary>Ein Markt oder Rohstoff, der im Bereich „Markt“ eine eigene Zeile hat.</summary>
/// <param name="Note">Woran gemessen wird.</param>
/// <param name="Series">Tages- oder Monatsreihe in US-Dollar in <see cref="Bitcoin.IMarketSeriesStore"/>.</param>
/// <param name="Limit">Ab so viel Prozent über oder unter dem Durchschnitt gilt der Trend als bullish oder bearish; je stärker etwas schwankt, desto mehr.</param>
public sealed record Asset(string Id, string Name, string Note, AssetClass Class, string Group, string Series, double Limit)
{
    /// <summary>Kürzel des Terminkontrakts bei OKX für den laufenden Kurs; feste, geprüfte Zuordnung, nie erraten.</summary>
    public string? Live { get; init; }
    /// <summary>Macht aus dem laufenden Kurs einen Preis je <see cref="Unit"/>.</summary>
    public decimal LiveFactor { get; init; } = 1;
    /// <summary>Macht aus der Reihe einen Preis je <see cref="Unit"/>; <c>null</c>, wenn sie keiner ist (Fondsanteil).</summary>
    public decimal? Factor { get; init; }
    /// <summary>Einheit des Preises. „Punkte“ werden nicht in Euro umgerechnet.</summary>
    public string? Unit { get; init; }
    /// <summary>
    /// Eigene Seite wie jeder andere, aber außen vor, wenn die App über alle Märkte misst: Der DAX steckt schon in Deutschland, der Dow Jones im S&amp;P 500, und doppelt gezählte Firmen täuschen mehr Belege vor, als es gibt.
    /// </summary>
    public bool Extra { get; init; }
    /// <summary>Die Quelle nennt nur Monatsdurchschnitte.</summary>
    public bool Monthly { get; init; }
}

/// <summary>Alle Aktienmärkte und Rohstoffe der App. Auswahl und Quellen stehen in docs/11-markt.md.</summary>
public static class AssetCatalog
{
    public const string Points = "Punkte", Ounce = "Feinunze", Barrel = "Fass", Ton = "Tonne", Kilo = "Kilogramm", MegawattHour = "MWh";
    private const decimal KiloPerPound = 0.45359237m, MegawattHourPerMmbtu = 0.29307107m;
    internal const string Europe = "Europa";
    private const string NorthAmerica = "Nordamerika", Asia = "Asien und Pazifik", Emerging = "Schwellenländer", Global = "Weltweit";
    private const string Precious = "Edelmetalle", Energy = "Energie", Industrial = "Industriemetalle", Farming = "Landwirtschaft";

    /// <summary>Der ganze Markt in einer Kurve; steht über den einzelnen Werten.</summary>
    public static readonly Asset World = new("world", "Aktien weltweit", "MSCI World, 23 Industrieländer", AssetClass.Stocks, "Welt", MarketIds.Fund("urth"), 1);
    public static readonly Asset Goods = new("goods", "Rohstoffe gesamt", "S&P GSCI: Energie, Metalle, Landwirtschaft", AssetClass.Commodities, "Gesamt", MarketIds.GoodsTrust, 2);

    public static readonly IReadOnlyList<Asset> Stocks =
    [
        Fund("us", "S&P 500", "Die 500 größten US-Firmen", NorthAmerica, MarketIds.Fund("ivv"), 1) with { Live = "US500", Unit = Points },
        Fund("nasdaq", "Nasdaq 100", "Große US-Firmen, vor allem Technologie", NorthAmerica, MarketIds.Nasdaq100, 2) with { Live = "US100", Unit = Points, Factor = 1 },
        Index("dow", "Dow Jones", "Dow Jones Industrial Average, 30 bekannte US-Firmen", NorthAmerica, 1),
        Fund("midcap", "S&P MidCap 400", "400 mittelgroße US-Firmen", NorthAmerica, MarketIds.Fund("ijh")) with { Extra = true },
        Fund("small", "Russell 2000", "Rund 2.000 kleinere US-Firmen", NorthAmerica, MarketIds.Fund("iwm"), 2) with { Live = "IWM" },
        Fund("canada", "Kanada", "MSCI Canada: Banken, Energie und Bergbau", NorthAmerica, MarketIds.Fund("ewc")),
        Index("stoxx600", "STOXX Europe 600", "600 Firmen aus ganz Europa, auch kleinere", Europe, 1),
        Fund("europe", "S&P Europe 350", "350 große Firmen aus 16 Ländern", Europe, MarketIds.Fund("iev"), 1),
        Index("eurostoxx50", "EURO STOXX 50", "Die 50 größten Firmen im Euroraum", Europe),
        Index("dax", "DAX", "Die 40 größten Firmen der Frankfurter Börse", Europe),
        Index("mdax", "MDAX", "Die 50 nächstgrößeren Firmen nach dem DAX", Europe),
        Index("tecdax", "TecDAX", "30 deutsche Firmen aus Technik, Medizin und Telefon", Europe),
        Fund("germany", "Deutschland", "MSCI Germany, ähnlich wie DAX und MDAX zusammen", Europe, MarketIds.Fund("ewg")),
        Fund("france", "Frankreich", "MSCI France, ähnlich wie der CAC 40", Europe, MarketIds.Fund("ewq")),
        Index("ftse100", "FTSE 100", "Die 100 größten Firmen der Londoner Börse", Europe),
        Index("ftse250", "FTSE 250", "Die 250 nächstgrößeren Firmen der Londoner Börse", Europe),
        Fund("uk", "Großbritannien", "MSCI UK, ähnlich wie der FTSE 100", Europe, MarketIds.Fund("ewu")),
        Fund("switzerland", "Schweiz", "MSCI Switzerland, ähnlich wie der SMI", Europe, MarketIds.Fund("ewl")),
        Fund("netherlands", "Niederlande", "MSCI Netherlands, ähnlich wie der AEX", Europe, MarketIds.Fund("ewn")),
        Fund("italy", "Italien", "MSCI Italy, ähnlich wie der FTSE MIB", Europe, MarketIds.Fund("ewi")),
        Fund("spain", "Spanien", "MSCI Spain, ähnlich wie der IBEX 35", Europe, MarketIds.Fund("ewp")),
        Fund("sweden", "Schweden", "MSCI Sweden, ähnlich wie der OMX Stockholm 30", Europe, MarketIds.Fund("ewd")),
        Index("atx", "ATX (Österreich)", "Die 20 größten Firmen der Wiener Börse", Europe),
        Fund("belgium", "Belgien", "MSCI Belgium: Pharma, Bier, Banken", Europe, MarketIds.Fund("ewk")) with { Extra = true },
        Fund("denmark", "Dänemark", "MSCI Denmark, geprägt von Novo Nordisk", Europe, MarketIds.Fund("eden")) with { Extra = true },
        Fund("finland", "Finnland", "MSCI Finland: Banken, Netze, Maschinen", Europe, MarketIds.Fund("efnl")) with { Extra = true },
        Index("nikkei", "Nikkei 225", "225 große Firmen der Börse Tokio", Asia),
        Fund("japan", "Japan", "MSCI Japan, ähnlich wie der TOPIX", Asia, MarketIds.Fund("ewj")) with { Live = "EWJ" },
        Fund("china", "China", "MSCI China: rund 600 Firmen, vor allem Internet", Asia, MarketIds.Fund("mchi")),
        Fund("india", "Indien", "MSCI India: Banken, Energie, IT-Dienste", Asia, MarketIds.Fund("inda")),
        Fund("taiwan", "Taiwan", "MSCI Taiwan, geprägt vom Chiphersteller TSMC", Asia, MarketIds.Fund("ewt")) with { Live = "EWT" },
        Fund("korea", "Südkorea", "MSCI Korea, geprägt von Samsung und SK Hynix", Asia, MarketIds.Fund("ewy")) with { Live = "EWY" },
        Fund("hongkong", "Hongkong", "MSCI Hong Kong: Versicherer, Börse, Immobilien", Asia, MarketIds.Fund("ewh")),
        Fund("australia", "Australien", "MSCI Australia: Banken und Bergbau", Asia, MarketIds.Fund("ewa")),
        Fund("singapore", "Singapur", "MSCI Singapore: vor allem Banken", Asia, MarketIds.Fund("ews")) with { Extra = true },
        Fund("israel", "Israel", "MSCI Israel: Banken, Pharma, Technologie", Asia, MarketIds.Fund("eis")) with { Extra = true },
        Fund("emerging", "Schwellenländer gesamt", "MSCI Emerging Markets: China, Taiwan, Indien und andere", Emerging, MarketIds.Fund("eem")),
        Fund("brazil", "Brasilien", "MSCI Brazil: Rohstoffe und Banken", Emerging, MarketIds.Fund("ewz")) with { Live = "EWZ" },
        Fund("mexico", "Mexiko", "MSCI Mexico: Konsum, Bergbau, Banken", Emerging, MarketIds.Fund("eww")),
        Fund("southafrica", "Südafrika", "MSCI South Africa: Goldminen, Medien, Banken", Emerging, MarketIds.Fund("eza")),
        Fund("saudi", "Saudi-Arabien", "MSCI Saudi Arabia: Banken und Öl", Emerging, MarketIds.Fund("ksa")) with { Extra = true },
        Fund("acwi", "Welt mit Schwellenländern", "MSCI ACWI, 47 Länder; ähnlich wie der FTSE All-World", Global, MarketIds.Fund("acwi"), 1) with { Extra = true },
    ];

    public static readonly IReadOnlyList<Asset> Commodities =
    [
        Good("gold", "Gold", "Fonds mit Goldbarren", Precious, MarketIds.GoldTrust, 2) with { Live = "XAU", Unit = Ounce },
        Good("silver", "Silber", "Fonds mit Silberbarren", Precious, MarketIds.SilverTrust, 3) with { Live = "XAG", Unit = Ounce },
        Good("platinum", "Platin", "Terminkontrakt bei OKX, seit Februar 2026", Precious, MarketIds.Contract("XPT"), 3) with { Live = "XPT", Unit = Ounce, Factor = 1 },
        Good("palladium", "Palladium", "Terminkontrakt bei OKX, seit Februar 2026", Precious, MarketIds.Contract("XPD"), 4) with { Live = "XPD", Unit = Ounce, Factor = 1 },
        Good("oil", "Öl", "Sorte Brent", Energy, MarketIds.Oil, 3) with { Live = "BZ", Unit = Barrel, Factor = 1 },
        Good("gas", "Erdgas USA", "Henry Hub; Gas in Europa ist meist teurer", Energy, MarketIds.Gas, 5) with { Live = "NG", LiveFactor = 1 / MegawattHourPerMmbtu, Unit = MegawattHour, Factor = 1 / MegawattHourPerMmbtu },
        Month("copper", "Kupfer", Industrial, "PCOPPUSDM", Ton, 1) with { Live = "XCU", LiveFactor = 1000 / KiloPerPound },
        Month("aluminium", "Aluminium", Industrial, "PALUMUSDM", Ton, 1),
        Month("wheat", "Weizen", Farming, "PWHEAMTUSDM", Ton, 1),
        Month("corn", "Mais", Farming, "PMAIZMTUSDM", Ton, 1),
        Month("soy", "Sojabohnen", Farming, "PSOYBUSDM", Ton, 1),
        // Die Quelle nennt US-Cent je Pfund.
        Month("coffee", "Kaffee", Farming, "PCOFFOTMUSDM", Kilo, 0.01m / KiloPerPound),
        Month("cocoa", "Kakao", Farming, "PCOCOUSDM", Ton, 1),
        Month("sugar", "Zucker", Farming, "PSUGAISAUSDM", Kilo, 0.01m / KiloPerPound),
    ];

    public static readonly IReadOnlyList<Asset> All = [World, .. Stocks, Goods, .. Commodities];

    public static Asset? Find(string id) => All.FirstOrDefault(a => a.Id == id);

    private static Asset Fund(string id, string name, string note, string group, string series, double limit = 2) => new(id, name, note, AssetClass.Stocks, group, series, limit);
    /// <summary>Echter Index mit eigenem Namen; Reihe und Fondsdatei tragen seine Kennung.</summary>
    private static Asset Index(string id, string name, string note, string group, double limit = 2) => new(id, name, note, AssetClass.Stocks, group, MarketIds.Index(id), limit) { Extra = true };
    private static Asset Good(string id, string name, string note, string group, string series, double limit) => new(id, name, note, AssetClass.Commodities, group, series, limit);
    private static Asset Month(string id, string name, string group, string code, string unit, decimal factor) =>
        new(id, name, "Weltmarktpreis, Schnitt je Monat", AssetClass.Commodities, group, "fred-" + code, 3) { Unit = unit, Factor = factor, Monthly = true };
}
