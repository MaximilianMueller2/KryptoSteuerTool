using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Assets;

/// <summary>Eine Zahl zur Wirtschaft eines Landes.</summary>
/// <param name="Id">Kennung aus <see cref="StoryIds.Measures"/>.</param>
/// <param name="Change">Veränderung in sechs Monaten; <c>null</c>, wenn der Vergleichswert fehlt.</param>
/// <param name="Months">Verlauf der letzten drei Jahre, ein Wert je Monat.</param>
public sealed record CountryFigure(string Id, DateOnly Month, double Value, double? Change, IReadOnlyList<double> Months);

/// <summary>Ausschüttung der letzten zwölf Monate in Prozent des Werts.</summary>
/// <param name="Rank">So viel Prozent der früheren Werte waren niedriger; <c>null</c> bei kurzer Geschichte.</param>
public sealed record DividendLevel(double Yield, double? Rank);

/// <summary>Ein Aktienmarkt in der Vergleichstabelle.</summary>
/// <param name="RateChange">Veränderung des Zinses für zehn Jahre in sechs Monaten in Prozentpunkten.</param>
/// <param name="Tie">Gleichlauf mit dem Weltmarkt, 0 bis 1.</param>
public sealed record MarketRow(string Id, string Name, string Group, DividendLevel? Dividend, double? Rate, double? RateChange, double? Tie);

/// <param name="FiguresOf">Worauf sich die Zahlen zur Wirtschaft beziehen, falls nicht auf den Markt selbst.</param>
/// <param name="Currency">Währung des Markts; <c>null</c> bei mehreren.</param>
/// <param name="Payouts">Nennt die Quelle Ausschüttungen? Bei Rohstoffen und beim Nasdaq 100 nicht.</param>
/// <param name="Tie">Gleichlauf der Wochenveränderungen mit dem Weltmarkt in drei Jahren.</param>
/// <param name="Stock">Lagerbestand, nur bei einigen Rohstoffen.</param>
/// <param name="Profile">Steckbrief mit Stand und Quellen.</param>
public sealed record AssetStory(
    string Id, string Name, AssetClass Class, string? Currency, bool Payouts, IReadOnlyList<ReturnSplit> Splits, Composition? Composition, string? FiguresOf, IReadOnlyList<CountryFigure> Figures, DividendLevel? Dividend, double? Tie,
    StockLevel? Stock, AssetProfile? Profile)
{
    /// <summary>Ausschüttungen stecken im Verlauf, die Quelle weist sie aber nicht einzeln aus.</summary>
    public bool Reinvested { get; init; }
}

/// <summary>Hält die Vergleichstabelle, bis neue Daten da sind.</summary>
public sealed class StoryCache
{
    internal (Func<bool> Current, IReadOnlyList<MarketRow> Rows)? Table { get; set; }
}

/// <summary>Erzählt zu einem Aktienmarkt oder Rohstoff, woher seine Entwicklung kam und was dahintersteckt. Rechnet nur mit gespeicherten Reihen.</summary>
public sealed class AssetStoryService(IMarketSeriesStore store, IFundReportStore funds, StoryCache cache, TimeProvider clock)
{
    private const int TieWeeks = 156, LeastWeeks = 100, FigureMonths = 36;

    /// <summary>Zahlen der OECD erscheinen ein bis drei Monate später; Älteres ist kein heutiger Stand.</summary>
    private const int StaleMonths = 6;
    private const string Total = "-total";
    /// <summary>Der Verlauf des Nasdaq 100 stammt vom Index, seine Zusammensetzung von diesem Fonds.</summary>
    private const string NasdaqFund = "iqq";

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    /// <returns><c>null</c>, wenn die App den Wert nicht kennt.</returns>
    public async Task<AssetStory?> GetAsync(string id, CancellationToken cancellationToken)
    {
        if (AssetCatalog.Find(id.ToLowerInvariant()) is not { } asset) return null;
        var (country, fund) = (Countries.Of(asset.Id), FundOf(asset));
        var points = await store.LoadAsync(asset.Series, cancellationToken);
        var value = fund is null ? points : await store.LoadAsync(FactorIds.FundValue(fund), cancellationToken);
        var usd = await store.LoadAsync(MarketIds.UsdPerEur, cancellationToken);
        var stocks = asset.Class == AssetClass.Stocks;
        var currency = stocks ? country.Currency : "USD";
        var splits = ReturnSplits.Calculate(new(value, fund is null ? null : points, usd, await PerEuroAsync(currency, usd, cancellationToken), asset.Monthly) { Growth = asset.Id == "us" ? await GrowthAsync(cancellationToken) : new Dictionary<string, double>() });
        return new(asset.Id, asset.Name, asset.Class, currency, fund is not null, splits, (fund ?? HolderOf(asset)) is { } holder ? Compositions.Of(await funds.LoadAsync(holder, cancellationToken)) : null,
            country.CodeName, stocks && country.Code is { } code ? await FiguresAsync(code, cancellationToken) : [], fund is null ? null : DividendOf(points, value),
            stocks && asset != AssetCatalog.World ? TieOf(points, await store.LoadAsync(AssetCatalog.World.Series, cancellationToken)) : null, stocks ? null : await StockAsync(asset.Id, cancellationToken), AssetProfiles.Of(asset.Id)) { Reinvested = IsIndex(asset) };
    }

