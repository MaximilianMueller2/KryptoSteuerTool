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
/// Aktuelle Kurse aus den öffentlichen Kurslisten von Bitvavo (in Euro) und Bitget (in USDT, für Coins, die Bitvavo nicht führt). Nur für die Anzeige
/// „ungefährer Wert“; für die Steuer gelten ausschließlich die gespeicherten Kurse mit Quelle. Es werden keine Angaben des Nutzers übertragen.
/// </summary>
public sealed class ExchangeLivePrices(IHttpClientFactory httpClients, TimeProvider clock, ILogger<ExchangeLivePrices> logger) : ILivePriceSource
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);
    private static readonly IReadOnlyDictionary<string, decimal> None = new Dictionary<string, decimal>();
    private LivePriceList _last = LivePriceList.Empty;

    public async Task<LivePriceList> GetAsync(CancellationToken cancellationToken)
    {
        if (_last.AtUtc is { } at && clock.GetUtcNow() - at < CacheTime) return _last;
        var bitvavo = LoadAsync(BitvavoClientFactory.HttpClientName, "/v2/ticker/price", ParseBitvavo, cancellationToken);
        var bitget = LoadAsync(BitgetClientFactory.HttpClientName, "/api/v2/spot/market/tickers", ParseBitget, cancellationToken);
        var (eur, usdt) = (await bitvavo, await bitget);
        if (eur is null) return LivePriceList.Empty;
        return _last = new LivePriceList(clock.GetUtcNow(), Merge(eur, usdt ?? None));
    }

    private async Task<IReadOnlyDictionary<string, decimal>?> LoadAsync(
        string client, string url, Func<string, IReadOnlyDictionary<string, decimal>> parse, CancellationToken cancellationToken)
    {
        try
        {
            using var http = httpClients.CreateClient(client);
            http.Timeout = TimeSpan.FromSeconds(10);
            return parse(await http.GetStringAsync(url, cancellationToken));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Aktuelle Kurse von {Client} nicht abrufbar: {Message}", client, ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Bitvavo geht vor. Einen Kurs für USDT gibt es dort nicht: Er ergibt sich aus Bitcoin in Euro und Bitcoin in USDT und rechnet auch die übrigen
    /// Bitget-Kurse um.
    /// </summary>
    public static IReadOnlyDictionary<string, decimal> Merge(IReadOnlyDictionary<string, decimal> eur, IReadOnlyDictionary<string, decimal> usdt)
    {
        var merged = new Dictionary<string, decimal>(eur, StringComparer.OrdinalIgnoreCase);
        if (!merged.TryGetValue("USDT", out var rate))
        {
            if (!eur.TryGetValue("BTC", out var btcEur) || !usdt.TryGetValue("BTC", out var btcUsdt)) return merged;
            merged["USDT"] = rate = btcEur / btcUsdt;
        }

        foreach (var (symbol, price) in usdt) merged.TryAdd(symbol, price * rate);
        return merged;
    }

    public static IReadOnlyDictionary<string, decimal> ParseBitvavo(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Read(doc.RootElement, "market", "-EUR", "price");
    }

    public static IReadOnlyDictionary<string, decimal> ParseBitget(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("data", out var data)) throw new JsonException("Unerwartetes Format der Kursliste.");
        return Read(data, "symbol", "USDT", "lastPr");
    }

    private static Dictionary<string, decimal> Read(JsonElement rows, string marketField, string suffix, string priceField)
    {
        var prices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        if (rows.ValueKind != JsonValueKind.Array) throw new JsonException("Unerwartetes Format der Kursliste.");
        foreach (var e in rows.EnumerateArray())
            if (e.TryGetProperty(marketField, out var market) && market.GetString() is { } m && m.EndsWith(suffix, StringComparison.Ordinal) && m.Length > suffix.Length
                && e.TryGetProperty(priceField, out var price)
                && decimal.TryParse(price.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0)
                prices[m[..^suffix.Length]] = value;
        return prices;
    }
}
