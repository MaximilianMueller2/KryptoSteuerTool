namespace KryptoSteuer.Api.Exchanges;

/// <summary>
/// Hintergrundjob: ruft alle Konten mit API-Zugang beim Start der App und danach täglich (Standard 03:30 UTC) ab. Dazwischen prüft er auch ohne offene
/// Oberfläche alle paar Minuten die Kontostände und holt bei einer Änderung die Buchungen.
/// Eigener Hosted Service statt Hangfire/Quartz, weil ein einziger täglicher Lauf für eine Person reicht.
/// Abschaltbar über <c>Exchanges:AutoRefresh:Enabled=false</c>.
/// </summary>
public sealed class ExchangeRefreshService(
    ExchangeHub hub, IConfiguration configuration, TimeProvider clock, ILogger<ExchangeRefreshService> logger, TimeSpan? runAtUtc = null) : BackgroundService
{
    private static readonly TimeSpan WatchEvery = TimeSpan.FromMinutes(5);
    private readonly TimeSpan _runAt = runAtUtc ?? new TimeSpan(3, 30, 0);

    public static DateTimeOffset NextRun(DateTimeOffset now, TimeSpan runAtUtc)
    {
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero) + runAtUtc;
        return today > now ? today : today.AddDays(1);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!ExchangeServiceCollectionExtensions.AutoRefreshEnabled(configuration)) return;
        // Den Start der API nicht aufhalten.
        await Task.Yield();
        try
        {
            while (true)
            {
                await RunOnceAsync(() => hub.RefreshAsync(ExchangeHub.MinAge, stoppingToken));
                var next = NextRun(clock.GetUtcNow(), _runAt);
                for (var left = next - clock.GetUtcNow(); left > TimeSpan.Zero; left = next - clock.GetUtcNow())
                {
                    await Task.Delay(left < WatchEvery ? left : WatchEvery, clock, stoppingToken);
                    if (clock.GetUtcNow() < next) await RunOnceAsync(() => hub.WatchAsync(stoppingToken));
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Die App wird beendet.
        }
    }

    private async Task RunOnceAsync(Func<Task> run)
    {
        try
        {
            await run();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Z. B. Datenbank noch nicht bereit: der Job darf daran nicht enden.
            logger.LogWarning(ex, "Automatischer Abruf der Börsen fehlgeschlagen");
        }
    }
}
