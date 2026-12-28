using System.Globalization;
using KryptoSteuer.Application.Assets;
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

    private const int Average = 200, AverageMonths = 10, Year = 365;

    /// <param name="Limit">Ab so viel Prozent über oder unter dem 200-Tage-Schnitt gilt der Trend als bullish oder bearish; je stärker etwas schwankt, desto mehr.</param>
    private sealed record Item(string Id, string Name, string Note, string Series, double Limit, string? Symbol = null, bool Shown = true);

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

        // Aktien und Rohstoffe stehen in Euro, denn der Wechselkurs gehört zum Ergebnis. Ohne Kurse der EZB bleiben sie in US-Dollar und sagen das auch.
        var rates = Points(MarketIds.UsdPerEur);
        MarketAsset? Of(Asset a)
        {
            var usd = Points(a.Series);
            var points = rates.Count > 0 ? Euro.From(usd, rates, a.Monthly) : usd;
            var item = new Item(a.Id, a.Name, a.Note, a.Series, a.Limit, Shown: false);
            var asset = a.Monthly ? MonthlyOf(item, points) : Asset(item, points, MarketSignals.LagOf(a.Series));
            return asset is null ? null : asset with
            {
                Group = a.Group, Monthly = a.Monthly, Currency = rates.Count > 0 ? "EUR" : "USD", Unit = a.Unit,
                Euro = rates.Count > 0 ? new(asset.Month, asset.Quarter, asset.Year) : null,
                Price = a.Factor is { } factor ? Short((double)((a.Unit == AssetCatalog.Points ? usd : points)[^1].Value * factor)) : null,
            };
        }

        MarketAsset? Coin(Item i, IReadOnlyList<SeriesPoint> points) =>
            Asset(i, points, 0) is not { } coin ? null : rates.Count > 0 && Asset(i, Euro.From(points, rates), 0) is { } euro ? coin with { Euro = new(euro.Month, euro.Quarter, euro.Year) } : coin;
        MarketWorld WithGaps(MarketWorld w, Asset index, IEnumerable<Asset> all) =>
            w with { Missing = [.. all.Prepend(index).Where(a => a.Id != w.Index?.Id && w.Assets.All(x => x.Id != a.Id)).Select(a => a.Name)] };

        MarketAsset[] Assets(IEnumerable<Asset> items) => [.. items.Select(Of).OfType<MarketAsset>()];

        // Umfeld: dieselben Kennzahlen wie bei Bitcoin, aber mit der Erklärung für diesen Markt und ohne den Rückblick, der nur für Bitcoin gilt.
        MarketSignal[] Around(string world, params (string Id, string Why)[] wanted) =>
            [.. wanted.Join(signals, w => w.Id, s => s.Id, (w, s) => s with { Area = world, Why = w.Why, Evidence = null })];

        var bitcoin = data.Closes.Length == 0 ? null
            : Coin(new(Bitcoin, "Bitcoin", "Kurs in US-Dollar", "btc-usd", 2, "BTC"), [.. data.Closes.Select((c, i) => new SeriesPoint(data.Start.AddDays(i), (decimal)c))]);
        var stocks = Assets(AssetCatalog.Stocks);
        var commodities = Assets(AssetCatalog.Commodities);

        MarketWorld Coins(string id, string name, string note, string returns, string index, IReadOnlyList<string> members)
        {
            var basket = Coin(new(id, name, note, index, 4), Chain(Points(returns)));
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

            return World(id, basket, coins, around, []);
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
            WithGaps(World(Stocks, Of(AssetCatalog.World), stocks, stocksAround, stocks), AssetCatalog.World, AssetCatalog.Stocks),
            WithGaps(World(Commodities, Of(AssetCatalog.Goods), commodities, commoditiesAround, commodities), AssetCatalog.Goods, AssetCatalog.Commodities),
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

    /// <param name="members">Zählen neben <paramref name="index"/> zum Trend; jede Gruppe gleich viel, damit zehn Länder Europas nicht mehr wiegen als die USA.</param>
    private static MarketWorld World(string id, MarketAsset? index, IReadOnlyList<MarketAsset> assets, IReadOnlyList<MarketSignal> around, IReadOnlyList<MarketAsset> members)
    {
        var trend = new List<double>();
        if (index is not null) trend.Add(index.Scale.Position);
        if (members.Count > 0) trend.Add(members.GroupBy(a => a.Group).Average(g => g.Average(a => a.Scale.Position)));
        if (trend.Count == 0) return new(id, null, index, assets, around);
        var scales = around.Where(s => s.Scale is not null).Select(s => s.Scale!.Position).ToArray();
        return new(id, Math.Round(scales.Length == 0 ? trend.Average() : (trend.Average() + scales.Average()) / 2, 3), index, assets, around);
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
        var spark = Enumerable.Range(0, Year / 7 + 1).Select(i => values[^(1 + 7 * (Year / 7 - i))]).Where(double.IsFinite).Select(Short).ToArray();
        return new(item.Id, item.Name, item.Note, item.Symbol, item.Shown ? item.Series : null, points[^1].Day, Change(30), Change(90), Change(Year), Math.Round(average, 2), limits.Tone(average),
            limits.Scale(average, MarketSignals.SignedP), spark) { High = double.IsFinite(values[^Year]) ? Below(values.TakeLast(Year)) : null };
    }

    /// <summary>Monatsdurchschnitte: verglichen mit dem Schnitt der letzten zehn Monate, dem üblichen Gegenstück zu 200 Tagen.</summary>
    private static MarketAsset? MonthlyOf(Item item, IReadOnlyList<SeriesPoint> points)
    {
        if (points.Count < AverageMonths) return null;
        var (values, last) = (points.ToDictionary(p => p.Day, p => (double)p.Value), (double)points[^1].Value);
        double? Change(int months) => values.TryGetValue(points[^1].Day.AddMonths(-months), out var then) && then > 0 ? Math.Round((last / then - 1) * 100, 2) : null;
        var average = (last / points.TakeLast(AverageMonths).Average(p => (double)p.Value) - 1) * 100;
        var limits = new MarketSignals.Limits(item.Limit, -item.Limit);
        return new(item.Id, item.Name, item.Note, null, null, points[^1].Day, Change(1), Change(3), Change(12), Math.Round(average, 2), limits.Tone(average), limits.Scale(average, MarketSignals.SignedP),
            [.. points.TakeLast(13).Select(p => Short((double)p.Value))]) { High = points.Count < 12 ? null : Below(points.TakeLast(12).Select(p => (double)p.Value)) };
    }

    private static double Below(IEnumerable<double> values)
    {
        var known = values.Where(double.IsFinite).ToArray();
        return Math.Round((known[^1] / known.Max() - 1) * 100, 2);
    }

    /// <summary>Fünf gültige Stellen reichen für Schaubild und Anzeige.</summary>
    private static double Short(double value) => double.Parse(value.ToString("G5", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static decimal? Before(IReadOnlyList<SeriesPoint> points, DateOnly day)
    {
        for (var i = points.Count - 1; i >= 0; i--)
            if (points[i].Day <= day) return points[i].Value;
        return null;
    }
}
