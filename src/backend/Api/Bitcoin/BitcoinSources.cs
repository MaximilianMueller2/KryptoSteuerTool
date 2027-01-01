using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Api.Charting;
using KryptoSteuer.Api.Licensing;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Licensing;

namespace KryptoSteuer.Api.Bitcoin;

/// <summary>Coin Metrics Community (ohne Anmeldung): Tageskurse in USD, für Bitcoin seit Juli 2010, <c>GET /v4/timeseries/asset-metrics</c>.</summary>
public sealed class CoinMetricsHistory(HttpClient http) : IMarketSeriesSource, ICoinCloseSource
{
    public string Series => MarketSeries.History;
    public string Provider => "Coin Metrics (Community)";
    public string Website => "https://coinmetrics.io/community-network-data/";
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) => GetAsync("btc", lastKnown, cancellationToken);

    public async Task<IReadOnlyList<SeriesPoint>> GetAsync(string symbol, DateOnly? from, CancellationToken cancellationToken)
    {
        var points = new List<SeriesPoint>();
        var url = $"/v4/timeseries/asset-metrics?assets={symbol.ToLowerInvariant()}&metrics=PriceUSD&frequency=1d&page_size=10000" + (from is { } d ? $"&start_time={BitcoinJson.Day(d)}" : "");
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

/// <summary>Eine Reihe der US-Notenbank aus der Datenbank FRED, z. B. der Leitzins (DFEDTARU, täglich seit Dezember 2008) oder die Bilanzsumme (WALCL, wöchentlich seit Dezember 2002).</summary>
public sealed class FredSeries(FredClient fred, string series, string code) : IMarketSeriesSource
{
    public string Series => series;
    public string Provider => FredClient.Provider;
    public string Website => $"https://fred.stlouisfed.org/series/{code}";
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public async Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken) =>
        (await fred.GetAsync([code], lastKnown, false, cancellationToken))[code];
}

/// <summary>Kurs in USD, den Bitview (offenes Projekt, ohne Anmeldung, Daten unter CC BY 4.0) aus der Blockchain berechnet, je Tag seit August 2010.</summary>
public sealed class BitviewPrice(HttpClient http, string series, string column) : IMarketSeriesSource
{
    private static readonly DateOnly Zero = new(2009, 1, 1), FirstDay = new(2010, 7, 18);

    public string Series => series;
    public string Provider => "Bitview (CC BY 4.0)";
    public string Website => "https://bitview.space/";
    public TimeSpan MaxAge => TimeSpan.FromHours(3);

    public async Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
    {
        // Die letzten Tage gelten als vorläufig.
        var start = (lastKnown?.AddDays(-7) ?? FirstDay).DayNumber - Zero.DayNumber;
        var rows = (await http.GetStringAsync($"/api/series/bulk?series=date,{column}&index=day1&start={start}&format=csv", cancellationToken))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(r => r.Split(',')).ToArray();
        if (rows is not [["date", var name], ..] || name != column) throw new FormatException("Unerwartete Antwort von Bitview.");
        return [.. rows.Skip(1).Where(r => r is [_, not ""]).Select(r => new SeriesPoint(
            DateOnly.ParseExact(r[0], "yyyy-MM-dd", CultureInfo.InvariantCulture), Math.Round(decimal.Parse(r[1], NumberStyles.Float, CultureInfo.InvariantCulture), 2)))];
    }
}

/// <summary>Bitcoin-Wochenkerzen von Bitview, seit 2010; Wochen beginnen am Montag.</summary>
public sealed class BitviewWeeks(HttpClient http) : IWeekCandleSource
{
    private static readonly string[] Header = ["date", "price_open", "price_high", "price_low", "price_close"];

    public string Provider => "Bitview (CC BY 4.0)";
    public string Website => "https://bitview.space/";

    public async Task<IReadOnlyList<Candle>> GetAsync(CancellationToken cancellationToken)
    {
        var rows = (await http.GetStringAsync($"/api/series/bulk?series={string.Join(',', Header)}&index=week1&start=0&format=csv", cancellationToken))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(r => r.Split(',')).ToArray();
        if (rows.Length < 2 || !rows[0].SequenceEqual(Header)) throw new FormatException("Unerwartete Antwort von Bitview.");
        static double N(string v) => double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture);
        return [.. rows.Skip(1).Where(r => r.Length == Header.Length && r.All(v => v.Length > 0) && N(r[3]) > 0).Select(r =>
            new Candle(new(DateOnly.ParseExact(r[0], "yyyy-MM-dd", CultureInfo.InvariantCulture).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), N(r[1]), N(r[2]), N(r[3]), N(r[4]), 0))];
    }
}

/// <summary>
/// Offenes Interesse je Stunde am Terminmarkt von OKX (BTC/USDT, unbefristet) und Stundenkerzen vom Binance-Spotmarkt.
/// Binance-Futures scheiden aus: Die Schnittstelle ist je nach Land gesperrt.
/// </summary>
public sealed class OkxOpenInterest(HttpClient okx, HttpClient binance, TimeProvider clock) : IOpenInterestSource
{
    private const int Days = 29;
    private const int PageSize = 100;

