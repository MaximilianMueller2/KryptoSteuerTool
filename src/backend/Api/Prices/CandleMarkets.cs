using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using KryptoSteuer.Api.Licensing;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.Prices;

/// <summary>Eine Kerze der Kurshistorie (Beginn, erster und letzter Kurs).</summary>
public readonly record struct Candle(DateTimeOffset Start, decimal Open, decimal Close);

/// <summary>Kurshistorie einer Börse: probiert Minuten-, Stunden- und Tageskerzen. Anfragen enthalten nur Handelspaar und Zeitraum.</summary>
public abstract partial class CandleMarket(HttpClient http) : IMarketPriceSource
{
    protected enum Interval { Minute, Hour, Day }

    private static readonly TimeSpan NearestWindow = TimeSpan.FromDays(3);

    /// <summary>Liegen Anfang und Ende einer Kerze weiter auseinander, ist die Eröffnung der Startpreis einer Börseneinführung und kein Marktkurs.</summary>
    private const decimal MaxCandleMove = 1.5m;

    public abstract string Platform { get; }

    protected abstract string Quote { get; }
    public string DailyQuote => Quote;

    /// <summary>So viele Kerzen liefert die Börse höchstens je Anfrage.</summary>
    protected abstract int PageSize { get; }

    /// <summary>Adresse für alle Kerzen, die in [from, to) beginnen.</summary>
    protected abstract string Url(string symbol, Interval interval, DateTimeOffset from, DateTimeOffset to, int limit);

    /// <summary>Liste der Kerzen in der Antwort: je Kerze ein Feld [Beginn in ms, Eröffnung, Hoch, Tief, Schluss, …].</summary>
    protected virtual JsonElement Rows(JsonElement root) => root;

    [GeneratedRegex("^[A-Z0-9]{1,20}\\z")]
    private static partial Regex SymbolPattern();

    private static TimeSpan LengthOf(Interval interval) => interval switch
    {
        Interval.Minute => TimeSpan.FromMinutes(1),
        Interval.Hour => TimeSpan.FromHours(1),
        _ => TimeSpan.FromDays(1),
    };

    public async Task<MarketPrice?> FindAsync(string symbol, DateTimeOffset at, bool nearest, CancellationToken cancellationToken)
    {
        symbol = symbol.ToUpperInvariant();
        if (!SymbolPattern().IsMatch(symbol) || symbol == Quote) return null;
        at = at.ToUniversalTime();
        return nearest ? await NearestAsync(symbol, at, cancellationToken) : await ExactAsync(symbol, at, cancellationToken);
    }

    private async Task<MarketPrice?> ExactAsync(string symbol, DateTimeOffset at, CancellationToken cancellationToken)
    {
        foreach (var interval in new[] { Interval.Minute, Interval.Hour, Interval.Day })
        {
            var length = LengthOf(interval);
            var start = new DateTimeOffset(at.Ticks - at.Ticks % length.Ticks, TimeSpan.Zero);
            foreach (var c in await LoadAsync(symbol, interval, start, start + length, cancellationToken))
                if (c.Start == start)
                    // Der Rand der Kerze, der näher am Zeitpunkt liegt.
                    return new MarketPrice(at - start <= length / 2 && IsTraded(c) ? c.Open : c.Close, Quote, at, Market(symbol),
                        interval switch { Interval.Minute => "Minutenkurs", Interval.Hour => "Stundenkurs", _ => "Tageskurs" });
        }

        return null;
    }

    private async Task<MarketPrice?> NearestAsync(string symbol, DateTimeOffset at, CancellationToken cancellationToken)
    {
        MarketPrice? best = null;
        foreach (var c in await LoadAsync(symbol, Interval.Hour, at - NearestWindow, at + NearestWindow, cancellationToken))
        {
            // Immer der Schluss: Die Eröffnung der allerersten Kerze ist nur der Startpreis der Börse.
            var when = c.Start + LengthOf(Interval.Hour);
            if (best is null || (when - at).Duration() < (best.QuotedAtUtc - at).Duration())
                best = new MarketPrice(c.Close, Quote, when, Market(symbol), $"nächster Kurs {when.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)} UTC");
        }

        return best;
    }

