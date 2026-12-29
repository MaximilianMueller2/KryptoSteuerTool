using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Coinbase;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Exchanges;

public class CoinbaseImporterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
    private readonly BundleTest _test = new(new CoinbaseApiImporter());
    private readonly List<JsonElement> _entries = [];

    private void Entry(string type, string coin, string amount, string more = "", string status = "completed", DateTimeOffset? at = null)
    {
        var id = _entries.Count;
        _entries.Add(BundleTest.Json($$"""{"id":"t{{id:00}}","type":"{{type}}","status":"{{status}}","amount":{"amount":"{{amount}}","currency":"{{coin}}"},"created_at":"{{at ?? Now.AddDays(-3).AddMinutes(id):yyyy-MM-ddTHH:mm:ssZ}}"{{more}}}"""));
    }

    private async Task<string[]> Import()
    {
        await _test.ImportAsync(CoinbaseApiImporter.Group(_entries, Now));
        return _test.Lines();
    }

    [Fact]
    public async Task Beide_Seiten_eines_Kaufs_gehoeren_ueber_seine_Nummer_zusammen()
    {
        Entry("buy", "BTC", "0.01", ",\"buy\":{\"id\":\"b1\"}");
        Entry("buy", "EUR", "-507.50", ",\"buy\":{\"id\":\"b1\"}");
        Entry("trade", "BTC", "-0.1", ",\"trade\":{\"id\":\"c1\"}");
        Entry("trade", "SOL", "39.5", ",\"trade\":{\"id\":\"c1\"}");

        (await Import()).Should().Equal("Buy +0.01 BTC -507.5 EUR", "Trade +39.5 SOL -0.1 BTC");
    }

    [Fact]
    public async Task Ein_Kauf_mit_Karte_bringt_das_Geld_selbst_mit()
    {
        Entry("buy", "ETH", "2", ",\"buy\":{\"id\":\"b2\"},\"native_amount\":{\"amount\":\"6000.00\",\"currency\":\"EUR\"}");
        Entry("sell", "ETH", "-1", ",\"sell\":{\"id\":\"s2\"},\"native_amount\":{\"amount\":\"-2900.00\",\"currency\":\"EUR\"}");

        (await Import()).Should().Equal("Buy +2 ETH -6000 EUR", "Deposit +6000 EUR", "Sell -1 ETH +2900 EUR");
    }

    [Theory]
    [InlineData("-503")]
    [InlineData("-500")]
    public async Task Ausfuehrung_einer_Order_nennt_die_Gebuehr_getrennt(string money)
    {
        const string Fill = ",\"advanced_trade_fill\":{\"order_id\":\"o1\",\"product_id\":\"BTC-EUR\",\"fill_price\":\"50000\",\"commission\":\"3\",\"order_side\":\"BUY\"}";
        Entry("advanced_trade_fill", "BTC", "0.01", Fill, at: Now.AddDays(-1));
        Entry("advanced_trade_fill", "EUR", money, Fill, at: Now.AddDays(-1));

        (await Import()).Should().Equal("Buy +0.01 BTC -500 EUR fee-3 EUR");
    }

    [Fact]
    public async Task Verkauf_ueber_eine_Order_bucht_den_Erloes_vor_Gebuehr_und_meldet_Unplausibles()
    {
        string Fill(string order, string price) => $",\"advanced_trade_fill\":{{\"order_id\":\"{order}\",\"product_id\":\"BTC-USDC\",\"fill_price\":\"{price}\",\"commission\":\"3\",\"order_side\":\"SELL\"}}";
        Entry("advanced_trade_fill", "BTC", "-0.01", Fill("o1", "50000"), at: Now.AddDays(-2));
        Entry("advanced_trade_fill", "USDC", "497", Fill("o1", "50000"), at: Now.AddDays(-2));
        Entry("advanced_trade_fill", "BTC", "-0.01", Fill("o2", "90000"), at: Now.AddDays(-1));
        Entry("advanced_trade_fill", "USDC", "497", Fill("o2", "90000"), at: Now.AddDays(-1));

        (await Import()).Should().Equal("Trade +500 USDC -0.01 BTC fee-3 USDC", "?Trade +500 USDC -0.01 BTC fee-3 USDC");
    }

    [Fact]
    public async Task Uebrige_Arten_werden_zugeordnet()
    {
        Entry("fiat_deposit", "EUR", "100");
        Entry("send", "BTC", "-0.00133", ",\"network\":{\"status\":\"confirmed\",\"transaction_fee\":{\"amount\":\"0.00033\",\"currency\":\"BTC\"}}");
        Entry("send", "BCH", "2");
        Entry("staking_reward", "SOL", "0.01");
        Entry("earn_payout", "USDC", "1.2");
        Entry("incentives_rewards_payout", "EUR", "10");
        Entry("staking_transfer", "ETH", "-1");
        Entry("unstaking_transfer", "ETH", "1");
        Entry("fiat_withdrawal", "EUR", "-50");

        (await Import()).Should().Equal("Deposit +100 EUR", "Withdrawal -0.001 BTC fee-0.00033 BTC", "Deposit +2 BCH", "Staking +0.01 SOL", "Interest +1.2 USDC", "Bonus +10 EUR",
            "~Unknown", "~Unknown", "Withdrawal -50 EUR");
    }

    [Fact]
    public async Task Unbekanntes_steht_zur_Pruefung_an_und_Abgebrochenes_faellt_weg()
    {
        Entry("tx", "BTC", "0.1");
        Entry("pro_deposit", "BTC", "-0.1");
        Entry("send", "BTC", "-0.1", status: "neuer_stand");
        Entry("trade", "BTC", "-0.1", ",\"trade\":{\"id\":\"c9\"}");
        Entry("send", "BTC", "-0.1", status: "failed");
        Entry("send", "BTC", "-0.1", status: "pending");
        Entry("request", "BTC", "0.1");

        (await Import()).Should().Equal("?Unknown +0.1 BTC", "?Unknown -0.1 BTC", "?Unknown -0.1 BTC", "?Unknown -0.1 BTC");
    }
}

