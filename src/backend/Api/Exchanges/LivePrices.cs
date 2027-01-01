using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Api.Licensing;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Imports;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>Aktuelle EUR-Kurse je Coin. <c>AtUtc</c> ist <c>null</c>, wenn keine Kurse geladen werden konnten.</summary>
public sealed record LivePriceList(DateTimeOffset? AtUtc, IReadOnlyDictionary<string, decimal> EurPrices)
{
    public static readonly LivePriceList Empty = new(null, new Dictionary<string, decimal>());

    /// <summary>Für einen gefragten Coin fehlt der Kurs, weil eine Quelle noch nicht geantwortet hat; die nächste Frage weiß mehr.</summary>
    public bool Waiting { get; init; }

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

/// <summary>Kurslisten der Börsen: Adresse, Abstand der Abrufe und Aufbau der Antwort.</summary>
/// <param name="InEuro">Kurse in Euro, sonst in USDT.</param>
/// <param name="Always">Gehört zu jedem Abruf; die übrigen Listen sind groß und nur für fehlende Coins oder bei einer Störung nötig.</param>
public sealed record LiveFeed(string Client, string Url, double Seconds, bool InEuro, bool Always, Func<string, IReadOnlyDictionary<string, decimal>> Parse);

public static class LiveFeeds
{
    /// <summary>Die erste Börse, die einen Coin führt, gibt den Kurs vor.</summary>
    public static readonly IReadOnlyList<LiveFeed> All =
    [
        new("live-Bitvavo", "/v2/ticker/price", 2.5, true, true, Bitvavo),
        new("live-Binance", "/api/v3/ticker/price", 2.5, false, true, json => Read(json, r => r, "symbol", "USDT", "price")),
        new("live-Bitget", "/api/v2/spot/market/tickers", 5, false, false, Bitget),
        new("live-Bybit", "/v5/market/tickers?category=spot", 5, false, false, Bybit),
        new("live-BybitEu", "/v5/market/tickers?category=spot", 5, false, false, Bybit),
        new("live-Okx", "/api/v5/market/tickers?instType=SPOT", 5, false, false, json => Read(json, r => r.GetProperty("data"), "instId", "-USDT", "last")),
    ];

    public static IReadOnlyDictionary<string, decimal> Bitvavo(string json) => Read(json, r => r, "market", "-EUR", "price");
    public static IReadOnlyDictionary<string, decimal> Bitget(string json) => Read(json, r => r.GetProperty("data"), "symbol", "USDT", "lastPr");
    private static IReadOnlyDictionary<string, decimal> Bybit(string json) => Read(json, r => r.GetProperty("result").GetProperty("list"), "symbol", "USDT", "lastPrice");

    /// <exception cref="JsonException">Anderer Aufbau als erwartet.</exception>
    private static Dictionary<string, decimal> Read(string json, Func<JsonElement, JsonElement> list, string marketField, string suffix, string priceField)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var prices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in list(doc.RootElement).EnumerateArray())
                if (e.TryGetProperty(marketField, out var market) && market.GetString() is { } m && m.EndsWith(suffix, StringComparison.Ordinal) && m.Length > suffix.Length
                    && e.TryGetProperty(priceField, out var price)
                    && decimal.TryParse(price.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0)
                    prices[m[..^suffix.Length]] = value;
            return prices;
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            throw new JsonException("Unerwartetes Format der Kursliste.", ex);
        }
    }

    /// <summary>Adressen lassen sich über <c>Prices:{Börse}Url</c> ändern.</summary>
    public static IServiceCollection AddLiveFeeds(this IServiceCollection services)
    {
        foreach (var (name, url) in new[]
        {
            ("Bitvavo", "https://api.bitvavo.com"), ("Binance", "https://data-api.binance.vision"), ("Bitget", "https://api.bitget.com"),
            ("Bybit", "https://api.bybit.com"), ("BybitEu", "https://api.bybit.eu"), ("Okx", "https://www.okx.com"),
        })
            services.AddHttpClient("live-" + name, (sp, client) =>
            {
                var configured = sp.GetRequiredService<IConfiguration>()[$"Prices:{name}Url"];
                client.BaseAddress = new Uri(string.IsNullOrWhiteSpace(configured) ? url : configured);
                client.Timeout = TimeSpan.FromSeconds(8);
            }).AddLicenceGate(url).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All });
        return services;
    }
}

