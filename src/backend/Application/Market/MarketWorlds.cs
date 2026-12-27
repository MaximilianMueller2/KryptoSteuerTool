using System.Globalization;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Market;

/// <summary>
/// Lage je Markt: Bitcoin, OG-Coins, Altcoins, Aktien und Rohstoffe. Der Trend der Kurse und das Umfeld zählen je zur Hälfte; ohne Kurse gibt es keine Lage.
/// Die Grenzen sind gängige Faustregeln und stehen in docs/11-markt.md.
/// </summary>
public static class MarketWorlds
{
    public const string Bitcoin = "bitcoin", Og = "og", Alts = "alts", Stocks = "stocks", Commodities = "commodities";
    /// <summary>Kurven der beiden Coin-Körbe, am ersten Tag 100.</summary>
    public const string OgIndex = "og-index", AltIndex = "alt-index";

    private const int Average = 200, Year = 365;

    /// <param name="Limit">Ab so viel Prozent über oder unter dem 200-Tage-Schnitt gilt der Trend als bullish oder bearish; je stärker etwas schwankt, desto mehr.</param>
    private sealed record Item(string Id, string Name, string Note, string Series, double Limit, string? Symbol = null, bool Shown = true);

    private static readonly Item[] StockItems =
    [
        new("world", "Aktien weltweit", "MSCI World, 23 Industrieländer", MarketIds.WorldEtf, 1), new("us", "USA", "S&P 500, die 500 größten US-Firmen", MarketIds.LargeCapEtf, 1),
        new("tech", "US-Technologie", "Apple, Microsoft, Nvidia und andere", MarketIds.TechEtf, 1), new("europe", "Europa", "350 große Firmen", MarketIds.EuropeEtf, 1),
        new("germany", "Deutschland", "Große und mittlere Firmen", MarketIds.GermanyEtf, 1), new("emerging", "Schwellenländer", "China, Taiwan, Indien und andere", MarketIds.EmergingEtf, 1),
    ];

    private static readonly Item[] CommodityItems =
    [
        new("gold", "Gold", "Fonds mit Goldbarren", MarketIds.GoldTrust, 2), new("silver", "Silber", "Fonds mit Silberbarren", MarketIds.SilverTrust, 3), new("oil", "Öl", "Brent, je Fass", MarketIds.Oil, 3),
        new("goods", "Rohstoffe gesamt", "S&P GSCI: Energie, Metalle, Landwirtschaft", MarketIds.GoodsTrust, 2),
    ];

    private static readonly Dictionary<string, string> CoinNames = new()
    {
        ["eth"] = "Ethereum", ["ltc"] = "Litecoin", ["xrp"] = "XRP", ["doge"] = "Dogecoin", ["dash"] = "Dash", ["xlm"] = "Stellar", ["bch"] = "Bitcoin Cash", ["etc"] = "Ethereum Classic", ["ada"] = "Cardano",
        ["xmr"] = "Monero", ["zec"] = "Zcash", ["link"] = "Chainlink", ["bnb"] = "BNB", ["sol"] = "Solana", ["trx"] = "TRON", ["hype"] = "Hyperliquid", ["avax"] = "Avalanche", ["sui"] = "Sui", ["near"] = "NEAR",
        ["uni"] = "Uniswap", ["hbar"] = "Hedera", ["tao_bittensor"] = "Bittensor", ["shib"] = "Shiba Inu", ["aave"] = "Aave",
    };

