using System.Globalization;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Assets;

public sealed record AssetLine(string Id, string Name, SeriesView Values);

/// <summary>Verlauf eines Markts oder Rohstoffs, dazu zum Vergleich der ganze Markt.</summary>
/// <param name="Start">Tag 0 der Reihen.</param>
/// <param name="Currency">EUR, ohne Kurse der EZB USD.</param>
/// <param name="Compare"><c>null</c>, wenn der Wert selbst der ganze Markt ist oder dessen Reihe fehlt.</param>
public sealed record AssetHistory(DateOnly Start, string Currency, bool Monthly, AssetLine Asset, AssetLine? Compare);

/// <summary>Liefert die lange Geschichte eines Werts erst, wenn jemand ihn ansieht; in der Marktlage stehen sonst 40 Reihen auf Vorrat.</summary>
public sealed class AssetHistoryService(IMarketSeriesStore store)
{
    /// <returns><c>null</c>, wenn die App den Wert nicht kennt.</returns>
    public async Task<AssetHistory?> GetAsync(string id, CancellationToken cancellationToken)
    {
        if (AssetCatalog.Find(id) is not { } asset) return null;
        var rates = await store.LoadAsync(MarketIds.UsdPerEur, cancellationToken);
        var whole = asset.Class == AssetClass.Stocks ? AssetCatalog.World : AssetCatalog.Goods;

        async Task<AssetLine> Line(Asset a)
        {
            var points = await store.LoadAsync(a.Series, cancellationToken);
            var shown = (rates.Count > 0 ? Euro.From(points, rates, a.Monthly) : points).Where(p => p.Day >= MarketService.Start).ToArray();
            return new(a.Id, a.Name, new([.. shown.Select(p => p.Day.DayNumber - MarketService.Start.DayNumber)],
                [.. shown.Select(p => double.Parse(p.Value.ToString("G6", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture))]));
        }

        var compare = asset == whole ? null : await Line(whole);
        return new(MarketService.Start, rates.Count > 0 ? "EUR" : "USD", asset.Monthly, await Line(asset), compare is { Values.Days.Count: > 0 } ? compare : null);
    }
}