public class CoinbaseSyncServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private sealed class Client : ICoinbaseClient, ICoinbaseClientFactory
    {
        public List<string> Targets { get; } = [];
        public Dictionary<string, string> Answers { get; } = new()
        {
            ["/v2/accounts?limit=1"] = Page(""), ["/api/v3/brokerage/key_permissions"] = "{\"can_view\":true,\"can_trade\":true}",
            ["/v2/accounts?limit=100"] = Page("{\"id\":\"a1\",\"balance\":{\"amount\":\"1\",\"currency\":\"BTC\"}}", "/v2/accounts?limit=100&starting_after=a1"),
            ["/v2/accounts?limit=100&starting_after=a1"] = Page("{\"id\":\"EUR\",\"balance\":{\"amount\":\"0\",\"currency\":\"EUR\"}}"),
            ["/v2/accounts/a1/transactions?limit=100"] = Page(""), ["/v2/accounts/EUR/transactions?limit=100"] = Page(""),
        };
        public KeyValues? Key { get; private set; }

        public ICoinbaseClient Create(KeyValues key)
        {
            Key = key;
            return this;
        }

        public Task<JsonElement> GetAsync(string target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return Task.FromResult(BundleTest.Json(Answers[target]));
        }
    }

    private static string Page(string data, string? next = null) => $"{{\"pagination\":{{\"next_uri\":{(next is null ? "null" : $"\"{next}\"")}}},\"data\":[{data}]}}";

    private static string Tx(string id, DateTimeOffset at, string status = "completed", string amount = "1") =>
        $"{{\"id\":\"{id}\",\"type\":\"receive\",\"status\":\"{status}\",\"amount\":{{\"amount\":\"{amount}\",\"currency\":\"BTC\"}},\"created_at\":\"{at:yyyy-MM-ddTHH:mm:ssZ}\"}}";

    private readonly Client _client = new();
    private readonly InMemoryImportStore _importStore = new();
    private readonly InMemoryExchangeSyncStore _store;
    private readonly CoinbaseSyncService _service;
    private readonly FakeTimeProvider _clock = new(Now);

    public CoinbaseSyncServiceTests()
    {
        _store = new InMemoryExchangeSyncStore(_importStore);
        _service = new CoinbaseSyncService(_store, _importStore, new ImportService([new CoinbaseApiImporter()], _importStore, _clock), new FakeSecretProtector(), _client, _clock);
    }

    private Task<KeyCheck> Connect(string secret) =>
        _service.ConnectAsync(_importStore.AccountId, new Dictionary<string, string> { ["apiKey"] = "organizations/x/apiKeys/y", ["secret"] = secret }, CancellationToken.None);

    [Fact]
    public async Task Nimmt_den_Schluessel_auch_aus_der_heruntergeladenen_Datei_und_warnt_vor_zu_vielen_Rechten()
    {
        var pem = CoinbaseKeys.New();

        (await Connect($"\"{pem.Replace("\n", "\\n")}\\n\"")).Warnings.Should().ContainSingle().Which.Should().Contain("View");

        _client.Key!.Secret.Should().Be(pem);
    }

    [Theory]
    [InlineData("YWJjZGVmZ2hpamtsbW5vcHFyc3R1dnd4eXphYmNkZWZnaGlqa2xtbm9wcXJzdHV2d3h5emFiY2RlZmdoaWprbA==", "ECDSA")]
    [InlineData("-----BEGIN EC PRIVATE KEY-----\nMHc\n-----END EC PRIVATE KEY-----", "unvollständig")]
    public async Task Ein_falscher_Schluessel_wird_vor_dem_ersten_Aufruf_erklaert(string secret, string expected)
    {
        (await FluentActions.Awaiting(() => Connect(secret)).Should().ThrowAsync<ExchangeSyncException>()).Which.Message.Should().Contain(expected).And.NotContain(secret);
        _client.Targets.Should().BeEmpty();
        _store.Credentials.Should().BeEmpty();
    }

    [Fact]
    public async Task Geht_durch_alle_Konten_und_hoert_bei_bekannten_Buchungen_auf()
    {
        await Connect(CoinbaseKeys.New());
        _client.Answers["/v2/accounts/a1/transactions?limit=100"] = Page(Tx("t2", Now.AddDays(-1)), "/v2/accounts/a1/transactions?limit=100&starting_after=t2");
        _client.Answers["/v2/accounts/a1/transactions?limit=100&starting_after=t2"] = Page(Tx("t1", Now.AddDays(-400)));

        (await _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Import.New.Should().Be(2);
        _client.Targets.Clear();
        _client.Answers["/v2/accounts/a1/transactions?limit=100"] = Page($"{Tx("t2", Now.AddDays(-1))},{Tx("t1", Now.AddDays(-400))}", "/nie");

        (await _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Import.New.Should().Be(0);
        _client.Targets.Should().NotContain("/nie").And.Contain("/v2/accounts/EUR/transactions?limit=100");
    }

    [Fact]
    public async Task Eine_offene_Buchung_geht_nicht_verloren_auch_wenn_sie_erst_Wochen_spaeter_fertig_wird()
    {
        await Connect(CoinbaseKeys.New());
        var at = Now.AddDays(-2);
        _client.Answers["/v2/accounts/a1/transactions?limit=100"] = Page(Tx("t1", at, "pending"));
        (await _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Import.New.Should().Be(0);
        _store.States[_importStore.AccountId]["transactions"].Should().Be(at);

        _clock.Advance(TimeSpan.FromDays(20));
        (await _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Import.New.Should().Be(0);
        _clock.Advance(TimeSpan.FromDays(5));
        _client.Answers["/v2/accounts/a1/transactions?limit=100"] = Page(Tx("t1", at));
        (await _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Import.New.Should().Be(1);
    }
}

public class CoinbaseClientTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == CoinbaseHttpClient.TimePath)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{{\"data\":{{\"epoch\":{Now.AddMinutes(5).ToUnixTimeSeconds()}}}}}") });
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static (CoinbaseHttpClient, Handler) Create(string pem, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new Handler(respond);
        return (new CoinbaseHttpClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.coinbase.test") }, new KeyValues("organizations/x/apiKeys/y", pem), new FakeTimeProvider(Now), (_, _) => Task.CompletedTask), handler);
    }

    [Fact]
    public async Task Jeder_Aufruf_traegt_ein_eigenes_Token_fuer_genau_diesen_Pfad()
    {
        var pem = CoinbaseKeys.New();
        var (client, handler) = Create(pem, _ => new(HttpStatusCode.OK) { Content = new StringContent("{\"data\":[]}") });

        await client.GetAsync("/v2/accounts?limit=100", CancellationToken.None);
        await client.GetAsync("/v2/accounts?limit=100", CancellationToken.None);

        var tokens = handler.Requests.Select(r => r.Headers.GetValues("Authorization").Single()["Bearer ".Length..].Split('.')).ToList();
        var (head, body) = (BundleTest.Json(Encoding.UTF8.GetString(Base64Url.DecodeFromChars(tokens[0][0]))), BundleTest.Json(Encoding.UTF8.GetString(Base64Url.DecodeFromChars(tokens[0][1]))));
        (head.GetProperty("alg").GetString(), head.GetProperty("kid").GetString()).Should().Be(("ES256", "organizations/x/apiKeys/y"));
        (body.GetProperty("iss").GetString(), body.GetProperty("uri").GetString()).Should().Be(("cdp", "GET api.coinbase.com/v2/accounts"));
        body.GetProperty("nbf").GetInt64().Should().Be(Now.AddMinutes(5).ToUnixTimeSeconds(), "es zählt die Uhr von Coinbase");
        (body.GetProperty("exp").GetInt64() - body.GetProperty("nbf").GetInt64()).Should().Be(120);
        tokens[0][0].Should().NotBe(tokens[1][0]);
        using var key = CoinbaseKey.Read(pem);
        key.VerifyData(Encoding.ASCII.GetBytes($"{tokens[0][0]}.{tokens[0][1]}"), Base64Url.DecodeFromChars(tokens[0][2]), HashAlgorithmName.SHA256).Should().BeTrue();
    }

    [Theory]
    [InlineData("https://boese.example/v2/accounts")]
    [InlineData("//boese.example/v2/accounts")]
    public async Task Das_Token_geht_nie_an_eine_fremde_Adresse(string next)
    {
        var (client, handler) = Create(CoinbaseKeys.New(), _ => new(HttpStatusCode.OK));
        await FluentActions.Awaiting(() => client.GetAsync(next, CancellationToken.None)).Should().ThrowAsync<CoinbaseApiException>();
        handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Eine_Ablehnung_als_reiner_Text_wird_verstaendlich()
    {
        var (client, _) = Create(CoinbaseKeys.New(), _ => new(HttpStatusCode.Unauthorized) { Content = new StringContent("Unauthorized") });
        (await FluentActions.Awaiting(() => client.GetAsync("/v2/accounts", CancellationToken.None)).Should().ThrowAsync<CoinbaseApiException>()).Which.Message.Should().Contain("kennt diesen Schlüssel nicht");
    }
}
