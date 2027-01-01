using System.Collections.Concurrent;
using System.Globalization;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using Microsoft.Extensions.DependencyInjection;

namespace KryptoSteuer.Application.Assets;

/// <param name="Year">Prognose für ein Jahr; <c>null</c>, solange sie nicht verlässlich ist.</param>
public sealed record OutlookAsset(string Id, string Name, string Note, string Group, bool Monthly, DateOnly Day, OutlookRange? Year);

/// <param name="Missing">Namen der Werte, zu denen noch Kurse fehlen.</param>
public sealed record OutlookBoard(AssetClass Class, string Currency, IReadOnlyList<OutlookAsset> Assets, IReadOnlyList<string> Missing);

/// <summary>Prognose eines Werts samt bisherigem Verlauf. Beträge gelten in <see cref="Currency"/>.</summary>
/// <param name="Unit">Einheit des Kurses; <c>null</c>, wenn er nur ein Index ist (heute = 100, mit Ausschüttungen).</param>
/// <param name="Price">Kurs, von dem aus gerechnet wird.</param>
/// <param name="Start">Tag 0 des Verlaufs.</param>
/// <param name="Ai">Stand der jüngsten KI-Analyse und die Spannen mit ihrer Korrektur; <c>null</c> ohne Analyse.</param>
/// <param name="Buy">Günstige Zonen, gemessen am 200-Week MA; <c>null</c>, solange Vorgeschichte fehlt oder der Kurs kaum schwankt.</param>
public sealed record AssetOutlookView(
    string Id, string Name, string Note, string Group, bool Monthly, string Currency, string? Unit, double Price, DateOnly Start, IReadOnlyList<int> Days, IReadOnlyList<double> Closes, AssetForecast Outlook, BuyView? Buy, Ai.AiBlendView? Ai = null);

/// <summary>Hält die Rechnung je Klasse, bis neue Kurse da sind.</summary>
public sealed class AssetForecastCache
{
    /// <param name="Current">Gelten die gelesenen Kurse noch unverändert?</param>
    internal sealed record Result(Func<bool> Current, OutlookBoard Board, IReadOnlyDictionary<string, AssetOutlookView> Views);

    internal ConcurrentDictionary<AssetClass, Result> Known { get; } = new();
    internal ConcurrentDictionary<AssetClass, SingleRun> Runs { get; } = new();
}

/// <summary>Kursprognose für Aktienmärkte und Rohstoffe. Rechnet nur mit gespeicherten Kursen und wartet nie auf eine fremde Quelle.</summary>
public sealed class AssetForecastService(IServiceScopeFactory scopes, AssetForecastCache cache)
{
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(250), FirstPatience = TimeSpan.FromMinutes(1);

    /// <summary>So viele Jahre Vorgeschichte zeigt das Schaubild.</summary>
    private const int ShownYears = 5;

    public async Task<OutlookBoard> GetBoardAsync(AssetClass kind, CancellationToken cancellationToken) => (await ResultAsync(kind, cancellationToken)).Board;

    /// <returns><c>null</c>, wenn die App den Wert nicht kennt oder noch keine Kurse hat.</returns>
    public async Task<AssetOutlookView?> GetAsync(AssetClass kind, string id, CancellationToken cancellationToken) => (await ResultAsync(kind, cancellationToken)).Views.GetValueOrDefault(id.ToLowerInvariant());

