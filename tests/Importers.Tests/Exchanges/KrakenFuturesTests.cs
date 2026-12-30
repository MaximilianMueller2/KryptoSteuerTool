using System.Net;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Kraken;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Exchanges;

/// <summary>Alle Einträge sind erfunden; nur ihr Aufbau stammt aus der Doku von Kraken.</summary>
public class KrakenFuturesImporterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
    private readonly BundleTest _test = new(new KrakenFuturesImporter());
    private readonly List<JsonElement> _logs = [];

    private void Entry(string info, string asset, string before, string after, string more = "", DateTimeOffset? at = null)
    {
        var id = _logs.Count + 1;
        _logs.Add(BundleTest.Json($$"""{"id":{{id}},"booking_uid":"b{{id:00}}","date":"{{(at ?? Now.AddDays(-3).AddMinutes(id)):yyyy-MM-ddTHH:mm:ss.fffZ}}","info":"{{info}}","asset":"{{asset}}","old_balance":{{before}},"new_balance":{{after}}{{(more.Length > 0 ? "," + more : "")}}}"""));
    }

    private async Task<string[]> Import()
    {
        await _test.ImportAsync(KrakenFuturesImporter.Group(_logs, Now));
        return _test.Lines();
    }

    [Fact]
    public async Task Ergebnis_Gebuehr_und_Funding_ergeben_zusammen_die_Aenderung_des_Guthabens()
    {
        // 100 Gewinn, 2 Gebühr, 3 Funding bezahlt: 95 mehr als vorher
        Entry("futures trade", "usd", "1000", "1095", "\"contract\":\"pf_xbtusd\",\"realized_pnl\":100,\"fee\":2,\"realized_funding\":-3,\"collateral\":\"usd\"");
        Entry("futures trade", "pf_xbtusd", "1", "0", "\"contract\":\"pf_xbtusd\",\"realized_pnl\":null,\"fee\":null");

        (await Import()).Should().Equal("FuturesPnL +100 USD fee-2 USD", "FundingFee -3 USD", "~Unknown");
        _test.Store.Transactions.Should().Contain(t => t.Note == "Futures PF_XBTUSD");
    }

    [Fact]
    public async Task Eine_reine_Gebuehr_bleibt_bei_den_Futures_und_eine_Verguetung_zaehlt_zum_Ergebnis()
    {
        Entry("futures trade", "usd", "1000", "998.5", "\"contract\":\"pf_xbtusd\",\"fee\":1.5");
        Entry("futures trade", "xbt", "1", "0.99998", "\"contract\":\"pi_xbtusd\",\"fee\":0.00002");
        Entry("futures trade", "xbt", "1", "1.00001", "\"contract\":\"pi_xbtusd\",\"fee\":-0.00001");

        (await Import()).Should().Equal("FuturesPnL -1.5 USD", "Fee -0.00002 BTC", "FuturesPnL +0.00001 BTC");
    }

    [Fact]
    public async Task Rundungsreste_der_Kommazahlen_verschwinden()
    {
        Entry("futures trade", "xbt", "0.30000000000000004", "0.1", "\"contract\":\"pi_xbtusd\",\"fee\":0");
        (await Import()).Should().Equal("FuturesPnL -0.2 BTC");
    }

    [Fact]
    public async Task Eine_Gebuehr_in_anderer_Waehrung_bleibt_im_Ergebnis()
    {
        Entry("futures trade", "xbt", "1", "0.9", "\"contract\":\"pf_xbtusd\",\"fee\":50,\"collateral\":\"usd\"");
        (await Import()).Should().Equal("FuturesPnL -0.1 BTC");
    }

    [Fact]
    public async Task Uebrige_Arten_werden_zugeordnet()
    {
        Entry("cross-exchange transfer", "xbt", "0", "0.5");
        Entry("withdrawal", "xbt", "0.5", "0.2999", "\"fee\":0.0001");
        Entry("futures liquidation", "usd", "100", "10", "\"contract\":\"pf_ethusd\",\"fee\":1,\"liquidation_fee\":4");
        Entry("funding rate change", "usd", "10", "9.5", "\"contract\":\"pf_ethusd\",\"realized_funding\":-0.5");
        Entry("transfer", "usd", "10", "4");
        Entry("interest payment", "usd", "10", "9");
        Entry("interest payment credit", "usdc", "10", "11");
        Entry("fee credit", "xbt", "0", "0.001");
        Entry("kfee applied", "kfee", "10", "4");
        Entry("futures trade", "usd", "5", "5");

        (await Import()).Should().Equal(
            "Deposit +0.5 BTC", "Withdrawal -0.2 BTC fee-0.0001 BTC", "Liquidation -85 USD fee-5 USD", "FundingFee -0.5 USD", "~Unknown", "Fee -1 USD", "Interest +1 USDC", "Bonus +0.001 BTC",
            "~Unknown", "~Unknown");
    }

    [Fact]
    public async Task Umtausch_entsteht_aus_beiden_Seiten()
    {
        Entry("conversion", "xbt", "1", "0.9", "\"execution\":\"e1\"");
        Entry("conversion", "usd", "0", "9000", "\"execution\":\"e1\"");
        Entry("conversion", "usd", "9000", "8000", "\"execution\":\"e2\"");
        Entry("conversion", "usdt", "0", "999", "\"execution\":\"e2\"");

        (await Import()).Should().Equal("Sell +9000 USD -0.1 BTC", "Buy +999 USDT -1000 USD");
    }

    [Fact]
    public async Task Unbekanntes_und_Unklares_steht_zur_Pruefung_an_statt_zu_fehlen()
    {
        Entry("options trade", "usd", "10", "4");
        Entry("ganz neu", "xbt", "1", "2");
        Entry("conversion", "xbt", "1", "0.9", "\"execution\":\"e1\"");
        Entry("interest payment credit", "usd", "1", "2");
        Entry("deposit", "xbt", "1", "0.5");

        (await Import()).Should().Equal("?Unknown -6 USD", "?Unknown +1 BTC", "?Unknown -0.1 BTC", "?Unknown +1 USD", "?Unknown -0.5 BTC");
    }

    [Fact]
    public async Task Fehlt_einem_frischen_Umtausch_eine_Seite_kommt_er_erst_beim_naechsten_Abruf()
    {
        Entry("conversion", "xbt", "1", "0.9", "\"execution\":\"e1\"", Now.AddMinutes(-1));
        (await Import()).Should().BeEmpty();

        Entry("conversion", "usd", "0", "9000", "\"execution\":\"e1\"", Now.AddMinutes(-1));
        (await Import()).Should().Equal("Sell +9000 USD -0.1 BTC");
    }

    [Fact]
    public async Task Fehlt_ein_Kontostand_wird_die_Zeile_gemeldet_und_nie_als_0_gebucht()
    {
        _logs.Add(BundleTest.Json("""{"id":1,"booking_uid":"b1","date":"2026-01-01T00:00:00Z","info":"futures trade","asset":"usd","old_balance":null,"new_balance":5}"""));
        (await Import()).Should().NotContain(l => l.StartsWith("FuturesPnL"));
    }
}

