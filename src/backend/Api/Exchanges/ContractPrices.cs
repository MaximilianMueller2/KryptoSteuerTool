using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>
/// Kurs eines Coins, den die angebundenen Börsen nicht mehr handeln: Bitget nennt zu jedem Coin die Vertragsadresse, CoinGecko dazu den Kurs. Die Adresse ist
/// eindeutig, das Kürzel allein nicht. Übertragen werden nur Kürzel und Vertragsadresse.
/// </summary>
public sealed partial class ContractPrices(IHttpClientFactory httpClients, TimeProvider clock, ILogger<ContractPrices> logger)
{
    /// <summary>CoinGecko erlaubt ohne Anmeldung nur wenige Anfragen je Minute.</summary>
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxStale = TimeSpan.FromHours(1);

    /// <summary>Netzwerke, wie Bitget und wie CoinGecko sie nennen.</summary>
    private static readonly Dictionary<string, string> Platforms = new()
    {
        ["ERC20"] = "ethereum", ["BEP20"] = "binance-smart-chain", ["SOL"] = "solana", ["TON"] = "the-open-network", ["BASE"] = "base", ["ArbitrumOne"] = "arbitrum-one",
        ["Polygon"] = "polygon-pos", ["TRC20"] = "tron", ["AVAXC-Chain"] = "avalanche",
    };

    private sealed record Contract(string Platform, string Address);
    private readonly record struct Known(DateTimeOffset CheckedAt, DateTimeOffset At, decimal? Price);

    private readonly ConcurrentDictionary<string, Contract?> _contracts = new();
    private readonly ConcurrentDictionary<string, Known> _prices = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    [GeneratedRegex("^[A-Z0-9]{1,20}\\z")]
    private static partial Regex SymbolPattern();

    public async Task<decimal?> FindAsync(string symbol, CancellationToken cancellationToken)
    {
        if (!SymbolPattern().IsMatch(symbol)) return null;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow();
            var known = _prices.GetValueOrDefault(symbol);
            if (now - known.CheckedAt >= CacheTime)
            {
                known = known with { CheckedAt = now };
                if (await TryAsync(symbol, cancellationToken) is { } price) known = new(now, now, price);
                _prices[symbol] = known;
            }

            return now - known.At <= MaxStale ? known.Price : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<decimal?> TryAsync(string symbol, CancellationToken cancellationToken)
    {
        try
        {
            if (!_contracts.TryGetValue(symbol, out var contract)) _contracts[symbol] = contract = ParseContract(await LoadAsync(BitgetClientFactory.HttpClientName, $"/api/v2/spot/public/coins?coin={symbol}", cancellationToken));
            return contract is null ? null : ParsePrice(await LoadAsync("market-coingecko", $"/api/v3/simple/token_price/{contract.Platform}?contract_addresses={Uri.EscapeDataString(contract.Address)}&vs_currencies=eur", cancellationToken));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            logger.LogWarning("Kurs über die Vertragsadresse nicht abrufbar: {Message}", ex.Message);
            return null;
        }
    }

    private async Task<string> LoadAsync(string client, string url, CancellationToken cancellationToken)
    {
        using var http = httpClients.CreateClient(client);
        http.Timeout = TimeSpan.FromSeconds(10);
        return await http.GetStringAsync(url, cancellationToken);
    }

    private static Contract? ParseContract(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return null;
        foreach (var chain in data.EnumerateArray().Where(c => c.TryGetProperty("chains", out var chains) && chains.ValueKind == JsonValueKind.Array).SelectMany(c => c.GetProperty("chains").EnumerateArray()))
            if (Platforms.TryGetValue(chain.GetProperty("chain").GetString() ?? "", out var platform)
                && chain.TryGetProperty("contractAddress", out var a) && a.ValueKind == JsonValueKind.String && a.GetString() is { Length: > 0 } address)
                return new(platform, address);
        return null;
    }

    private static decimal? ParsePrice(string json)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var coin in doc.RootElement.EnumerateObject())
            if (coin.Value.ValueKind == JsonValueKind.Object && coin.Value.TryGetProperty("eur", out var eur)
                && decimal.TryParse(eur.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var price) && price > 0) return price;
        return null;
    }
}