    public static IReadOnlyList<MarketWorld> Build(MarketData data, IReadOnlyList<MarketSignal> signals)
    {
        IReadOnlyList<SeriesPoint> Points(string id) => data.Series.TryGetValue(id, out var p) ? p : [];
        var last = data.Start.AddDays(data.Closes.Length - 1);
        MarketAsset? Asset(Item i, IReadOnlyList<SeriesPoint> points, int lag) => AssetOf(i, points, last, lag);
        MarketAsset[] Assets(Item[] items) => [.. items.Select(i => Asset(i, Points(i.Series), MarketSignals.LagOf(i.Series))).OfType<MarketAsset>()];

        // Umfeld: dieselben Kennzahlen wie bei Bitcoin, aber mit der Erklärung für diesen Markt und ohne den Rückblick, der nur für Bitcoin gilt.
        MarketSignal[] Around(string world, params (string Id, string Why)[] wanted) =>
            [.. wanted.Join(signals, w => w.Id, s => s.Id, (w, s) => s with { Area = world, Why = w.Why, Evidence = null })];

        var bitcoin = data.Closes.Length == 0 ? null
            : Asset(new(Bitcoin, "Bitcoin", "Kurs in US-Dollar", "btc-usd", 2, "BTC"), [.. data.Closes.Select((c, i) => new SeriesPoint(data.Start.AddDays(i), (decimal)c))], 0);
        var stocks = Assets(StockItems);
        var commodities = Assets(CommodityItems);

        MarketWorld Coins(string id, string name, string note, string returns, string index, IReadOnlyList<string> members)
        {
            var basket = Asset(new(id, name, note, index, 4), Chain(Points(returns)), 0);
            var coins = members.Select(c => Asset(new(c, CoinNames[c], "", MarketIds.CoinPrice(c), 4, c.Split('_')[0].ToUpperInvariant(), false), Points(MarketIds.CoinPrice(c)), 0)).OfType<MarketAsset>().ToArray();
            List<MarketSignal> around = [];
            void Add(string signal, string title, double value, Func<double, string> text, string reading, MarketSignals.Limits limits, string why) =>
                around.Add(new(signal, id, title, text(value), reading, limits.Tone(value), limits.Scale(value, text), why, null));

            if (basket?.Quarter is { } own && bitcoin?.Quarter is { } other)
            {
                var ahead = ((1 + own / 100) / (1 + other / 100) - 1) * 100;
                Add("ahead", "Vorsprung vor Bitcoin", ahead, MarketSignals.SignedP, $"In 90 Tagen liefen sie {MarketSignals.P(Math.Abs(ahead))} {(ahead < 0 ? "schlechter" : "besser")} als Bitcoin.", new(5, -5),
                    "Laufen andere Coins besser als Bitcoin, sind Anleger bereit, mehr zu riskieren. Fallen sie zurück, ziehen sich viele auf Bitcoin zurück.");
            }

            if (coins.Length >= 3)
            {
                var up = coins.Count(c => c.Average > 0);
                Add("breadth", "Wie viele steigen mit?", up * 100d / coins.Length, v => MarketSignals.P(v, 0), $"{up} von {coins.Length} Coins liegen über ihrem Durchschnitt der letzten 200 Tage.", new(66, 33),
                    "Ein Anstieg trägt eher, wenn viele Coins mitziehen. Steigen nur ein oder zwei, hängt alles an ihnen.");
            }

            if (bitcoin is not null)
                around.Add(new("bitcoin", id, "Bitcoin als Zugpferd", MarketSignals.SignedP(bitcoin.Average), $"Bitcoin liegt {MarketSignals.P(Math.Abs(bitcoin.Average))} {(bitcoin.Average < 0 ? "unter" : "über")} dem Durchschnitt der letzten 200 Tage.",
                    bitcoin.Tone, bitcoin.Scale, "Fast alle Coins folgen Bitcoin, meist mit stärkeren Ausschlägen in beide Richtungen.", null));
            var stable = Points(MarketIds.DominanceStable);
            if (stable.Count > 0 && Before(stable, stable[^1].Day.AddDays(-30)) is { } then)
            {
                var parked = (double)(stable[^1].Value - then);
                Add("parked", "Geparktes Geld (Stablecoins)", parked, MarketSignals.Points2, $"Der Anteil der Stablecoins am Kryptomarkt ist in 30 Tagen um {MarketSignals.N(Math.Abs(parked), 2)} Punkte {(parked < 0 ? "gesunken" : "gestiegen")}.", new(-0.5, 0.5),
                    "Steigt der Anteil, haben viele verkauft und warten ab. Sinkt er, fließt das Geld wieder in Coins.");
            }

            return World(id, basket, coins, around, basket is null ? [] : [basket]);
        }

        var stocksAround = Around(Stocks,
            ("vix", "Der VIX misst, wie starke Schwankungen Anleger am US-Aktienmarkt erwarten. Über 25 herrscht Unruhe."),
            ("rates", "Sinkende Zinsen verbilligen Kredite für Firmen und machen Aktien gegenüber Anleihen attraktiver. Steigende bremsen sie."),
            ("real", "Werfen sichere Anleihen nach Inflation mehr ab, verlieren Aktien an Reiz, vor allem teure Technologiewerte."),
            ("cycle-us", "Im Aufschwung wachsen Umsätze und Gewinne der Firmen, im Abschwung schrumpfen sie. Die Börse nimmt das meist einige Monate vorweg."),
            ("recession", "In Rezessionen brechen Gewinne ein, und Aktien fielen bisher meist deutlich."));
        var commoditiesAround = Around(Commodities,
            ("dollar", "Rohstoffe werden in Dollar gehandelt. Wird er schwächer, sind sie für alle anderen billiger, und die Nachfrage steigt."),
            ("real", "Gold und Silber werfen keine Zinsen ab. Bringen sichere Anleihen nach Inflation mehr, werden sie weniger attraktiv."),
            ("cycle-us", "Läuft die Wirtschaft, braucht sie mehr Öl, Kupfer und Silber. Im Abschwung sinkt der Verbrauch."));

        return
        [
            new(Bitcoin, ScoreOf(signals), bitcoin, [], []),
            Coins(Og, "OG-Coins", "Zwölf Coins, die es seit 2017 oder länger gibt, nach Größe gewichtet", MarketIds.OgReturn, OgIndex, AltcoinMarket.Established),
            Coins(Alts, "Altcoins", "Die 50 größten übrigen Coins ohne Stablecoins, nach Größe gewichtet", MarketIds.AltReturn, AltIndex, AltcoinMarket.Newer),
            World(Stocks, stocks.FirstOrDefault(a => a.Id == "world"), stocks, stocksAround, stocks),
            World(Commodities, commodities.FirstOrDefault(a => a.Id == "goods"), commodities, commoditiesAround, commodities),
        ];
    }

