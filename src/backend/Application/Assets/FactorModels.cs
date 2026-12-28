using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Application.Assets;

/// <summary>Reihen, die nur die Fach-Indikatoren brauchen.</summary>
public static class FactorIds
{
    /// <summary>Gewinne aller US-Unternehmen nach Steuern, aufs Jahr hochgerechnet, je Quartal.</summary>
    public const string Profits = RiskIds.Prefix + "CP";
    /// <summary>Erwartete Schwankung von Gold und Öl aus Optionspreisen (Cboe).</summary>
    public const string GoldVolatility = "fred-GVZCLS", OilVolatility = "fred-OVXCLS";

    /// <summary>Preis eines Rohstoffs in US-Dollar je Monat seit 1960 (Weltbank).</summary>
    public static string WorldBank(string asset) => "wb-" + asset;
    /// <summary>Käufe minus Verkäufe großer Spekulanten am Terminmarkt in Prozent aller offenen Kontrakte (CFTC); der Tag ist der Stichtag, veröffentlicht wird drei Tage später.</summary>
    public static string Positions(string asset) => "cot-" + asset;
    /// <summary>Wert eines Fondsanteils ohne Ausschüttungen; zusammen mit der Reihe samt Ausschüttungen ergibt er deren Höhe.</summary>
    public static string FundValue(string ticker) => ticker + "-nav";
}

/// <param name="Day">Ab diesem Tag war der Wert bekannt.</param>
public readonly record struct FactorPoint(DateOnly Day, double Value);

/// <summary>Ein Fach-Indikator. Jeder Wert steht an dem Tag, an dem man ihn kannte, nicht an dem, den er beschreibt.</summary>
/// <param name="Keep">So viele Tage gilt ein Wert ohne neuen weiter.</param>
/// <param name="Hidden">Dient nur einem Signal und wird nicht gezeichnet.</param>
public sealed record Factor(string Id, IReadOnlyList<FactorPoint> Points, int Keep, bool Hidden = false)
{
    public const string Buffett = "buffett", BuffettRank = "buffettRank", Cape = "cape", CapeRank = "capeRank", Premium = "premium", PremiumRank = "premiumRank", Dividend = "dividend", DividendRank = "dividendRank",
        Vix = "vix", Spread = "spread", SpreadJump = "spreadJump", Mood = "mood", Curve = "curve", Yield = "yield10", YieldChange = "yieldChange", ShortRate = "shortRate", ShortRateChange = "shortRateChange",
        Inflation = "inflation", InflationChange = "inflationChange", Sahm = "sahm", RealPrice = "realPrice", GoldSilver = "goldSilver", Positions = "cot", PositionIndex = "cotIndex", OptionVolatility = "optionVolatility",
        RealYield = "realYield", RealYieldChange = "realYieldChange", Dollar = "dollar", DollarChange = "dollarChange", CopperGold = "copperGold";
}

/// <summary>Ein Signal aus einem Fach-Indikator.</summary>
/// <param name="Split">Erstes Jahr des zweiten Zeitraums; die Reihen reichen verschieden weit zurück.</param>
/// <param name="Only">Gilt nur für diese Werte; <c>null</c> für alle.</param>
public sealed record FactorSignal(TrendSignal Signal, int Split, IReadOnlyList<string>? Only = null)
{
    public bool For(string asset) => Only is null || Only.Contains(asset);
}

/// <summary>Verlauf für das Schaubild. <paramref name="Days"/> zählt ab <paramref name="Start"/>.</summary>
/// <param name="Rank">Anteil der früheren Werte darunter, 0 bis 100; <c>null</c> bei kurzer Geschichte.</param>
public sealed record FactorLine(string Id, DateOnly Start, IReadOnlyList<int> Days, IReadOnlyList<double> Values, double? Rank);

/// <param name="Key">low, middle oder high.</param>
/// <param name="Yearly">Mittlere Veränderung je Jahr in Prozent; <c>null</c>, wenn die Lage nicht vorkam.</param>
public sealed record LaterGroup(string Key, int Months, double? Yearly);
/// <param name="Cases">So viele getrennte Folgezeiträume stecken darin.</param>
public sealed record LaterHalf(int From, int To, int Cases, IReadOnlyList<LaterGroup> Groups);
/// <summary>Was in den Jahren nach günstigen, mittleren und teuren Zeiten kam.</summary>
/// <param name="Now">Heutige Lage.</param>
public sealed record LaterReturns(string Indicator, int Years, string? Now, IReadOnlyList<LaterHalf> Halves);

/// <summary>Mittlere Veränderung eines Kalendermonats in Prozent, je Zeitraum.</summary>
public sealed record SeasonMonth(int Month, double First, double Second);
/// <param name="Steady">So viele Monate lagen in beiden Zeiträumen auf derselben Seite des Durchschnitts; bei reinem Zufall wäre es etwa die Hälfte.</param>
public sealed record SeasonView(int From, int Split, int To, IReadOnlyList<SeasonMonth> Months, int Steady);
/// <summary>Winterhalbjahr (November bis April) gegen Sommerhalbjahr in allen Märkten.</summary>
public sealed record WinterRecord(SignalVerdict Verdict, IReadOnlyList<SignalHalf> Halves);

/// <summary>Was bei diesem Wert allein auf ein Signal folgte, gemessen wie <see cref="SignalHalf.Gain"/>; <c>null</c>, wenn es zu selten vorkam. Ein Signal kann bei den meisten helfen und bei einem nie.</summary>
public sealed record OwnRecord(string Id, double? First, double? Second);

/// <summary>Bewertung, Stimmung, Umfeld und Saison eines Aktienmarkts oder Rohstoffs.</summary>
/// <param name="Records">Zeugnis über alle Werte der Klasse, <paramref name="Own"/> dasselbe nur für diesen.</param>
/// <param name="Active">Signale, die heute bestehen.</param>
/// <param name="Missing">Indikatoren, zu denen noch Daten fehlen.</param>
public sealed record FactorView(
    string Id, string Name, IReadOnlyList<FactorLine> Lines, IReadOnlyList<SignalRecord> Records, IReadOnlyList<OwnRecord> Own, IReadOnlyList<string> Active, IReadOnlyList<LaterReturns> Later, SeasonView? Season, WinterRecord? Winter,
    IReadOnlyList<string> Missing);
