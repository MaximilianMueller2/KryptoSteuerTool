using System.Net;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Api.Market;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Steckbriefe der Coins; CoinGecko und Bitget sind nachgestellt, eine Datenbank braucht es nicht.</summary>
public sealed class CoinEndpointTests : IAsyncLifetime
{
    private sealed class FakeWeb : HttpMessageHandler
    {
        public bool Down { get; set; }
        public TaskCompletionSource? Slow { get; set; }
        public List<string> Asked { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Slow is { } sign) await sign.Task.WaitAsync(cancellationToken);
            return await AnswerAsync(request);
        }

        private Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request)
        {
            var url = request.RequestUri!;
            lock (Asked) Asked.Add(url.PathAndQuery);
            if (Down) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
            var query = System.Web.HttpUtility.ParseQueryString(url.Query);
            var body = url.AbsolutePath switch
            {
                "/api/v3/coins/markets" when query["symbols"] is { } symbols => symbols == "xyz" ? """[{"id":"xyz-coin","symbol":"xyz","market_cap":1000000}]""" : "[]",
                "/api/v3/coins/markets" => "[" + string.Join(',', query["ids"]!.Split(',').Where(i => i != "supra").Select(Row)) + "]",
                "/api/v3/coins/xyz-coin" => """
                    {"id":"xyz-coin","name":"Xyz","genesis_date":"2021-05-01","categories":["Layer 1 (L1)",null,"Gaming"],
                     "description":{"en":"Xyz is a <a href=\"https://boese.example\">network</a> for games &amp; apps.\r\n\r\nMore text."},
                     "links":{"homepage":["https://xyz.example",""]}}
                    """,
                "/api/v2/spot/public/coins" => """{"data":[]}""",
                _ => null,
            };
            return Task.FromResult(body is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }

        private static string Row(string id) => $$"""
            {"id":"{{id}}","symbol":"x","current_price":50.5,"market_cap":1000,"market_cap_rank":7,"total_volume":20,"price_change_percentage_24h":-1.25,"price_change_percentage_1y_in_currency":null,
             "circulating_supply":60,"total_supply":80,"max_supply":100,"ath":101,"ath_change_percentage":-50,"ath_date":"2025-10-06T10:57:42.000Z","last_updated":"2026-12-27T10:00:00.000Z"}
            """;
    }

    private readonly FakeWeb _web = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 27, 10, 0, 0, TimeSpan.Zero));
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=1").WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            foreach (var name in MarketSourceExtensions.ClientNames.Append("live-Bitget")) services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => _web);
            services.AddSingleton<TimeProvider>(_clock);
        }));
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<JsonElement> Get(string url) => JsonDocument.Parse(await _client.GetStringAsync(url)).RootElement;

    [Fact]
    public async Task Uebersicht_nennt_Einstufung_und_aktuelle_Zahlen_und_laesst_Unbekanntes_leer()
    {
        var coins = (await Get("/api/coins")).EnumerateArray().ToDictionary(c => c.GetProperty("symbol").GetString()!);
        var btc = coins["BTC"];
        btc.GetProperty("group").GetString().Should().Be("Money");
        btc.GetProperty("scores").EnumerateArray().Should().HaveCount(7);
        btc.GetProperty("scores")[0].GetProperty("aspect").GetString().Should().Be("Use");
        var facts = btc.GetProperty("facts");
        facts.GetProperty("priceEur").GetDecimal().Should().Be(50.5m);
        facts.GetProperty("rank").GetInt32().Should().Be(7);
        facts.GetProperty("change1y").ValueKind.Should().Be(JsonValueKind.Null, "ein fehlender Wert ist nicht 0");
        coins["SUPRA"].GetProperty("facts").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Fragt_hoechstens_alle_fuenf_Minuten_und_behaelt_bei_einer_Stoerung_den_letzten_Stand()
    {
        await Get("/api/coins");
        await Get("/api/coins");
        await Get("/api/coins/ETH");
        _web.Asked.Should().ContainSingle();

        _clock.Advance(TimeSpan.FromMinutes(6));
        _web.Down = true;
        var coins = await Get("/api/coins");
        _web.Asked.Should().HaveCount(2);
        coins.EnumerateArray().First(c => c.GetProperty("symbol").GetString() == "BTC").GetProperty("facts").GetProperty("priceEur").GetDecimal().Should().Be(50.5m);

        _clock.Advance(TimeSpan.FromDays(2));
        coins = await Get("/api/coins");
        coins.EnumerateArray().Should().OnlyContain(c => c.GetProperty("facts").ValueKind == JsonValueKind.Null, "ein zwei Tage alter Kurs ist nicht mehr aktuell");
        coins.GetArrayLength().Should().BeGreaterThan(40, "die Steckbriefe brauchen kein Netz");
    }

    [Fact]
    public async Task Antwortet_CoinGecko_nie_stehen_die_Steckbriefe_trotzdem_da()
    {
        _web.Slow = new();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        (await Get("/api/coins/BTC")).GetProperty("facts").ValueKind.Should().Be(JsonValueKind.Null);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(8));

        _web.Slow.SetResult();
        await Task.Delay(300);
        (await Get("/api/coins/BTC")).GetProperty("facts").GetProperty("rank").GetInt32().Should().Be(7);
        _web.Asked.Should().ContainSingle("der erste Abruf lief weiter");
    }

    [Fact]
    public async Task Steckbrief_beantwortet_auch_das_fruehere_Kuerzel()
    {
        var sheet = await Get("/api/coins/ftm");
        sheet.GetProperty("symbol").GetString().Should().Be("S");
        sheet.GetProperty("profile").GetProperty("risks").GetArrayLength().Should().BeGreaterThan(1);
        sheet.GetProperty("facts").GetProperty("maxSupply").GetDecimal().Should().Be(100m);
        sheet.GetProperty("brief").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Coin_ohne_Steckbrief_bekommt_die_Beschreibung_von_CoinGecko_als_reinen_Text()
    {
        var sheet = await Get("/api/coins/XYZ");
        sheet.GetProperty("profile").ValueKind.Should().Be(JsonValueKind.Null);
        var brief = sheet.GetProperty("brief");
        brief.GetProperty("name").GetString().Should().Be("Xyz");
        brief.GetProperty("about").GetString().Should().Be("Xyz is a network for games & apps.\n\nMore text.");
        brief.GetProperty("categories").EnumerateArray().Select(c => c.GetString()).Should().Equal("Layer 1 (L1)", "Gaming");
        brief.GetProperty("since").GetInt32().Should().Be(2021);
        brief.GetProperty("website").GetString().Should().Be("https://xyz.example");
        sheet.GetProperty("facts").GetProperty("rank").GetInt32().Should().Be(7);

        var asked = _web.Asked.Count;
        await Get("/api/coins/XYZ");
        _web.Asked.Should().HaveCount(asked, "die Beschreibung ändert sich selten");
    }

    [Theory]
    [InlineData("GIBTESNICHT")]
    [InlineData("a%26b")]
    public async Task Unbekannte_Coins_ergeben_404(string symbol) => (await _client.GetAsync($"/api/coins/{symbol}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

    [Fact]
    public async Task Fuer_die_Steckbriefe_verlaesst_kein_ungueltiges_Kuerzel_die_App()
    {
        await _client.GetAsync("/api/coins/a%26b");
        _web.Asked.Should().BeEmpty();
    }
}
