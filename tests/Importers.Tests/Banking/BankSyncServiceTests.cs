using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Banking;

/// <summary>Anmeldung bei Trade Republic über Enable Banking. Aufbau der Antworten nach der Doku des Dienstes; alle Werte sind erfunden.</summary>
public class BankSyncServiceTests
{
    private const string App = "7b0f4a52-6b1e-4a6e-9f0c-1f2e3d4c5b6a", Landing = "https://localhost/zurueck";

    private sealed class FakeBank : IBankClient, IBankClientFactory
    {
        public List<string> Calls { get; } = [];
        public List<BankKey> Keys { get; } = [];
        public Dictionary<string, string> Answers { get; } = new()
        {
            ["/application"] = $"{{\"name\":\"Meine App\",\"environment\":\"PRODUCTION\",\"active\":true,\"redirect_urls\":[\"{Landing}\"]}}",
            ["/aspsps"] = "{\"aspsps\":[{\"name\":\"ING\",\"country\":\"DE\"},{\"name\":\"Trade Republic\",\"country\":\"DE\",\"maximum_consent_validity\":7776000}]}",
            ["/auth"] = "{\"url\":\"https://auth.enablebanking.com/ais/start?sessionid=1\"}",
            ["/sessions"] = "{\"session_id\":\"s-1\",\"accounts\":[{\"uid\":\"u-1\",\"account_id\":{\"iban\":\"DE00123\"}}],\"access\":{\"valid_until\":\"2027-03-01T00:00:00Z\"}}",
            ["/accounts/u-1/balances"] = "{\"balances\":[{\"balance_type\":\"CLAV\",\"balance_amount\":{\"currency\":\"EUR\",\"amount\":\"90.10\"}},{\"balance_type\":\"ITBD\",\"balance_amount\":{\"currency\":\"EUR\",\"amount\":\"100.25\"}}]}",
            ["/accounts/u-1/transactions"] = "{\"transactions\":[{\"booking_date\":\"2026-12-02\"},{\"booking_date\":\"2026-12-20\"}],\"continuation_key\":\"weiter\"}",
        };
        public Dictionary<string, BankApiException> Errors { get; } = [];
        public JsonElement Auth;

        public IBankClient Create(BankKey key)
        {
            Keys.Add(key);
            return this;
        }

        private JsonElement Answer(string path)
        {
            Calls.Add(path);
            var name = path.Split('?')[0];
            if (Errors.TryGetValue(name, out var error)) throw error;
            var text = path.Contains("continuation_key=weiter") ? "{\"transactions\":[{\"booking_date\":\"2026-12-24\"}]}" : Answers[name];
            return JsonDocument.Parse(text).RootElement.Clone();
        }

        public Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken) => Task.FromResult(Answer(path));

        public Task<JsonElement> PostAsync(string path, object body, CancellationToken cancellationToken)
        {
            if (path == "/auth") Auth = JsonSerializer.SerializeToElement(body);
            return Task.FromResult(Answer(path));
        }

