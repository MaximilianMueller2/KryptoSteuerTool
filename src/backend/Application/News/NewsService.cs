using System.Collections.Concurrent;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Social;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.News;

/// <param name="Reaction">Bewegung des gefragten Coins in 24 Stunden und was früher auf ähnliche folgte.</param>
/// <param name="Refreshing">Im Hintergrund kommen gerade neue Beiträge oder Kurse; gleich noch einmal fragen.</param>
public sealed record NewsView(IReadOnlyList<NewsItem> Items, NewsBalance Balance, NewsRecord Record, Reaction? Reaction, DateTimeOffset? CheckedAtUtc, string? Error, bool Refreshing);

/// <summary>Stundenkurse zu den Meldungen und Zeitpunkt der letzten Prüfung.</summary>
public sealed class NewsState
{
    internal static readonly TimeSpan Age = TimeSpan.FromMinutes(5);
    internal ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<Candle> Candles)> Prices { get; } = new();
    /// <summary>Coins, deren Kurse eine geöffnete Seite braucht.</summary>
    internal ConcurrentDictionary<string, DateTimeOffset> Asked { get; } = new();
    internal DateTimeOffset? CheckedAt { get; set; }
    internal string? Error { get; set; }
    internal SingleRun Run { get; } = new();
}

/// <summary>Meldungen aus den verfolgten Kanälen, eingeordnet und mit der Kursbewegung seither. Nur Anzeige; in die Prognose gehen allein die Zahlen je Tag ein, und erst wenn genug davon da sind.</summary>
public sealed class NewsService(SocialService social, IMarketSeriesStore series, ICandleSource candles, NewsState state, IServiceScopeFactory scopes, TimeProvider clock, ILogger<NewsService> logger)
{
    /// <summary>So weit reichen Meldungen und Stundenkurse zurück.</summary>
    private static readonly TimeSpan Shown = TimeSpan.FromDays(3);
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(250), AskedFor = TimeSpan.FromMinutes(30);
    private const int MaxCoins = 6;

    /// <summary>Liefert sofort den gespeicherten Stand und holt Neues im Hintergrund. X fragt das nicht ab, weil dort jeder Beitrag Geld kostet.</summary>
    public async Task<NewsView> GetAsync(ChartCoin coin, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        state.Asked[coin.Symbol] = now;
        var due = state.CheckedAt is not { } at || now - at >= NewsState.Age || !state.Prices.ContainsKey(coin.Symbol);
        var ready = !due || await SingleRun.WithinAsync(state.Run.Start(RunAsync), Patience, cancellationToken);

        var items = NewsBuilder.Items(await social.PostsAsync(now - Shown, cancellationToken), state.Prices.ToDictionary(p => p.Key, p => p.Value.Candles), now);
        var days = await series.LoadAsync(MarketIds.NewsBalance, cancellationToken);
        var (start, closes, _) = BitcoinService.Combine(await series.LoadAsync(MarketSeries.History, cancellationToken), await series.LoadAsync(MarketSeries.Recent, cancellationToken));
        return new(NewsBuilder.Stories(items), NewsBuilder.Balance(items, now), NewsBuilder.Record(days, start, closes), await ReactionAsync(coin.Symbol, closes, cancellationToken), state.CheckedAt, state.Error, !ready);
    }

    private async Task RunAsync()
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NewsService>().LoadAsync(CancellationToken.None);
    }

    internal async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            state.Error = await social.RefreshChannelsAsync(cancellationToken);
            var now = clock.GetUtcNow();
            var stored = await social.PostsAsync(now - Shown, cancellationToken);
            // Der zuletzt gefragte Coin zuerst; fehlte er unter den sechs, rechnete jede Anfrage alles neu.
            string[] wanted = ["BTC", .. state.Asked.Where(a => now - a.Value < AskedFor).OrderByDescending(a => a.Value).Select(a => a.Key), .. stored.Select(p => NewsReader.Read(p.Text, p.Newsroom).Coins.FirstOrDefault()).OfType<string>()];
            await Task.WhenAll(wanted.Distinct().Take(MaxCoins).Select(s => PricesAsync(s, now, cancellationToken)));
            // Aus allen noch gespeicherten Beiträgen, damit auch Tage zählen, an denen die App erst später lief.
            await series.SaveAsync(MarketIds.NewsBalance, NewsBuilder.Days(NewsBuilder.Items(await social.PostsAsync(null, cancellationToken), new Dictionary<string, IReadOnlyList<Candle>>(), now), DateOnly.FromDateTime(now.UtcDateTime)), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Meldungen nicht aktualisiert");
        }
        finally
        {
            state.CheckedAt = clock.GetUtcNow();
        }
    }

    private async Task PricesAsync(string symbol, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (state.Prices.TryGetValue(symbol, out var known) && now - known.At < NewsState.Age) return;
        try
        {
            state.Prices[symbol] = (now, await candles.GetAsync(symbol, Timeframe.Of("1h")!, now - Shown - TimeSpan.FromHours(1), cancellationToken));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // Dann fehlt nur die Kursbewegung; alte Kurse gelten nach drei Stunden nicht mehr. Der leere Eintrag verhindert Abfragen bei jedem Aufruf.
            state.Prices.TryAdd(symbol, (now, []));
            logger.LogWarning("Stundenkurse für {Coin} nicht abrufbar: {Grund}", symbol, ex.Message);
        }
    }

    private async Task<Reaction?> ReactionAsync(string symbol, double[] bitcoin, CancellationToken cancellationToken)
    {
        if (!state.Prices.TryGetValue(symbol, out var p) || p.Candles.Count < 25 || clock.GetUtcNow() - p.Candles[^1].At > TimeSpan.FromHours(3)) return null;
        var closes = symbol == "BTC" ? bitcoin : BitcoinService.Combine(await series.LoadAsync(ForecastService.Prefix + symbol, cancellationToken), []).Closes;
        return MoveAftermath.Calculate(symbol, closes, (p.Candles[^1].Close / p.Candles[^25].Close - 1) * 100);
    }
}