    /// <summary>Lage von Bitcoin: Jeder Bereich zählt gleich viel, egal wie viele Kennzahlen er hat.</summary>
    public static double? ScoreOf(IEnumerable<MarketSignal> signals)
    {
        var areas = signals.Where(s => s.Scale is not null).GroupBy(s => s.Area).Select(g => g.Average(s => s.Scale!.Position)).ToArray();
        return areas.Length == 0 ? null : areas.Average();
    }

    /// <summary>Reiht tägliche Veränderungen in Prozent aneinander; am Tag vor der ersten steht die Kurve bei 100.</summary>
    public static IReadOnlyList<SeriesPoint> Chain(IReadOnlyList<SeriesPoint> returns)
    {
        if (returns.Count == 0) return [];
        var level = 100d;
        var result = new List<SeriesPoint> { new(returns[0].Day.AddDays(-1), 100) };
        foreach (var r in returns) result.Add(new(r.Day, Math.Round((decimal)(level *= 1 + (double)r.Value / 100), 3)));
        return result;
    }

    private static MarketWorld World(string id, MarketAsset? index, IReadOnlyList<MarketAsset> assets, IReadOnlyList<MarketSignal> around, IReadOnlyList<MarketAsset> trend)
    {
        if (trend.Count == 0) return new(id, null, index, assets, around);
        var course = trend.Average(a => a.Scale.Position);
        var scales = around.Where(s => s.Scale is not null).Select(s => s.Scale!.Position).ToArray();
        return new(id, Math.Round(scales.Length == 0 ? course : (course + scales.Average()) / 2, 3), index, assets, around);
    }

    /// <summary>Ohne 200 Tage Geschichte gibt es keinen Trend und damit keinen Eintrag.</summary>
    private static MarketAsset? AssetOf(Item item, IReadOnlyList<SeriesPoint> points, DateOnly last, int lag)
    {
        if (points.Count == 0) return null;
        const int count = Year + Average;
        var values = MarketMath.Align(points, last.AddDays(1 - count), count, lag);
        var average = MarketMath.AboveAverage(values, Average)[^1];
        if (!double.IsFinite(average)) return null;
        double? Change(int days) => values[^(days + 1)] is > 0 and var then ? Math.Round((values[^1] / then - 1) * 100, 2) : null;
        var limits = new MarketSignals.Limits(item.Limit, -item.Limit);
        var spark = Enumerable.Range(0, Year / 7 + 1).Select(i => values[^(1 + 7 * (Year / 7 - i))]).Where(double.IsFinite).Select(v => double.Parse(v.ToString("G5", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)).ToArray();
        return new(item.Id, item.Name, item.Note, item.Symbol, item.Shown ? item.Series : null, points[^1].Day, Change(30), Change(90), Change(Year), Math.Round(average, 2), limits.Tone(average),
            limits.Scale(average, MarketSignals.SignedP), spark);
    }

    private static decimal? Before(IReadOnlyList<SeriesPoint> points, DateOnly day)
    {
        for (var i = points.Count - 1; i >= 0; i--)
            if (points[i].Day <= day) return points[i].Value;
        return null;
    }
}
