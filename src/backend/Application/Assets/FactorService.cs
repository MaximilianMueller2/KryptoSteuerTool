using System.Collections.Concurrent;
using System.Globalization;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;
using Microsoft.Extensions.DependencyInjection;

namespace KryptoSteuer.Application.Assets;

/// <summary>Hält die Fach-Indikatoren je Klasse, bis neue Daten da sind.</summary>
public sealed class FactorCache
{
    /// <param name="Current">Gelten die gelesenen Reihen noch unverändert?</param>
    /// <param name="Day">Tag der Rechnung (UTC); mit dem nächsten verschieben sich Monate und Ränge.</param>
    internal sealed record Result(Func<bool> Current, DateOnly Day, IReadOnlyDictionary<string, FactorView> Views)
    {
        public bool Gaps { get; } = Views.Values.Any(v => v.Missing.Count > 0);
    }

    internal ConcurrentDictionary<AssetClass, Result> Known { get; } = new();
    internal ConcurrentDictionary<AssetClass, SingleRun> Runs { get; } = new();
}

/// <summary>Bewertung, Stimmung, Umfeld und Saison für Aktienmärkte und Rohstoffe. Rechnet nur mit gespeicherten Reihen und wartet nie auf eine fremde Quelle.</summary>
public sealed class FactorService(IServiceScopeFactory scopes, FactorCache cache, TimeProvider clock)
{
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(250), FirstPatience = TimeSpan.FromMinutes(1);

    /// <summary>Wer zuerst kommt, wartet auf die Rechnung; danach kommt immer sofort der letzte Stand, und der neue entsteht dahinter.</summary>
    /// <returns><c>null</c> für Coins und unbekannte Werte.</returns>
    public async Task<FactorView?> GetAsync(AssetClass kind, string id, CancellationToken cancellationToken)
    {
        if (kind == AssetClass.Crypto || AssetCatalog.Find(id.ToLowerInvariant()) is not { } asset || asset.Class != kind) return null;
        var known = cache.Known.GetValueOrDefault(kind);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (known is null || known.Day != today || !known.Current())
        {
            var run = cache.Runs.GetOrAdd(kind, _ => new()).Start(async () =>
            {
                using var scope = scopes.CreateScope();
                var views = await scope.ServiceProvider.GetRequiredService<FactorBuilder>().BuildAsync(kind, today, CancellationToken.None);
                cache.Known[kind] = new(scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>().Unchanged(), today, views);
            });
            await SingleRun.WithinAsync(run, known is null || known.Gaps ? FirstPatience : Patience, cancellationToken);
            known = cache.Known.GetValueOrDefault(kind) ?? throw new TimeoutException("Die Indikatoren werden noch gerechnet.");
        }

        return known.Views[asset.Id];
    }
}

/// <summary>Stellt die Fach-Indikatoren einer Klasse aus den gespeicherten Reihen zusammen, jeweils mit Zeugnis.</summary>
public sealed class FactorBuilder(IMarketSeriesStore store, IndicatorService indicators)
{
    /// <summary>Hälften für die Bewertung über viele Jahre.</summary>
    private const int UsSplit = 1994, GoodSplit = 1998, SilverSplit = 2000;

    /// <summary>Bis dahin waren diese Preise festgelegt und sagen über den Markt nichts.</summary>
    private static readonly DateOnly Free = new(1973, 1, 1);
    private static readonly string[] Fixed = ["gold", "silver", "oil"];

    /// <summary>Rohstoffe, deren Preis die Weltbank seit 1960 je Monat nennt.</summary>
    public static readonly IReadOnlyList<string> Priced = [.. AssetCatalog.Commodities.Select(a => a.Id).Where(id => id != "palladium")];

    private static readonly string[] StockSeries =
    [
        RiskIds.Shares, RiskIds.Yield10, RiskIds.Bill, RiskIds.Corporate, RiskIds.Prices, RiskIds.Sahm, RiskIds.Equities, RiskIds.Output, FactorIds.Profits, MarketIds.Vix, MarketIds.LargeCapEtf,
    ];