public class KrakenFuturesSyncTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Secret = Convert.ToBase64String("erfunden"u8);

    private readonly InMemoryImportStore _importStore = new();
    private readonly InMemoryExchangeSyncStore _syncStore;
    private readonly Handler _handler = new();
    private readonly KrakenFuturesSyncService _service;

    public KrakenFuturesSyncTests()
    {
        _syncStore = new InMemoryExchangeSyncStore(_importStore);
        var clock = new FakeTimeProvider(Now);
        _service = new(_syncStore, _importStore, new ImportService([new KrakenFuturesImporter()], _importStore, clock), new FakeSecretProtector(), new Factory(_handler), clock);
    }

    private sealed class Factory(Handler handler) : IKrakenFuturesClientFactory
    {
        public IKrakenFuturesClient Create(KeyValues key) => new KrakenFuturesHttpClient(new HttpClient(handler, false) { BaseAddress = new Uri("https://futures.kraken.test") }, key, (_, _) => Task.CompletedTask);
    }

    /// <summary>Börse mit fortlaufend nummerierten Einzahlungen, die Seiten liefert und ihr Kontingent aufbrauchen kann.</summary>
    private sealed class Handler : HttpMessageHandler
    {
        public string General = "READ_ONLY", Transfer = "NO_ACCESS", Accounts = "{\"cash\":{\"balances\":{}}}";
        public int Entries, Cap = int.MaxValue, Allowed = int.MaxValue;
        public List<HttpRequestMessage> Calls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add(request);
            var uri = request.RequestUri!;
            if (uri.AbsolutePath.EndsWith("/check")) return Json($"{{\"accountUid\":\"konto-1\",\"permissions\":{{\"general\":\"{General}\",\"transfer\":\"{Transfer}\"}}}}");
            if (uri.AbsolutePath.EndsWith("/accounts")) return Json($"{{\"result\":\"success\",\"accounts\":{Accounts}}}");
            if (Allowed-- <= 0) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("limit") });
            var query = uri.Query.TrimStart('?').Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => long.Parse(p[1] == "asc" ? "0" : p[1]));
            var first = (int)Math.Max(query.GetValueOrDefault("from", 1), 1);
            var ids = Enumerable.Range(1, Entries).Where(i => i >= first && At(i).ToUnixTimeMilliseconds() >= query["since"]).Take((int)Math.Min(Cap, query["count"]));
            return Json($"{{\"logs\":[{string.Join(',', ids.Select(i => $"{{\"id\":{i},\"booking_uid\":\"b{i}\",\"date\":\"{At(i):yyyy-MM-ddTHH:mm:ssZ}\",\"info\":\"deposit\",\"asset\":\"xbt\",\"old_balance\":0,\"new_balance\":0.001}}"))}]}}");
        }

        public static DateTimeOffset At(int id) => Now.AddDays(-100).AddMinutes(id);
        private static Task<HttpResponseMessage> Json(string text) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") });
    }

    private Task<KeyCheck> Connect() => _service.ConnectAsync(_importStore.AccountId, new Dictionary<string, string> { ["apiKey"] = "mein-key", ["secret"] = Secret }, CancellationToken.None);
    private Task<ExchangeSyncResult> Sync() => _service.SyncAsync(_importStore.AccountId, CancellationToken.None);

    [Fact]
    public void Signiert_den_Pfad_ohne_den_Vorsatz_der_Handels_Schnittstelle()
    {
        KrakenFuturesHttpClient.Sign(Secret, "/derivatives/api/v3/accounts", "").Should().Be(KrakenFuturesHttpClient.Sign(Secret, "/api/v3/accounts", ""));
        KrakenFuturesHttpClient.Sign(Secret, "/api/history/v3/account-log", "count=1").Should().NotBe(KrakenFuturesHttpClient.Sign(Secret, "/api/history/v3/account-log", "count=2"));
    }

    [Theory]
    [InlineData(1500, int.MaxValue)]
    [InlineData(1500, 400)]
    public async Task Liest_alle_Seiten_auch_wenn_Kraken_weniger_liefert_als_verlangt(int entries, int cap)
    {
        (_handler.Entries, _handler.Cap) = (entries, cap);
        _handler.Accounts = $"{{\"cash\":{{\"balances\":{{\"xbt\":\"1.5\"}}}}}}";
        await Connect();

        var result = await Sync();

        result.Import.New.Should().Be(entries);
        result.BalanceMismatches.Should().BeEmpty();
        result.BalanceCheckSkipped.Should().BeNull();
    }

    [Fact]
    public async Task Ist_das_Kontingent_erschoepft_macht_der_naechste_Abruf_dort_weiter()
    {
        (_handler.Entries, _handler.Allowed) = (1500, 1);
        await Connect();

        var first = await Sync();

        first.Import.New.Should().Be(1000);
        first.BalanceCheckSkipped.Should().Contain("noch nicht alle Buchungen");
        _syncStore.AppliedMismatches.Should().BeEmpty();
        _syncStore.States.Values.SelectMany(s => s.Values).Should().Equal(Handler.At(1000));

        _handler.Allowed = int.MaxValue;
        (await Sync()).Import.New.Should().Be(500);
    }

    [Fact]
    public async Task Ist_das_Kontingent_schon_am_Anfang_erschoepft_wird_das_gesagt()
    {
        await Connect();
        _handler.Allowed = 0;
        (await FluentActions.Awaiting(Sync).Should().ThrowAsync<ExchangeSyncException>()).Which.Message.Should().Contain("zehn Minuten");
        _syncStore.States.Should().BeEmpty();
    }

    [Theory]
    [InlineData("READ_ONLY", "NO_ACCESS", 0)]
    [InlineData("FULL_ACCESS", "NO_ACCESS", 1)]
    [InlineData("READ_ONLY", "FULL_ACCESS", 1)]
    public async Task Warnt_wenn_der_Key_mehr_als_lesen_darf(string general, string transfer, int warnings)
    {
        (_handler.General, _handler.Transfer) = (general, transfer);
        var check = await Connect();
        check.Warnings.Should().HaveCount(warnings);
        check.Identifier.Should().Be("konto-1");
    }

    [Fact]
    public async Task Ohne_Leserecht_oder_mit_halbem_Private_Key_wird_nichts_gespeichert()
    {
        _handler.General = "NO_ACCESS";
        (await FluentActions.Awaiting(Connect).Should().ThrowAsync<ExchangeSyncException>()).Which.Message.Should().Contain("Read Only");

        _handler.Calls.Clear();
        await FluentActions.Awaiting(() => _service.ConnectAsync(_importStore.AccountId, new Dictionary<string, string> { ["apiKey"] = "k", ["secret"] = "kein base64!" }, CancellationToken.None))
            .Should().ThrowAsync<ExchangeSyncException>();
        _handler.Calls.Should().BeEmpty();
        _syncStore.Credentials.Should().BeEmpty();
    }

    [Fact]
    public async Task Kontostand_zaehlt_alle_Guthaben_und_nennt_offene_Ergebnisse_getrennt()
    {
        _handler.Accounts = """
            {"cash":{"balances":{"xbt":"0.1","usd":"5","kfee":"9"}},"fi_xbtusd":{"currency":"xbt","balances":{"xbt":0.2,"pi_xbtusd":100}},
             "flex":{"currencies":{"XBT":{"quantity":0.3},"USD":{"quantity":-20.5}},"totalUnrealized":-12.5}}
            """;
        await Connect();

        var standing = await _service.GetStandingAsync(_importStore.AccountId, CancellationToken.None);

        standing.Balances.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["BTC"] = 0.6m, ["USD"] = -15.5m });
        standing.OpenResults.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["USD"] = -12.5m });
    }

    [Theory]
    [InlineData("""{"flex":{"currencies":{"XBT":{"value":3}}}}""")]
    [InlineData("""{"cash":{"balances":{"xbt":"viel"}}}""")]
    [InlineData("""{"cash":{}}""")]
    public async Task Ein_unlesbarer_Kontostand_ist_ein_Fehler_und_nie_0(string accounts)
    {
        _handler.Accounts = accounts;
        await Connect();
        await FluentActions.Awaiting(() => _service.GetStandingAsync(_importStore.AccountId, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>();
    }
}
