using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Cockpit über HTTP und PostgreSQL: Buchungen, eigene Einträge, Kurse von Wertpapieren und Verlauf. Alle Daten sind erfunden.</summary>
public sealed class WealthEndpointTests : IAsyncLifetime
{
    private sealed class SwitchablePrices : ILivePriceSource
    {
        public bool Down { get; set; }

        public Task<LivePriceList> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Down ? LivePriceList.Empty : new LivePriceList(DateTimeOffset.UtcNow, new Dictionary<string, decimal> { ["BTC"] = 80_000m }));
    }

    /// <summary>Bitcoin kostete an jedem früheren Tag 60.000 €.</summary>
    private sealed class Market : IMarketPriceSource
    {
        public List<(string Symbol, DateOnly From, DateOnly To)> Asked { get; } = [];
        public string Platform => "Bitvavo";
        public Task<MarketPrice?> FindAsync(string symbol, DateTimeOffset at, bool nearest, CancellationToken cancellationToken) => Task.FromResult<MarketPrice?>(null);

        public Task<IReadOnlyList<DailyClose>> DailyAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            Asked.Add((symbol, from, to));
            return Task.FromResult<IReadOnlyList<DailyClose>>(symbol != "BTC" ? [] : Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => new DailyClose(from.AddDays(i), 60_000m)).ToList());
        }
    }

    private readonly Market _market = new();
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly SwitchablePrices _prices = new();

    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private static async Task<JsonElement> Wealth(HttpClient client) => await client.GetFromJsonAsync<JsonElement>("/api/wealth");

    private static async Task<JsonElement> History(HttpClient client) => await client.GetFromJsonAsync<JsonElement>("/api/wealth/history");

    private static List<decimal?> Values(JsonElement history, string name, string of = "values") =>
        history.GetProperty("classes").EnumerateArray().Single(c => c.GetProperty("class").GetString() == name).GetProperty(of).EnumerateArray()
            .Select(v => v.ValueKind == JsonValueKind.Null ? (decimal?)null : v.GetDecimal()).ToList();

    private static JsonElement Group(JsonElement view, string name) =>
        view.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("class").GetString() == name);

    private static async Task<(Guid Account, Guid Etf)> SeedAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = new Account { Name = "Broker", Type = AccountType.Broker, Platform = "TradeRepublic" };
        var (btc, etf, eur) = (new Asset { Symbol = "BTC", Class = AssetClass.Crypto }, new Asset { Symbol = "WELT", Name = "Welt-ETF", Class = AssetClass.Etf }, new Asset { Symbol = "EUR", Class = AssetClass.Fiat });
        db.AddRange(account, btc, etf, eur);
        Transaction Buy(Asset asset, decimal quantity, decimal cost) => new()
        {
            Type = TransactionType.Buy, TimestampUtc = new DateTimeOffset(2025, 3, 3, 12, 0, 0, TimeSpan.Zero), AccountId = account.Id, Source = "test", ExternalId = asset.Symbol,
            Legs = [new() { AssetId = asset.Id, Amount = quantity, Direction = LegDirection.In }, new() { AssetId = eur.Id, Amount = cost, Direction = LegDirection.Out }],
        };
        db.AddRange(Buy(btc, 0.1m, 5_000m), Buy(etf, 10m, 1_000m));
        await db.SaveChangesAsync();
        return (account.Id, etf.Id);
    }

    [Fact]
    public async Task Alle_Besitztuemer_in_einer_Summe_mit_Verlauf()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.AddSingleton<ILivePriceSource>(_prices);
            foreach (var d in s.Where(d => d.ServiceType == typeof(IMarketPriceSource)).ToList()) s.Remove(d);
            s.AddSingleton<IMarketPriceSource>(_market);
        }));
        using var client = app.CreateClient();
        var empty = await Wealth(client);
        empty.GetProperty("groups").GetArrayLength().Should().Be(0);
        (await client.GetAsync("/api/wealth/history")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var (account, etf) = await SeedAsync(app.Services);
        var view = await Wealth(client);
        view.GetProperty("totalEur").GetDecimal().Should().Be(9_000m);
        Group(view, "Crypto").GetProperty("positions")[0].GetProperty("costEur").GetDecimal().Should().Be(5_000m);
        Group(view, "Securities").GetProperty("positions")[0].GetProperty("valuedOn").GetString().Should().Be("2025-03-03");
        view.GetProperty("cashHints")[0].GetProperty("account").GetString().Should().Be("Broker");

        // Kurs des ETF, Guthaben beim Broker und ein Kredit von Hand; die Steuerdaten bleiben davon unberührt.
        (await client.PutAsJsonAsync($"/api/wealth/quotes/{etf}", new { eurPrice = 120 })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/api/wealth/quotes/{Guid.NewGuid()}", new { eurPrice = 120 })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/wealth/possessions", new { name = "Guthaben", @class = "Cash", valueEur = 300, accountId = account })).EnsureSuccessStatusCode();
        var created = await client.PostAsJsonAsync("/api/wealth/possessions", new { name = "Kredit", @class = "Debt", valueEur = 2000 });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await client.PutAsJsonAsync($"/api/wealth/possessions/{id}", new { name = "Kredit", @class = "Debt", valueEur = 1500, valuedOn = "2026-01-01" })).EnsureSuccessStatusCode();
        view = await Wealth(client);
        view.GetProperty("totalEur").GetDecimal().Should().Be(8_000m + 1_200m + 300m - 1_500m);
        view.GetProperty("cashHints").GetArrayLength().Should().Be(0);

        // Der Verlauf reicht bis zur ersten Buchung zurück, obwohl die App erst seit heute läuft.
        var history = await History(client);
        history.GetProperty("start").GetString().Should().Be("2025-03-03");
        history.GetProperty("incomplete").GetBoolean().Should().BeFalse();
        Values(history, "Crypto")[0].Should().Be(6_000m);
        Values(history, "Crypto")[^1].Should().Be(8_000m);
        Values(history, "Crypto", "gain")[^1].Should().Be(3_000m);
        Values(history, "Securities")[^2].Should().Be(1_000m);
        Values(history, "Securities")[^1].Should().Be(1_200m);
        Values(history, "Cash").Where(v => v is not null).Should().Equal(300m);
        Values(history, "Debt")[^1].Should().Be(-1_500m);
        var asked = _market.Asked.Count;
        _market.Asked.Should().Contain(a => a.Symbol == "BTC" && a.From == new DateOnly(2025, 3, 3));
        await History(client);
        _market.Asked.Should().HaveCount(asked, "frühere Kurse bleiben gespeichert");
        (await client.GetFromJsonAsync<JsonElement>("/api/overview")).GetProperty("prices").GetInt32().Should().Be(0);

        // Ohne Kurse kein falscher Einbruch im Verlauf.
        _prices.Down = true;
        view = await Wealth(client);
        view.GetProperty("problems").GetArrayLength().Should().Be(1);
        Group(view, "Crypto").GetProperty("withoutValue")[0].GetString().Should().Be("BTC");

        _prices.Down = false;
        (await client.DeleteAsync($"/api/wealth/possessions/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.DeleteAsync($"/api/wealth/possessions/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await Wealth(client);
        (await History(client)).GetProperty("classes").EnumerateArray().Select(c => c.GetProperty("class").GetString()).Should().Equal("Crypto", "Securities", "Cash");
    }

    [Fact]
    public async Task Ungueltige_Eintraege_werden_verstaendlich_abgelehnt()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        using var client = app.CreateClient();
        foreach (var body in new object[]
                 {
                     new { name = " ", @class = "Cash", valueEur = 1 }, new { name = "x", @class = "Cash", valueEur = -1 },
                     new { name = "x", @class = "Cash", valueEur = 1, valuedOn = "2999-01-01" }, new { name = "x", @class = "Cash", valueEur = 1, accountId = Guid.NewGuid() },
                 })
            (await client.PostAsJsonAsync("/api/wealth/possessions", body)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Laufende_Kurse_nur_fuer_die_gefragten_Coins()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true)
            .WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<ILivePriceSource>(_prices)));
        using var client = app.CreateClient();
        var live = await client.GetFromJsonAsync<JsonElement>("/api/prices/live?symbols=btc,NIX");
        live.GetProperty("eurPrices").EnumerateObject().Should().ContainSingle().Which.Value.GetDecimal().Should().Be(80_000m);
        live.GetProperty("atUtc").ValueKind.Should().Be(JsonValueKind.String);
    }
}

