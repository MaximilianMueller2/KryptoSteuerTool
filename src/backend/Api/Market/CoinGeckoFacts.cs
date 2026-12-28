using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Coins;

namespace KryptoSteuer.Api.Market;

/// <summary>Marktwert, Menge und Beschreibung von CoinGecko (ohne Anmeldung). Alle Coins teilen sich eine Anfrage, weil der Dienst nur wenige je Minute erlaubt.</summary>
public sealed partial class CoinGeckoFacts(IHttpClientFactory httpClients, CoinGeckoPrices prices, TimeProvider clock, ILogger<CoinGeckoFacts> logger) : ICoinFactSource
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RetryFailed = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxStale = TimeSpan.FromDays(1);
    private static readonly TimeSpan BriefAge = TimeSpan.FromDays(1);
    /// <summary>So lange wartet eine Seite auf neue Zahlen, ohne bekannte etwas länger; danach kommen sie mit der nächsten Frage.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(300), FirstPatience = TimeSpan.FromSeconds(1.5);
    private const int MaxIds = 250;
    private const int MaxAbout = 1500;

    private readonly ConcurrentDictionary<string, CoinFacts> _facts = [];
    /// <summary>Wann nach diesem Coin zuletzt gefragt wurde, auch wenn CoinGecko ihn nicht kennt.</summary>
    private readonly ConcurrentDictionary<string, DateTimeOffset> _asked = [];
    private readonly Dictionary<string, (string Id, CoinBrief Brief, DateTimeOffset At)> _briefs = [];
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SingleRun _run = new();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    public async Task<IReadOnlyDictionary<string, CoinFacts>> FactsAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
    {
        if (Due())
            await SingleRun.WithinAsync(_run.Start(async () =>
            {
                if (!Due()) return;
                var now = clock.GetUtcNow();
                // Auch die Coins der Steckbriefe mitfragen: Das kostet nichts extra und erspart die nächste Anfrage.
                var all = ids.Concat(CoinProfiles.All.Select(p => p.Id)).Distinct().Take(MaxIds).ToList();
                var loaded = await LoadAsync(all, now, CancellationToken.None);
                foreach (var (id, facts) in loaded ?? []) _facts[id] = facts;
                foreach (var id in all) _asked[id] = loaded is null ? now - MaxAge + RetryFailed : now;
            }), Known().Count > 0 ? Patience : FirstPatience, cancellationToken);
        return Known();

        bool Due() => ids.Any(id => !_asked.TryGetValue(id, out var at) || clock.GetUtcNow() - at >= MaxAge);
        Dictionary<string, CoinFacts> Known() => ids.Select(id => (Id: id, Facts: _facts.GetValueOrDefault(id))).Where(f => f.Facts is not null && clock.GetUtcNow() - f.Facts.AtUtc <= MaxStale).ToDictionary(f => f.Id, f => f.Facts!);
    }

    public async Task<(string Id, CoinBrief Brief)?> FindAsync(string symbol, CancellationToken cancellationToken)
    {
        var id = await prices.IdOfAsync(symbol, cancellationToken);
        if (id is null) return null;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow();
            if (_briefs.TryGetValue(symbol, out var known) && now - known.At < BriefAge) return (known.Id, known.Brief);
            var json = await TryAsync($"/api/v3/coins/{Uri.EscapeDataString(id)}?localization=false&tickers=false&market_data=false&community_data=false&developer_data=false", cancellationToken);
            if (json is null) return known.Brief is null ? null : (known.Id, known.Brief);
            using (json) _briefs[symbol] = (id, ParseBrief(json.RootElement), now);
            return (id, _briefs[symbol].Brief);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <returns><c>null</c> bei einer Störung.</returns>
    private async Task<List<(string Id, CoinFacts Facts)>?> LoadAsync(IReadOnlyList<string> ids, DateTimeOffset now, CancellationToken cancellationToken)
    {
        using var json = await TryAsync($"/api/v3/coins/markets?vs_currency=eur&per_page={MaxIds}&price_change_percentage=1y&ids={Uri.EscapeDataString(string.Join(',', ids))}", cancellationToken);
        return json is null ? null : [.. json.RootElement.EnumerateArray().Where(c => Number(c, "current_price") > 0).Select(c => (c.GetProperty("id").GetString()!, ParseFacts(c, now)))];
    }

    private async Task<JsonDocument?> TryAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var http = httpClients.CreateClient("market-coingecko");
            return JsonDocument.Parse(await http.GetStringAsync(url, cancellationToken));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Zahlen zu Coins von CoinGecko nicht abrufbar: {Message}", ex.Message);
            return null;
        }
    }

    private static CoinFacts ParseFacts(JsonElement c, DateTimeOffset now) => new(
        Number(c, "current_price")!.Value, Positive(c, "market_cap"), (int?)Number(c, "market_cap_rank"), Number(c, "total_volume"),
        (double?)Number(c, "price_change_percentage_24h"), (double?)Number(c, "price_change_percentage_1y_in_currency"), (double?)Number(c, "ath_change_percentage"), Day(c, "ath_date"),
        Positive(c, "circulating_supply"), Positive(c, "total_supply"), Positive(c, "max_supply"), now);

    private static CoinBrief ParseBrief(JsonElement c)
    {
        var about = c.TryGetProperty("description", out var d) && d.TryGetProperty("en", out var en) ? en.GetString() : null;
        about = WebUtility.HtmlDecode(Tags().Replace(about ?? "", "")).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (about.Length > MaxAbout) about = about[..MaxAbout].TrimEnd() + " …";
        var categories = c.TryGetProperty("categories", out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().Select(x => x.GetString()).OfType<string>().Take(6).ToArray() : [];
        var site = c.TryGetProperty("links", out var links) && links.TryGetProperty("homepage", out var home) && home.ValueKind == JsonValueKind.Array
            ? home.EnumerateArray().Select(x => x.GetString()).FirstOrDefault(x => Uri.TryCreate(x, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps) : null;
        return new(c.GetProperty("name").GetString()!, about.Length > 0 ? about : null, categories, site, Day(c, "genesis_date")?.Year);
    }

    private static decimal? Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && decimal.TryParse(v.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>CoinGecko meldet Unbekanntes auch als 0.</summary>
    private static decimal? Positive(JsonElement e, string name) => Number(e, name) is > 0 and var n ? n : null;

    private static DateOnly? Day(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: >= 10 } s && DateOnly.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
}
