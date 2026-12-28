using System.Globalization;
using System.Net;
using System.Web;
using KryptoSteuer.Api.Charting;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Kerzen von OKX: Seiten, Reihenfolge, Fehler und Bremse (ohne Netzwerk).</summary>
public class OkxCandlesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 30, 0, TimeSpan.Zero), Start = Now.AddMinutes(-30).AddHours(-2000);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Kontrakt mit 2.001 Stundenkerzen, neueste zuerst, höchstens 300 je Seite.</summary>
    private sealed class Okx : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public int Refuse { get; set; }
        public string? Error { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add(request.RequestUri!.PathAndQuery);
                if (Refuse-- > 0) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
            }

            if (Error is { } code) return Answer($"{{\"code\":\"{code}\",\"data\":[]}}");
            var after = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(HttpUtility.ParseQueryString(request.RequestUri.Query)["after"]!, CultureInfo.InvariantCulture));
            var rows = Enumerable.Range(0, 2001).Select(i => Start.AddHours(i)).Where(t => t < after).Reverse().Take(300)
                .Select(t => $"[\"{t.ToUnixTimeMilliseconds()}\",\"1.5\",\"3\",\"1\",\"2\",\"500\",\"5\",\"10\",\"{(t.AddHours(1) <= Now ? 1 : 0)}\"]");
            return Answer($"{{\"code\":\"0\",\"data\":[{string.Join(',', rows)}]}}");
        }

        private static Task<HttpResponseMessage> Answer(string body) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }

    private static OkxCandles Source(Okx okx) => new(new HttpClient(okx) { BaseAddress = new("https://example.test") }, new Clock());

    [Fact]
    public async Task Alle_Seiten_kommen_lueckenlos_und_aufsteigend()
    {
        var okx = new Okx();
        var candles = await Source(okx).GetAsync("XAU", hourly: true, DateTimeOffset.UnixEpoch, CancellationToken.None);

        candles.Select(c => c.At).Should().Equal(Enumerable.Range(0, 2001).Select(i => Start.AddHours(i)));
        candles[0].Should().Be(new Application.Charting.Candle(Start, 1.5, 3, 1, 2, 5), "der Umsatz zählt in Stück, nicht in Kontrakten");
        okx.Requests.Should().HaveCountLessThanOrEqualTo(8).And.OnlyContain(r => r.Contains("instId=XAU-USDT-SWAP&bar=1H&limit=300", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Fuer_das_Neue_reicht_eine_Abfrage()
    {
        var okx = new Okx();
        (await Source(okx).GetAsync("XAU", hourly: true, Now.AddHours(-3), CancellationToken.None)).Should().HaveCount(3);
        okx.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task Bremst_OKX_wartet_die_App_und_fragt_noch_einmal()
    {
        var okx = new Okx { Refuse = 1 };
        (await Source(okx).GetAsync("XAU", hourly: true, Now.AddHours(-3), CancellationToken.None)).Should().HaveCount(3);
        okx.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task Eine_Fehlermeldung_ist_kein_leerer_Chart() =>
        await Source(new Okx { Error = "51001" }).Invoking(s => s.GetAsync("XYZ", hourly: false, Now.AddDays(-3), CancellationToken.None)).Should().ThrowAsync<HttpRequestException>().WithMessage("*51001*");
}
