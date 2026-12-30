using System.Net;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Kraken;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Exchanges;

public class KrakenImporterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
    private readonly BundleTest _test = new(new KrakenApiImporter());
    private readonly Dictionary<string, JsonElement> _ledger = [];

    private void Entry(string type, string asset, string amount, string fee = "0", string subtype = "", string? refid = null, DateTimeOffset? at = null, string aclass = "currency")
    {
        var id = $"L{_ledger.Count:00}";
        _ledger[id] = BundleTest.Json($$"""{"refid":"{{refid ?? "R" + id}}","time":{{(at ?? Now.AddDays(-3).AddMinutes(_ledger.Count)).ToUnixTimeSeconds()}}.1787,"type":"{{type}}","subtype":"{{subtype}}","aclass":"{{aclass}}","asset":"{{asset}}","amount":"{{amount}}","fee":"{{fee}}","balance":"1"}""");
    }

    private async Task<string[]> Import()
    {
        await _test.ImportAsync(KrakenApiImporter.Group(_ledger, Now));
        return _test.Lines();
    }

    [Theory]
    [InlineData("XXBT", "BTC")]
    [InlineData("XBT.M", "BTC")]
    [InlineData("XBT.F", "BTC")]
    [InlineData("ZEUR", "EUR")]
    [InlineData("EUR.HOLD", "EUR")]
    [InlineData("XETH", "ETH")]
    [InlineData("ETH2.S", "ETH")]
    [InlineData("DOT28.S", "DOT")]
    [InlineData("XDG", "DOGE")]
    [InlineData("SOL", "SOL")]
    [InlineData("API3", "API3")]
    [InlineData("XTZ", "XTZ")]
    [InlineData("ABC12", "ABC12")]
    public void Uebersetzt_die_eigenen_Kuerzel(string asset, string expected) => KrakenAssets.Coin(asset).Should().Be(expected);

    [Fact]
    public async Task Kauf_Verkauf_und_Tausch_entstehen_aus_beiden_Seiten()
    {
        Entry("trade", "ZEUR", "-500.00", "1.25", refid: "T1");
        Entry("trade", "XXBT", "0.01", refid: "T1");
        Entry("spend", "XETH", "-1", refid: "T2");
        Entry("receive", "ZEUR", "3000", "30", refid: "T2");
        Entry("trade", "XXBT", "-0.1", "0.0001", refid: "T3");
        Entry("trade", "SOL", "40", refid: "T3");

        (await Import()).Should().Equal(
            "Buy +0.01 BTC -500 EUR fee-1.25 EUR", "Sell +3000 EUR -1 ETH fee-30 EUR", "Trade +40 SOL -0.1 BTC fee-0.0001 BTC");
    }

    [Fact]
    public async Task Uebrige_Arten_werden_zugeordnet()
    {
        Entry("deposit", "ZEUR", "100");
        Entry("withdrawal", "XXBT", "-0.2", "0.0002");
        Entry("staking", "DOT.S", "1.0", "0.2");
        Entry("earn", "XBT.M", "0.001", "0", "reward");
        Entry("staking", "FLR", "5", subtype: "airdrop");
        Entry("transfer", "DOT", "-10", subtype: "spottostaking");
        Entry("transfer", "DOT.S", "10", subtype: "stakingfromspot");
        Entry("transfer", "XXBT", "-0.1", subtype: "spottofutures");
        Entry("transfer", "XXBT", "0.12", subtype: "spotfromfutures");
        Entry("reward", "ZEUR", "10");
        Entry("margin", "ZEUR", "0", "2");
        Entry("margin", "ZEUR", "-25", "1");
        Entry("rollover", "ZEUR", "0", "0.5");

        (await Import()).Should().Equal(
            "Deposit +100 EUR", "Withdrawal -0.2 BTC fee-0.0002 BTC", "Staking +0.8 DOT", "Staking +0.001 BTC", "Airdrop +5 FLR", "~Unknown", "~Unknown", "Withdrawal -0.1 BTC", "Deposit +0.12 BTC", "Bonus +10 EUR",
            "Fee -2 EUR", "FuturesPnL -25 EUR fee-1 EUR", "Fee -0.5 EUR");
    }

    [Fact]
    public async Task Unbekanntes_und_Unklares_steht_zur_Pruefung_an_statt_zu_fehlen()
    {
        Entry("transfer", "XXBT", "-0.1", subtype: "unterkonto");
        Entry("krakcard", "ZEUR", "-12");
        Entry("withdrawal", "XXBT", "0.2");
        Entry("trade", "ZEUR", "-10", refid: "ALT");
        Entry("trade", "AAPLX", "1", refid: "AKTIE", aclass: "tokenized_asset");
        Entry("staking", "DOT.S", "-1");

        (await Import()).Should().Equal("?Unknown -0.1 BTC", "?Unknown -12 EUR", "?Unknown +0.2 BTC", "?Unknown -10 EUR", "?Unknown +1 AAPLX", "?Unknown -1 DOT");
    }

    [Fact]
    public async Task Gebuehrengutschriften_und_Umbenennungen_bewegen_nichts()
    {
        Entry("trade", "ZEUR", "-500", refid: "T1");
        Entry("trade", "XXBT", "0.01", refid: "T1");
        Entry("trade", "KFEE", "0", "80", refid: "T1");
        Entry("conversion", "ETH2.S", "-2", refid: "C1");
        Entry("conversion", "XETH", "2", refid: "C1");

        (await Import()).Should().Equal("Buy +0.01 BTC -500 EUR", "~Unknown");
    }

    [Fact]
    public async Task Fehlt_einem_frischen_Handel_eine_Seite_kommt_er_erst_beim_naechsten_Abruf()
    {
        Entry("spend", "ZEUR", "-50", refid: "N1", at: Now.AddMinutes(-1));
        (await Import()).Should().BeEmpty();

        Entry("receive", "SOL", "0.4", refid: "N1", at: Now.AddMinutes(-1));
        (await Import()).Should().Equal("Buy +0.4 SOL -50 EUR");
    }
}

