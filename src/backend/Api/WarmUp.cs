using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Api;

/// <summary>
/// Rechnet nach dem Start vor, was sonst der erste Besuch einer Seite abwarten müsste: Marktdaten, die Bitcoin-Prognose, danach die übrigen Coins, einer nach dem anderen, zuletzt Aktienmärkte und Rohstoffe.
/// Abschaltbar über <c>WarmUp:Enabled=false</c>.
/// </summary>
public sealed class WarmUp(BitcoinRefresher bitcoin, MarketRefresher market, ForecastRefresher forecasts, IServiceScopeFactory scopes, IConfiguration configuration, ILogger<WarmUp> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("WarmUp:Enabled", true)) return;
        // Den Start der API nicht aufhalten.
        await Task.Yield();
        _ = bitcoin.Start();
        _ = market.Start();
        foreach (var coin in ForecastService.Coins)
        {
            try
            {
                await forecasts.GetAsync(coin, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Dann rechnet der erste Besuch der Seite.
                logger.LogWarning("Prognose für {Coin} nicht vorbereitet: {Message}", coin.Symbol, ex.Message);
            }
        }

        foreach (var kind in new[] { AssetClass.Stocks, AssetClass.Commodities })
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<AssetForecastService>().GetBoardAsync(kind, stoppingToken);
                await scope.ServiceProvider.GetRequiredService<FactorService>().GetAsync(kind, kind == AssetClass.Stocks ? AssetCatalog.World.Id : AssetCatalog.Goods.Id, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Prognose und Indikatoren für {Class} nicht vorbereitet: {Message}", kind, ex.Message);
            }
        }
    }
}