        public Task DeleteAsync(string path, CancellationToken cancellationToken)
        {
            Calls.Add("DELETE " + path);
            return Task.CompletedTask;
        }
    }

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeBank _bank = new();
    private readonly InMemoryImportStore _imports = new();
    private readonly InMemoryExchangeSyncStore _store;
    private readonly BankSyncService _service;

    public BankSyncServiceTests()
    {
        _store = new(_imports);
        _service = new(_store, _imports, new FakeSecretProtector(), _bank, _clock);
    }

    private Task<string> Start(BankKey? key) => _service.StartAsync(_imports.AccountId, key, default);

    private async Task Connect()
    {
        await Start(new BankKey(App, "PEM"));
        await _service.ConfirmAsync(_imports.AccountId, $"{Landing}?state={_bank.Auth.GetProperty("state").GetString()}&code=abc%2B1", default);
    }

    private async Task<string> Fails(Func<Task> action) => (await action.Should().ThrowAsync<ExchangeSyncException>()).Which.Message;

    [Fact]
    public async Task Anmeldung_fuehrt_auf_die_Seite_der_Bank_und_speichert_nichts_im_Klartext()
    {
        (await Start(new BankKey($" {App} ", " PEM\n"))).Should().StartWith("https://auth.enablebanking.com/");

        _bank.Auth.GetProperty("redirect_url").GetString().Should().Be(Landing);
        _bank.Auth.GetProperty("aspsp").GetProperty("name").GetString().Should().Be("Trade Republic");
        DateTimeOffset.Parse(_bank.Auth.GetProperty("access").GetProperty("valid_until").GetString()!).Should().Be(_clock.GetUtcNow().AddDays(90).AddHours(-1), "länger erlaubt die Bank nicht");
        var status = await _service.StatusAsync(_imports.AccountId, default);
        (status.Configured, status.Waiting).Should().Be((false, true));
        _store.Credentials.Should().BeEmpty("vor der Bestätigung gibt es nichts abzurufen");
        var stored = _store.Setups[_imports.AccountId];
        (stored.EncryptedApiKey + stored.EncryptedSecret).Should().NotContain(App).And.NotContain("PEM");
    }

    [Fact]
    public async Task Nach_der_Bestaetigung_kommen_Kontostand_und_Hinweis_auf_neuere_Bewegungen()
    {
        _imports.Transactions.Add(new Transaction { Type = TransactionType.Deposit, TimestampUtc = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero), AccountId = _imports.AccountId, Source = "test", Legs = [] });
        await Connect();
        await _service.SyncAsync(_imports.AccountId, default);

        (await _service.GetBalancesAsync(_imports.AccountId, default)).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["EUR"] = 100.25m }, "gebucht und verfügbar sind dasselbe Geld");
        (await _service.BalancesStoredAtAsync(_imports.AccountId, default)).Should().Be(_clock.GetUtcNow());
        var status = await _service.StatusAsync(_imports.AccountId, default);
        status.Should().BeEquivalentTo(new { Configured = true, Waiting = false, ValidUntil = new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero), Error = (string?)null });
        // Der 20.12. kann noch die Buchung vom 18.12. sein, der 24.12. nicht mehr.
        (status.NewerCount, status.NewestOn).Should().Be((1, new DateOnly(2026, 12, 24)));
        _bank.Calls.Should().Contain("/accounts/u-1/transactions?date_from=2026-09-29&continuation_key=weiter");
        _store.Identifiers[_imports.AccountId].Should().Be("IBAN DE00123");
        _store.Setups.Should().BeEmpty();
        _imports.Transactions.Should().ContainSingle("ohne Art der Buchung wird nichts importiert");
    }

    [Fact]
    public async Task Ohne_Buchungen_in_der_App_fehlt_der_ganze_Export_und_nicht_nur_Neues()
    {
        await Connect();
        await _service.SyncAsync(_imports.AccountId, default);
        (await _service.StatusAsync(_imports.AccountId, default)).NewerCount.Should().Be(0);
    }

    [Fact]
    public async Task Falsche_Adressen_werden_erklaert_und_veraendern_nichts()
    {
        await Start(new BankKey(App, "PEM"));
        (await Fails(() => _service.ConfirmAsync(_imports.AccountId, Landing, default))).Should().Contain("code=");
        (await Fails(() => _service.ConfirmAsync(_imports.AccountId, $"{Landing}?code=1&state=fremd", default))).Should().Contain("anderen Anmeldung");
        (await Fails(() => _service.ConfirmAsync(_imports.AccountId, $"{Landing}?error=access_denied&state=x", default))).Should().Contain("abgebrochen");
        _store.Credentials.Should().BeEmpty();
        _bank.Calls.Should().NotContain("/sessions");
    }

    [Theory]
    [InlineData("{\"environment\":\"SANDBOX\",\"active\":true,\"redirect_urls\":[\"https://a.de\"]}", "Sandbox")]
    [InlineData("{\"environment\":\"PRODUCTION\",\"active\":false,\"redirect_urls\":[\"https://a.de\"]}", "freigeschaltet")]
    [InlineData("{\"environment\":\"PRODUCTION\",\"active\":true,\"redirect_urls\":[]}", "Rücksprung")]
    public async Task Unfertige_Anwendungen_nennen_den_naechsten_Schritt(string app, string expected)
    {
        _bank.Answers["/application"] = app;
        (await Fails(() => Start(new BankKey(App, "PEM")))).Should().Contain(expected);
        _store.Setups.Should().BeEmpty();
    }

    [Fact]
    public async Task Nur_eine_sichere_Webadresse_darf_im_Browser_landen()
    {
        _bank.Answers["/auth"] = "{\"url\":\"javascript:alert(1)\"}";
        (await Fails(() => Start(new BankKey(App, "PEM")))).Should().Contain("Anmeldeseite");
        (await Fails(() => Start(new BankKey("datei", "PEM")))).Should().Contain(".pem");
    }

    [Fact]
    public async Task Abgelaufene_Freigabe_laesst_sich_mit_dem_gespeicherten_Schluessel_erneuern()
    {
        await Connect();
        await _service.SyncAsync(_imports.AccountId, default);
        _clock.SetUtcNow(new(2027, 3, 1, 1, 0, 0, TimeSpan.Zero));
        var calls = _bank.Calls.Count;

        (await Fails(() => _service.SyncAsync(_imports.AccountId, default))).Should().Contain("erneuern");
        _bank.Calls.Should().HaveCount(calls);
        (await _service.StatusAsync(_imports.AccountId, default)).Error.Should().Contain("erneuern");
        (await _service.GetBalancesAsync(_imports.AccountId, default)).Should().ContainKey("EUR", "der letzte Stand bleibt mit seinem Datum sichtbar");

        await Start(null);
        _bank.Keys[^1].Should().Be(new BankKey(App, "PEM"));
        (await _service.StatusAsync(_imports.AccountId, default)).Should().BeEquivalentTo(new { Configured = true, Waiting = true });
    }

    [Fact]
    public async Task Tageslimit_wird_verstaendlich_gemeldet_und_Entfernen_beendet_die_Freigabe()
    {
        await Connect();
        _bank.Errors["/accounts/u-1/balances"] = new("ASPSP_RATE_LIMIT_EXCEEDED", "Für heute sind keine weiteren Abrufe erlaubt.");
        (await Fails(() => _service.SyncAsync(_imports.AccountId, default))).Should().Contain("Für heute");
        _store.Credentials[_imports.AccountId].LastSyncAtUtc.Should().Be(_clock.GetUtcNow(), "der nächste Versuch wartet");

        (await _service.RemoveAsync(_imports.AccountId, default)).Should().BeTrue();
        _bank.Calls[^1].Should().Be("DELETE /sessions/s-1");
        (await _service.RemoveAsync(_imports.AccountId, default)).Should().BeFalse();
    }

    private sealed class Reply(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Seen { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    [Fact]
    public async Task Jede_Anfrage_traegt_ein_unterschriebenes_kurzlebiges_Token()
    {
        using var rsa = RSA.Create(2048);
        var reply = new Reply(HttpStatusCode.OK, "{\"ok\":true}");
        using var http = new HttpClient(reply) { BaseAddress = new Uri("https://bank.test") };
        await new BankHttpClient(http, new BankKey(App, rsa.ExportPkcs8PrivateKeyPem()), _clock).GetAsync("/application", default);

        var parts = reply.Seen!.Headers.Authorization!.Parameter!.Split('.');
        static byte[] Bytes(string s) => Convert.FromBase64String(s.Replace('-', '+').Replace('_', '/').PadRight((s.Length + 3) / 4 * 4, '='));
        JsonDocument.Parse(Bytes(parts[0])).RootElement.GetProperty("kid").GetString().Should().Be(App);
        var body = JsonDocument.Parse(Bytes(parts[1])).RootElement;
        body.GetProperty("aud").GetString().Should().Be("api.enablebanking.com");
        (body.GetProperty("exp").GetInt64() - body.GetProperty("iat").GetInt64()).Should().Be(300);
        rsa.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Bytes(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).Should().BeTrue();
    }

    [Fact]
    public async Task Fehler_des_Dienstes_nennen_nie_dessen_eigene_Meldung()
    {
        using var rsa = RSA.Create(2048);
        using var http = new HttpClient(new Reply(HttpStatusCode.Unauthorized, "{\"message\":\"geheim DE00123\",\"error\":\"EXPIRED_SESSION\"}")) { BaseAddress = new Uri("https://bank.test") };
        var client = new BankHttpClient(http, new BankKey(App, rsa.ExportPkcs8PrivateKeyPem()), _clock);
        var error = (await client.Invoking(c => c.GetAsync("/x", default)).Should().ThrowAsync<BankApiException>()).Which;
        error.SessionEnded.Should().BeTrue();
        error.Message.Should().Contain("erneuern").And.NotContain("DE00123");
    }

    [Fact]
    public async Task Eine_unlesbare_Schluesseldatei_wird_erklaert()
    {
        using var http = new HttpClient(new Reply(HttpStatusCode.OK, "{}")) { BaseAddress = new Uri("https://bank.test") };
        var real = new BankSyncService(_store, _imports, new FakeSecretProtector(), new RealClients(http, _clock), _clock);
        (await Fails(() => real.StartAsync(_imports.AccountId, new BankKey(App, "kein Schlüssel"), default))).Should().Contain(".pem");
    }

    private sealed class RealClients(HttpClient http, TimeProvider clock) : IBankClientFactory
    {
        public IBankClient Create(BankKey key) => new BankHttpClient(http, key, clock);
    }
}