    /// <summary>Wer zuerst kommt, wartet auf die Rechnung; danach kommt immer sofort der letzte Stand, und der neue entsteht dahinter.</summary>
    private async Task<AssetForecastCache.Result> ResultAsync(AssetClass kind, CancellationToken cancellationToken)
    {
        var known = cache.Known.GetValueOrDefault(kind);
        // Die Rechnung hängt allein an den Kursen, nicht an der Uhr.
        if (known is not null && known.Current()) return known;
        var run = cache.Runs.GetOrAdd(kind, _ => new()).Start(async () =>
        {
            using var scope = scopes.CreateScope();
            Asset[] assets = [.. AssetCatalog.All.Where(a => a.Class == kind)];
            var store = scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>();
            var (series, currency) = await AssetPoints.LoadAsync(store, assets, CancellationToken.None);
            var stocks = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
            if (kind == AssetClass.Commodities)
            {
                await store.PreloadAsync(StockSigns.Series, CancellationToken.None);
                foreach (var id in StockSigns.Series) stocks[id] = await store.LoadAsync(id, CancellationToken.None);
            }

            cache.Known[kind] = Calculate(kind, assets, series, StockEffects.Of(stocks), currency, store.Unchanged());
        });
        // Fehlten eben noch Kurse, lohnt das Warten; sonst nur, wenn die Rechnung ohnehin gleich fertig ist.
        await SingleRun.WithinAsync(run, known is null || known.Board.Missing.Count > 0 ? FirstPatience : Patience, cancellationToken);
        return cache.Known.GetValueOrDefault(kind) ?? throw new TimeoutException("Die Prognose wird noch gerechnet.");
    }

    private static AssetForecastCache.Result Calculate(AssetClass kind, Asset[] assets, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, StockEffects? stocks, string currency, Func<bool> current)
    {
        // Tageskurse und Monatsmittel schwanken verschieden und werden deshalb nie gemeinsam gerechnet.
        var forecasts = assets.GroupBy(a => a.Monthly)
            .SelectMany(g => AssetOutlook.Calculate([.. g.Select(a => new OutlookMarket(a.Id, series[a.Id], a.Extra, a.Id == "oil" ? stocks : null))], kind == AssetClass.Stocks ? OutlookRules.Stocks : g.Key ? OutlookRules.MonthlyCommodities : OutlookRules.Commodities)).ToDictionary(f => f.Key, f => f.Value);
        Asset[] known = [.. assets.Where(a => forecasts.ContainsKey(a.Id))];
        return new(
            current,
            new(kind, currency, [.. known.Select(a => new OutlookAsset(a.Id, a.Name, a.Note, a.Group, a.Monthly, forecasts[a.Id].Day, forecasts[a.Id].Horizons.First(h => h.Months == 12).Range))], [.. assets.Except(known).Select(a => a.Name)]),
            known.ToDictionary(a => a.Id, a => ViewOf(a, [.. series[a.Id].Where(p => p.Value > 0)], currency, forecasts[a.Id])));
    }

    private static AssetOutlookView ViewOf(Asset asset, SeriesPoint[] points, string currency, AssetForecast forecast)
    {
        var index = AssetPoints.IsIndex(asset);
        var factor = index ? 100 / (double)points[^1].Value : (double)asset.Factor!.Value;
        SeriesPoint[] shown = [.. points.Where(p => p.Day >= points[^1].Day.AddYears(-ShownYears))];
        return new(
            asset.Id, asset.Name, asset.Note, asset.Group, asset.Monthly, currency, index ? null : asset.Unit ?? "", Price(points[^1]), shown[0].Day,
            [.. shown.Select(p => p.Day.DayNumber - shown[0].Day.DayNumber)], [.. shown.Select(Price)], forecast, BuyOf(points, factor, forecast));

        double Price(SeriesPoint p) => double.Parse(((double)p.Value * factor).ToString("G5", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    /// <summary>Günstige Zonen rechnen mit Kalendertagen; an Tagen ohne Handel gilt der letzte Kurs.</summary>
    private static BuyView? BuyOf(SeriesPoint[] points, double factor, AssetForecast forecast)
    {
        var closes = new double[points[^1].Day.DayNumber - points[0].Day.DayNumber + 1];
        for (int i = 0, next = 0; i < closes.Length; i++)
        {
            while (next + 1 < points.Length && points[next + 1].Day.DayNumber - points[0].Day.DayNumber <= i) next++;
            closes[i] = (double)points[next].Value * factor;
        }

        return BuyZones.Calculate(closes, points[0].Day, [], points[0].Day) is { } buy
            ? buy with { Zones = [.. buy.Zones.Select(z => z with { Reached = [.. AssetOutlook.DipMonths.Select(m => forecast.Reach(z.To / closes[^1] - 1, m)).OfType<double>()] })] }
            : null;
    }
}
