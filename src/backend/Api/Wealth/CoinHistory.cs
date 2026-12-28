using System.Collections.Concurrent;
using System.Text.Json;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.Wealth;

/// <summary>Früherer Euro-Kurs eines Coins für Produkte, die ihn abbilden. Nur Anzeige; gemerkt bis zum Neustart, denn alte Kurse ändern sich nicht.</summary>
public sealed class CoinHistory(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CoinHistory> logger)
{
    private static readonly TimeSpan RetryUnknown = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RetryFailed = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<(string, DateTimeOffset), (DateTimeOffset RetryAt, decimal? Price)> _known = new();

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
