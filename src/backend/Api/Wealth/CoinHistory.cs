using System.Collections.Concurrent;
using System.Text.Json;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.Wealth;

/// <summary>Früherer Euro-Kurs eines Coins für Produkte, die ihn abbilden. Nur Anzeige; gemerkt bis zum Neustart, denn alte Kurse ändern sich nicht.</summary>
public sealed class CoinHistory(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CoinHistory> logger)
{
    private static readonly TimeSpan RetryUnknown = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RetryFailed = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<(string Coin, DateTimeOffset At), (DateTimeOffset RetryAt, decimal? Price)> _known = new();
    private readonly ConcurrentDictionary<(string Coin, DateTimeOffset At), Lazy<Task>> _running = new();
    private readonly SemaphoreSlim _atOnce = new(6);

    /// <summary>Mehrere Kurse zugleich. Was nach <paramref name="patience"/> fehlt, kommt im Hintergrund und ist beim nächsten Mal da.</summary>
    /// <returns><c>Complete</c> ist <c>false</c>, solange noch gesucht wird.</returns>
    public async Task<(IReadOnlyDictionary<(string Coin, DateTimeOffset At), decimal> Prices, bool Complete)> WithinAsync(
        IReadOnlyCollection<(string Coin, DateTimeOffset At)> wanted, TimeSpan patience, CancellationToken cancellationToken)
    {
        var open = wanted.Where(IsOpen).Distinct().Select(key => _running.GetOrAdd(key, k => new(() => Task.Run(async () =>
        {
            await _atOnce.WaitAsync();
            try
            {
                await FindAsync(k.Coin, k.At, CancellationToken.None);
            }
            finally
            {
                _atOnce.Release();
                _running.TryRemove(k, out _);
            }
        }))).Value).ToList();
        var complete = open.Count == 0 || await SingleRun.WithinAsync(Task.WhenAll(open), patience, cancellationToken);
        var prices = new Dictionary<(string Coin, DateTimeOffset At), decimal>();
        foreach (var key in wanted)
            if (_known.TryGetValue(key, out var known) && known.Price is { } price) prices[key] = price;
        return (prices, complete);
    }

    private bool IsOpen((string Coin, DateTimeOffset At) key) => !_known.TryGetValue(key, out var known) || (known.Price is null && clock.GetUtcNow() >= known.RetryAt);

    public async Task<decimal?> FindAsync(string symbol, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (_known.TryGetValue((symbol, at), out var known) && (known.Price is not null || clock.GetUtcNow() < known.RetryAt)) return known.Price;
        decimal? price = null;
        var failed = false;
        await using var scope = scopes.CreateAsyncScope();
        // Nur Börsen mit Kursen in Euro; eine Umrechnung brächte weitere Unschärfe.
        foreach (var market in scope.ServiceProvider.GetServices<IMarketPriceSource>().Where(m => m.DailyQuote == "EUR"))
        {
            try
            {
                if (await market.FindAsync(symbol, at, false, cancellationToken) is { Quote: "EUR" } p) price = p.Price;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                failed = true;
                logger.LogWarning("Früherer Kurs von {Symbol} bei {Market} nicht abrufbar: {Message}", symbol, market.Platform, ex.Message);
            }

            if (price is not null) break;
        }

        _known[(symbol, at)] = (clock.GetUtcNow() + (failed ? RetryFailed : RetryUnknown), price);
        return price;
    }
}
