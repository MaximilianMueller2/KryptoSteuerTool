using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>Aktuelle EUR-Kurse je Coin. <c>AtUtc</c> ist <c>null</c>, wenn keine Kurse geladen werden konnten.</summary>
public sealed record LivePriceList(DateTimeOffset? AtUtc, IReadOnlyDictionary<string, decimal> EurPrices)
{
    public static readonly LivePriceList Empty = new(null, new Dictionary<string, decimal>());

    /// <summary>EUR-Kurs eines Coins; <c>null</c>, wenn keiner bekannt ist (nie 0).</summary>
    public decimal? Of(string symbol) =>
        symbol.Equals("EUR", StringComparison.OrdinalIgnoreCase) ? 1m : EurPrices.TryGetValue(symbol.ToUpperInvariant(), out var p) ? p : null;
}

public interface ILivePriceSource
{
    Task<LivePriceList> GetAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Aktuelle Kurse aus dem öffentlichen Bitvavo-Ticker (<c>GET /v2/ticker/price</c>, ohne Anmeldung). Nur für die Anzeige „ungefährer Wert“;
/// für die Steuer gelten ausschließlich die gespeicherten Kurse mit Quelle. Es werden keine Angaben des Nutzers übertragen.
/// </summary>
public sealed class BitvavoLivePrices(IHttpClientFactory httpClients, TimeProvider clock, ILogger<BitvavoLivePrices> logger) : ILivePriceSource
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);
    private LivePriceList _last = LivePriceList.Empty;

    public async Task<LivePriceList> GetAsync(CancellationToken cancellationToken)
    {
        if (_last.AtUtc is { } at && clock.GetUtcNow() - at < CacheTime) return _last;
        try
        {
            using var http = httpClients.CreateClient(BitvavoClientFactory.HttpClientName);
            http.Timeout = TimeSpan.FromSeconds(10);
            _last = new LivePriceList(clock.GetUtcNow(), Parse(await http.GetStringAsync("/v2/ticker/price", cancellationToken)));
            return _last;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Aktuelle Kurse nicht abrufbar: {Message}", ex.Message);
            return LivePriceList.Empty;
        }
    }

    public static IReadOnlyDictionary<string, decimal> Parse(string json)
    {
        var prices = new ConcurrentDictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("Unerwartetes Format der Kursliste.");
        foreach (var e in doc.RootElement.EnumerateArray())
            if (e.TryGetProperty("market", out var market) && market.GetString() is { } m && m.EndsWith("-EUR", StringComparison.Ordinal)
                && e.TryGetProperty("price", out var price)
                && decimal.TryParse(price.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0)
                prices[m[..^4]] = value;
        return prices;
    }
}
