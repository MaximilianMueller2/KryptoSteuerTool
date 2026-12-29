using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>
/// Kurse von CoinGecko für Coins, die keine der gefragten Börsen handelt. Welcher Coin gemeint ist, sagt zuerst die Vertragsadresse, die Bitget nennt. Fehlt sie, gilt der
/// größte Coin mit diesem Kürzel, aber nur, wenn er deutlich größer ist als alle anderen: Ein falscher Kurs wäre schlechter als keiner. Übertragen werden nur Kürzel und Vertragsadresse.
/// </summary>
public sealed partial class CoinGeckoPrices(IHttpClientFactory httpClients, TimeProvider clock, ILogger<CoinGeckoPrices> logger)
{
    private const string Client = "market-coingecko";

    /// <summary>CoinGecko erlaubt ohne Anmeldung nur wenige Anfragen je Minute; alle Coins teilen sich deshalb eine.</summary>
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan MaxStale = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RetryUnknown = TimeSpan.FromHours(6);
    private static readonly TimeSpan RetryFailed = TimeSpan.FromMinutes(2);

    /// <summary>So alt darf der letzte Handel sein.</summary>
    private static readonly TimeSpan MaxTradeAge = TimeSpan.FromDays(1);

    /// <summary>So viel größer als der zweite muss ein Coin sein, damit sein Kürzel als eindeutig gilt.</summary>
    private const decimal Dominance = 10;

    /// <summary>Netzwerke, wie Bitget und wie CoinGecko sie nennen.</summary>
    private static readonly Dictionary<string, string> Platforms = new()
    {
        ["ERC20"] = "ethereum", ["BEP20"] = "binance-smart-chain", ["SOL"] = "solana", ["TON"] = "the-open-network", ["BASE"] = "base", ["ArbitrumOne"] = "arbitrum-one",
        ["Polygon"] = "polygon-pos", ["TRC20"] = "tron", ["AVAXC-Chain"] = "avalanche",
    };

    /// <summary>Kürzel, die Kopien auf anderen Netzen mitbenutzen; gemeint ist das Original. Von Hand abgeglichen am 29.12.2026.</summary>
    private static readonly Dictionary<string, string> Originals = new() { ["DAI"] = "dai", ["WETH"] = "weth" };

    /// <param name="Id">Name des Coins bei CoinGecko; <c>null</c>, wenn er dort nicht eindeutig zu finden war.</param>
    private sealed record Identity(string? Id, DateTimeOffset RetryAt);
    private sealed record Quote(decimal Eur, DateTimeOffset At);

    private readonly ConcurrentDictionary<string, Identity> _ids = [];
    private readonly ConcurrentDictionary<string, Quote> _quotes = [];
    private DateTimeOffset _checkedAt;
    private readonly SemaphoreSlim _gate = new(1, 1);

    [GeneratedRegex("^[A-Z0-9]{1,20}\\z")]
    private static partial Regex SymbolPattern();

    /// <returns>EUR-Kurse; Coins ohne Kurs fehlen.</returns>
    public async Task<IReadOnlyDictionary<string, decimal>> FindAsync(IReadOnlyCollection<string> symbols, CancellationToken cancellationToken)
    {
        var wanted = symbols.Where(s => SymbolPattern().IsMatch(s)).Distinct().ToList();
        if (wanted.Count == 0) return new Dictionary<string, decimal>();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow();
            var unknown = Unknown(wanted, now);
            await IdentifyAsync(unknown, now, cancellationToken);
            if (unknown.Any(s => _ids[s].Id is not null) || (now - _checkedAt >= CacheTime && wanted.Any(s => _ids[s].Id is not null))) await LoadPricesAsync(now, cancellationToken);
            return Known(wanted);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <returns>Schon bekannte EUR-Kurse, ohne Abruf.</returns>
    public IReadOnlyDictionary<string, decimal> Known(IEnumerable<string> symbols)
    {
        var now = clock.GetUtcNow();
        var known = new Dictionary<string, decimal>();
        foreach (var symbol in symbols)
            if (_ids.GetValueOrDefault(symbol)?.Id is { } id && _quotes.GetValueOrDefault(id) is { } q && now - q.At <= MaxStale) known[symbol] = q.Eur;
        return known;
    }

    /// <returns>Name des Coins bei CoinGecko oder <c>null</c>, wenn er nicht eindeutig ist.</returns>
    public async Task<string?> IdOfAsync(string symbol, CancellationToken cancellationToken)
    {
        if (!SymbolPattern().IsMatch(symbol)) return null;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow();
            await IdentifyAsync(Unknown([symbol], now), now, cancellationToken);
            return _ids[symbol].Id;
        }
        finally
        {
            _gate.Release();
        }
    }