public class KrakenClientTests
{
    private static readonly KeyValues Key = new("mein-key", Convert.ToBase64String("erfunden"u8));

    private sealed class Handler(Func<int, string> respond, Action<string>? seen = null) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            seen?.Invoke(body);
            Calls.Add((request, body));
            return new(HttpStatusCode.OK) { Content = new StringContent(respond(Calls.Count), Encoding.UTF8, "application/json") };
        }
    }

    private static (KrakenHttpClient Client, Handler Handler, FakeTimeProvider Clock) Create(Func<int, string> respond)
    {
        var (handler, clock) = (new Handler(respond), new FakeTimeProvider(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero)));
        return (new KrakenHttpClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.kraken.test") }, Key, clock, new KrakenPace(), (t, _) => { clock.Advance(t); return Task.CompletedTask; }), handler, clock);
    }

    /// <summary>Veröffentlichtes Beispiel aus der Doku von Kraken.</summary>
    [Fact]
    public void Signatur_stimmt_mit_dem_Beispiel_der_Doku_ueberein() =>
        KrakenHttpClient.Sign("kQH5HW/8p1uGOVjbgWA7FunAmGO8lsSUXNsu3eow76sz84Q18fWxnyRzBHCd3pd5nE9qa99HAZtuZuj6F1huXg==", "/0/private/AddOrder", 1616492376594,
            "nonce=1616492376594&ordertype=limit&pair=XBTUSD&price=37500&type=buy&volume=1.25")
            .Should().Be("4/dpxb3iT4tp/ZCVEwSnEsLxx0bqyhLpdfOpc6fn7OR8+UClSV5n9E6aSS8MPtnRfp32bAb0nmbRn6H8ndwLUQ==");

    [Fact]
    public async Task Die_Nummer_steigt_auch_ohne_vergangene_Zeit_und_bei_gleichzeitigen_Aufrufen()
    {
        var (client, handler, _) = Create(_ => "{\"error\":[],\"result\":{}}");

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.QueryAsync("BalanceEx", [], CancellationToken.None)));

        handler.Calls.Select(c => long.Parse(c.Body["nonce=".Length..])).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Bremst_selbst_bevor_der_Zaehler_von_Kraken_voll_ist()
    {
        var (client, handler, clock) = Create(_ => "{\"error\":[],\"result\":{}}");
        var start = clock.GetUtcNow();

        for (var i = 0; i < 20; i++) await client.QueryAsync("Ledgers", [], CancellationToken.None);

        handler.Calls.Should().HaveCount(20);
        // 40 Punkte, davon höchstens 12 auf einmal; der Rest baut mit 0,33 je Sekunde ab.
        (clock.GetUtcNow() - start).Should().BeCloseTo(TimeSpan.FromSeconds(28 / 0.33), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Wiederholt_bei_Ueberlastung_aber_nie_mit_einem_abgelehnten_Key()
    {
        var (busy, busyHandler, _) = Create(n => n < 3 ? "{\"error\":[\"EAPI:Rate limit exceeded\"]}" : "{\"error\":[\"WGeneral:Hinweis\"],\"result\":{}}");
        await busy.QueryAsync("BalanceEx", [], CancellationToken.None);
        busyHandler.Calls.Should().HaveCount(3);

        var (wrong, wrongHandler, _) = Create(_ => "{\"error\":[\"EAPI:Invalid key\"]}");
        (await FluentActions.Awaiting(() => wrong.QueryAsync("BalanceEx", [], CancellationToken.None)).Should().ThrowAsync<KrakenApiException>()).Which.Message.Should().Contain("kennt diesen Key nicht");
        wrongHandler.Calls.Should().ContainSingle("mehrere Fehlversuche sperren die Adresse");
    }
}

public class KrakenSyncServiceTests
{
    private sealed class Client : IKrakenClient, IKrakenClientFactory
    {
        public List<(string Method, Dictionary<string, string> Values)> Calls { get; } = [];
        public Func<string, Dictionary<string, string>, string> Answer { get; set; } = (_, _) => "{}";
        public IKrakenClient Create(KeyValues key) => this;

        public Task<JsonElement> QueryAsync(string method, IReadOnlyList<KeyValuePair<string, string>> values, CancellationToken cancellationToken)
        {
            var v = values.ToDictionary(x => x.Key, x => x.Value);
            Calls.Add((method, v));
            return Task.FromResult(BundleTest.Json(Answer(method, v)));
        }
    }

    private readonly Client _client = new();
    private readonly InMemoryImportStore _importStore = new();
    private readonly InMemoryExchangeSyncStore _store;
    private readonly KrakenSyncService _service;

    public KrakenSyncServiceTests()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
        _store = new InMemoryExchangeSyncStore(_importStore);
        _service = new KrakenSyncService(_store, _importStore, new ImportService([new KrakenApiImporter()], _importStore, clock), new FakeSecretProtector(), _client, clock);
    }

    private Task<KeyCheck> Connect(string? secret = null) =>
        _service.ConnectAsync(_importStore.AccountId, new Dictionary<string, string> { ["apiKey"] = "k-123", ["secret"] = secret ?? Convert.ToBase64String("erfunden"u8) }, CancellationToken.None);

    private static string Info(string rights, string more = "") => $"{{\"permissions\":[{rights}],\"iban\":\"AA00 TEST TEST TEST\",\"valid_until\":\"0\",\"query_from\":\"0\"{more}}}";

    [Fact]
    public async Task Uebernimmt_die_Konto_ID_und_warnt_vor_zu_vielen_Rechten_und_einem_Startdatum()
    {
        _client.Answer = (_, _) => Info("\"query-funds\",\"query-ledger\",\"withdraw-funds\"").Replace("\"query_from\":\"0\"", "\"query_from\":\"1735689600\"");

        var check = await Connect();

        check.Warnings.Should().HaveCount(2).And.Contain(w => w.Contains("mehr als lesen")).And.Contain(w => w.Contains("01.01.2025"));
        _store.Identifiers[_importStore.AccountId].Should().Be("AA00 TEST TEST TEST");
    }

    [Fact]
    public async Task Fehlende_Leserechte_und_ein_unvollstaendiger_Private_Key_werden_erklaert()
    {
        (await FluentActions.Awaiting(() => Connect("kein base64!")).Should().ThrowAsync<ExchangeSyncException>()).Which.Message.Should().Contain("Private Key");
        _client.Calls.Should().BeEmpty();

        _client.Answer = (_, _) => Info("\"query-funds\"");
        (await FluentActions.Awaiting(() => Connect()).Should().ThrowAsync<ExchangeSyncException>()).Which.Message.Should().Contain("Query ledger entries").And.NotContain("Query Funds");
        _store.Credentials.Should().BeEmpty();
    }

    [Fact]
    public async Task Holt_alle_Seiten_und_summiert_gestaktes_Guthaben()
    {
        string Row(string id) => $"\"{id}\":{{\"refid\":\"R{id}\",\"time\":1700000000,\"type\":\"deposit\",\"subtype\":\"\",\"aclass\":\"currency\",\"asset\":\"DOT\",\"amount\":\"5\",\"fee\":\"0\",\"balance\":\"5\"}}";
        _client.Answer = (method, values) => method switch
        {
            "GetApiKeyInfo" => Info("\"query-funds\",\"query-ledger\""),
            "BalanceEx" => "{\"DOT\":{\"balance\":\"4\"},\"DOT.S\":{\"balance\":\"6\"},\"KFEE\":{\"balance\":\"100\"}}",
            _ => values.TryGetValue("cursor", out var cursor) && cursor == "c2" ? $"{{\"ledger\":{{{Row("B")}}},\"count\":null}}" : $"{{\"ledger\":{{{Row("A")}}},\"count\":null,\"cursor\":{{\"next\":\"c2\"}}}}",
        };
        await Connect();

        var result = await _service.SyncAsync(_importStore.AccountId, CancellationToken.None);

        result.Import.New.Should().Be(2);
        result.BalanceMismatches.Should().BeEmpty("4 frei und 6 gestakt sind 10 DOT");
    }

    [Fact]
    public async Task Ein_unlesbarer_Kontostand_gilt_nie_als_0()
    {
        _client.Answer = (method, _) => method == "GetApiKeyInfo" ? Info("\"query-funds\",\"query-ledger\"") : "{\"XXBT\":{\"balance\":\"?\"}}";
        await Connect();
        await FluentActions.Awaiting(() => _service.GetBalancesAsync(_importStore.AccountId, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>();
    }
}
