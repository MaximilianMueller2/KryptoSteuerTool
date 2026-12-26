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

    /// <summary>Wie oben, sucht aber für diese Coins auch dann einen Kurs, wenn die angebundenen Börsen sie nicht mehr handeln.</summary>
    Task<LivePriceList> GetAsync(IReadOnlyCollection<string> wanted, CancellationToken cancellationToken) => GetAsync(cancellationToken);
}

/// <summary>
/// Aktuelle Kurse aus den öffentlichen Kurslisten von Bitvavo (in Euro) und Bitget (in USDT, für Coins, die Bitvavo nicht führt). Nur für die Anzeige
/// „ungefährer Wert“; für die Steuer gelten ausschließlich die gespeicherten Kurse mit Quelle. Es werden keine Angaben des Nutzers übertragen.
/// </summary>
public sealed class ExchangeLivePrices(IHttpClientFactory httpClients, ContractPrices contracts, TimeProvider clock, ILogger<ExchangeLivePrices> logger) : ILivePriceSource
{
    /// <summary>So lange gilt bei einer Störung der letzte Stand weiter.</summary>
    private static readonly TimeSpan MaxStale = TimeSpan.FromMinutes(5);

    /// <summary>Kursliste einer Börse; gleichzeitige Anfragen teilen sich einen Abruf.</summary>
    private sealed class Feed(string client, string url, TimeSpan age, Func<string, IReadOnlyDictionary<string, decimal>> parse)
    {
        public string Client => client;
        public string Url => url;
        public TimeSpan Age => age;
        public Func<string, IReadOnlyDictionary<string, decimal>> Parse => parse;
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public DateTimeOffset? CheckedAt { get; set; }
        public DateTimeOffset? At { get; set; }
        public IReadOnlyDictionary<string, decimal>? Prices { get; set; }
    }

    private readonly Feed _bitvavo = new(BitvavoClientFactory.HttpClientName, "/v2/ticker/price", TimeSpan.FromSeconds(2.5), ParseBitvavo);
    // Diese Liste ist rund ein Megabyte groß und nur für seltene Coins nötig.
    private readonly Feed _bitget = new(BitgetClientFactory.HttpClientName, "/api/v2/spot/market/tickers", TimeSpan.FromSeconds(15), ParseBitget);

    public Task<LivePriceList> GetAsync(CancellationToken cancellationToken) => GetAsync([], cancellationToken);

    public async Task<LivePriceList> GetAsync(IReadOnlyCollection<string> wanted, CancellationToken cancellationToken)
    {
        await Task.WhenAll(UpdateAsync(_bitvavo, cancellationToken), UpdateAsync(_bitget, cancellationToken));
        if (_bitvavo is not { At: { } at, Prices: { } eur } || clock.GetUtcNow() - at > MaxStale) return LivePriceList.Empty;
        var merged = Merge(eur, _bitget.At is { } b && clock.GetUtcNow() - b <= MaxStale ? _bitget.Prices! : new Dictionary<string, decimal>());
        var missing = wanted.Select(w => w.ToUpperInvariant()).Where(w => w != "EUR" && !merged.ContainsKey(w)).Distinct().ToList();
        if (missing.Count == 0) return new LivePriceList(at, merged);
        var all = new Dictionary<string, decimal>(merged, StringComparer.OrdinalIgnoreCase);
        foreach (var symbol in missing)
            if (await contracts.FindAsync(symbol, cancellationToken) is { } price) all[symbol] = price;
        return new LivePriceList(at, all);
    }

    private async Task UpdateAsync(Feed feed, CancellationToken cancellationToken)
    {
        await feed.Gate.WaitAsync(cancellationToken);
        try
        {
            if (feed.CheckedAt is { } last && clock.GetUtcNow() - last < feed.Age) return;
            using var http = httpClients.CreateClient(feed.Client);
            http.Timeout = TimeSpan.FromSeconds(10);
            feed.Prices = feed.Parse(await http.GetStringAsync(feed.Url, cancellationToken));
            feed.At = clock.GetUtcNow();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Aktuelle Kurse von {Client} nicht abrufbar: {Message}", feed.Client, ex.Message);
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested) feed.CheckedAt = clock.GetUtcNow();
            feed.Gate.Release();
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
