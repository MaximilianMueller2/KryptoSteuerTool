using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Api.Bitcoin;

/// <summary>Coin Metrics Community (ohne Anmeldung): Tageskurse in USD seit Juli 2010, <c>GET /v4/timeseries/asset-metrics</c>.</summary>
public sealed class CoinMetricsHistory(HttpClient http) : IMarketSeriesSource
{
    public string Series => MarketSeries.History;
    public string Provider => "Coin Metrics (Community)";
    public string Website => "https://coinmetrics.io/community-network-data/";
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public async Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var points = new List<SeriesPoint>();
        var url = "/v4/timeseries/asset-metrics?assets=btc&metrics=PriceUSD&frequency=1d&page_size=10000" + (lastKnown is { } d ? $"&start_time={BitcoinJson.Day(d)}" : "");
        for (string? token = null, next = url; next is not null; next = token is null ? null : $"{url}&next_page_token={Uri.EscapeDataString(token)}")
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync(next, cancellationToken));
            foreach (var row in doc.RootElement.GetProperty("data").EnumerateArray())
                if (row.TryGetProperty("PriceUSD", out var price) && price.ValueKind == JsonValueKind.String)
                    points.Add(new(DateOnly.ParseExact(row.GetProperty("time").GetString()![..10], "yyyy-MM-dd", CultureInfo.InvariantCulture), BitcoinJson.Number(price)));
            token = doc.RootElement.TryGetProperty("next_page_token", out var t) ? t.GetString() : null;
        }

        return points;
    }
}

/// <summary>Binance (öffentliche Marktdaten): Tageskerzen BTC/USDT einschließlich des laufenden Tags und der aktuelle Kurs. USDT gilt hier als US-Dollar.</summary>
public sealed class BinanceBitcoin(HttpClient http, TimeProvider clock) : IMarketSeriesSource, IBitcoinTicker
{
    private const int PageSize = 1000;
    private static readonly DateOnly FirstDay = new(2017, 8, 17);

    public string Series => MarketSeries.Recent;
    public string Provider => "Binance";
    public string Website => "https://www.binance.com/";
    public TimeSpan MaxAge => TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var points = new List<SeriesPoint>();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        for (var from = lastKnown ?? FirstDay; from <= today; from = from.AddDays(PageSize))
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeMilliseconds();
            using var doc = JsonDocument.Parse(await http.GetStringAsync($"/api/v3/klines?symbol=BTCUSDT&interval=1d&startTime={start}&limit={PageSize}", cancellationToken));
            foreach (var row in doc.RootElement.EnumerateArray())
                points.Add(new(DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(row[0].GetInt64()).UtcDateTime), BitcoinJson.Number(row[4])));
        }

        return points;
    }

    public async Task<BitcoinPrice> GetAsync(CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"/api/v3/ticker/24hr?symbols={Uri.EscapeDataString("[\"BTCUSDT\",\"BTCEUR\"]")}", cancellationToken));
        var rows = doc.RootElement.EnumerateArray().ToDictionary(r => r.GetProperty("symbol").GetString()!);
        var usd = rows["BTCUSDT"];
        return new BitcoinPrice(BitcoinJson.Number(usd.GetProperty("lastPrice")), rows.TryGetValue("BTCEUR", out var eur) ? BitcoinJson.Number(eur.GetProperty("lastPrice")) : null,
            (double)BitcoinJson.Number(usd.GetProperty("priceChangePercent")), clock.GetUtcNow());
    }
}

/// <summary>Crypto Fear &amp; Greed Index von alternative.me, täglich seit Februar 2018. Die Quellenangabe am Schaubild ist Nutzungsbedingung.</summary>
public sealed class FearGreedIndex(HttpClient http, TimeProvider clock) : IMarketSeriesSource
{
    public string Series => MarketSeries.FearGreed;
    public string Provider => "alternative.me";
    public string Website => "https://alternative.me/crypto/fear-and-greed-index/";
    public TimeSpan MaxAge => TimeSpan.FromMinutes(30);

    public async Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        // Der Endpunkt kennt nur eine Anzahl; 0 heißt alles.
        var limit = lastKnown is { } d ? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber - d.DayNumber + 2 : 0;
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"/fng/?limit={limit}", cancellationToken));
        return doc.RootElement.GetProperty("data").EnumerateArray().Select(r => new SeriesPoint(
            DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds((long)BitcoinJson.Number(r.GetProperty("timestamp"))).UtcDateTime), BitcoinJson.Number(r.GetProperty("value")))).ToArray();
    }
}

/// <summary>Leitzins der US-Notenbank (obere Grenze des Zielbands) aus der Datenbank FRED, täglich seit Dezember 2008.</summary>
public sealed class FredRate(HttpClient http) : IMarketSeriesSource
{
    public string Series => MarketSeries.FedRate;
    public string Provider => "FRED, Federal Reserve Bank of St. Louis";
    public string Website => "https://fred.stlouisfed.org/series/DFEDTARU";
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public async Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        var csv = await http.GetStringAsync("/graph/fredgraph.csv?id=DFEDTARU" + (lastKnown is { } d ? $"&cosd={BitcoinJson.Day(d)}" : ""), cancellationToken);
        var rows = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (rows.Length == 0 || !rows[0].EndsWith("DFEDTARU", StringComparison.Ordinal)) throw new FormatException("Unerwartete Antwort von FRED.");
        // Ein Punkt steht für „kein Wert an diesem Tag“.
        return rows.Skip(1).Select(r => r.Split(',')).Where(r => r.Length == 2 && r[1] is not ("." or ""))
            .Select(r => new SeriesPoint(DateOnly.ParseExact(r[0], "yyyy-MM-dd", CultureInfo.InvariantCulture), decimal.Parse(r[1], CultureInfo.InvariantCulture))).ToArray();
    }
}

