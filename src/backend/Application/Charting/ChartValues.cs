using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Charting;

/// <summary>Findet zu einem Aktienmarkt, Rohstoff oder einer Aktie den geprüften Kontrakt und wertet ihn aus.</summary>
public sealed class ChartValues(AssetChartService charts, EquityService equities, IStockCandles stocks, IMarketSeriesStore series)
{
    /// <returns><c>null</c>, wenn es den Wert oder die Zeitebene nicht gibt.</returns>
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar und nichts zwischengespeichert.</exception>
    public async Task<AssetChart?> ChartAsync(ChartKind kind, string id, string timeframe, CancellationToken cancellationToken)
    {
        if (Timeframe.Of(timeframe) is null || await FindAsync(kind, id, cancellationToken) is not { } found) return null;
        return found.Value is { } value ? await charts.GetAsync(value, timeframe, await EuroAsync(cancellationToken), cancellationToken) : new(null, found.Gap);
    }

    /// <returns><c>null</c>, wenn es den Wert nicht gibt.</returns>
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar und nichts zwischengespeichert.</exception>
    public async Task<AssetCharts?> SummaryAsync(ChartKind kind, string id, CancellationToken cancellationToken)
    {
        if (await FindAsync(kind, id, cancellationToken) is not { } found) return null;
        return found.Value is { } value ? await charts.SummaryAsync(value, await EuroAsync(cancellationToken), cancellationToken) : new([], [], found.Gap);
    }

    private async Task<(ChartValue? Value, ChartGap? Gap)?> FindAsync(ChartKind kind, string id, CancellationToken cancellationToken)
    {
        if (kind == ChartKind.Equities)
        {
            if (await equities.FindAsync(id, cancellationToken) is not { } equity) return null;
            var symbol = StockContracts.SymbolOf(equity);
            if (!equity.American || !await stocks.IsListedAsync(symbol, cancellationToken)) return (null, ChartGap.NoContract);
            var days = await charts.DaysAsync(symbol, cancellationToken);
            return StockContracts.Fits([.. days.Select(c => new SeriesPoint(DateOnly.FromDateTime(c.At.UtcDateTime), (decimal)c.Close))], equity) ? (new(kind, equity.Id, symbol), null) : (null, ChartGap.Mismatch);
        }

        var wanted = kind == ChartKind.Commodities ? AssetClass.Commodities : AssetClass.Stocks;
        if (kind == ChartKind.Coins || AssetCatalog.Find(id) is not { } asset || asset.Class != wanted) return null;
        return ChartValue.Of(asset) is { } value ? (value, null) : (null, ChartGap.NoContract);
    }

    private async Task<decimal?> EuroAsync(CancellationToken cancellationToken) => await series.LoadAsync(MarketIds.UsdPerEur, cancellationToken) is { Count: > 0 } points ? points[^1].Value : null;
}
