using System.Net;
using KryptoSteuer.Api.Prices;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Kurshistorie der Börsen: Auswahl der Kerze, Antwortformate und Fehler (ohne Netzwerk).</summary>
public class CandleMarketTests
{
    private static readonly DateTimeOffset At = new(2025, 3, 1, 10, 30, 50, TimeSpan.Zero);

    private sealed class Handler(Func<string, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.PathAndQuery;
            Requests.Add(url);
            var (status, body) = answer(url);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static HttpClient Client(Handler h) => new(h) { BaseAddress = new Uri("https://example.test") };

    private static long Ms(int hour, int minute = 0, int day = 1) => new DateTimeOffset(2025, 3, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [Fact]
    public async Task Bitget_nimmt_den_Rand_der_Minutenkerze_der_naeher_am_Zeitpunkt_liegt()
    {
        var h = new Handler(_ => (HttpStatusCode.OK,
            $"{{\"code\":\"00000\",\"data\":[[\"{Ms(10, 29)}\",\"1\",\"9\",\"1\",\"2\",\"5\"],[\"{Ms(10, 30)}\",\"3\",\"9\",\"1\",\"4\",\"5\"],[\"{Ms(10, 31)}\",\"5\",\"9\",\"1\",\"6\",\"5\"]]}}"));
        var p = await new BitgetCandles(Client(h)).FindAsync("sol", At, nearest: false, CancellationToken.None);

        p!.Price.Should().Be(4);
        p.Should().BeEquivalentTo(new { Quote = "USDT", Market = "Bitget SOL/USDT", Precision = "Minutenkurs" });
        h.Requests.Should().ContainSingle().Which.Should().Contain("symbol=SOLUSDT&granularity=1min").And.Contain($"endTime={Ms(10, 31)}");
    }

    [Fact]
    public async Task Ohne_Minutenkerze_gelten_Stunde_und_Tag()
    {
        var h = new Handler(url => (HttpStatusCode.OK, url.Contains("interval=1d", StringComparison.Ordinal) ? $"[[{Ms(0)},\"0.5\",\"1\",\"0.4\",\"0.6\",\"9\"]]" : "[]"));
        var p = await new BitvavoCandles(Client(h)).FindAsync("XRP", At, nearest: false, CancellationToken.None);

        p.Should().BeEquivalentTo(new { Price = 0.5m, Quote = "EUR", Precision = "Tageskurs" });
        h.Requests.Should().HaveCount(3).And.OnlyContain(u => u.StartsWith("/v2/XRP-EUR/candles?", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Naechster_Kurs_nennt_seinen_Zeitpunkt()
    {
        var h = new Handler(_ => (HttpStatusCode.OK, $"[[{Ms(1)},\"1\",\"1\",\"1\",\"1.5\",\"9\"],[{Ms(9, 0, 2)},\"2\",\"2\",\"2\",\"2.5\",\"9\"]]"));
        var p = await new BinanceCandles(Client(h)).FindAsync("S", At, nearest: true, CancellationToken.None);

        p.Should().BeEquivalentTo(new { Price = 1.5m, QuotedAtUtc = new DateTimeOffset(2025, 3, 1, 2, 0, 0, TimeSpan.Zero), Precision = "nächster Kurs 01.03.2025 02:00 UTC" });
    }

    [Fact]
    public async Task Der_Startpreis_einer_Boerseneinfuehrung_gilt_nicht_als_Kurs()
    {
        // Echter Fall: S wurde mit 0,07 $ eingeführt, gehandelt wurde ab der ersten Minute um 0,80 $.
        var h = new Handler(_ => (HttpStatusCode.OK, $"{{\"data\":[[\"{Ms(8, 0, 2)}\",\"0.07\",\"0.861\",\"0.07\",\"0.7901\",\"9\"],[\"{Ms(9, 0, 2)}\",\"0.7901\",\"0.8\",\"0.7\",\"0.7942\",\"9\"]]}}"));
        var before = await new BitgetCandles(Client(h)).FindAsync("S", At, nearest: true, CancellationToken.None);
        before.Should().BeEquivalentTo(new { Price = 0.7901m, Precision = "nächster Kurs 02.03.2025 09:00 UTC" });

        var exact = await new BitgetCandles(Client(h)).FindAsync("S", new DateTimeOffset(2025, 3, 2, 8, 0, 5, TimeSpan.Zero), nearest: false, CancellationToken.None);
        exact!.Price.Should().Be(0.7901m);
    }

    [Fact]
    public async Task Tageskurse_kommen_seitenweise_bis_zur_Boerseneinfuehrung()
    {
        // Gehandelt ab dem 1.3.2025; Bitget liefert höchstens 200 Kerzen vor einem Zeitpunkt.
        var listed = new DateTimeOffset(2025, 3, 1, 0, 0, 0, TimeSpan.Zero);
        var h = new Handler(url =>
        {
            var end = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(System.Text.RegularExpressions.Regex.Match(url, "endTime=(\\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
            var rows = Enumerable.Range(1, 200).Select(i => end.AddDays(-i)).Where(d => d >= listed).Select(d => $"[\"{d.ToUnixTimeMilliseconds()}\",\"1\",\"2\",\"1\",\"{d.Month}\",\"5\"]");
            return (HttpStatusCode.OK, $"{{\"data\":[{string.Join(',', rows)}]}}");
        });
        var closes = await new BitgetCandles(Client(h)).DailyAsync("sol", new DateOnly(2020, 1, 1), new DateOnly(2025, 12, 31), CancellationToken.None);

        closes.Should().HaveCount(306).And.BeInAscendingOrder(c => c.Day);
        closes[0].Should().Be(new KryptoSteuer.Application.Prices.DailyClose(new DateOnly(2025, 3, 1), 3m));
        h.Requests.Should().HaveCount(3).And.OnlyContain(u => u.Contains("granularity=1Dutc") && u.Contains("limit=200"));
        (await new BitgetCandles(Client(h)).DailyAsync("USDT", new DateOnly(2020, 1, 1), new DateOnly(2025, 12, 31), CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task Unbekannter_Coin_ist_kein_Fehler_Stoerungen_schon()
    {
        var unknown = new BinanceCandles(Client(new Handler(_ => (HttpStatusCode.BadRequest, "{\"code\":-1121}"))));
        (await unknown.FindAsync("NIX", At, false, CancellationToken.None)).Should().BeNull();
        (await unknown.FindAsync("A&b", At, false, CancellationToken.None)).Should().BeNull();

        var down = new BinanceCandles(Client(new Handler(_ => (HttpStatusCode.ServiceUnavailable, ""))));
        await down.Invoking(d => d.FindAsync("BTC", At, false, CancellationToken.None)).Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Bybit_und_OKX_liefern_Kurse_im_eigenen_Format()
    {
        var bybit = new Handler(_ => (HttpStatusCode.OK, $"{{\"retCode\":0,\"result\":{{\"symbol\":\"NEUUSDT\",\"list\":[[\"{Ms(10, 30)}\",\"3\",\"9\",\"1\",\"4\",\"5\",\"5\"]]}}}}"));
        (await new BybitCandles(Client(bybit)).FindAsync("NEU", At, nearest: false, CancellationToken.None)).Should().BeEquivalentTo(new { Price = 4m, Quote = "USDT", Market = "Bybit NEU/USDT" });
        bybit.Requests.Should().ContainSingle().Which.Should().Contain("category=spot&symbol=NEUUSDT&interval=1&").And.Contain($"start={Ms(10, 30)}&end={Ms(10, 31) - 1}");

        var okx = new Handler(_ => (HttpStatusCode.OK, $"{{\"code\":\"0\",\"data\":[[\"{Ms(10, 30)}\",\"3\",\"9\",\"1\",\"4\",\"5\",\"5\",\"5\",\"1\"]]}}"));
        (await new OkxCandles(Client(okx)).FindAsync("NEU", At, nearest: false, CancellationToken.None)).Should().BeEquivalentTo(new { Price = 4m, Quote = "USDT", Market = "OKX NEU/USDT" });
        okx.Requests.Should().ContainSingle().Which.Should().Contain("instId=NEU-USDT&bar=1m&").And.Contain($"after={Ms(10, 31)}&before={Ms(10, 30) - 1}");

        // Unbekanntes Paar: Beide antworten mit einer Fehlernummer ohne Kerzen.
        var none = new Handler(_ => (HttpStatusCode.OK, "{\"retCode\":10001,\"code\":\"51001\",\"result\":{},\"data\":[]}"));
        (await new BybitCandles(Client(none)).DailyAsync("X", new(2025, 1, 1), new(2025, 1, 5), CancellationToken.None)).Should().BeEmpty();
        (await new OkxCandles(Client(none)).DailyAsync("X", new(2025, 1, 1), new(2025, 1, 5), CancellationToken.None)).Should().BeEmpty();
    }
}
