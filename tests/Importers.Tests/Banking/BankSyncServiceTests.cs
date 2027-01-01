using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Banking;

/// <summary>Anmeldung bei Trade Republic und anderen Banken über Enable Banking. Aufbau der Antworten nach der Doku des Dienstes; alle Werte sind erfunden.</summary>
public class BankSyncServiceTests
{
    private const string App = "7b0f4a52-6b1e-4a6e-9f0c-1f2e3d4c5b6a", Landing = "https://localhost/zurueck";
    /// <summary>Das „ü“ kommt in verschlüsseltem Text nie zufällig vor.</summary>
    private const string Pem = "PEM-Schlüssel";

    /// <param name="more">Weitere Felder, jeweils mit führendem Komma.</param>
    private static string Move(string day, string amount, string direction = "CRDT", string more = "") =>
        $"{{\"booking_date\":\"{day}\",\"transaction_amount\":{{\"currency\":\"EUR\",\"amount\":\"{amount}\"}},\"credit_debit_indicator\":\"{direction}\"{more}}}";

    private sealed class MemoryMoves : IBankMoveStore
    {
        public List<BankMoveEntry> All { get; } = [];

        public Task AddAsync(Guid accountId, IReadOnlyList<BankMoveEntry> entries, CancellationToken cancellationToken)
        {
            foreach (var e in entries)
                if (!All.Any(a => a.Key == e.Key && a.Move.AccountId == accountId)) All.Add(e);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<BankMove>> AmountsAsync(Guid? accountId, DateOnly from, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BankMove>>(All.Select(e => e.Move).Where(m => m.Day >= from && (accountId is null || m.AccountId == accountId)).ToList());

        public Task<IReadOnlyList<BankMoveEntry>> ListAsync(Guid? accountId, DateOnly from, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<DateOnly?> LastDayAsync(Guid accountId, CancellationToken cancellationToken) =>
            Task.FromResult(All.Where(e => e.Move.AccountId == accountId).Select(e => (DateOnly?)e.Move.Day).Max());
    }

    /// <summary>Übersteht wie die Datenbank jeden Neustart und jedes Trennen.</summary>
    private sealed class MemoryFetches : IBankFetchStore
    {
        private readonly List<(string Key, DateTimeOffset At)> _all = [];

        public async Task<bool> TryTakeAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, bool sameFetch, CancellationToken cancellationToken)
        {
            if ((await TakenAsync(keys, now, cancellationToken)).Values.Any(t => !BankFetchLimit.Allows(t, now, sameFetch))) return false;
            _all.AddRange(keys.Select(k => (k, now)));
            return true;
        }

        public Task ExhaustAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken)
        {
            for (var i = 0; i < BankFetchLimit.PerDay; i++) _all.AddRange(keys.Select(k => (k, now)));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyDictionary<string, IReadOnlyList<DateTimeOffset>>> TakenAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<DateTimeOffset>>>(_all.Where(f => keys.Contains(f.Key)).GroupBy(f => f.Key)
                .ToDictionary(g => g.Key, IReadOnlyList<DateTimeOffset> (g) => [.. g.Select(f => f.At)]));
    }

    private sealed class MemoryKeys : IServiceKeyStore
    {
        public Dictionary<string, string> All { get; } = [];
        public Task<IReadOnlySet<string>> NamesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlySet<string>>(All.Keys.ToHashSet());
        public Task<string?> EncryptedAsync(string name, CancellationToken cancellationToken) => Task.FromResult(All.GetValueOrDefault(name));
        public Task SaveAsync(string name, string? encrypted, DateTimeOffset at, CancellationToken cancellationToken)
        {
            if (encrypted is null) All.Remove(name); else All[name] = encrypted;
            return Task.CompletedTask;
        }
    }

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
            ["/accounts/u-1/transactions"] = $"{{\"transactions\":[{Move("2026-12-02", "5.00")},{Move("2026-12-20", "7.50", "DBIT")}],\"continuation_key\":\"weiter\"}}",
        };
        public Dictionary<string, Exception> Errors { get; } = [];
        /// <summary>So oft wurde nach dem Kontostand und neu nach Umsätzen gefragt; Folgeseiten gehören zum selben Abruf.</summary>
        public int Asked(string what) => Calls.Count(c => c.StartsWith("/accounts/u-1/" + what, StringComparison.Ordinal) && !c.Contains("continuation_key"));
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
            if (Errors.TryGetValue(name, out var error) || Errors.TryGetValue(path, out error)) throw error;
            var text = path.Contains("continuation_key=weiter") ? $"{{\"transactions\":[{Move("2026-12-24", "9.99", "DBIT")}]}}" : Answers[name];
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
    private readonly MemoryMoves _moves = new();
    private readonly MemoryFetches _fetches = new();
    private readonly MemoryKeys _keys = new();
    private readonly InMemoryImportStore _imports = new();
    private readonly InMemoryExchangeSyncStore _store;
    private readonly BankSyncService _service;