    public async Task<IReadOnlyList<DailyClose>> DailyAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        symbol = symbol.ToUpperInvariant();
        if (!SymbolPattern().IsMatch(symbol) || symbol == Quote) return [];
        var closes = new List<DailyClose>();
        // Rückwärts, damit nach dem Tag der Börseneinführung nicht weiter gefragt wird.
        for (var end = to.AddDays(1); end > from; end = end.AddDays(-PageSize))
        {
            var start = end.AddDays(-PageSize) < from ? from : end.AddDays(-PageSize);
            var candles = await LoadAsync(symbol, Interval.Day, Midnight(start), Midnight(end), cancellationToken);
            // Leer am Ende heißt nur: Der Handel wurde inzwischen eingestellt.
            if (candles.Count == 0 && closes.Count > 0) break;
            closes.AddRange(candles.Select(c => new DailyClose(DateOnly.FromDateTime(c.Start.UtcDateTime), c.Close)));
        }

        return closes.DistinctBy(c => c.Day).OrderBy(c => c.Day).ToList();
    }

    private static DateTimeOffset Midnight(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static bool IsTraded(Candle c) => Math.Max(c.Open, c.Close) <= Math.Min(c.Open, c.Close) * MaxCandleMove;

    private string Market(string symbol) => $"{Platform} {symbol}/{Quote}";

    private async Task<IReadOnlyList<Candle>> LoadAsync(string symbol, Interval interval, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(Url(symbol, interval, from, to, (int)Math.Min(PageSize, (to - from) / LengthOf(interval) + 2)), cancellationToken);
        // Unbekanntes Handelspaar oder nicht (mehr) verfügbare Kerzen: kein Kurs, aber auch keine Störung.
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound) return [];
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var rows = Rows(doc.RootElement);
        if (rows.ValueKind != JsonValueKind.Array) return [];
        var candles = new List<Candle>();
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 5) continue;
            if (Number(row[0]) is { } ms && Number(row[1]) is > 0 and { } open && Number(row[4]) is > 0 and { } close)
            {
                var start = DateTimeOffset.FromUnixTimeMilliseconds((long)ms);
                if (start >= from && start < to) candles.Add(new Candle(start, open, close));
            }
        }

        return candles;
    }

    private static decimal? Number(JsonElement e) =>
        decimal.TryParse(e.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
}

/// <summary>Bitget: <c>GET /api/v2/spot/market/history-candles</c>. Der Endpunkt kennt nur ein Ende und eine Anzahl (höchstens 200).</summary>
public sealed class BitgetCandles(HttpClient http) : CandleMarket(http)
{
    public override string Platform => "Bitget";
    protected override string Quote => "USDT";

    protected override int PageSize => 200;

    protected override string Url(string symbol, Interval interval, DateTimeOffset from, DateTimeOffset to, int limit) =>
        $"/api/v2/spot/market/history-candles?symbol={symbol}USDT&granularity={interval switch { Interval.Minute => "1min", Interval.Hour => "1h", _ => "1Dutc" }}" +
        $"&endTime={to.ToUnixTimeMilliseconds()}&limit={limit}";

    protected override JsonElement Rows(JsonElement root) => root.TryGetProperty("data", out var data) ? data : default;
}

/// <summary>Bitvavo: <c>GET /v2/{market}/candles</c>, Kurse direkt in EUR.</summary>
public sealed class BitvavoCandles(HttpClient http) : CandleMarket(http)
{
    public override string Platform => "Bitvavo";
    protected override string Quote => "EUR";

    protected override int PageSize => 1000;

    protected override string Url(string symbol, Interval interval, DateTimeOffset from, DateTimeOffset to, int limit) =>
        $"/v2/{symbol}-EUR/candles?interval={interval switch { Interval.Minute => "1m", Interval.Hour => "1h", _ => "1d" }}" +
        $"&start={from.ToUnixTimeMilliseconds()}&end={to.ToUnixTimeMilliseconds()}&limit={limit}";
}

