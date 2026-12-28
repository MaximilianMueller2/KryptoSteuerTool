using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Assets;

/// <summary>Gespeicherte Kurse aller Aktienmärkte oder Rohstoffe, in Euro, solange die Referenzkurse der EZB da sind; gemischt wird nie.</summary>
internal static class AssetPoints
{
    public static async Task<(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> Series, string Currency)> LoadAsync(IMarketSeriesStore store, IReadOnlyCollection<Asset> assets, CancellationToken cancellationToken)
    {
        await store.PreloadAsync(assets.Select(a => a.Series).Append(MarketIds.UsdPerEur), cancellationToken);
        var rates = await store.LoadAsync(MarketIds.UsdPerEur, cancellationToken);
        var series = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var asset in assets)
        {
            var points = await store.LoadAsync(asset.Series, cancellationToken);
            series[asset.Id] = rates.Count > 0 ? Euro.From(points, rates, asset.Monthly) : points;
        }

        return (series, rates.Count > 0 ? "EUR" : "USD");
    }

    /// <summary>Ein Fondsanteil sagt niemandem etwas, und der Punktestand des Nasdaq 100 gilt in US-Dollar: Beide stehen als Index da.</summary>
    public static bool IsIndex(Asset asset) => asset.Factor is null || asset.Unit == AssetCatalog.Points;
}