    public BankSyncServiceTests()
    {
        _store = new(_imports);
        _service = Service();
    }

    /// <summary>Wie nach einem Neustart der App.</summary>
    private BankSyncService Service(bool ownReturn = false) => new(_store, _imports, new FakeSecretProtector(), _keys, _bank, _moves, _fetches, new BankReturnPage(ownReturn), _clock);

    private async Task<bool> Sync()
    {
        try
        {
            await Service().SyncAsync(_imports.AccountId, default);
            return true;
        }
        catch (Exception ex) when (ex is ExchangeSyncException or HttpRequestException)
        {
            return false;
        }
    }

    private async Task<string?> Start(BankKey? key, string bank = "TradeRepublic") => (await _service.StartAsync(_imports.AccountId, key, bank, default)).Url;

    private async Task Connect(string bank = "TradeRepublic")
    {
        await Start(new BankKey(App, Pem), bank);
        await _service.ConfirmAsync(_imports.AccountId, $"{Landing}?state={_bank.Auth.GetProperty("state").GetString()}&code=abc%2B1", default);
    }

    private async Task<string> Fails(Func<Task> action) => (await action.Should().ThrowAsync<ExchangeSyncException>()).Which.Message;

    [Theory]
    // Der Dienst streicht Konten, die dort nicht verknüpft sind, und schickt ohne Fehler eine leere Liste.
    [InlineData("[]", "Link accounts")]
    // Ein Konto ohne Kennung lässt sich nicht abfragen; Verknüpfen hülfe dann nicht.
    [InlineData("[{\"uid\":null,\"identification_hash\":\"h\"}]", "weder Guthaben noch Umsätze")]
    public async Task Kommt_kein_Konto_an_nennt_die_Meldung_den_wahren_Grund(string accounts, string expected)
    {
        await _service.StartAsync(_imports.AccountId, new BankKey(App, Pem), "Trade Republic", default);
        var state = _bank.Auth.GetProperty("state").GetString();
        _bank.Answers["/sessions"] = $"{{\"session_id\":\"s-1\",\"accounts\":{accounts}}}";
        (await _service.Invoking(s => s.ConfirmAsync(_imports.AccountId, $"{Landing}?state={state}&code=c", default)).Should().ThrowAsync<ExchangeSyncException>())
            .Which.Message.Should().Contain(expected).And.Contain("Trade Republic");
        (await _service.StatusAsync(_imports.AccountId, default)).Should().Match<BankStatus>(s => !s.Configured && !s.Waiting && s.KeyKnown && s.Unlinked == (accounts == "[]"), "verbraucht ist nur diese Anmeldung, der Schlüssel bleibt");
        await Start(null);
        (await _service.StatusAsync(_imports.AccountId, default)).Should().Match<BankStatus>(s => s.Waiting && !s.Unlinked);
    }

    [Fact]
    public async Task Nach_der_Bank_findet_die_App_das_Konto_selbst_auch_wenn_mehrere_warten()
    {
        await Start(new BankKey(App, Pem));
        var first = _bank.Auth.GetProperty("state").GetString();
        var other = Guid.NewGuid();
        _imports.OtherAccounts.Add(other);
        (await _service.StartAsync(other, null, "ING", default)).Url.Should().NotBeNull();
        var second = _bank.Auth.GetProperty("state").GetString();
        second.Should().NotBe(first, "jede Anmeldung hat ihre eigene Kennung");

        (await _service.ReturnAsync($"{Landing}?state={second}&code=b", default)).Should().Be(new BankReturn(other, "ING", BankOutcome.Connected, null));
        (await _service.ReturnAsync($"{Landing}?state={first}&code=a", default)).Should().Be(new BankReturn(_imports.AccountId, "Trade Republic", BankOutcome.Connected, null));
        (await _service.StatusAsync(other, default)).Should().Match<BankStatus>(s => s.Configured && s.Bank == "ING");
        (await _service.StatusAsync(_imports.AccountId, default)).Should().Match<BankStatus>(s => s.Configured && s.Bank == "Trade Republic");
        (await Fails(() => _service.ReturnAsync($"{Landing}?state={first}&code=a", default))).Should().Contain("neu");
    }