/// <summary>
/// Aktuelle Kurse aus den öffentlichen Kurslisten mehrerer Börsen (<see cref="LiveFeeds"/>), für dort nicht gehandelte Coins von CoinGecko. Nur für die Anzeige
/// „ungefährer Wert“; für die Steuer gelten ausschließlich die gespeicherten Kurse mit Quelle. Es werden keine Angaben des Nutzers übertragen.
/// </summary>
public sealed class ExchangeLivePrices(IHttpClientFactory httpClients, CoinGeckoPrices gecko, TimeProvider clock, ILogger<ExchangeLivePrices> logger) : ILivePriceSource
{
    /// <summary>So lange gilt bei einer Störung der letzte Stand weiter.</summary>
    private static readonly TimeSpan MaxStale = TimeSpan.FromMinutes(5);

    /// <summary>So lange wartet eine Anfrage auf neue Kurse, wenn es schon welche gibt, sonst <see cref="FirstPatience"/>; eine langsame Börse liefert ihre Liste dann für die nächste nach.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan FirstPatience = TimeSpan.FromSeconds(1.5);

    /// <summary>Stand einer Kursliste; gleichzeitige Anfragen teilen sich einen Abruf.</summary>
    private sealed class State(LiveFeed feed)
    {
        public LiveFeed Feed => feed;
        public SingleRun Run { get; } = new();
        public DateTimeOffset? CheckedAt { get; set; }
        public DateTimeOffset? At { get; set; }
        public bool Failed { get; set; }
        public IReadOnlyDictionary<string, decimal> Prices { get; set; } = new Dictionary<string, decimal>();
    }

    private readonly State[] _states = [.. LiveFeeds.All.Select(f => new State(f))];

    public Task<LivePriceList> GetAsync(CancellationToken cancellationToken) => GetAsync([], cancellationToken);

    public async Task<LivePriceList> GetAsync(IReadOnlyCollection<string> wanted, CancellationToken cancellationToken)
    {
        var waiting = !await UpdateAsync(_states.Where(s => s.Feed.Always), cancellationToken);
        var list = Collect(_states.Where(s => s.Feed.Always));
        var missing = Missing(list);
        if (missing.Count > 0 || _states.Any(s => s.Feed.Always && s.Failed))
        {
            waiting |= !await UpdateAsync(_states.Where(s => !s.Feed.Always), cancellationToken);
            list = Collect(_states);
            missing = Missing(list);
        }

        // CoinGecko kennt Coins, die wie eine Währung heißen; danach fragen ergäbe einen falschen Kurs.
        missing.RemoveAll(AssetCatalog.IsCurrency);
        if (missing.Count == 0) return list with { Waiting = waiting && list.AtUtc is null };
        var search = Task.Run(() => gecko.FindAsync(missing, CancellationToken.None), CancellationToken.None);
        waiting |= !await SingleRun.WithinAsync(search, Patience, cancellationToken);
        var found = search.IsCompletedSuccessfully ? await search : gecko.Known(missing);
        if (found.Count == 0) return list with { Waiting = waiting };
        var all = new Dictionary<string, decimal>(list.EurPrices, StringComparer.OrdinalIgnoreCase);
        foreach (var (symbol, price) in found) all[symbol] = price;
        return new LivePriceList(list.AtUtc ?? clock.GetUtcNow(), all) { Waiting = waiting && missing.Any(m => !found.ContainsKey(m)) };

        List<string> Missing(LivePriceList known) => [.. wanted.Select(w => w.ToUpperInvariant()).Where(w => known.Of(w) is null).Distinct()];
    }