/// <summary>Binance (öffentliche Marktdaten ohne Konto): <c>GET /api/v3/klines</c>; ergänzt Coins, die es bei den anderen nicht (mehr) gibt.</summary>
public sealed class BinanceCandles(HttpClient http) : CandleMarket(http)
{
    public override string Platform => "Binance";
    protected override string Quote => "USDT";

    protected override int PageSize => 1000;

    protected override string Url(string symbol, Interval interval, DateTimeOffset from, DateTimeOffset to, int limit) =>
        $"/api/v3/klines?symbol={symbol}USDT&interval={interval switch { Interval.Minute => "1m", Interval.Hour => "1h", _ => "1d" }}" +
        $"&startTime={from.ToUnixTimeMilliseconds()}&endTime={to.ToUnixTimeMilliseconds() - 1}&limit={limit}";
}

/// <summary>Bybit: <c>GET /v5/market/kline</c>, neueste Kerze zuerst; ein unbekanntes Paar ergibt eine leere Antwort.</summary>
public sealed class BybitCandles(HttpClient http) : CandleMarket(http)
{
    public override string Platform => "Bybit";
    protected override string Quote => "USDT";

    protected override int PageSize => 1000;

    protected override string Url(string symbol, Interval interval, DateTimeOffset from, DateTimeOffset to, int limit) =>
        $"/v5/market/kline?category=spot&symbol={symbol}USDT&interval={interval switch { Interval.Minute => "1", Interval.Hour => "60", _ => "D" }}" +
        $"&start={from.ToUnixTimeMilliseconds()}&end={to.ToUnixTimeMilliseconds() - 1}&limit={limit}";

    protected override JsonElement Rows(JsonElement root) => root.TryGetProperty("result", out var result) && result.TryGetProperty("list", out var list) ? list : default;
}

/// <summary>OKX: <c>GET /api/v5/market/history-candles</c>. <c>after</c> heißt dort „älter als“, <c>before</c> „neuer als“, beides ohne den Zeitpunkt selbst.</summary>
public sealed class OkxCandles(HttpClient http) : CandleMarket(http)
{
    public override string Platform => "OKX";
    protected override string Quote => "USDT";

    protected override int PageSize => 300;

    protected override string Url(string symbol, Interval interval, DateTimeOffset from, DateTimeOffset to, int limit) =>
        $"/api/v5/market/history-candles?instId={symbol}-USDT&bar={interval switch { Interval.Minute => "1m", Interval.Hour => "1H", _ => "1Dutc" }}" +
        $"&after={to.ToUnixTimeMilliseconds()}&before={from.ToUnixTimeMilliseconds() - 1}&limit={limit}";

    protected override JsonElement Rows(JsonElement root) => root.TryGetProperty("data", out var data) ? data : default;
}

public static class CandleMarketExtensions
{
    /// <summary>Reihenfolge ohne passendes Konto: Bitvavo (direkt in EUR), Bitget, Binance, Bybit, OKX. Adressen lassen sich über <c>Prices:{Börse}Url</c> ändern.</summary>
    public static IServiceCollection AddMarketPrices(this IServiceCollection services)
    {
        void Add(string name, string url, Func<HttpClient, IMarketPriceSource> create)
        {
            services.AddHttpClient("candles-" + name, (sp, client) =>
            {
                var configured = sp.GetRequiredService<IConfiguration>()[$"Prices:{name}Url"];
                client.BaseAddress = new Uri(string.IsNullOrWhiteSpace(configured) ? url : configured);
                client.Timeout = TimeSpan.FromSeconds(15);
            }).AddLicenceGate(url);
            services.AddScoped(sp => create(sp.GetRequiredService<IHttpClientFactory>().CreateClient("candles-" + name)));
        }

        Add("Bitvavo", "https://api.bitvavo.com", http => new BitvavoCandles(http));
        Add("Bitget", "https://api.bitget.com", http => new BitgetCandles(http));
        Add("Binance", "https://data-api.binance.vision", http => new BinanceCandles(http));
        Add("Bybit", "https://api.bybit.com", http => new BybitCandles(http));
        Add("Okx", "https://www.okx.com", http => new OkxCandles(http));
        return services;
    }
}