    [Fact]
    public async Task Klappt_die_Anmeldung_nicht_nennt_die_Rueckkehr_Konto_und_Grund()
    {
        await Start(new BankKey(App, Pem));
        var state = _bank.Auth.GetProperty("state").GetString();
        (await _service.ReturnAsync($"{Landing}?state={state}&error=access_denied", default)).Should().Match<BankReturn>(r => r.AccountId == _imports.AccountId && r.Outcome == BankOutcome.Cancelled);
        await Start(null);
        _bank.Answers["/sessions"] = "{\"session_id\":\"s-1\",\"accounts\":[]}";
        (await _service.ReturnAsync($"{Landing}?state={_bank.Auth.GetProperty("state").GetString()}&code=c", default)).Should().Match<BankReturn>(r => r.AccountId == _imports.AccountId && r.Outcome == BankOutcome.Unlinked && r.Bank == "Trade Republic");
    }

    [Theory]
    [InlineData(false, false, Landing)]
    [InlineData(true, true, Landing)]
    // Eine Weiterleitung auf eigener Adresse geht vor: Dort warnt kein Browser.
    [InlineData(true, true, "https://beispiel.example/zurueck/", "https://beispiel.example/", Landing)]
    [InlineData(false, true, "https://beispiel.example/zurueck.html", Landing)]
    [InlineData(true, false, "https://beispiel.example/")]
    [InlineData(true, true, Landing, "https://beispiel.example/")]
    public async Task Die_App_waehlt_die_Adresse_die_zu_ihr_zurueckfuehrt(bool ownReturn, bool returns, string expected, params string[] more)
    {
        _bank.Answers["/application"] = $"{{\"environment\":\"PRODUCTION\",\"active\":true,\"redirect_urls\":{JsonSerializer.Serialize(more.Append(expected))}}}";
        var start = await Service(ownReturn).StartAsync(_imports.AccountId, new BankKey(App, Pem), "ING", default);
        start.Returns.Should().Be(returns);
        _bank.Auth.GetProperty("redirect_url").GetString().Should().Be(expected);
    }

    [Fact]
    public async Task Der_Schluessel_bleibt_nach_Abbruch_und_Trennen_hinterlegt()
    {
        await Start(new BankKey(App, Pem));
        await _service.RemoveAsync(_imports.AccountId, default);
        (await _service.StatusAsync(_imports.AccountId, default)).Should().Match<BankStatus>(s => !s.Waiting && s.KeyKnown);
        (await Start(null)).Should().StartWith("https://");
        _bank.Keys[^1].Should().Be(new BankKey(App, Pem));
        _keys.All.Values.Should().NotContain(v => v.Contains(App) || v.Contains(Pem));
    }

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
        (stored.EncryptedApiKey + stored.EncryptedSecret).Should().NotContain(App).And.NotContain(Pem);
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
    public async Task Passt_der_Name_auf_mehrere_Banken_waehlt_der_Nutzer()
    {
        _bank.Answers["/aspsps"] = "{\"aspsps\":[{\"name\":\"Sparkasse Süd\"},{\"name\":\"ING\"},{\"name\":\"Sparkasse Nord\"}]}";
        var several = await _service.StartAsync(_imports.AccountId, new BankKey(App, Pem), "Sparkasse", default);
        several.Should().BeEquivalentTo(new BankStart(null, ["Sparkasse Nord", "Sparkasse Süd"]), o => o.WithStrictOrdering());
        _store.Setups.Should().BeEmpty("geraten wird nie");
        _bank.Calls.Should().NotContain("/auth");

        (await _service.StartAsync(_imports.AccountId, new BankKey(App, Pem), "Andere Bank", default)).Banks.Should().HaveCount(3, "ein unbekannter Name führt zur ganzen Liste");
        (await Fails(() => Start(new BankKey(App, Pem)))).Should().Contain("Trade Republic");

        await Connect("Sparkasse Süd");
        _bank.Auth.GetProperty("aspsp").GetProperty("name").GetString().Should().Be("Sparkasse Süd");
        (await _service.StatusAsync(_imports.AccountId, default)).Bank.Should().Be("Sparkasse Süd");
    }

