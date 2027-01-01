using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Api;

/// <summary>
/// Rechnet nach dem Start vor, was sonst der erste Besuch einer Seite abwarten müsste: Marktlage und Bitcoin-Prognose, danach Aktienmärkte, Rohstoffe und fehlende Rückrechnungen der übrigen Coins, mehrere gleichzeitig.
/// Abschaltbar über <c>WarmUp:Enabled=false</c>.
/// </summary>
public sealed class WarmUp(BitcoinRefresher bitcoin, MarketRefresher market, ForecastRefresher forecasts, IServiceScopeFactory scopes, IConfiguration configuration, ILogger<WarmUp> logger) : BackgroundService
{
    /// <summary>Jede Prognose verteilt sich selbst auf mehrere Kerne: Mehr Aufträge zugleich sparten gemessen kaum Zeit, kosteten aber deutlich mehr Rechenzeit (siehe docs/07-betrieb.md).</summary>
    private const int MostAtOnce = 2;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("WarmUp:Enabled", true)) return;
        // Den Start der API nicht aufhalten.
        await Task.Yield();
        _ = bitcoin.Start();
        _ = market.Start();
        // Was die Startseite braucht, kommt zuerst. Jede Rechnung hat ihren eigenen Datenbankkontext; ein Teil der Kerne bleibt für die Seiten frei, die gerade jemand öffnet.
        (string Name, Func<IServiceProvider, CancellationToken, Task> Run)[] jobs =
        [
            ("Marktlage", (sp, token) => sp.GetRequiredService<MarketService>().GetAsync(token)),
            ("Bitcoin", (sp, token) => sp.GetRequiredService<BitcoinService>().GetAsync(token)),
            .. new[] { AssetClass.Stocks, AssetClass.Commodities }.SelectMany(kind => new (string, Func<IServiceProvider, CancellationToken, Task>)[]
            {
                ($"Prognose {kind}", (sp, token) => sp.GetRequiredService<AssetForecastService>().GetBoardAsync(kind, token)),
                ($"Indikatoren {kind}", (sp, token) => sp.GetRequiredService<FactorService>().GetAsync(kind, kind == AssetClass.Stocks ? AssetCatalog.World.Id : AssetCatalog.Goods.Id, token)),
            }),
            ("Vergleich der Aktienmärkte", (sp, token) => sp.GetRequiredService<AssetStoryService>().GetTableAsync(token)),
            ("Black-Swan-Barometer", (sp, token) => sp.GetRequiredService<RiskService>().GetAsync(token)),
            ("Indikatoren Krypto", (sp, token) => sp.GetRequiredService<IndicatorService>().GetBoardAsync(AssetClass.Crypto, token)),
            .. ForecastService.Coins.Skip(1).Select(coin => ($"Prognose {coin.Symbol}", (Func<IServiceProvider, CancellationToken, Task>)((sp, token) => sp.GetRequiredService<ForecastService>().PrepareAsync(coin, token)))),
        ];
        // Die größte Rechnung beginnt allein: Zusammen mit einer zweiten wartete die Seite Prognose direkt nach dem Start gemessen anderthalb Sekunden länger.
        await RunAsync(("Prognose BTC", (_, token) => forecasts.GetAsync(ForecastService.Coins[0], token)), stoppingToken);
        await Parallel.ForEachAsync(jobs, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 4, 1, MostAtOnce), CancellationToken = stoppingToken }, async (job, token) => await RunAsync(job, token));
        // Das Vorrechnen braucht kurz ein Mehrfaches dessen, was bleibt. Einmal aufgeräumt, bekommt das Betriebssystem den Rest zurück.
        IdleTidy.Tidy();

        async Task RunAsync((string Name, Func<IServiceProvider, CancellationToken, Task> Run) job, CancellationToken token)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await job.Run(scope.ServiceProvider, token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Dann rechnet der erste Besuch der Seite.
                logger.LogWarning("{Name} nicht vorbereitet: {Message}", job.Name, ex.Message);
            }
        }
    }
}