    /// <summary>Was angezeigt sein müsste; fehlt etwas davon, sagt die Oberfläche es.</summary>
    private static readonly string[] StockLines =
        [Factor.Buffett, Factor.Cape, Factor.Premium, Factor.Vix, Factor.Mood, Factor.Spread, Factor.Curve, Factor.Yield, Factor.ShortRate, Factor.Inflation, Factor.Sahm];
    private static readonly string[] GoodLines = [Factor.RealYield, Factor.Dollar, Factor.Inflation];

    /// <returns>Eine Ansicht für jeden Wert der Klasse, auch wenn noch Daten fehlen.</returns>
    public Task<IReadOnlyDictionary<string, FactorView>> BuildAsync(AssetClass kind, DateOnly today, CancellationToken cancellationToken) => kind == AssetClass.Stocks ? StocksAsync(today, cancellationToken) : GoodsAsync(today, cancellationToken);

    private async Task<IReadOnlyDictionary<string, FactorView>> StocksAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var entries = await indicators.EntriesAsync(AssetClass.Stocks, cancellationToken);
        await store.PreloadAsync(AssetCatalog.All.Where(a => a.Class == AssetClass.Stocks && a.Series.EndsWith("-total", StringComparison.Ordinal)).Select(a => FactorIds.FundValue(a.Series[..^"-total".Length])), cancellationToken);
        var series = await LoadAsync(StockSeries, cancellationToken);
        // Der Abstand zum 200-Day MA soll den Markt zeigen, nicht den Wechselkurs: deshalb in US-Dollar.
        var shares = TrendIndicators.Calculate(await store.LoadAsync(MarketIds.Fund("ivv"), cancellationToken), false);
        var shared = FactorMath.OfStocks(series, shares, today);
        var own = new Dictionary<string, IReadOnlyList<Factor>>();
        foreach (var asset in AssetCatalog.All.Where(a => a.Class == AssetClass.Stocks))
            own[asset.Id] = [.. shared, .. asset.Series.EndsWith("-total", StringComparison.Ordinal)
                ? FactorMath.OfFund(await store.LoadAsync(asset.Series, cancellationToken), await store.LoadAsync(FactorIds.FundValue(asset.Series[..^"-total".Length]), cancellationToken)) : []];