    private List<string> Unknown(IEnumerable<string> symbols, DateTimeOffset now) => [.. symbols.Where(s => !_ids.TryGetValue(s, out var i) || (i.Id is null && now >= i.RetryAt))];

    private async Task IdentifyAsync(IReadOnlyList<string> symbols, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var open = new List<string>();
        foreach (var symbol in symbols)
        {
            if (Originals.TryGetValue(symbol, out var original))
            {
                _ids[symbol] = new(original, now);
                continue;
            }

            // Erst nach der Antwort merken: Bricht der Aufrufer ab, gälte der Coin sonst stundenlang als unbekannt.
            if (await TryAsync(() => ByContractAsync(symbol, cancellationToken), cancellationToken) is { Length: > 0 } id) _ids[symbol] = new(id, now);
            else open.Add(symbol);
        }

        if (open.Count == 0) return;
        var rows = await TryAsync(async () => ParseMarkets(await LoadAsync(Client,
            $"/api/v3/coins/markets?vs_currency=eur&include_tokens=all&symbols={string.Join(',', open.Select(s => s.ToLowerInvariant()))}", cancellationToken)), cancellationToken);
        foreach (var symbol in open)
        {
            var same = rows?.Where(r => r.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)).OrderByDescending(r => r.Cap).ToList();
            if (same is null) _ids[symbol] = new(null, now + RetryFailed);
            else if (same.Count > 0 && same[0].Cap > 0 && (same.Count == 1 || same[0].Cap >= same[1].Cap * Dominance)) _ids[symbol] = new(same[0].Id, now);
            else _ids[symbol] = new(null, now + RetryUnknown);
        }
    }

    private async Task<string?> ByContractAsync(string symbol, CancellationToken cancellationToken)
    {
        if (ParseContract(await LoadAsync("live-Bitget", $"/api/v2/spot/public/coins?coin={symbol}", cancellationToken)) is not var (platform, address)) return null;
        using var doc = JsonDocument.Parse(await LoadAsync(Client, $"/api/v3/coins/{platform}/contract/{Uri.EscapeDataString(address)}", cancellationToken));
        return doc.RootElement.GetProperty("id").GetString();
    }

    private async Task LoadPricesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        _checkedAt = now;
        var ids = _ids.Values.Select(i => i.Id).OfType<string>().Distinct().Order(StringComparer.Ordinal);
        var quotes = await TryAsync(async () => ParsePrices(await LoadAsync(Client,
            $"/api/v3/simple/price?vs_currencies=eur&include_last_updated_at=true&ids={Uri.EscapeDataString(string.Join(',', ids))}", cancellationToken), now), cancellationToken);
        foreach (var (id, price) in quotes ?? []) _quotes[id] = new(price, now);
    }

    private async Task<T?> TryAsync<T>(Func<Task<T>> load, CancellationToken cancellationToken) where T : class?
    {
        try
        {
            return await load();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            logger.LogWarning("Kurse von CoinGecko nicht abrufbar: {Message}", ex.Message);
            return null;
        }
    }

    private async Task<string> LoadAsync(string client, string url, CancellationToken cancellationToken)
    {
        using var http = httpClients.CreateClient(client);
        http.Timeout = TimeSpan.FromSeconds(10);
        return await http.GetStringAsync(url, cancellationToken);
    }

    private static (string Platform, string Address)? ParseContract(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return null;
        foreach (var chain in data.EnumerateArray().Where(c => c.TryGetProperty("chains", out var chains) && chains.ValueKind == JsonValueKind.Array).SelectMany(c => c.GetProperty("chains").EnumerateArray()))
            if (Platforms.TryGetValue(chain.GetProperty("chain").GetString() ?? "", out var platform)
                && chain.TryGetProperty("contractAddress", out var a) && a.ValueKind == JsonValueKind.String && a.GetString() is { Length: > 0 } address)
                return (platform, address);
        return null;
    }

    private static List<(string Id, string Symbol, decimal Cap)> ParseMarkets(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return [.. doc.RootElement.EnumerateArray().Select(r => (r.GetProperty("id").GetString()!, r.GetProperty("symbol").GetString()!, Number(r, "market_cap") ?? 0))];
    }

    private static List<(string Id, decimal Eur)> ParsePrices(string json, DateTimeOffset now)
    {
        using var doc = JsonDocument.Parse(json);
        return [.. doc.RootElement.EnumerateObject()
            .Where(c => Number(c.Value, "eur") > 0 && Number(c.Value, "last_updated_at") is { } at && now - DateTimeOffset.FromUnixTimeSeconds((long)at) <= MaxTradeAge)
            .Select(c => (c.Name, Number(c.Value, "eur")!.Value))];
    }

    private static decimal? Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var value) && decimal.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;
}
