using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using KryptoSteuer.TaxEngine.Time;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Asset = KryptoSteuer.Domain.Ledger.Asset;
using AssetClass = KryptoSteuer.Domain.Ledger.AssetClass;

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
        /// <summary>Kurs um 0 Uhr Berliner Zeit; die Tageskerze endet erst danach.</summary>
        public Task<MarketPrice?> FindAsync(string symbol, DateTimeOffset at, bool nearest, CancellationToken cancellationToken) =>
            Task.FromResult(symbol == "BTC" && at == BerlinTime.ToUtc(BerlinTime.DateOf(DateTimeOffset.UtcNow), TimeOnly.MinValue) ? new MarketPrice(65_000m, "EUR", at, "Bitvavo BTC/EUR", "Minutenkurs") : null);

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
        var (btc, etf, eur) = (new Asset { Symbol = "BTC", Class = AssetClass.Crypto }, new Asset { Symbol = "WELT", Name = "MSCI World USD (Acc)", Class = AssetClass.Etf }, new Asset { Symbol = "EUR", Class = AssetClass.Fiat });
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
        (await client.GetAsync("/api/wealth/depot")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var (account, etf) = await SeedAsync(app.Services);
        var view = await Wealth(client);
        view.GetProperty("totalEur").GetDecimal().Should().Be(9_000m);
        Group(view, "Crypto").GetProperty("positions")[0].GetProperty("costEur").GetDecimal().Should().Be(5_000m);
        Group(view, "Securities").GetProperty("positions")[0].GetProperty("valuedOn").GetString().Should().Be("2025-03-03");
        view.GetProperty("cashHints")[0].GetProperty("account").GetString().Should().Be("Broker");

        // Ohne Fondsdatei sagt die App, was fehlt; mit ihr rechnet sie den Fonds in Firmen um.
        var depot = await client.GetFromJsonAsync<JsonElement>("/api/wealth/depot");
        depot.GetProperty("others")[0].GetProperty("why").GetString().Should().Be("NoFile");
        await using (var scope = app.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IFundReportStore>().SaveAsync(
                new("urth", new(2026, 12, 24), [new("AAPL", "APPLE INC", "Information Technology", "United States", 75, 1), new("SAP", "SAP", "Information Technology", "Germany", 25, 1)]), CancellationToken.None);
        depot = await client.GetFromJsonAsync<JsonElement>("/api/wealth/depot");
        depot.GetProperty("others").GetArrayLength().Should().Be(0);
        depot.GetProperty("firms")[0].GetProperty("name").GetString().Should().Be("Apple");
        depot.GetProperty("firms")[0].GetProperty("valueEur").GetDecimal().Should().Be(750m);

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
        Values(history, "Crypto")[^2].Should().Be(6_500m, "„heute“ beginnt um 0 Uhr in Berlin, nicht mit der Tageskerze");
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
        view.GetProperty("problems")[0].GetString().Should().Contain("letzten bekannten");
        Group(view, "Crypto").GetProperty("withoutValue").GetArrayLength().Should().Be(0);
        var last = Group(view, "Crypto").GetProperty("positions")[0];
        last.GetProperty("valuedOn").GetString().Should().NotBeNull("der Kurs ist nicht von jetzt");
        last.GetProperty("valueEur").GetDecimal().Should().BeGreaterThan(5_000m);
        Values(await History(client), "Crypto")[^1].Should().Be(last.GetProperty("valueEur").GetDecimal());

        _prices.Down = false;
        (await client.DeleteAsync($"/api/wealth/possessions/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.DeleteAsync($"/api/wealth/possessions/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await Wealth(client);
        (await History(client)).GetProperty("classes").EnumerateArray().Select(c => c.GetProperty("class").GetString()).Should().Equal("Crypto", "Securities", "Cash");
    }

    private sealed class Dollar : ILivePriceSource
    {
        public Task<LivePriceList> GetAsync(CancellationToken cancellationToken) => Task.FromResult(new LivePriceList(DateTimeOffset.UtcNow, new Dictionary<string, decimal> { ["USDT"] = 0.9m }));
    }

    /// <summary>Kursliste von OKX mit einem erfundenen Goldkurs; <see cref="Down"/> meint eine Störung.</summary>
    private sealed class Okx : HttpMessageHandler
    {
        public bool Down { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Down ? throw new HttpRequestException("weg") : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($$$"""{"data":[{"instId":"XAU-USDT-SWAP","last":"3110.34768","open24h":"3000","ts":"{{{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}}}"}]}"""),
        });
    }

    [Fact]
    public async Task Gold_nach_Gewicht_und_Kredit_mit_Rate_rechnen_selbst_weiter()
    {
        var okx = new Okx();
        WebApplicationFactory<Program> App() => new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.AddSingleton<ILivePriceSource>(new Dollar());
            s.AddHttpClient(KryptoSteuer.Api.Market.AssetLivePrices.ClientName).ConfigurePrimaryHttpMessageHandler(() => okx);
        }));
        await using (var app = App())
        {
            using var client = app.CreateClient();
            object gold = new { kind = "Gold", weight = 10, unit = "Gram", fineness = 585 };
            foreach (var bad in new object[]
                     {
                         new { name = "x", @class = "Cash", valueEur = 0, metal = gold }, new { name = "x", @class = "Metals", valueEur = 0, metal = new { kind = "Gold", weight = 0, unit = "Gram", fineness = 585 } },
                         new { name = "x", @class = "Metals", valueEur = 0, metal = new { kind = "Gold", weight = 1, unit = "Gram", fineness = 1001 } },
                         new { name = "x", @class = "Debt", valueEur = 100_000, loan = new { rate = 6, payment = 500 } }, new { name = "x", @class = "Other", valueEur = 5, loan = new { rate = 1, payment = 1 } },
                     })
                (await client.PostAsJsonAsync("/api/wealth/possessions", bad)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

            (await client.PostAsJsonAsync("/api/wealth/possessions", new { name = "Ring", @class = "Metals", valueEur = 0, metal = gold })).EnsureSuccessStatusCode();
            var start = BerlinTime.DateOf(DateTimeOffset.UtcNow).AddMonths(-1).AddDays(-1);
            (await client.PostAsJsonAsync("/api/wealth/possessions", new { name = "Auto", @class = "Debt", valueEur = 1_000, valuedOn = start.ToString("yyyy-MM-dd"), loan = new { rate = 12, payment = 500 } })).EnsureSuccessStatusCode();

            var view = await Wealth(client);
            var ring = Group(view, "Metals").GetProperty("positions")[0];
            // 3110,34768 USDT je Unze sind 100 USDT oder 90 € je Gramm.
            ring.GetProperty("valueEur").GetDecimal().Should().BeApproximately(5.85m * 90m, 0.001m);
            ring.GetProperty("metal").GetProperty("unit").GetString().Should().Be("Gram");
            Group(view, "Debt").GetProperty("valueEur").GetDecimal().Should().Be(-510m);
            Group(view, "Debt").GetProperty("positions")[0].GetProperty("loan").GetProperty("interestLeft").GetDecimal().Should().Be(5.25m);
        }

        // Neu gestartet und OKX gestört: Der gespeicherte Kurs gilt weiter.
        okx.Down = true;
        await using var later = App();
        using var again = later.CreateClient();
        var after = await Wealth(again);
        Group(after, "Metals").GetProperty("valueEur").GetDecimal().Should().BeApproximately(5.85m * 90m, 0.001m);
        after.GetProperty("problems").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task Geldfluss_aus_Buchungen_Bankumsaetzen_und_Kartenzahlungen()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        using var client = app.CreateClient();
        (await client.GetAsync("/api/wealth/cash-flow")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var (broker, giro, savings) = (new Account { Name = "Broker", Type = AccountType.Broker, Platform = "TradeRepublic" }, new Account { Name = "Giro", Type = AccountType.Bank, Platform = "Musterbank" },
                new Account { Name = "Tagesgeld", Type = AccountType.Bank, Platform = "Andere Bank", Identifier = "DE89 3704 0044 0532 0130 00" });
            var eur = new Asset { Symbol = "EUR", Class = AssetClass.Fiat };
            var run = new ImportRun { AccountId = broker.Id, Source = "traderepublic-csv", FileName = "x.csv", FileHash = "f", Content = [], ReportJson = "{}", CreatedAtUtc = DateTimeOffset.UtcNow };
            Transaction Booking(TransactionType type, decimal amount) => new()
            {
                Type = type, TimestampUtc = new DateTimeOffset(2026, 3, 3, 12, 0, 0, TimeSpan.Zero), AccountId = broker.Id, Source = "test", ExternalId = type.ToString(),
                Legs = [new() { AssetId = eur.Id, Amount = amount, Direction = LegDirection.In }],
            };
            const string card = "\"datetime\",\"type\",\"amount\",\"currency\"\n\"2026-04-10T10:00:00Z\",\"CARD_TRANSACTION\",\"-12.50\",\"EUR\"";
            db.AddRange(broker, giro, savings, eur, run, Booking(TransactionType.Deposit, 400m), Booking(TransactionType.Dividend, 9m),
                new RawRecord { Source = "traderepublic-csv", ExternalId = "tr:1", Payload = card, FileHash = "f", ContentHash = "c", ImportRunId = run.Id, ImportedAtUtc = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            BankMoveEntry Move(string key, decimal amount, string? iban) => new(key, new(giro.Id, new(2026, 3, 2), amount, "EUR"), new(null, null, iban, null, null));
            await scope.ServiceProvider.GetRequiredService<IBankMoveStore>().AddAsync(giro.Id, [Move("1", 2_000m, null), Move("2", -400m, "DE75512108001245126199"), Move("3", -300m, "DE89370400440532013000"), Move("4", -50m, null)], CancellationToken.None);
        }

        var flow = await client.GetFromJsonAsync<JsonElement>("/api/wealth/cash-flow");
        var months = flow.GetProperty("months").EnumerateArray().ToList();
        months[0].GetProperty("month").GetString().Should().Be("2026-03-01");
        decimal Of(int month, string name) => months[month].GetProperty(name).GetDecimal();
        (Of(0, "income"), Of(0, "spending"), Of(0, "dividends"), Of(0, "paidIn")).Should().Be((2_000m, 50m, 9m, 400m));
        Of(1, "spending").Should().Be(12.5m);
        flow.GetProperty("bankSince").GetString().Should().Be("2026-03-02");
        flow.GetProperty("hasCards").GetBoolean().Should().BeTrue();
        flow.GetProperty("refreshing").GetBoolean().Should().BeFalse();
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
        /// <summary>Gestörte Anbieter; „*“ meint alle.</summary>
        public HashSet<string> Down { get; } = [];
        /// <summary>Dieser Anbieter antwortet erst auf Zeichen.</summary>
        public (string Client, TaskCompletionSource Sign)? Slow { get; set; }
        public decimal Bitcoin { get; set; } = 80_000m;
        public string Dated { get; set; } = "1798286400";
        public List<string> Asked { get; } = [];

        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new Uri($"https://{name.ToLowerInvariant()}.test") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.PathAndQuery;
            if (Slow is { } slow && request.RequestUri.Host == slow.Client + ".test") await slow.Sign.Task;
            lock (Asked) Asked.Add(path);
            if (Down.Contains("*") || Down.Contains(request.RequestUri.Host[..^5])) throw new HttpRequestException("gestört");
            var body = path switch
            {
                "/v2/ticker/price" => $"[{{\"market\":\"BTC-EUR\",\"price\":\"{Bitcoin.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"}}]",
                "/api/v3/ticker/price" => "[{\"symbol\":\"BTCUSDT\",\"price\":\"100000\"},{\"symbol\":\"EURUSDT\",\"price\":\"1.25\"}]",
                "/api/v2/spot/market/tickers" => "{\"data\":[{\"symbol\":\"BTCUSDT\",\"lastPr\":\"100000\"},{\"symbol\":\"GETUSDT\",\"lastPr\":\"3\"}]}",
                "/api/v5/market/tickers?instType=SPOT" => "{\"code\":\"0\",\"data\":[{\"instId\":\"OKK-USDT\",\"last\":\"5\"},{\"instId\":\"GETTY-USDT\",\"last\":\"\"}]}",
                "/v5/market/tickers?category=spot" => "{\"retCode\":0,\"result\":{\"category\":\"spot\",\"list\":[{\"symbol\":\"BYBUSDT\",\"lastPrice\":\"10\"}]}}",
                "/api/v2/spot/public/coins?coin=ALT" => "{\"data\":[{\"coin\":\"ALT\",\"chains\":[{\"chain\":\"Neu\",\"contractAddress\":\"a\"},{\"chain\":\"TON\",\"contractAddress\":\"EQ_1\"}]}]}",
                "/api/v3/coins/the-open-network/contract/EQ_1" => "{\"id\":\"alt-coin\",\"symbol\":\"alt\"}",
                _ when path.StartsWith("/api/v2/spot/public/coins", StringComparison.Ordinal) => "{\"data\":[{\"chains\":[]}]}",
                _ when path.StartsWith("/api/v3/coins/markets?vs_currency=eur&include_tokens=all&symbols=", StringComparison.Ordinal) =>
                    "[{\"id\":\"supra\",\"symbol\":\"supra\",\"market_cap\":4000000},{\"id\":\"supra-fake\",\"symbol\":\"supra\",\"market_cap\":9000},"
                    + "{\"id\":\"dup-1\",\"symbol\":\"dup\",\"market_cap\":100},{\"id\":\"dup-2\",\"symbol\":\"dup\",\"market_cap\":90}]",
                _ when path.StartsWith("/api/v3/simple/price?", StringComparison.Ordinal) =>
                    $"{{\"alt-coin\":{{\"eur\":3.22e-06,\"last_updated_at\":{Dated}}},\"supra\":{{\"eur\":8.7e-05,\"last_updated_at\":{Dated}}},\"weth\":{{\"eur\":1450,\"last_updated_at\":{Dated}}}}}",
                _ => throw new InvalidOperationException(path),
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }
    }

    private readonly Clock _clock = new();
    private readonly Web _web = new();

    private CoinGeckoPrices Gecko() => new(_web, _clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<CoinGeckoPrices>.Instance);
    private ExchangeLivePrices Create() => new(_web, Gecko(), _clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<ExchangeLivePrices>.Instance);

    [Theory]
    [InlineData("BTC\n")]
    [InlineData("BTC&x=1")]
    [InlineData("")]
    public async Task Ungueltige_Kuerzel_verlassen_die_App_nicht(string symbol)
    {
        (await Gecko().FindAsync([symbol], CancellationToken.None)).Should().BeEmpty();
        _web.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task Viele_gleichzeitige_Fragen_ergeben_einen_Abruf_und_eine_Stoerung_behaelt_den_letzten_Stand()
    {
        var prices = Create();
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => prices.GetAsync(CancellationToken.None)));
        _web.Asked.Should().BeEquivalentTo("/v2/ticker/price", "/api/v3/ticker/price");

        _clock.Now += TimeSpan.FromSeconds(3);
        _web.Bitcoin = 81_000m;
        var second = await prices.GetAsync(CancellationToken.None);
        second.Of("BTC").Should().Be(81_000m);
        second.Of("USDT").Should().Be(0.81m);

        _web.Down.Add("*");
        _clock.Now += TimeSpan.FromMinutes(1);
        var stale = await prices.GetAsync(CancellationToken.None);
        stale.Should().BeEquivalentTo(new { second.AtUtc });
        stale.Of("BTC").Should().Be(81_000m);
        _clock.Now += TimeSpan.FromMinutes(10);
        (await prices.GetAsync(CancellationToken.None)).AtUtc.Should().BeNull("ein alter Kurs ist kein aktueller");
    }

    [Fact]
    public async Task Eine_langsame_Boerse_haelt_die_Kurse_der_anderen_nicht_auf()
    {
        var prices = Create();
        _web.Slow = ("live-binance", new TaskCompletionSource());
        var watch = System.Diagnostics.Stopwatch.StartNew();
        (await prices.GetAsync(CancellationToken.None)).Of("BTC").Should().Be(80_000m);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(7));

        _web.Slow.Value.Sign.SetResult();
        _web.Slow = null;
        await Task.Delay(300);
        (await prices.GetAsync(CancellationToken.None)).Of("USDT").Should().Be(0.8m, "die Liste ist inzwischen da");
    }

    [Theory]
    [InlineData("live-bitvavo")]
    [InlineData("market-coingecko")]
    public async Task Antwortet_eine_Quelle_nie_kommt_trotzdem_eine_Antwort_und_der_Rest_spaeter(string client)
    {
        var prices = Create();
        _web.Slow = (client, new TaskCompletionSource());
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var first = await prices.GetAsync(["BTC", "SUPRA"], CancellationToken.None);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(6));
        first.Waiting.Should().Be(client == "market-coingecko", "sonst hielte der Verlauf einen zu niedrigen Wert fest");
        first.Of("SUPRA").Should().Be(client == "market-coingecko" ? null : 0.000087m);

        _web.Slow.Value.Sign.SetResult();
        _web.Slow = null;
        await Task.Delay(500);
        var second = await prices.GetAsync(["BTC", "SUPRA"], CancellationToken.None);
        second.Waiting.Should().BeFalse();
        second.Of("BTC").Should().Be(80_000m);
        second.Of("SUPRA").Should().Be(0.000087m);
    }

    [Fact]
    public async Task Weitere_Boersen_werden_nur_fuer_fehlende_Coins_gefragt()
    {
        var prices = Create();
        await prices.GetAsync(["BTC", "USDT"], CancellationToken.None);
        _web.Asked.Should().HaveCount(2);

        var list = await prices.GetAsync(["GET", "OKK", "BYB"], CancellationToken.None);
        list.Of("GET").Should().Be(2.4m);
        list.Of("OKK").Should().Be(4m);
        list.Of("BYB").Should().Be(8m);
        _web.Asked.Should().NotContain(u => u.StartsWith("/api/v3/coins", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Faellt_Bitvavo_aus_kommen_die_Kurse_von_den_anderen()
    {
        _web.Down.Add("live-bitvavo");
        var list = await Create().GetAsync(["BTC", "OKK"], CancellationToken.None);
        list.AtUtc.Should().Be(_clock.Now);
        list.Of("BTC").Should().Be(80_000m, "ein Euro kostet 1,25 USDT");
        list.Of("OKK").Should().Be(4m);
    }

    [Fact]
    public async Task Ohne_Bitvavo_gilt_der_frische_Kurs_einer_anderen_Boerse_vor_dem_alten()
    {
        var prices = Create();
        await prices.GetAsync(CancellationToken.None);
        _web.Down.Add("live-bitvavo");
        _web.Bitcoin = 1m;
        _clock.Now += TimeSpan.FromMinutes(2);
        var list = await prices.GetAsync(CancellationToken.None);
        list.AtUtc.Should().Be(_clock.Now);
        list.Of("BTC").Should().Be(80_000m);
    }

    [Fact]
    public async Task Coin_ohne_Boerse_bekommt_den_Kurs_von_CoinGecko()
    {
        var prices = Create();
        var list = await prices.GetAsync(["ALT", "SUPRA", "NIX", "DUP", "WETH", "BTC"], CancellationToken.None);
        list.Of("WETH").Should().Be(1450m, "gemeint ist das Original, nicht seine Kopien auf anderen Netzen");
        list.Of("ALT").Should().Be(0.00000322m, "die Vertragsadresse ist eindeutig");
        list.Of("SUPRA").Should().Be(0.000087m, "der andere Coin mit diesem Kürzel ist winzig");
        list.Of("DUP").Should().BeNull("zwei ähnlich große Coins teilen sich das Kürzel");
        list.Of("NIX").Should().BeNull();
        var gecko = _web.Asked.Count(u => u.StartsWith("/api/v3/simple", StringComparison.Ordinal));
        gecko.Should().Be(1, "alle Coins teilen sich eine Anfrage");

        await prices.GetAsync(["ALT", "SUPRA"], CancellationToken.None);
        _web.Asked.Count(u => u.StartsWith("/api/v3/simple", StringComparison.Ordinal)).Should().Be(1);
        _clock.Now += TimeSpan.FromMinutes(1);
        await prices.GetAsync(["ALT", "SUPRA"], CancellationToken.None);
        _web.Asked.Count(u => u.StartsWith("/api/v3/simple", StringComparison.Ordinal)).Should().Be(2);
        _web.Asked.Count(u => u.Contains("/contract/") || u.Contains("/coins/markets")).Should().Be(2, "wer gemeint ist, ändert sich nicht");
    }

    [Fact]
    public async Task Ein_alter_Kurs_bei_CoinGecko_ist_kein_Kurs()
    {
        _web.Dated = "1798000000";
        (await Create().GetAsync(["SUPRA"], CancellationToken.None)).Of("SUPRA").Should().BeNull();
    }
}