        var split = IndicatorService.SplitOf(AssetClass.Stocks);
        var markets = entries.Where(e => e.Asset != AssetCatalog.World && !e.Asset.Extra).ToArray();
        var beside = entries.ToDictionary(e => e.Asset.Id, e => FactorMath.Beside(e.Lines(), own[e.Asset.Id]));
        var records = FactorSignals.Records(FactorSignals.Stocks, [.. markets.Select(e => (e.Asset.Id, beside[e.Asset.Id]))]);
        var months = entries.ToDictionary(e => e.Asset.Id, e => MonthlyReturns.Calculate(e.Points, today));
        var winter = Seasonality.Winter([.. markets.Select(e => months[e.Asset.Id])], split);
        var later = LaterOfStocks(series, shared, today);
        return own.ToDictionary(o => o.Key, o => View(
            AssetCatalog.Find(o.Key)!, o.Value, FactorSignals.Stocks, records, beside.GetValueOrDefault(o.Key), later, months.TryGetValue(o.Key, out var m) ? Seasonality.Calculate(m, split) : null, winter, StockLines, today));
    }

    private async Task<IReadOnlyDictionary<string, FactorView>> GoodsAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var goods = AssetCatalog.All.Where(a => a.Class == AssetClass.Commodities).ToArray();
        var series = await LoadAsync(
            [RiskIds.Yield10, RiskIds.Prices, MarketIds.Dollar, FactorIds.GoldVolatility, FactorIds.OilVolatility, .. goods.SelectMany(a => new[] { FactorIds.WorldBank(a.Id), FactorIds.Positions(a.Id) })], cancellationToken);
        var shared = FactorMath.OfGoods(series, today);
        var own = goods.ToDictionary(a => a.Id, a => (IReadOnlyList<Factor>)[.. shared, .. FactorMath.OfGood(a.Id, series, today)]);
        var prices = Priced.ToDictionary(id => id, id => (IReadOnlyList<SeriesPoint>)[.. series[FactorIds.WorldBank(id)].Where(p => p.Day >= Free || !Fixed.Contains(id))]);
        var markets = prices.Select(p => (Asset: p.Key, Lines: TrendIndicators.Calculate(p.Value, true))).Where(m => m.Lines is not null).Select(m => (m.Asset, FactorMath.Beside(m.Lines!, own[m.Asset]))).ToArray();
        var records = FactorSignals.Records(FactorSignals.Goods, markets);
        var real = LaterOfPrices(series, own, prices, today);
        return own.ToDictionary(o => o.Key, o => View(
            AssetCatalog.Find(o.Key)!, o.Value, FactorSignals.Goods, records, markets.FirstOrDefault(m => m.Asset == o.Key).Item2, [.. real(o.Key), .. o.Key is "gold" or "silver" ? LaterOfSilver(series, o.Value, today) : []],
            prices.TryGetValue(o.Key, out var p) ? Seasonality.Calculate(MonthlyReturns.Calculate(p, today), GoodSplit) : null, null, [.. GoodLines, .. Priced.Contains(o.Key) ? [Factor.RealPrice] : Array.Empty<string>()], today));
    }

    private static FactorView View(
        Asset asset, IReadOnlyList<Factor> factors, IReadOnlyList<FactorSignal> signals, IReadOnlyList<SignalRecord> records, TrendLines? lines, IReadOnlyList<LaterReturns> later, SeasonView? season, WinterRecord? winter,
        IReadOnlyList<string> expected, DateOnly today)
    {
        var known = factors.Where(f => f.Points.Count > 0).ToArray();
        // Ein Zeugnis gehört nur zu einem Wert, für den es den Indikator auch gibt.
        string[] ids = [.. signals.Where(s => s.For(asset.Id) && known.Any(f => f.Id == s.Signal.Indicator)).Select(s => s.Signal.Id)];
        return new(
            asset.Id, asset.Name, [.. known.Where(f => !f.Hidden).Select(LineOf)], [.. records.Where(r => ids.Contains(r.Id))],
            lines is null ? [] : [.. FactorSignals.Own(signals, asset.Id, lines).Where(r => ids.Contains(r.Id))], FactorSignals.Active(signals, asset.Id, factors, today),
            [.. later.Where(l => known.Any(f => f.Id == l.Indicator))], season, winter, [.. expected.Where(id => known.All(f => f.Id != id))]);
    }

    private static FactorLine LineOf(Factor factor)
    {
        var start = factor.Points[0].Day;
        var now = factor.Points[^1];
        // Unter fünf Jahren sagt ein Rang wenig.
        var rank = now.Day.DayNumber - start.DayNumber < 5 * 365 ? (double?)null : Math.Round(factor.Points.Count(p => p.Value < now.Value) * 100d / factor.Points.Count, 1);
        return new(factor.Id, start, [.. factor.Points.Select(p => p.Day.DayNumber - start.DayNumber)], [.. factor.Points.Select(p => Short(p.Value))], rank);
    }

    /// <summary>US-Aktien nach Abzug der Inflation in den zehn Jahren nach günstigen und teuren Zeiten; gemessen am Rang unter allen früheren Monaten.</summary>
    private static IReadOnlyList<LaterReturns> LaterOfStocks(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, IReadOnlyList<Factor> shared, DateOnly today)
    {
        var m = new MonthGrid(series, MonthGrid.Index(today));
        var price = Real(m, m.Fill(MonthGrid.UsShares(series)));
        return [.. new[] { (Factor.Buffett, Factor.BuffettRank, false), (Factor.Cape, Factor.CapeRank, false), (Factor.Premium, Factor.PremiumRank, true) }
            .Select(x =>
            {
                // Bei der Risikoprämie heißt hoch günstig.
                var zones = Zones(m, shared.First(f => f.Id == x.Item2), v => (x.Item3 ? 100 - v : v) switch { < 100 / 3d => 0, < 200 / 3d => 1, _ => 2 });
                return LaterYears.Calculate(x.Item1, 10, MonthGrid.First.Year, UsSplit, [new(zones, price)], Now(zones));
            }).OfType<LaterReturns>()];
    }

    /// <summary>Reale Preise aller Rohstoffe in den fünf Jahren danach; die Lage heute ist die des jeweiligen Rohstoffs.</summary>
    private static Func<string, IReadOnlyList<LaterReturns>> LaterOfPrices(
        IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, IReadOnlyDictionary<string, IReadOnlyList<Factor>> own, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> prices, DateOnly today)
    {
        var m = new MonthGrid(new Dictionary<string, IReadOnlyList<SeriesPoint>>(prices) { [RiskIds.Prices] = series[RiskIds.Prices] }, MonthGrid.Index(today));
        var markets = prices.Keys.Where(id => own[id].Any(f => f.Id == Factor.RealPrice))
            .ToDictionary(id => id, id => new LaterYears.Market(Zones(m, own[id].First(f => f.Id == Factor.RealPrice), v => v switch { < -20 => 0, <= 20 => 1, _ => 2 }), Real(m, m.Mean(id))));
        var all = markets.Count == 0 ? null : LaterYears.Calculate(Factor.RealPrice, 5, MonthGrid.First.Year, GoodSplit, [.. markets.Values], null);
        return id => all is null || !markets.TryGetValue(id, out var market) ? [] : [all with { Now = Now(market.Zones) switch { 0 => "low", 1 => "middle", 2 => "high", _ => null } }];
    }

    /// <summary>Silber im Vergleich zu Gold in den drei Jahren nach einem niedrigen, mittleren und hohen Verhältnis.</summary>
    private static IReadOnlyList<LaterReturns> LaterOfSilver(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, IReadOnlyList<Factor> own, DateOnly today)
    {
        if (own.FirstOrDefault(f => f.Id == Factor.GoldSilver) is not { } ratio) return [];
        var m = new MonthGrid(series, MonthGrid.Index(today));
        // Ein hohes Verhältnis heißt: Silber ist gemessen an Gold günstig.
        var zones = Zones(m, ratio, v => v switch { > 80 => 0, >= 50 => 1, _ => 2 });
        var (gold, silver) = (m.Mean(FactorIds.WorldBank("gold")), m.Mean(FactorIds.WorldBank("silver")));
        var price = m.Each(t => t < MonthGrid.Index(Free) ? null : silver[t] / gold[t]);
        return LaterYears.Calculate(Factor.GoldSilver, 3, MonthGrid.First.Year, SilverSplit, [new(zones, price)], Now(zones)) is { } later ? [later] : [];
    }

    /// <summary>Lage im letzten bekannten Monat; Preise der Weltbank kommen mit etwas Verzug.</summary>
    private static int? Now(int?[] zones) => zones.TakeLast(MonthGrid.Stale + 1).LastOrDefault(z => z is not null);

    private static double?[] Real(MonthGrid m, double?[] price)
    {
        var cpi = m.Of(RiskIds.Prices);
        return m.Each(t => price[t] / cpi[t]);
    }

    private static int?[] Zones(MonthGrid m, Factor factor, Func<double, int> of)
    {
        var known = factor.Points.ToDictionary(p => MonthGrid.Index(p.Day), p => p.Value);
        return [.. Enumerable.Range(0, m.Last + 1).Select(t => known.TryGetValue(t, out var v) ? of(v) : (int?)null)];
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> LoadAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
    {
        await store.PreloadAsync(ids, cancellationToken);
        var result = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var id in ids) result[id] = await store.LoadAsync(id, cancellationToken);
        return result;
    }

    private static double Short(double value) => double.Parse(value.ToString("G5", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
