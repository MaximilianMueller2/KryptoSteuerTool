using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Importers.Bitvavo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Automatischer Abruf beim Start, Live-Kontostände und Bitvavo-Anbindung über HTTP und PostgreSQL; die Börse ist ein Ersatz im Speicher.</summary>
public sealed class ExchangeConnectionTests : IAsyncLifetime
{
    private sealed class ScriptedBitvavo : IBitvavoClient, IBitvavoClientFactory
    {
        public Exception? Error { get; set; }
        public int HistoryCalls;

        public IBitvavoClient Create(BitvavoCredentials credentials) => this;

        public Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken)
        {
            if (Error is not null) throw Error;
            if (path != "/balance") Interlocked.Increment(ref HistoryCalls);
            var body = path == "/balance"
                ? "[{\"symbol\":\"BTC\",\"available\":\"0.5\",\"inOrder\":\"0\"},{\"symbol\":\"EUR\",\"available\":\"100\",\"inOrder\":\"0\"},{\"symbol\":\"NEUCOIN\",\"available\":\"7\",\"inOrder\":\"0\"}]"
                : "{\"items\":[{\"transactionId\":\"d1\",\"executedAt\":\"2026-02-01T08:00:00Z\",\"type\":\"deposit\",\"receivedCurrency\":\"BTC\",\"receivedAmount\":\"0.5\"}],\"currentPage\":1,\"totalPages\":1,\"maxItems\":100}";
            return Task.FromResult(JsonDocument.Parse(body).RootElement.Clone());
        }
    }

    private sealed class FixedPrices : ILivePriceSource
    {
        public Task<LivePriceList> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new LivePriceList(DateTimeOffset.UtcNow, new Dictionary<string, decimal> { ["BTC"] = 80000m }));
    }

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly ScriptedBitvavo _bitvavo = new();
    private readonly string _keysPath = Path.Combine(Path.GetTempPath(), "ks-keys-" + Guid.NewGuid());

    public Task InitializeAsync() => _postgres.StartAsync();

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        if (Directory.Exists(_keysPath)) Directory.Delete(_keysPath, recursive: true);
    }

    private WebApplicationFactory<Program> App(bool autoRefresh) =>
        new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DataProtection:KeysPath"] = _keysPath, ["Exchanges:AutoRefresh:Enabled"] = autoRefresh.ToString(),
            }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IBitvavoClientFactory>(_bitvavo);
                services.AddSingleton<ILivePriceSource>(new FixedPrices());
            });
        });

    private static async Task<Guid> CreateWithKey(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/api/accounts", new { name = "Bitvavo", type = "Exchange", platform = "Bitvavo", country = "NL" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var saved = await client.PutAsJsonAsync($"/api/accounts/{id}/bitvavo", new { apiKey = "KEY-123", secret = "SECRET-456" });
        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        (await saved.Content.ReadAsStringAsync()).Should().NotContain("KEY-123").And.NotContain("SECRET-456");
        return id;
    }

    private static async Task<JsonElement> WaitForSync(HttpClient client)
    {
        for (var i = 0; i < 100; i++)
        {
            var status = await client.GetFromJsonAsync<JsonElement>("/api/connections");
            if (!status.GetProperty("running").GetBoolean() && status.GetProperty("accounts")[0].GetProperty("lastSyncAtUtc").ValueKind != JsonValueKind.Null)
                return status;
            await Task.Delay(100);
        }

        throw new TimeoutException("Der automatische Abruf ist nicht fertig geworden.");
    }

    [Fact]
    public async Task Beim_Start_werden_alle_Konten_mit_Key_abgerufen_und_kurz_danach_nicht_erneut()
    {
        await using (var first = App(autoRefresh: false))
        {
            using var client = first.CreateClient();
            await CreateWithKey(client);
            // Abgeschaltet: auch das Öffnen der Oberfläche ruft nichts ab.
            (await client.PostAsync("/api/connections/refresh", null)).EnsureSuccessStatusCode();
            (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts")[0].GetProperty("lastSyncAtUtc").ValueKind.Should().Be(JsonValueKind.Null);
        }

        await using var second = App(autoRefresh: true);
        using var restarted = second.CreateClient();
        var account = (await WaitForSync(restarted)).GetProperty("accounts")[0];

        account.GetProperty("newTransactions").GetInt32().Should().Be(1);
        account.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
        (await restarted.GetFromJsonAsync<JsonElement>("/api/ledger"))[0].GetProperty("state").GetString().Should().Be("Complete", "Bitvavo liefert die ganze Historie");

        var calls = _bitvavo.HistoryCalls;
        (await restarted.PostAsync("/api/connections/refresh", null)).EnsureSuccessStatusCode();
        await WaitForSync(restarted);
        _bitvavo.HistoryCalls.Should().Be(calls);
    }

    [Fact]
    public async Task Live_Kontostand_mit_Wert_und_ohne_erfundene_Kurse()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        var id = await CreateWithKey(client);

        var view = await client.GetFromJsonAsync<JsonElement>("/api/connections/balances");

        var account = view.GetProperty("accounts")[0];
        account.GetProperty("accountId").GetGuid().Should().Be(id);
        account.GetProperty("totalEur").GetDecimal().Should().Be(40100m);
        account.GetProperty("withoutPrice").EnumerateArray().Select(e => e.GetString()).Should().Equal("NEUCOIN");
        account.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("asset").GetString()).Should().Equal("BTC", "EUR", "NEUCOIN");
        view.GetProperty("eurPrices").GetProperty("BTC").GetDecimal().Should().Be(80000m);
    }

    [Fact]
    public async Task Ausfall_der_Boerse_wird_verstaendlich_gemeldet_und_nach_neuem_Key_vergessen()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        var id = await CreateWithKey(client);
        _bitvavo.Error = new HttpRequestException("connection refused");

        var response = await client.PostAsync($"/api/accounts/{id}/bitvavo/sync", null);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("nicht erreichbar").And.NotContain("refused");
        (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts")[0].GetProperty("error").GetString().Should().Contain("nicht erreichbar");
        (await client.GetFromJsonAsync<JsonElement>("/api/connections/balances")).GetProperty("accounts")[0].GetProperty("totalEur").ValueKind.Should().Be(JsonValueKind.Null);
        (await client.PutAsJsonAsync($"/api/accounts/{id}/bitvavo", new { apiKey = "K", secret = "S" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        _bitvavo.Error = null;
        (await client.PutAsJsonAsync($"/api/accounts/{id}/bitvavo", new { apiKey = "K", secret = "S" })).EnsureSuccessStatusCode();
        (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts")[0].GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);

        (await client.DeleteAsync($"/api/accounts/{id}/bitvavo")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts").GetArrayLength().Should().Be(0);
    }
}

public class LivePriceParserTests
{
    [Fact]
    public void Liest_nur_EUR_Maerkte_mit_gueltigem_Kurs()
    {
        var prices = ExchangeLivePrices.ParseBitvavo(
            "[{\"market\":\"BTC-EUR\",\"price\":\"80000.5\"},{\"market\":\"ETH-BTC\",\"price\":\"0.03\"},{\"market\":\"X-EUR\",\"price\":\"0\"},{\"market\":\"Y-EUR\"}]");

        prices.Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, decimal>("BTC", 80000.5m));
        new LivePriceList(null, prices).Of("eur").Should().Be(1m);
        new LivePriceList(null, prices).Of("Y").Should().BeNull();
    }

    [Fact]
    public void Bitget_ergaenzt_fehlende_Coins_und_USDT_wird_ueber_Bitcoin_umgerechnet()
    {
        var usdt = ExchangeLivePrices.ParseBitget("{\"code\":\"00000\",\"data\":[{\"symbol\":\"BTCUSDT\",\"lastPr\":\"100000\"},{\"symbol\":\"NEUUSDT\",\"lastPr\":\"2\"},{\"symbol\":\"ETHBTC\",\"lastPr\":\"0.03\"}]}");
        var prices = ExchangeLivePrices.Merge(new Dictionary<string, decimal> { ["BTC"] = 90000m }, usdt);

        prices.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["BTC"] = 90000m, ["USDT"] = 0.9m, ["NEU"] = 1.8m });
        // Ohne Bitcoin-Kurs gibt es keine Umrechnung, also auch keinen erfundenen Wert.
        ExchangeLivePrices.Merge(new Dictionary<string, decimal>(), usdt).Should().BeEmpty();
    }
}
