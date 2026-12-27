using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Api;

/// <summary>
/// Rechnet nach dem Start vor, was sonst der erste Besuch einer Seite abwarten müsste: Marktdaten, die Bitcoin-Prognose und danach die übrigen Coins, einer nach dem anderen.
/// Abschaltbar über <c>WarmUp:Enabled=false</c>.
/// </summary>
public sealed class WarmUp(BitcoinRefresher bitcoin, MarketRefresher market, ForecastRefresher forecasts, IConfiguration configuration, ILogger<WarmUp> logger) : BackgroundService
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
    }
}