/// <summary>Kurslisten der Börsen mit nachgestellten Antworten: Zwischenspeicher, Störung und Coins, die keine Börse mehr handelt.</summary>
public class ExchangeLivePricesTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Web : HttpMessageHandler, IHttpClientFactory
    {
        public bool Down { get; set; }
        public decimal Bitcoin { get; set; } = 80_000m;
        public List<string> Asked { get; } = [];

        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new Uri($"https://{name}.test") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.PathAndQuery;
            lock (Asked) Asked.Add(path);
            if (Down) throw new HttpRequestException("gestört");
            var body = path switch
            {
                "/v2/ticker/price" => $"[{{\"market\":\"BTC-EUR\",\"price\":\"{Bitcoin.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"}}]",
                "/api/v2/spot/market/tickers" => "{\"data\":[{\"symbol\":\"BTCUSDT\",\"lastPr\":\"100000\"}]}",
                "/api/v2/spot/public/coins?coin=ALT" => "{\"data\":[{\"coin\":\"ALT\",\"chains\":[{\"chain\":\"Neu\",\"contractAddress\":\"a\"},{\"chain\":\"TON\",\"contractAddress\":\"EQ_1\"}]}]}",
                "/api/v2/spot/public/coins?coin=NIX" => "{\"data\":[]}",
                "/api/v3/simple/token_price/the-open-network?contract_addresses=EQ_1&vs_currencies=eur" => "{\"EQ_1\":{\"eur\":3.22e-06}}",
                _ => throw new InvalidOperationException(path),
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    private readonly Clock _clock = new();
    private readonly Web _web = new();

    private ExchangeLivePrices Create() => new(_web, new ContractPrices(_web, _clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<ContractPrices>.Instance), _clock,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<ExchangeLivePrices>.Instance);

    [Theory]
    [InlineData("BTC\n")]
    [InlineData("BTC&x=1")]
    [InlineData("")]
    public async Task Ungueltige_Kuerzel_verlassen_die_App_nicht(string symbol)
    {
        var contracts = new ContractPrices(_web, _clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<ContractPrices>.Instance);
        (await contracts.FindAsync(symbol, CancellationToken.None)).Should().BeNull();
        _web.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task Viele_gleichzeitige_Fragen_ergeben_einen_Abruf_und_eine_Stoerung_behaelt_den_letzten_Stand()
    {
        var prices = Create();
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => prices.GetAsync(CancellationToken.None)));
        _web.Asked.Should().HaveCount(2);

        _clock.Now += TimeSpan.FromSeconds(3);
        _web.Bitcoin = 81_000m;
        var second = await prices.GetAsync(CancellationToken.None);
        second.Of("BTC").Should().Be(81_000m);
        _web.Asked.Should().HaveCount(3, "die große Liste von Bitget wird seltener geladen");

        _web.Down = true;
        _clock.Now += TimeSpan.FromMinutes(1);
        var stale = await prices.GetAsync(CancellationToken.None);
        stale.Should().BeEquivalentTo(new { second.AtUtc });
        stale.Of("BTC").Should().Be(81_000m);
        _clock.Now += TimeSpan.FromMinutes(10);
        (await prices.GetAsync(CancellationToken.None)).AtUtc.Should().BeNull("ein alter Kurs ist kein aktueller");
    }

    [Fact]
    public async Task Coin_ohne_Boersenhandel_bekommt_den_Kurs_zu_seiner_Vertragsadresse()
    {
        var prices = Create();
        var list = await prices.GetAsync(["ALT", "NIX", "BTC"], CancellationToken.None);
        list.Of("ALT").Should().Be(0.00000322m);
        list.Of("NIX").Should().BeNull();
        var asked = _web.Asked.Count;
        await prices.GetAsync(["ALT", "NIX"], CancellationToken.None);
        _web.Asked.Should().HaveCount(asked, "CoinGecko wird höchstens alle fünf Minuten gefragt");
    }
}