    /// <summary>Alle Aktienmärkte nebeneinander.</summary>
    public async Task<IReadOnlyList<MarketRow>> GetTableAsync(CancellationToken cancellationToken)
    {
        if (cache.Table is { } known && known.Current()) return known.Rows;
        string[] ids = [.. AssetCatalog.Stocks.SelectMany(a => new[] { a.Series, FundOf(a) is { } fund ? FactorIds.FundValue(fund) : null, Countries.Of(a.Id).Code is { } code ? StoryIds.Oecd(StoryIds.LongRate, code) : null }).OfType<string>(), AssetCatalog.World.Series];
        await store.PreloadAsync(ids, cancellationToken);
        var world = await store.LoadAsync(AssetCatalog.World.Series, cancellationToken);
        var rows = new List<MarketRow>();
        foreach (var asset in AssetCatalog.Stocks)
        {
            var points = await store.LoadAsync(asset.Series, cancellationToken);
            if (points.Count == 0) continue;
            var dividend = FundOf(asset) is { } fund ? DividendOf(points, await store.LoadAsync(FactorIds.FundValue(fund), cancellationToken)) : null;
            var rate = Countries.Of(asset.Id).Code is { } code ? FigureOf(StoryIds.LongRate, await store.LoadAsync(StoryIds.Oecd(StoryIds.LongRate, code), cancellationToken)) : null;
            rows.Add(new(asset.Id, asset.Name, asset.Group, dividend, rate?.Value, rate?.Change, TieOf(points, world)));
        }

        cache.Table = (store.Unchanged(ids), rows);
        return rows;
    }

    private static bool IsIndex(Asset asset) => asset.Series == MarketIds.Index(asset.Id);

    /// <summary>Fondsdatei eines Index, dessen Verlauf nicht aus einem US-Fonds stammt.</summary>
    private static string? HolderOf(Asset asset) => asset.Id == "nasdaq" ? NasdaqFund : IsIndex(asset) ? asset.Id : null;

    private static string? FundOf(Asset asset) => asset.Class == AssetClass.Stocks && asset.Series.EndsWith(Total, StringComparison.Ordinal) ? asset.Series[..^Total.Length] : null;

    /// <summary>Einheiten der Währung je Euro; leer, wenn es keine einzelne gibt oder ihr Kurs fehlt.</summary>
    private async Task<IReadOnlyList<SeriesPoint>> PerEuroAsync(string? currency, IReadOnlyList<SeriesPoint> usd, CancellationToken cancellationToken) => currency switch
    {
        null => [],
        "USD" => usd,
        "EUR" => [.. usd.Select(p => p with { Value = 1 })],
        "SAR" => [.. usd.Select(p => p with { Value = p.Value * Countries.RiyalPerDollar })],
        "TWD" => Cross(await store.LoadAsync(StoryIds.TaiwanPerDollar, cancellationToken), usd),
        _ => await store.LoadAsync(StoryIds.PerEuro(currency), cancellationToken),
    };

    /// <summary>Kurs je US-Dollar mal US-Dollar je Euro.</summary>
    private static IReadOnlyList<SeriesPoint> Cross(IReadOnlyList<SeriesPoint> perDollar, IReadOnlyList<SeriesPoint> usd)
    {
        var rates = usd.ToDictionary(p => p.Day, p => p.Value);
        return [.. perDollar.Where(p => rates.ContainsKey(p.Day)).Select(p => p with { Value = p.Value * rates[p.Day] })];
    }

