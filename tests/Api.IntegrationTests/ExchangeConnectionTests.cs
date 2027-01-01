using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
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
        public string Btc { get; set; } = "0.5";
        /// <summary>Solange gesetzt, antwortet die Börse nicht.</summary>
        public TaskCompletionSource? Wait { get; set; }

        public IBitvavoClient Create(BitvavoCredentials credentials) => this;

        public async Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken)
        {
            if (Wait is not null) await Wait.Task.WaitAsync(cancellationToken);
            if (Error is not null) throw Error;
            if (path != "/balance") Interlocked.Increment(ref HistoryCalls);
            var body = path == "/balance"
                ? "[{\"symbol\":\"BTC\",\"available\":\"" + Btc + "\",\"inOrder\":\"0\"},{\"symbol\":\"EUR\",\"available\":\"100\",\"inOrder\":\"0\"},{\"symbol\":\"NEUCOIN\",\"available\":\"7\",\"inOrder\":\"0\"}]"
                : "{\"items\":[{\"transactionId\":\"d1\",\"executedAt\":\"2026-02-01T08:00:00Z\",\"type\":\"deposit\",\"receivedCurrency\":\"BTC\",\"receivedAmount\":\"0.5\"}],\"currentPage\":1,\"totalPages\":1,\"maxItems\":100}";
            return JsonDocument.Parse(body).RootElement.Clone();
        }
    }

    /// <summary>Kennt den Key nur auf bybit.com und liefert eine Ausführung am Spotmarkt.</summary>
    private sealed class ScriptedBybit : IBybitClientFactory
    {
        public IBybitClient Create(BybitCredentials credentials, BybitSite site) => new Client(site);

        private sealed class Client(BybitSite site) : IBybitClient
        {
            public Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken)
            {
                if (site != BybitSite.Global) throw new BybitApiException("10003", "Der API-Key ist hier unbekannt.");
                var at = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeMilliseconds();
                string Row(string coin, string change) =>
                    $"{{\"id\":\"1\",\"symbol\":\"BTCEUR\",\"category\":\"spot\",\"type\":\"TRADE\",\"transactionTime\":\"{at}\",\"currency\":\"{coin}\",\"tradePrice\":\"60000\",\"fee\":\"0\",\"change\":\"{change}\",\"tradeId\":\"t1\"}}";
                var newest = query.Any(q => q.Key == "endTime" && long.Parse(q.Value) > at);
                return Task.FromResult(JsonDocument.Parse(path switch
                {
                    "/v5/user/query-api" => "{\"readOnly\":0,\"uta\":1,\"userID\":4711}",
                    "/v5/account/transaction-log" when newest => $"{{\"list\":[{Row("BTC", "0.01")},{Row("EUR", "-600")}]}}",
                    "/v5/account/wallet-balance" => "{\"list\":[{\"coin\":[{\"coin\":\"BTC\",\"walletBalance\":\"0.01\"}]}]}",
                    _ => "{}",
                }).RootElement.Clone());
            }
        }
    }

    /// <summary>Antwortet wie Enable Banking mit einem Konto bei Trade Republic.</summary>
    private sealed class ScriptedBank : IBankClient, IBankClientFactory
    {
        public string State = "";
        public int BalanceCalls;

        public IBankClient Create(BankKey key) => this;

        public Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken)
        {
            if (path.EndsWith("/balances")) Interlocked.Increment(ref BalanceCalls);
            return Json(path.Split('?')[0] switch
            {
                "/application" => "{\"environment\":\"PRODUCTION\",\"active\":true,\"redirect_urls\":[\"https://localhost/zurueck\"]}",
                "/aspsps" => "{\"aspsps\":[{\"name\":\"Trade Republic\",\"country\":\"DE\"},{\"name\":\"ING\",\"country\":\"DE\"}]}",
                "/accounts/u/balances" => "{\"balances\":[{\"balance_type\":\"ITBD\",\"balance_amount\":{\"currency\":\"EUR\",\"amount\":\"250.50\"}}]}",
                _ => $"{{\"transactions\":[{{\"booking_date\":\"{DateTime.UtcNow.AddDays(-1):yyyy-MM-dd}\",\"transaction_amount\":{{\"currency\":\"EUR\",\"amount\":\"12.30\"}},\"credit_debit_indicator\":\"DBIT\",\"creditor\":{{\"name\":\"Laden Muster\"}}}}]}}",
            });
        }

        public Task<JsonElement> PostAsync(string path, object body, CancellationToken cancellationToken)
        {
            if (path != "/auth") return Json("{\"session_id\":\"s\",\"accounts\":[{\"uid\":\"u\"}]}");
            State = JsonSerializer.SerializeToElement(body).GetProperty("state").GetString()!;
            return Json("{\"url\":\"https://auth.example/start\"}");
        }

        public Task DeleteAsync(string path, CancellationToken cancellationToken) => Task.CompletedTask;

        private static Task<JsonElement> Json(string text) => Task.FromResult(JsonDocument.Parse(text).RootElement.Clone());
    }

    /// <summary>Blockchain-Dienst mit einem halben Bitcoin auf jeder Adresse.</summary>
    private sealed class ScriptedChain : HttpMessageHandler
    {
        public bool Down { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(Down
            ? new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            : new(HttpStatusCode.OK) { Content = new StringContent("{\"chain_stats\":{\"funded_txo_sum\":50000000,\"spent_txo_sum\":0,\"tx_count\":1},\"mempool_stats\":{\"funded_txo_sum\":0,\"spent_txo_sum\":0,\"tx_count\":0}}", System.Text.Encoding.UTF8, "application/json") });
    }

    private sealed class FixedPrices : ILivePriceSource
    {
        public Task<LivePriceList> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new LivePriceList(DateTimeOffset.UtcNow, new Dictionary<string, decimal> { ["BTC"] = 80000m }));
    }

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly ScriptedBitvavo _bitvavo = new();
    private readonly ScriptedBank _bank = new();
    private readonly ScriptedChain _chain = new();
    private readonly ShiftedClock _clock = new();

    private sealed class ShiftedClock : TimeProvider
    {
        public TimeSpan Offset { get; set; }
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
    }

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
                ["DataProtection:KeysPath"] = _keysPath, ["Exchanges:AutoRefresh:Enabled"] = autoRefresh.ToString(), ["Wallets:Pause"] = "00:00:00",
            }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IBitvavoClientFactory>(_bitvavo);
                services.AddSingleton<IBybitClientFactory>(new ScriptedBybit());
                services.AddSingleton<IBankClientFactory>(_bank);
                services.AddHttpClient(ExchangeServiceCollectionExtensions.WalletClientName).ConfigurePrimaryHttpMessageHandler(() => _chain);
                services.AddSingleton<ILivePriceSource>(new FixedPrices());
                services.AddSingleton<TimeProvider>(_clock);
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
        // Der erste Abruf rechnet danach Kurse und Vermögen; auf einem ausgelasteten Rechner reichten zehn Sekunden dafür nicht.
        for (var i = 0; i < 600; i++)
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

    private static async Task<Guid> CreateBybit(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/api/accounts", new { name = "Bybit", type = "Exchange", platform = "Bybit", country = "AT" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await client.PutAsJsonAsync($"/api/accounts/{id}/bybit", new { apiKey = "KEY-123", secret = "SECRET-456" })).EnsureSuccessStatusCode();
        return id;
    }

    [Fact]
    public async Task Eine_langsame_Boerse_haelt_den_Abruf_der_anderen_nicht_auf()
    {
        await using var app = App(autoRefresh: true);
        using var client = app.CreateClient();
        var slow = await CreateWithKey(client);
        var fast = await CreateBybit(client);
        _bitvavo.Wait = new();
        async Task<JsonElement> Account(Guid id) =>
            (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts").EnumerateArray().Single(a => a.GetProperty("accountId").GetGuid() == id);

        (await client.PostAsync("/api/connections/refresh", null)).EnsureSuccessStatusCode();
        for (var i = 0; i < 100 && (await Account(fast)).GetProperty("lastSyncAtUtc").ValueKind == JsonValueKind.Null; i++) await Task.Delay(100);

        (await Account(fast)).GetProperty("newTransactions").GetInt32().Should().Be(1);
        (await Account(slow)).GetProperty("running").GetBoolean().Should().BeTrue("die langsame Börse läuft daneben weiter");
        (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("running").GetBoolean().Should().BeTrue();

        _bitvavo.Wait.SetResult();
        for (var i = 0; i < 100 && (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("running").GetBoolean(); i++) await Task.Delay(100);
        (await Account(slow)).GetProperty("newTransactions").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Gleichzeitige_Abrufe_legen_denselben_Coin_nur_einmal_an()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        var (first, second) = (await CreateWithKey(client), await CreateBybit(client));

        var answers = await Task.WhenAll(client.PostAsync($"/api/accounts/{first}/bitvavo/sync", null), client.PostAsync($"/api/accounts/{second}/bybit/sync", null));

        answers.Should().OnlyContain(a => a.IsSuccessStatusCode);
        using var scope = app.Services.CreateScope();
        var assets = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Assets.Select(a => a.Symbol).ToListAsync();
        assets.Should().OnlyHaveUniqueItems().And.Contain("BTC");
    }

    [Fact]
    public async Task Wer_die_Seite_schliesst_bricht_den_Abruf_nicht_ab()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        var id = await CreateWithKey(client);
        _bitvavo.Wait = new();
        using var closed = new CancellationTokenSource();

        var waiting = client.PostAsync($"/api/accounts/{id}/bitvavo/sync", null, closed.Token);
        await Task.Delay(500);
        await closed.CancelAsync();
        await ((Func<Task>)(() => waiting)).Should().ThrowAsync<OperationCanceledException>();
        _bitvavo.Wait.SetResult();

        (await WaitForSync(client)).GetProperty("accounts")[0].GetProperty("newTransactions").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Jede_Boerse_nennt_die_Angaben_die_sie_braucht()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        var id = await CreateWithKey(client);
        async Task<string?[]> Fields(string provider) =>
            [.. (await client.GetFromJsonAsync<JsonElement>($"/api/accounts/{id}/{provider}")).GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("name").GetString())];

        (await Fields("bitvavo")).Should().Equal("apiKey", "secret");
        (await Fields("bitget")).Should().Equal("apiKey", "secret", "passphrase");
        var missing = await client.PutAsJsonAsync($"/api/accounts/{id}/bitget", new { apiKey = "a", secret = "b" });
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await missing.Content.ReadAsStringAsync()).Should().Contain("Passphrase");
        var account = (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts")[0];
        (account.GetProperty("live").GetBoolean(), account.GetProperty("bookings").GetBoolean()).Should().Be((true, true));
    }

    [Fact]
    public async Task Eine_langsame_Boerse_haelt_die_Seite_nicht_auf()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        await CreateWithKey(client);
        await client.GetFromJsonAsync<JsonElement>("/api/connections/balances");
        _clock.Offset = TimeSpan.FromMinutes(1);
        _bitvavo.Wait = new();

        var view = await client.GetFromJsonAsync<JsonElement>("/api/connections/balances");
        var account = view.GetProperty("accounts")[0];
        account.GetProperty("totalEur").GetDecimal().Should().Be(40100m, "der vorige Stand gilt weiter");
        account.GetProperty("atUtc").GetDateTimeOffset().Should().BeBefore(_clock.GetUtcNow().AddSeconds(-50), "die Uhrzeit zeigt, wie alt er ist");
        _bitvavo.Wait.SetResult();
    }

    [Fact]
    public async Task Auch_der_erste_Kontostand_haelt_die_Seite_nicht_auf_und_kommt_nicht_in_den_Verlauf()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        await CreateWithKey(client);
        _bitvavo.Wait = new();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var view = await client.GetFromJsonAsync<JsonElement>("/api/connections/balances");
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
        view.GetProperty("waiting").GetBoolean().Should().BeTrue();
        view.GetProperty("accounts")[0].GetProperty("error").GetString().Should().Contain("neu geladen");
        var wealth = await client.GetFromJsonAsync<JsonElement>("/api/wealth");
        wealth.GetProperty("refreshing").GetBoolean().Should().BeTrue();

        _bitvavo.Wait.SetResult();
        await Task.Delay(500);
        (await client.GetFromJsonAsync<JsonElement>("/api/connections/balances")).GetProperty("accounts")[0].GetProperty("totalEur").GetDecimal().Should().Be(40100m);
        (await client.GetFromJsonAsync<JsonElement>("/api/wealth")).GetProperty("refreshing").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Aendert_sich_der_Kontostand_holt_die_App_sofort_die_Buchungen()
    {
        await using var app = App(autoRefresh: true);
        using var client = app.CreateClient();
        await CreateWithKey(client);
        await client.PostAsync("/api/connections/refresh", null);
        await WaitForSync(client);
        async Task<int> CallsAfterWatch()
        {
            _clock.Offset += TimeSpan.FromMinutes(2);
            for (var i = 0; i < 10; i++)
            {
                (await client.PostAsync("/api/connections/watch", null)).EnsureSuccessStatusCode();
                await Task.Delay(100);
            }

            await WaitForSync(client);
            return _bitvavo.HistoryCalls;
        }

        var calls = await CallsAfterWatch();
        (await CallsAfterWatch()).Should().Be(calls, "ohne Änderung genügt der Kontostand");

        _bitvavo.Btc = "0.75";
        (await CallsAfterWatch()).Should().BeGreaterThan(calls);
        var view = await client.GetFromJsonAsync<JsonElement>("/api/connections");
        view.GetProperty("accounts")[0].GetProperty("balanceAtUtc").ValueKind.Should().Be(JsonValueKind.String);
    }

    [Fact]
    public async Task Bybit_erkennt_die_Plattform_uebernimmt_die_UID_und_holt_Buchungen()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        var created = await client.PostAsJsonAsync("/api/accounts", new { name = "Bybit", type = "Exchange", platform = "Bybit", country = "AT" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var saved = await client.PutAsJsonAsync($"/api/accounts/{id}/bybit", new { apiKey = "KEY-123", secret = "SECRET-456" });
        saved.EnsureSuccessStatusCode();
        var text = await saved.Content.ReadAsStringAsync();
        text.Should().Contain("bybit.com").And.Contain("mehr als lesen").And.NotContain("KEY-123").And.NotContain("SECRET-456");
        (await client.GetFromJsonAsync<JsonElement>("/api/accounts"))[0].GetProperty("identifier").GetString().Should().Be("UID 4711");

        var sync = await (await client.PostAsync($"/api/accounts/{id}/bybit/sync", null)).Content.ReadFromJsonAsync<JsonElement>();
        sync.GetProperty("import").GetProperty("new").GetInt32().Should().Be(1);
        sync.GetProperty("balanceMismatches").EnumerateArray().Select(m => m.GetProperty("symbol").GetString()).Should().Equal("EUR");
        (await client.GetFromJsonAsync<JsonElement>("/api/ledger"))[0].GetProperty("hints")[0].GetString().Should().Contain("liefert die API nicht", "bybit.com reicht nur zwei Jahre zurück");
    }

    [Fact]
    public async Task Trade_Republic_wird_per_Anmeldung_verbunden_und_nur_selten_gefragt()
    {
        await using var app = App(autoRefresh: true);
        using var client = app.CreateClient();
        var created = await client.PostAsJsonAsync("/api/accounts", new { name = "TR", type = "Broker", platform = "TradeRepublic", country = "DE" });
        var url = $"/api/accounts/{(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid()}/bank";
        var start = await client.PostAsJsonAsync($"{url}/start", new { applicationId = Guid.NewGuid().ToString(), privateKey = "SCHLUESSEL-1" });
        (await start.Content.ReadAsStringAsync()).Should().Contain("https://auth.example/start").And.NotContain("SCHLUESSEL-1");
        (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts").GetArrayLength().Should().Be(0, "ohne Bestätigung gibt es nichts abzurufen");
        (await client.PostAsJsonAsync($"{url}/confirm", new { address = "https://localhost/zurueck" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await client.PostAsJsonAsync("/api/bank/return", new { address = "?code=c&state=fremd" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var back = await (await client.PostAsJsonAsync("/api/bank/return", new { address = $"?code=c&state={_bank.State}" })).Content.ReadFromJsonAsync<JsonElement>();
        (back.GetProperty("outcome").GetString(), url.Contains(back.GetProperty("accountId").GetString()!)).Should().Be(("Connected", true));
        (await client.PostAsync($"{url}/sync", null)).EnsureSuccessStatusCode();

        for (var i = 0; i < 5; i++)
        {
            _clock.Offset += TimeSpan.FromMinutes(20);
            (await client.PostAsync("/api/connections/watch", null)).EnsureSuccessStatusCode();
            (await client.PostAsync("/api/connections/refresh", null)).EnsureSuccessStatusCode();
            await Task.Delay(50);
        }

        _bank.BalanceCalls.Should().Be(1, "Banken erlauben nur wenige Abrufe am Tag");
        var balance = (await client.GetFromJsonAsync<JsonElement>("/api/connections/balances")).GetProperty("accounts")[0];
        balance.GetProperty("totalEur").GetDecimal().Should().Be(250.50m);
        balance.GetProperty("onlyCash").GetBoolean().Should().BeTrue();
        balance.GetProperty("atUtc").GetDateTimeOffset().Should().BeBefore(_clock.GetUtcNow().AddMinutes(-90), "genannt wird die Zeit des Abrufs");

        _clock.Offset += TimeSpan.FromHours(8);
        (await client.PostAsync("/api/connections/watch", null)).EnsureSuccessStatusCode();
        for (var i = 0; i < 50 && _bank.BalanceCalls < 2; i++) await Task.Delay(100);
        _bank.BalanceCalls.Should().Be(2);

        // Dazwischen fragt niemand: weder von Hand noch nach Trennen und Neuverbinden.
        await Task.Delay(200);
        _clock.Offset += TimeSpan.FromMinutes(5);
        (await client.PostAsync($"{url}/sync", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.DeleteAsync(url)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync($"{url}/start", new { applicationId = Guid.NewGuid().ToString(), privateKey = "SCHLUESSEL-1" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"{url}/confirm", new { address = $"https://localhost/zurueck?code=c&state={_bank.State}" })).EnsureSuccessStatusCode();
        (await client.PostAsync($"{url}/sync", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _clock.Offset += TimeSpan.FromHours(7);
        (await client.PostAsync("/api/connections/watch", null)).EnsureSuccessStatusCode();
        await Task.Delay(300);
        _bank.BalanceCalls.Should().Be(2);
        (await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("nextFetchAtUtc").ValueKind.Should().Be(JsonValueKind.String);

        _clock.Offset += TimeSpan.FromHours(1);
        (await client.PostAsync("/api/connections/watch", null)).EnsureSuccessStatusCode();
        for (var i = 0; i < 50 && _bank.BalanceCalls < 3; i++) await Task.Delay(100);
        _bank.BalanceCalls.Should().Be(3, "nach acht Stunden geht es von selbst weiter");
        (await client.DeleteAsync(url)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Ein_Bankkonto_zeigt_Guthaben_und_Umsaetze_und_verraet_sie_nicht_der_Datenbank()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        var created = await client.PostAsJsonAsync("/api/accounts", new { name = "Giro", type = "Bank", platform = "Andere Bank", country = "DE" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var url = $"/api/accounts/{id}/bank";
        var key = new { applicationId = Guid.NewGuid().ToString(), privateKey = "SCHLUESSEL-1", bank = (string?)null };
        var choice = await (await client.PostAsJsonAsync($"{url}/start", key)).Content.ReadFromJsonAsync<JsonElement>();
        choice.GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null);
        choice.GetProperty("banks").EnumerateArray().Select(b => b.GetString()).Should().Equal("ING", "Trade Republic");
        (await client.PostAsJsonAsync($"{url}/start", key with { bank = "ING" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"{url}/confirm", new { address = $"https://localhost/zurueck?code=c&state={_bank.State}" })).EnsureSuccessStatusCode();
        for (var i = 0; i < 2; i++, _clock.Offset += TimeSpan.FromHours(8)) (await client.PostAsync($"{url}/sync", null)).EnsureSuccessStatusCode();
        _bank.BalanceCalls.Should().Be(2);

        var move = (await client.GetFromJsonAsync<JsonElement>($"{url}/moves")).EnumerateArray().Should().ContainSingle("derselbe Umsatz kommt bei jedem Abruf wieder").Subject;
        (move.GetProperty("amount").GetDecimal(), move.GetProperty("name").GetString()).Should().Be((-12.30m, "Laden Muster"));
        using (var scope = app.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>().BankMovements.SingleAsync()).EncryptedDetails.Should().NotContain("Muster");

        await client.GetFromJsonAsync<JsonElement>("/api/connections/balances");
        var wealth = await client.GetFromJsonAsync<JsonElement>("/api/wealth");
        wealth.GetProperty("totalEur").GetDecimal().Should().Be(250.50m);
        wealth.GetProperty("openMoves").GetArrayLength().Should().Be(0, "ein Bankkonto braucht keinen Export");
        wealth.GetProperty("places")[0].GetProperty("source").GetString().Should().BeOneOf("Live", "Stored");
    }

    [Fact]
    public async Task Gleichzeitige_Abrufe_einer_Bank_zaehlen_nacheinander()
    {
        await using var app = App(autoRefresh: false);
        using var client = app.CreateClient();
        await client.GetAsync("/api/accounts");
        var now = _clock.GetUtcNow();
        async Task<bool> Take(params string[] keys)
        {
            using var scope = app.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IBankFetchStore>().TryTakeAsync(keys, now, sameFetch: false, default);
        }

        (await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Take("a", "b")))).Count(ok => ok).Should().Be(1);
        (await Take("b", "c")).Should().BeFalse();
        using var check = app.Services.CreateScope();
        (await check.ServiceProvider.GetRequiredService<IBankFetchStore>().TakenAsync(["c"], now, default)).Should().BeEmpty("eine Absage verbraucht nichts");
    }

    [Fact]
    public async Task Der_letzte_Stand_uebersteht_Neustart_und_Ausfall_und_verschwindet_mit_dem_Key()
    {
        Guid id;
        await using (var first = App(autoRefresh: false))
        {
            using var client = first.CreateClient();
            id = await CreateWithKey(client);
            (await client.PostAsync($"/api/accounts/{id}/bitvavo/sync", null)).EnsureSuccessStatusCode();
            await client.GetFromJsonAsync<JsonElement>("/api/connections/balances");
            var live = (await client.GetFromJsonAsync<JsonElement>("/api/wealth")).GetProperty("places")[0];
            live.GetProperty("source").GetString().Should().Be("Live");
        }

        _bitvavo.Error = new HttpRequestException("connection refused");
        _clock.Offset = TimeSpan.FromHours(3);
        await using var second = App(autoRefresh: false);
        using var restarted = second.CreateClient();
        (await restarted.PostAsync($"/api/accounts/{id}/bitvavo/sync", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await restarted.GetFromJsonAsync<JsonElement>("/api/connections/balances");
        await Task.Delay(500);

        var wealth = await restarted.GetFromJsonAsync<JsonElement>("/api/wealth");
        wealth.GetProperty("totalEur").GetDecimal().Should().Be(40100m, "der letzte bestätigte Stand samt Euro gilt weiter, nicht nur die Buchungen");
        wealth.GetProperty("problems")[0].GetString().Should().Contain("letzte bekannte Stand");
        var place = wealth.GetProperty("places")[0];
        place.GetProperty("source").GetString().Should().Be("Stored");
        place.GetProperty("atUtc").GetDateTimeOffset().Should().BeBefore(_clock.GetUtcNow().AddHours(-2));

        var runs = await restarted.GetFromJsonAsync<JsonElement>($"/api/connections/{id}/runs");
        runs.EnumerateArray().Select(r => r.GetProperty("problem").ValueKind == JsonValueKind.Null).Should().Equal(false, true);
        runs[0].GetProperty("problem").GetString().Should().Contain("nicht erreichbar").And.NotContain("refused");
        runs[1].GetProperty("new").GetInt32().Should().Be(1);
        await restarted.PostAsync($"/api/accounts/{id}/bitvavo/sync", null);
        runs = await restarted.GetFromJsonAsync<JsonElement>($"/api/connections/{id}/runs");
        runs.GetArrayLength().Should().Be(2, "dieselbe Störung nacheinander ist eine Zeile");
        runs[0].GetProperty("count").GetInt32().Should().Be(2);

        (await restarted.DeleteAsync($"/api/accounts/{id}/bitvavo")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        place = (await restarted.GetFromJsonAsync<JsonElement>("/api/wealth")).GetProperty("places")[0];
        place.GetProperty("source").GetString().Should().Be("Bookings", "ohne Verbindung zählen wieder die Buchungen");
        (await restarted.GetFromJsonAsync<JsonElement>("/api/ledger"))[0].GetProperty("transactionCount").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Scalable_bringt_Depot_und_Guthaben_ueber_das_Skript_und_nie_eine_Buchung()
    {
        await using var factory = App(autoRefresh: false);
        using var client = factory.CreateClient();
        var id = (await (await client.PostAsJsonAsync("/api/accounts", new { name = "Depot", type = "Broker", platform = "Scalable", country = "DE" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        static object Holdings(string quantity) => new
        {
            ok = true, data = new { result = new { items = new[] { new { isin = "IE00B4L5Y983", name = "Welt-ETF", security_type = "ETF", quantity, valuation = "250", valuation_currency = "EUR", quote_timestamp_utc = "2026-12-29T11:00:00Z" } } } },
        };
        var cash = new { ok = true, data = new { result = new { cash_balance = "125.40" } } };

        (await client.PostAsJsonAsync($"/api/accounts/{id}/scalable", new { holdings = Holdings("2.5"), cash })).EnsureSuccessStatusCode();

        var wealth = await client.GetFromJsonAsync<JsonElement>("/api/wealth");
        wealth.GetProperty("totalEur").GetDecimal().Should().Be(375.40m);
        wealth.GetProperty("places")[0].GetProperty("source").GetString().Should().Be("Live");
        (await client.GetFromJsonAsync<string[]>($"/api/accounts/{id}/scalable/isins")).Should().Equal("IE00B4L5Y983");
        (await client.GetFromJsonAsync<JsonElement>("/api/ledger"))[0].GetProperty("transactionCount").GetInt32().Should().Be(0, "für die Steuer zählt nur der Export");

        // Abgelaufene Anmeldung: Der Stand bleibt, die Störung steht am Konto.
        _clock.Offset = TimeSpan.FromHours(2);
        var failed = await client.PostAsJsonAsync($"/api/accounts/{id}/scalable", new { problem = "no_session" });
        failed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetFromJsonAsync<JsonElement>("/api/connections")).GetProperty("accounts")[0].GetProperty("error").GetString().Should().Contain("Anmeldung");
        wealth = await client.GetFromJsonAsync<JsonElement>("/api/wealth");
        wealth.GetProperty("totalEur").GetDecimal().Should().Be(375.40m);
        wealth.GetProperty("places")[0].GetProperty("source").GetString().Should().Be("Stored");
        (await client.GetFromJsonAsync<JsonElement>($"/api/connections/{id}/runs")).GetArrayLength().Should().Be(2);
        (await client.PostAsync("/api/connections/refresh", null)).EnsureSuccessStatusCode();

        (await client.DeleteAsync($"/api/accounts/{id}/scalable")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<JsonElement>("/api/wealth")).GetProperty("totalEur").GetDecimal().Should().Be(0m);
    }

    [Fact]
    public async Task Eine_Wallet_zeigt_ihren_Stand_aus_der_Blockchain_ohne_Buchung_und_nimmt_nie_Geheimes_an()
    {
        const string address = "bc1qcr8te4kr609gcawutmrza0j4xv80jy8z306fyu";
        await using var factory = App(autoRefresh: false);
        using var client = factory.CreateClient();
        var id = (await (await client.PostAsJsonAsync("/api/accounts", new { name = "Ledger", type = "Wallet", platform = "Ledger" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var url = $"/api/accounts/{id}/wallet";
        Task<HttpResponseMessage> Save(params string[] addresses) => client.PutAsJsonAsync(url, new { addresses });

        (await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("configured").GetBoolean().Should().BeFalse();
        var secret = await Save("abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about");
        secret.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await secret.Content.ReadAsStringAsync()).Should().Contain("Seed-Phrase").And.NotContain("abandon");

        // Antwortet niemand, wird auch nichts gespeichert.
        _chain.Down = true;
        (await Save(address)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("configured").GetBoolean().Should().BeFalse();
        _chain.Down = false;

        var saved = await (await Save(address)).Content.ReadFromJsonAsync<JsonElement>();
        saved.GetProperty("addresses")[0].GetProperty("network").GetString().Should().Be("Bitcoin");
        saved.GetProperty("addresses")[0].GetProperty("balances").GetProperty("BTC").GetDecimal().Should().Be(0.5m);
        var wealth = await client.GetFromJsonAsync<JsonElement>("/api/wealth");
        wealth.GetProperty("totalEur").GetDecimal().Should().Be(40_000m);
        wealth.GetProperty("places")[0].GetProperty("source").GetString().Should().Be("Live");
        (await client.GetFromJsonAsync<JsonElement>("/api/ledger"))[0].GetProperty("transactionCount").GetInt32().Should().Be(0, "aus der Blockchain entsteht nie eine Buchung");
        (await client.GetFromJsonAsync<JsonElement>("/api/accounts"))[0].GetProperty("identifier").GetString().Should().Be(address);
        using (var scope = factory.Services.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<KryptoSteuer.Domain.Ledger.ExchangeCredential>().SingleAsync();
            stored.EncryptedPassphrase.Should().NotContain(address);
        }

        // Dienst gestört: Der Stand bleibt und sagt, von wann er ist.
        _chain.Down = true;
        _clock.Offset = TimeSpan.FromHours(2);
        (await client.PostAsync($"{url}/sync", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        wealth = await client.GetFromJsonAsync<JsonElement>("/api/wealth");
        wealth.GetProperty("totalEur").GetDecimal().Should().Be(40_000m);
        wealth.GetProperty("places")[0].GetProperty("source").GetString().Should().Be("Stored");

        (await client.DeleteAsync(url)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<JsonElement>("/api/wealth")).GetProperty("totalEur").GetDecimal().Should().Be(0m);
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
        var prices = LiveFeeds.Bitvavo(
            "[{\"market\":\"BTC-EUR\",\"price\":\"80000.5\"},{\"market\":\"ETH-BTC\",\"price\":\"0.03\"},{\"market\":\"X-EUR\",\"price\":\"0\"},{\"market\":\"Y-EUR\"}]");

        prices.Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, decimal>("BTC", 80000.5m));
        new LivePriceList(null, prices).Of("eur").Should().Be(1m);
        new LivePriceList(null, prices).Of("Y").Should().BeNull();
    }

    [Fact]
    public void Bitget_ergaenzt_fehlende_Coins_und_USDT_wird_ueber_Bitcoin_umgerechnet()
    {
        var usdt = LiveFeeds.Bitget("{\"code\":\"00000\",\"data\":[{\"symbol\":\"BTCUSDT\",\"lastPr\":\"100000\"},{\"symbol\":\"NEUUSDT\",\"lastPr\":\"2\"},{\"symbol\":\"ETHBTC\",\"lastPr\":\"0.03\"}]}");
        var prices = ExchangeLivePrices.Merge(new Dictionary<string, decimal> { ["BTC"] = 90000m }, usdt);

        prices.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["BTC"] = 90000m, ["USDT"] = 0.9m, ["USD"] = 0.9m, ["NEU"] = 1.8m });
        // Ohne Bitcoin-Kurs gibt es keine Umrechnung, also auch keinen erfundenen Wert.
        ExchangeLivePrices.Merge(new Dictionary<string, decimal>(), usdt).Should().BeEmpty();
        // Notfalls genügt der Kurs des Euro selbst.
        ExchangeLivePrices.Merge(new Dictionary<string, decimal>(), new Dictionary<string, decimal> { ["EUR"] = 1.25m, ["NEU"] = 2m })
            .Should().BeEquivalentTo(new Dictionary<string, decimal> { ["USDT"] = 0.8m, ["USD"] = 0.8m, ["NEU"] = 1.6m });
    }
}