    public async Task<IReadOnlyList<OpenInterestHour>> GetAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var start = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero).AddDays(-Days).ToUnixTimeMilliseconds();
        var interest = new Dictionary<long, double>();
        // Seiten von neu nach alt; „end“ liefert Werte davor.
        for (long? end = null; end is null || end > start;)
        {
            using var page = JsonDocument.Parse(await okx.GetStringAsync(
                $"/api/v5/rubik/stat/contracts/open-interest-history?instId=BTC-USDT-SWAP&period=1H&limit={PageSize}{(end is { } e ? $"&end={e}" : "")}", cancellationToken));
            var before = interest.Count;
            foreach (var row in page.RootElement.GetProperty("data").EnumerateArray())
                interest[(long)BitcoinJson.Number(row[0])] = (double)BitcoinJson.Number(row[2]);
            if (interest.Count == before) break;
            end = interest.Keys.Min();
        }

        using var candles = JsonDocument.Parse(await binance.GetStringAsync(
            $"/api/v3/klines?symbol=BTCUSDT&interval=1h&limit=1000&startTime={start}", cancellationToken));
        var hours = new List<OpenInterestHour>();
        foreach (var row in candles.RootElement.EnumerateArray())
        {
            double N(int i) => (double)BitcoinJson.Number(row[i]);
            // Fehlt eine Stunde, gilt der letzte Stand: dann zählt nur ihre Kursspanne.
            if (interest.TryGetValue(row[0].GetInt64(), out var open) || (hours.Count > 0 && (open = hours[^1].OpenInterest) > 0))
                hours.Add(new(DateTimeOffset.FromUnixTimeMilliseconds(row[0].GetInt64()), N(3), N(2), N(4), open));
        }

        return hours;
    }
}

/// <summary>Antwort von FRED: Kopfzeile mit Datum und Reihennamen, danach ein Tag je Zeile.</summary>
internal static class FredCsv
{
    public static IReadOnlyList<SeriesPoint> Parse(string csv, string code)
    {
        var rows = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var column = rows.Length == 0 ? -1 : Array.IndexOf(rows[0].Split(','), code);
        if (column < 1) throw new FormatException("Unerwartete Antwort von FRED.");
        // Ein Punkt oder ein leeres Feld steht für „kein Wert an diesem Tag“.
        return rows.Skip(1).Select(r => r.Split(',')).Where(r => r.Length > column && r[column] is not ("." or ""))
            .Select(r => new SeriesPoint(DateOnly.ParseExact(r[0], "yyyy-MM-dd", CultureInfo.InvariantCulture), decimal.Parse(r[column], CultureInfo.InvariantCulture))).ToArray();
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
        (FredClient.CsvClient, "FredUrl", "https://fred.stlouisfed.org"),
        (FredClient.ApiClient, "FredApiUrl", "https://api.stlouisfed.org"),
        ("btc-bitview", "BitviewUrl", "https://bitview.space"),
        ("btc-okx", "OkxUrl", "https://www.okx.com"),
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
            }).AddLicenceGate(url);

        // Der Schlüssel steht in der Adresse und darf nie ins Protokoll.
        services.AddHttpClient(FredClient.ApiClient).RemoveAllLoggers();
        services.AddSingleton<FredClient>();

        static HttpClient Client(IServiceProvider sp, string name) => sp.GetRequiredService<IHttpClientFactory>().CreateClient(name);
        // Erlaubt Coin Metrics die Nutzung nicht, kommt derselbe Verlauf von Bitview (CC BY 4.0). So bleibt der Bitcoin-Kurs immer erhalten.
        services.AddScoped<IMarketSeriesSource>(sp => sp.GetRequiredService<LicencePolicy>().Allows(DataLicences.Of(new("https://community-api.coinmetrics.io")))
            ? new CoinMetricsHistory(Client(sp, "btc-coinmetrics")) : new BitviewPrice(Client(sp, "btc-bitview"), MarketSeries.History, "price_close"));
        services.AddScoped<ICoinCloseSource>(sp => new CoinMetricsHistory(Client(sp, "btc-coinmetrics")));
        services.AddScoped(sp => new BinanceBitcoin(Client(sp, "btc-binance"), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IMarketSeriesSource>(sp => sp.GetRequiredService<BinanceBitcoin>());
        services.AddScoped<IBitcoinTicker>(sp => sp.GetRequiredService<BinanceBitcoin>());
        services.AddScoped<ICandleSource>(sp => new BinanceCandles(Client(sp, "btc-binance"), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IMarketSeriesSource>(sp => new FearGreedIndex(Client(sp, "btc-fear-greed"), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IMarketSeriesSource>(sp => new FredSeries(sp.GetRequiredService<FredClient>(), MarketSeries.FedRate, "DFEDTARU"));
        services.AddScoped<IMarketSeriesSource>(sp => new FredSeries(sp.GetRequiredService<FredClient>(), MarketSeries.FedBalance, "WALCL"));
        services.AddScoped<IMarketSeriesSource>(sp => new BitviewPrice(Client(sp, "btc-bitview"), MarketSeries.Balanced, "balanced_price"));
        services.AddScoped<IMarketSeriesSource>(sp => new BitviewPrice(Client(sp, "btc-bitview"), MarketSeries.Terminal, "terminal_price"));
        services.AddScoped<IWeekCandleSource>(sp => new BitviewWeeks(Client(sp, "btc-bitview")));
        services.AddScoped<IOpenInterestSource>(sp => new OkxOpenInterest(Client(sp, "btc-okx"), Client(sp, "btc-binance"), sp.GetRequiredService<TimeProvider>()));
        return services;
    }
}