    /// <summary>Gestörte Börsen kommen zuletzt: Ein frischer Kurs geht einem alten vor.</summary>
    private LivePriceList Collect(IEnumerable<State> states)
    {
        var now = clock.GetUtcNow();
        var usable = states.Where(s => s.At is { } at && now - at <= MaxStale).OrderBy(s => s.Failed).ToList();
        if (usable.Count == 0) return LivePriceList.Empty;
        var allFailed = usable[0].Failed;
        var merged = Merge(Join(usable.Where(s => s.Feed.InEuro && s.Failed == allFailed)), Join(usable.Where(s => !s.Feed.InEuro)));
        foreach (var (symbol, price) in Join(usable.Where(s => s.Feed.InEuro))) merged.TryAdd(symbol, price);
        return merged.Count == 0 ? LivePriceList.Empty : new LivePriceList(usable[0].At, merged);
    }

    private static Dictionary<string, decimal> Join(IEnumerable<State> states)
    {
        var joined = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var (symbol, price) in states.SelectMany(s => s.Prices)) joined.TryAdd(symbol, price);
        return joined;
    }

    /// <returns><c>false</c>, wenn eine Börse noch nicht geantwortet hat.</returns>
    private async Task<bool> UpdateAsync(IEnumerable<State> states, CancellationToken cancellationToken)
    {
        var due = states.ToList();
        var work = Task.WhenAll(due.Where(Due).Select(s => s.Run.Start(() => UpdateAsync(s))));
        return await SingleRun.WithinAsync(work, Collect(due).EurPrices.Count > 0 ? Patience : FirstPatience, cancellationToken);
    }

    /// <summary>Eine gestörte Börse wird seltener gefragt.</summary>
    private bool Due(State state) =>
        state.CheckedAt is not { } last || clock.GetUtcNow() - last >= TimeSpan.FromSeconds(state.Failed ? Math.Max(30, state.Feed.Seconds) : state.Feed.Seconds);

    private async Task UpdateAsync(State state)
    {
        var feed = state.Feed;
        if (!Due(state)) return;
        try
        {
            using var http = httpClients.CreateClient(feed.Client);
            state.Prices = feed.Parse(await http.GetStringAsync(feed.Url));
            state.At = clock.GetUtcNow();
            state.Failed = false;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            state.Failed = true;
            logger.LogWarning("Aktuelle Kurse von {Client} nicht abrufbar: {Message}", feed.Client, ex.Message);
        }
        finally
        {
            state.CheckedAt = clock.GetUtcNow();
        }
    }

    /// <summary>
    /// Kurse in Euro gehen vor. USDT hat dort oft keinen: Er ergibt sich aus Bitcoin in Euro und Bitcoin in USDT, notfalls aus dem Kurs des Euro in USDT, und rechnet
    /// die übrigen Kurse um.
    /// </summary>
    public static Dictionary<string, decimal> Merge(IReadOnlyDictionary<string, decimal> eur, IReadOnlyDictionary<string, decimal> usdt)
    {
        var merged = new Dictionary<string, decimal>(eur, StringComparer.OrdinalIgnoreCase);
        if (!merged.TryGetValue("USDT", out var rate))
        {
            if (eur.TryGetValue("BTC", out var btcEur) && usdt.TryGetValue("BTC", out var btcUsdt)) rate = btcEur / btcUsdt;
            else if (usdt.TryGetValue("EUR", out var euro)) rate = 1 / euro;
            else return merged;
            merged["USDT"] = rate;
        }

        // Ein Dollar gilt wie überall in der App als ein USDT.
        merged.TryAdd("USD", rate);
        foreach (var (symbol, price) in usdt)
            if (!symbol.Equals("EUR", StringComparison.OrdinalIgnoreCase)) merged.TryAdd(symbol, price * rate);
        return merged;
    }
}
