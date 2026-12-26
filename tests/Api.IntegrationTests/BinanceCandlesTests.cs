using System.Net;
using KryptoSteuer.Api.Charting;
using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Api.IntegrationTests;

public class BinanceCandlesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 30, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Binance_liefert_seitenweise()
    {
        var urls = new List<string>();
        using var http = new HttpClient(new Stub(url =>
        {
            urls.Add(url);
            var start = long.Parse(System.Web.HttpUtility.ParseQueryString(new Uri(url).Query)["startTime"]!);
            var count = urls.Count == 1 ? 1000 : 2;
            return "[" + string.Join(",", Enumerable.Range(0, count).Select(i => $"[{(start + 3_599_999) / 3_600_000 * 3_600_000 + i * 3_600_000L},\"1.5\",\"2\",\"1\",\"1.75\",\"10.5\",0,\"0\",0,\"0\",\"0\",\"0\"]")) + "]";
        })) { BaseAddress = new("https://binance.example") };

        var candles = await new BinanceCandles(http, new Clock()).GetAsync("BTC", Timeframe.Of("1h")!, Now.AddHours(-1002).AddMinutes(-30), default);

        candles.Should().HaveCount(1002);
        candles[0].Should().Be(new Candle(Now.AddHours(-1002).AddMinutes(-30), 1.5, 2, 1, 1.75, 10.5));
        candles.Select(c => c.At).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        urls[0].Should().Contain("symbol=BTCUSDT&interval=1h");
    }

    private sealed class Stub(Func<string, string> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer(request.RequestUri!.ToString())) });
    }
}