/// <summary>Binance-Futures BTC/USDT: offenes Interesse je Stunde (die Börse gibt nur 30 Tage heraus) und Stundenkerzen.</summary>
public sealed class BinanceOpenInterest(HttpClient http, TimeProvider clock) : IOpenInterestSource
{
    private const int Days = 29;
    private const int PageHours = 480;

    public async Task<IReadOnlyList<OpenInterestHour>> GetAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var start = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero).AddDays(-Days);
        var interest = new Dictionary<long, double>();
        for (var from = start; from < now; from = from.AddHours(PageHours))
        {
            var to = from.AddHours(PageHours).AddMilliseconds(-1);
            using var page = JsonDocument.Parse(await http.GetStringAsync(
                $"/futures/data/openInterestHist?symbol=BTCUSDT&period=1h&limit=500&startTime={from.ToUnixTimeMilliseconds()}&endTime={(to < now ? to : now).ToUnixTimeMilliseconds()}", cancellationToken));
            foreach (var row in page.RootElement.EnumerateArray())
                interest[(long)BitcoinJson.Number(row.GetProperty("timestamp"))] = (double)BitcoinJson.Number(row.GetProperty("sumOpenInterest"));
        }

        using var candles = JsonDocument.Parse(await http.GetStringAsync(
            $"/fapi/v1/klines?symbol=BTCUSDT&interval=1h&limit=1000&startTime={start.ToUnixTimeMilliseconds()}", cancellationToken));
        var hours = new List<OpenInterestHour>();
        foreach (var row in candles.RootElement.EnumerateArray())
        {
            var at = DateTimeOffset.FromUnixTimeMilliseconds(row[0].GetInt64());
            double N(int i) => (double)BitcoinJson.Number(row[i]);
            // Stand am Ende der Stunde; für die laufende gibt es ihn noch nicht, dann zählt nur ihre Kursspanne.
            if (interest.TryGetValue(at.AddHours(1).ToUnixTimeMilliseconds(), out var open) || (hours.Count > 0 && (open = hours[^1].OpenInterest) > 0))
                hours.Add(new(at, N(3), N(2), N(4), open));
        }

        return hours;
    }
}

internal static class BitcoinJson
{
    public static decimal Number(JsonElement e) => decimal.Parse(e.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);
    public static string Day(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public static class BitcoinSourceExtensions
{
    private static readonly (string Name, string Setting, string Url)[] Hosts =
    [
        ("btc-coinmetrics", "CoinMetricsUrl", "https://community-api.coinmetrics.io"),
        ("btc-binance", "BinanceUrl", "https://data-api.binance.vision"),
        ("btc-fear-greed", "FearGreedUrl", "https://api.alternative.me"),
        ("btc-fred", "FredUrl", "https://fred.stlouisfed.org"),
        ("btc-futures", "BinanceFuturesUrl", "https://fapi.binance.com"),
    ];

    public static IEnumerable<string> ClientNames => Hosts.Select(h => h.Name);

    /// <summary>Adressen lassen sich über <c>Bitcoin:{Name}</c> ändern, z. B. <c>Bitcoin:FredUrl</c>.</summary>
    public static IServiceCollection AddBitcoinSources(this IServiceCollection services)
    {
        foreach (var (name, setting, url) in Hosts)
            services.AddHttpClient(name, (sp, client) =>
            {
                var configured = sp.GetRequiredService<IConfiguration>()[$"Bitcoin:{setting}"];
                client.BaseAddress = new Uri(string.IsNullOrWhiteSpace(configured) ? url : configured);
                client.Timeout = TimeSpan.FromSeconds(20);
            });

        static HttpClient Client(IServiceProvider sp, string name) => sp.GetRequiredService<IHttpClientFactory>().CreateClient(name);
        services.AddScoped<IMarketSeriesSource>(sp => new CoinMetricsHistory(Client(sp, "btc-coinmetrics")));
        services.AddScoped(sp => new BinanceBitcoin(Client(sp, "btc-binance"), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IMarketSeriesSource>(sp => sp.GetRequiredService<BinanceBitcoin>());
        services.AddScoped<IBitcoinTicker>(sp => sp.GetRequiredService<BinanceBitcoin>());
        services.AddScoped<IMarketSeriesSource>(sp => new FearGreedIndex(Client(sp, "btc-fear-greed"), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IMarketSeriesSource>(sp => new FredRate(Client(sp, "btc-fred")));
        services.AddScoped<IOpenInterestSource>(sp => new BinanceOpenInterest(Client(sp, "btc-futures"), sp.GetRequiredService<TimeProvider>()));
        return services;
    }
}
