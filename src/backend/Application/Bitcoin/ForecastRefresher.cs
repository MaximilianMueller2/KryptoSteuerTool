using System.Collections.Concurrent;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using Microsoft.Extensions.DependencyInjection;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Prognose ohne Wartezeit: Ist schon einmal gerechnet worden, kommt dieser Stand sofort und der neue entsteht im Hintergrund (<see cref="ForecastView.Refreshing"/>). Nur die allererste Rechnung eines Coins lässt warten.
/// </summary>
public sealed class ForecastRefresher(IServiceScopeFactory scopes, BitcoinRefresher bitcoin, MarketRefresher market, ForecastCache cache, TimeProvider clock)
{
    /// <summary>So lange gilt ein Stand ohne neue Prüfung.</summary>
    private static readonly TimeSpan Age = TimeSpan.FromSeconds(20);

    /// <summary>Hat sich nichts geändert, ist die Prüfung in dieser Zeit fertig.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(250);

    /// <summary>So lange wartet die Bitcoin-Rechnung auf neue Kurse, bevor sie mit den gespeicherten beginnt.</summary>
    private static readonly TimeSpan PricePatience = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<string, SingleRun> _runs = new();

    /// <summary><c>null</c>, solange nicht mehr als vier Jahre Kurse vorliegen.</summary>
    /// <exception cref="HttpRequestException">Noch nie gerechnet und keine Quelle erreichbar.</exception>
    public async Task<ForecastView?> GetAsync(ChartCoin coin, CancellationToken cancellationToken)
    {
        var view = await LastAsync(coin, cancellationToken);
        // Beim ersten Start laden die Marktdaten noch: Dann fehlen günstige Zonen, Signale und Einflüsse, und die Seite soll nachfragen.
        return view is { Buy: null } && coin == ForecastService.Coins[0] && market.Loading ? view with { Refreshing = true } : view;
    }

    private async Task<ForecastView?> LastAsync(ChartCoin coin, CancellationToken cancellationToken)
    {
        var entry = cache.Of(coin.Symbol);
        var last = entry.Last;
        if (last is not null && clock.GetUtcNow() - entry.CheckedAt < Age) return last;
        var run = _runs.GetOrAdd(coin.Symbol, _ => new()).Start(() => UpdateAsync(coin, entry));
        if (last is null)
        {
            await run.WaitAsync(cancellationToken);
            return Current();
        }

        try
        {
            return await SingleRun.WithinAsync(run, Patience, cancellationToken) ? Current() : last with { Refreshing = true };
        }
        catch (HttpRequestException)
        {
            // Der letzte Stand trägt sein Datum und ist besser als eine Fehlermeldung.
            return last;
        }

        ForecastView? Current() => entry is { Waiting: true, Last: { } view } ? view with { Refreshing = true } : entry.Last;
    }

    private async Task UpdateAsync(ChartCoin coin, ForecastCache.Entry entry)
    {
        try
        {
            var bitcoinItself = coin == ForecastService.Coins[0];
            var prices = bitcoinItself ? bitcoin.Start() : Task.CompletedTask;
            var ready = await SingleRun.WithinAsync(prices, PricePatience, CancellationToken.None);
            await using var scope = scopes.CreateAsyncScope();
            var forecast = scope.ServiceProvider.GetRequiredService<ForecastService>();
            var view = await forecast.GetAsync(coin, CancellationToken.None);
            // Bei den übrigen Coins setzt ForecastService die Marke selbst. Hier muss sie auch wieder fallen, sonst hieße es bis zum Neustart „wird aktualisiert“.
            if (bitcoinItself) entry.Waiting = !ready;
            if (view is not null || ready) return;
            // Noch nichts gespeichert: Dann lohnt sich das Warten.
            await prices;
            await forecast.GetAsync(coin, CancellationToken.None);
            entry.Waiting = false;
        }
        finally
        {
            // Sind neuere Kurse noch unterwegs, sieht schon die nächste Anfrage wieder nach.
            entry.CheckedAt = entry.Waiting ? default : clock.GetUtcNow();
        }
    }
}