    [Fact]
    public async Task Der_Schluessel_eines_Kontos_gilt_auch_fuer_das_naechste()
    {
        (await _service.StatusAsync(_imports.AccountId, default)).KeyKnown.Should().BeFalse();
        await Connect();
        var first = _store.Credentials[_imports.AccountId];
        _store.Credentials.Clear();
        var other = Guid.NewGuid();
        _store.Credentials[other] = new ExchangeCredential
        {
            AccountId = other, Provider = first.Provider, CreatedAtUtc = first.CreatedAtUtc, EncryptedApiKey = first.EncryptedApiKey, EncryptedSecret = first.EncryptedSecret, EncryptedPassphrase = first.EncryptedPassphrase,
        };

        (await _service.StatusAsync(_imports.AccountId, default)).Should().BeEquivalentTo(new { Configured = false, KeyKnown = true });
        (await Start(null, "ING")).Should().StartWith("https://");
        _bank.Keys[^1].Should().Be(new BankKey(App, Pem));
    }

    [Fact]
    public async Task Umsaetze_einer_Bank_zaehlen_einmal_und_Vorgemerktes_nie()
    {
        _bank.Answers["/sessions"] = "{\"session_id\":\"s\",\"accounts\":[{\"uid\":\"u-1\",\"identification_hash\":\"h1\",\"cash_account_type\":\"CACC\",\"account_id\":{\"iban\":\"DE00123\"}},{\"uid\":\"kredit\",\"cash_account_type\":\"LOAN\"}]}";
        const string shop = ",\"status\":\"BOOK\",\"creditor\":{\"name\":\"Laden\"},\"creditor_account\":{\"iban\":\"DE00999\"},\"remittance_information\":[\"Einkauf \",\"Nr. 7\"],\"bank_transaction_code\":{\"description\":\"Kartenzahlung\"}";
        _bank.Answers["/accounts/u-1/transactions"] = $"{{\"transactions\":[{Move("2026-12-20", "3.00", "DBIT", shop)},{Move("2026-12-20", "3.00", "DBIT")},{Move("2026-12-21", "50.00", more: ",\"entry_reference\":\"r1\"")},{Move("2026-12-22", "8.00", "DBIT", ",\"status\":\"PDNG\"")}]}}";
        await Connect("ING");
        await _service.SyncAsync(_imports.AccountId, default);

        _bank.Calls[^1].Should().Be("/accounts/u-1/transactions?strategy=longest", "kurz nach der Anmeldung gibt es am meisten");
        _bank.Calls.Should().NotContain(c => c.Contains("kredit"));
        _moves.All.Select(m => m.Move.Amount).Should().Equal(-3m, -3m, 50m);
        _moves.All[0].Details.Should().Be(new BankMoveDetails("Laden", "Einkauf Nr. 7", "DE00999", "DE00123", "Kartenzahlung"));

        _clock.Advance(BankFetchLimit.Pause);
        await _service.SyncAsync(_imports.AccountId, default);
        _bank.Calls[^1].Should().Be("/accounts/u-1/transactions?date_from=2026-12-07", "Banken tragen Umsätze nach");
        _moves.All.Should().HaveCount(3);
        _imports.Transactions.Should().BeEmpty("eine Kartenzahlung ist nichts für die Steuer");
    }

    [Fact]
    public async Task Gibt_die_Bank_nicht_alles_heraus_reichen_neunzig_Tage()
    {
        await Connect("ING");
        _bank.Errors["/accounts/u-1/transactions?strategy=longest"] = new BankApiException("WRONG_TRANSACTIONS_PERIOD", "Zeitraum nicht erlaubt.");
        await _service.SyncAsync(_imports.AccountId, default);
        _bank.Calls.Should().Contain("/accounts/u-1/transactions?date_from=2026-09-29");
        _moves.All.Should().HaveCount(3);
        // Der zweite Versuch gehört zum selben Abruf, zählt aber mit: Nach zwei weiteren ist für diesen Tag Schluss.
        for (var i = 0; i < 2; i++)
        {
            _clock.Advance(BankFetchLimit.Pause);
            (await Sync()).Should().BeTrue();
        }

        _clock.Advance(BankFetchLimit.Pause);
        (await Sync()).Should().BeFalse();
        (await _service.RestsUntilAsync(_imports.AccountId, default)).Should().Be(_clock.GetUtcNow().AddHours(1));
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
        await Start(new BankKey(App, Pem));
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
        (await Fails(() => Start(new BankKey(App, Pem)))).Should().Contain(expected);
        _store.Setups.Should().BeEmpty();
    }

    [Fact]
    public async Task Nur_eine_sichere_Webadresse_darf_im_Browser_landen()
    {
        _bank.Answers["/auth"] = "{\"url\":\"javascript:alert(1)\"}";
        (await Fails(() => Start(new BankKey(App, Pem)))).Should().Contain("Anmeldeseite");
        (await Fails(() => Start(new BankKey("datei", Pem)))).Should().Contain(".pem");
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
        _bank.Keys[^1].Should().Be(new BankKey(App, Pem));
        (await _service.StatusAsync(_imports.AccountId, default)).Should().BeEquivalentTo(new { Configured = true, Waiting = true });
        await _service.CancelAsync(_imports.AccountId, default);
        (await _service.StatusAsync(_imports.AccountId, default)).Should().BeEquivalentTo(new { Configured = true, Waiting = false }, "abgebrochen ist nur die neue Anmeldung");
    }

    [Fact]
    public async Task Zwischen_zwei_Abrufen_liegen_auf_jedem_Weg_acht_Stunden()
    {
        await Connect();
        _moves.All.Add(new("alt", new(_imports.AccountId, new(2026, 12, 1), 1m, "EUR"), new(null, null, null, null, null)));
        // Drei Tage lang alle zehn Minuten: Knopf, Neustart, Netzfehler, Trennen und Neuverbinden durcheinander.
        var asked = new List<DateTimeOffset>();
        for (var i = 0; i < 3 * 144; i++, _clock.Advance(TimeSpan.FromMinutes(10)))
        {
            if (i % 5 == 1) _bank.Errors["/accounts/u-1/balances"] = new HttpRequestException("kein Netz");
            else _bank.Errors.Clear();
            if (i % 7 == 0) await _service.RemoveAsync(_imports.AccountId, default);
            if (i % 7 == 0 || i % 11 == 0) await Connect();
            var before = _bank.Asked("balances");
            await Sync();
            for (var n = before; n < _bank.Asked("balances"); n++) asked.Add(_clock.GetUtcNow());
        }

        asked.Count.Should().BeInRange(8, 9, "erlaubte Abrufe sollen auch stattfinden");
        asked.Zip(asked.Skip(1), (a, b) => b - a).Should().OnlyContain(gap => gap >= TimeSpan.FromHours(8));
        asked.Should().OnlyContain(t => asked.Count(o => o >= t && o < t.AddHours(24)) <= 4);
        _bank.Asked("transactions").Should().BeLessThanOrEqualTo(asked.Count);
    }

    [Fact]
    public async Task Ein_Fehlversuch_zaehlt_auch_wenn_die_App_dabei_abstuerzt()
    {
        await Connect();
        _bank.Errors["/accounts/u-1/balances"] = new HttpRequestException("kein Netz");
        (await Sync()).Should().BeFalse();
        (await _service.StatusAsync(_imports.AccountId, default)).NextFetchAtUtc.Should().Be(_clock.GetUtcNow().AddHours(8));
        _store.Credentials[_imports.AccountId].LastSyncAtUtc.Should().Be(_clock.GetUtcNow(), "sonst fragte die App alle fünf Minuten erneut");
    }

    [Fact]
    public async Task Vor_Ablauf_von_acht_Stunden_nennt_die_App_die_naechste_Uhrzeit_und_fragt_nicht()
    {
        await Connect();
        (await Sync()).Should().BeTrue();
        var (calls, next) = (_bank.Calls.Count, new DateTimeOffset(2026, 12, 27, 20, 0, 0, TimeSpan.Zero));

        // Der Abruf war um 12 Uhr UTC, also 13 Uhr in Deutschland.
        _clock.SetUtcNow(next.AddSeconds(-1));
        (await Fails(() => _service.SyncAsync(_imports.AccountId, default))).Should().Contain("acht Stunden").And.Contain("27.12., 21:00 Uhr");
        _bank.Calls.Should().HaveCount(calls);
        (await _service.StatusAsync(_imports.AccountId, default)).Should().BeEquivalentTo(new { NextFetchAtUtc = next, Error = (string?)null });
        (await _service.RestsUntilAsync(_imports.AccountId, default)).Should().Be(next);

        _clock.SetUtcNow(next);
        (await _service.RestsUntilAsync(_imports.AccountId, default)).Should().BeNull();
        (await Sync()).Should().BeTrue();
    }

    [Fact]
    public async Task Dasselbe_Bankkonto_zweimal_verbunden_teilt_sich_die_Abrufe()
    {
        _bank.Answers["/sessions"] = _bank.Answers["/sessions"].Replace("\"uid\":\"u-1\"", "\"uid\":\"u-1\",\"identification_hash\":\"h-1\"");
        await Connect();
        var second = Guid.NewGuid();
        var stored = _store.Credentials[_imports.AccountId];
        _store.Credentials[second] = new()
        {
            AccountId = second, Provider = stored.Provider, CreatedAtUtc = stored.CreatedAtUtc, EncryptedApiKey = stored.EncryptedApiKey, EncryptedSecret = stored.EncryptedSecret, EncryptedPassphrase = stored.EncryptedPassphrase,
        };
        await _service.SyncAsync(second, default);
        _clock.Advance(TimeSpan.FromHours(7));
        (await Fails(() => _service.SyncAsync(second, default))).Should().Contain("acht Stunden");
        (await Sync()).Should().BeFalse();
        (await _service.StatusAsync(_imports.AccountId, default)).NextFetchAtUtc.Should().Be(_clock.GetUtcNow().AddHours(1));
    }

    [Fact]
    public async Task Ein_zweiter_Anstoss_in_derselben_Minute_kostet_keinen_Abruf()
    {
        await Connect();
        for (var i = 0; i < 3; i++) (await Sync()).Should().BeTrue();
        _bank.Asked("balances").Should().Be(1);
    }

    [Fact]
    public async Task Nach_dem_Erneuern_gilt_der_letzte_Kontostand_weiter()
    {
        await Connect();
        (await Sync()).Should().BeTrue();
        _clock.Advance(TimeSpan.FromHours(1));
        await Connect();
        (await _service.GetBalancesAsync(_imports.AccountId, default)).Should().ContainKey("EUR");
        (await _service.StatusAsync(_imports.AccountId, default)).NextFetchAtUtc.Should().Be(_clock.GetUtcNow().AddHours(7));
    }

    [Fact]
    public async Task Tageslimit_wird_verstaendlich_gemeldet_und_Entfernen_beendet_die_Freigabe()
    {
        await Connect();
        _bank.Errors["/accounts/u-1/balances"] = new BankApiException("ASPSP_RATE_LIMIT_EXCEEDED", "Für heute sind keine weiteren Abrufe erlaubt.");
        (await Fails(() => _service.SyncAsync(_imports.AccountId, default))).Should().Contain("Für heute");
        _store.Credentials[_imports.AccountId].LastSyncAtUtc.Should().Be(_clock.GetUtcNow(), "der nächste Versuch wartet");
        // Sagt die Bank selbst, dass Schluss ist, fragt die App an diesem Tag gar nicht mehr.
        _bank.Errors.Clear();
        var calls = _bank.Calls.Count;
        _clock.Advance(TimeSpan.FromHours(24));
        (await Fails(() => _service.SyncAsync(_imports.AccountId, default))).Should().Contain("28.12., 14:00 Uhr");
        _bank.Calls.Should().HaveCount(calls);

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
        var real = new BankSyncService(_store, _imports, new FakeSecretProtector(), _keys, new RealClients(http, _clock), _moves, _fetches, new BankReturnPage(false), _clock);
        (await Fails(() => real.StartAsync(_imports.AccountId, new BankKey(App, "kein Schlüssel"), "Trade Republic", default))).Should().Contain(".pem");
    }

    private sealed class RealClients(HttpClient http, TimeProvider clock) : IBankClientFactory
    {
        public IBankClient Create(BankKey key) => new BankHttpClient(http, key, clock);
    }
}