    /// <summary>Wachstum der US-Unternehmensgewinne, soweit veröffentlicht: ein Jahr und fünf Jahre.</summary>
    private async Task<IReadOnlyDictionary<string, double>> GrowthAsync(CancellationToken cancellationToken)
    {
        var profits = await store.LoadAsync(FactorIds.Profits, cancellationToken);
        var result = new Dictionary<string, double>();
        if (profits.Count == 0 || profits[^1].Day < Today.AddMonths(-9)) return result;
        foreach (var (period, years) in new[] { ("year", 1), ("five", 5) })
            if (profits.FirstOrDefault(p => p.Day == profits[^1].Day.AddYears(-years)) is { Value: > 0 } before) result[period] = (double)(profits[^1].Value / before.Value - 1) * 100;
        return result;
    }

    private async Task<IReadOnlyList<CountryFigure>> FiguresAsync(string code, CancellationToken cancellationToken)
    {
        var result = new List<CountryFigure>();
        foreach (var measure in StoryIds.Measures)
            if (FigureOf(measure, await store.LoadAsync(StoryIds.Oecd(measure, code), cancellationToken)) is { } figure) result.Add(figure);
        return result;
    }

    private CountryFigure? FigureOf(string id, IReadOnlyList<SeriesPoint> points)
    {
        if (points.Count == 0 || points[^1].Day < Today.AddMonths(-StaleMonths)) return null;
        var (last, before) = (points[^1], points.FirstOrDefault(p => p.Day == points[^1].Day.AddMonths(-6)));
        return new(id, last.Day, (double)last.Value, before == default ? null : (double)(last.Value - before.Value), [.. points.Where(p => p.Day > last.Day.AddMonths(-FigureMonths)).Select(p => (double)p.Value)]);
    }

    private static DividendLevel? DividendOf(IReadOnlyList<SeriesPoint> total, IReadOnlyList<SeriesPoint> value)
    {
        var factors = FactorMath.OfFund(total, value);
        if (factors.FirstOrDefault(f => f.Id == Factor.Dividend) is not { Points.Count: > 0 } yields) return null;
        return new(Math.Round(yields.Points[^1].Value, 2), factors.First(f => f.Id == Factor.DividendRank).Points is { Count: > 0 } ranks ? Math.Round(ranks[^1].Value) : null);
    }

    private async Task<StockLevel?> StockAsync(string id, CancellationToken cancellationToken)
    {
        if (StoryIds.Stocks(id) is not { } series) return null;
        var points = await store.LoadAsync(series, cancellationToken);
        return StoryIds.Crops.Contains(id) ? StockLevels.Yearly(points, Today) : StockLevels.Weekly(points, Today);
    }

    /// <summary>Korrelation der Wochenveränderungen; Tage taugen nicht, weil die Börsen zu verschiedenen Zeiten schließen.</summary>
    public static double? TieOf(IReadOnlyList<SeriesPoint> points, IReadOnlyList<SeriesPoint> world)
    {
        if (points.Count == 0 || world.Count == 0) return null;
        var (a, b) = (points.ToDictionary(p => p.Day, p => (double)p.Value), world.ToDictionary(p => p.Day, p => (double)p.Value));
        // Mittwoch, weil dann am seltensten Feiertag ist.
        var days = a.Keys.Where(d => d.DayOfWeek == DayOfWeek.Wednesday && b.ContainsKey(d)).Order().TakeLast(TieWeeks + 1).ToArray();
        if (days.Length < LeastWeeks) return null;
        var moves = days.Skip(1).Zip(days, (now, then) => (X: Math.Log(a[now] / a[then]), Y: Math.Log(b[now] / b[then]))).ToArray();
        var (x, y) = (moves.Average(m => m.X), moves.Average(m => m.Y));
        var spread = Math.Sqrt(moves.Sum(m => (m.X - x) * (m.X - x)) * moves.Sum(m => (m.Y - y) * (m.Y - y)));
        return spread == 0 ? null : Math.Round(moves.Sum(m => (m.X - x) * (m.Y - y)) / spread, 2);
    }
}
