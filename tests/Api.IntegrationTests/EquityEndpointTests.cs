using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Application.Market;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Aktien-Check von der Quelle bis zur Schnittstelle, mit nachgestellten Antworten statt Internet.</summary>
public sealed class EquityEndpointTests : IAsyncLifetime
{
    private const string Contact = "leser@beispiel.example";
    /// <summary>Jedes Mal neu: Läuft die Testreihe über Mitternacht, gilt sonst noch gestern.</summary>
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeWeb _web = new();
    private readonly FakeAi _ai = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class FakeWeb : HttpMessageHandler
    {
        public List<(string Host, string Path, string Agent)> Requests { get; } = [];
        public bool Refuse { get; set; }
        public decimal ContractPrice { get; set; } = 100;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!;
            var agent = request.Headers.UserAgent.ToString() is { Length: > 0 } a ? a : string.Join(' ', request.Headers.TryGetValues("User-Agent", out var raw) ? raw : []);
            lock (Requests) Requests.Add((url.Host, url.AbsolutePath, agent));
            var sec = url.Host.EndsWith("sec.gov", StringComparison.Ordinal);
            if (sec && Refuse) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
            var body = (url.Host, url.AbsolutePath) switch
            {
                ("www.sec.gov", "/files/company_tickers.json") => """{"0":{"cik_str":77,"ticker":"MSTR","title":"MUSTER CORP"},"1":{"cik_str":78,"ticker":"LEER","title":"Leer Inc"}}""",
                ("data.sec.gov", "/api/xbrl/companyfacts/CIK0000000077.json") => Facts(),
                ("data.sec.gov", "/submissions/CIK0000000077.json") => Filings(),
                ("www.sec.gov", "/Archives/edgar/data/77/000000000426000004/form4.xml") => $"<ownershipDocument><issuer><issuerCik>0000000077</issuerCik></issuer><reportingOwner><reportingOwnerId><rptOwnerCik>9</rptOwnerCik><rptOwnerName>Muster Erika</rptOwnerName></reportingOwnerId><reportingOwnerRelationship><isDirector>1</isDirector></reportingOwnerRelationship></reportingOwner><nonDerivativeTable><nonDerivativeTransaction><transactionDate><value>{Today.AddDays(-9):yyyy-MM-dd}</value></transactionDate><transactionCoding><transactionCode>P</transactionCode></transactionCoding><transactionAmounts><transactionShares><value>100</value></transactionShares><transactionPricePerShare><value>99.5</value></transactionPricePerShare></transactionAmounts></nonDerivativeTransaction></nonDerivativeTable></ownershipDocument>",
                ("www.okx.com", "/api/v5/public/instruments") => """{"code":"0","data":[{"instId":"MSTR-USDT-SWAP","instCategory":"3","settleCcy":"USDT","ctValCcy":"MSTR"},{"instId":"LEER-USDT-SWAP","instCategory":"4","settleCcy":"USDT","ctValCcy":"LEER"}]}""",
                ("www.okx.com", _) when url.Query.Contains("MSTR", StringComparison.Ordinal) && (url.Query.Contains("limit=300", StringComparison.Ordinal) || !url.Query.Contains("after", StringComparison.Ordinal)) => Candles(),
                ("www.okx.com", _) => """{"code":"0","data":[]}""",
                _ => null,
            };
            return Task.FromResult(body is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new(HttpStatusCode.OK) { Content = new StringContent(body) });
        }

        private string Candles() => $"{{\"code\":\"0\",\"data\":[{string.Join(',', Enumerable.Range(0, 100).Select(i => $"[\"{new DateTimeOffset(Today.AddDays(-i).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeMilliseconds()}\",\"1\",\"1\",\"1\",\"{(ContractPrice + i % 2).ToString(CultureInfo.InvariantCulture)}\",\"5\",\"5\",\"5\",\"{(i > 0 ? 1 : 0)}\"]"))}]}}";

        /// <summary>Alle 91 Tage Geschäftszahlen, dazu ein Bericht am Tag danach, eine lesbare und eine kaputte Meldung über eigene Geschäfte.</summary>
        private static string Filings()
        {
            var rows = Enumerable.Range(0, 8).SelectMany(q => new[] { (Form: "10-Q", Day: Today.AddDays(-29 - 91 * q), Items: "", Doc: "q.htm"), (Form: "8-K", Day: Today.AddDays(-30 - 91 * q), Items: "2.02,9.01", Doc: "e.htm") })
                .Prepend(("4", Today.AddDays(-5), "", "xslF345X05/kaputt.xml")).Prepend(("4", Today.AddDays(-7), "", "xslF345X05/form4.xml")).ToArray();
            string Column(Func<(string Form, DateOnly Day, string Items, string Doc), string> of) => string.Join(',', rows.Select(r => $"\"{of(r)}\""));
            var n = 4;
            return $"{{\"cik\":\"77\",\"filings\":{{\"recent\":{{\"accessionNumber\":[{Column(_ => $"0000000004-26-{n++:D6}")}],\"filingDate\":[{Column(r => r.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))}],\"form\":[{Column(r => r.Form)}],\"items\":[{Column(r => r.Items)}],\"primaryDocument\":[{Column(r => r.Doc)}]}}}}}}";
        }

        private static string Facts()
        {
            string Rows(decimal start) => string.Join(',', Enumerable.Range(2021, 5).Select(y => $"{{\"start\":\"{y}-01-01\",\"end\":\"{y}-12-31\",\"val\":{(start + (y - 2021) * start / 10).ToString(CultureInfo.InvariantCulture)},\"form\":\"10-K\",\"filed\":\"{y + 1}-02-01\"}}"));
            return $"{{\"cik\":77,\"entityName\":\"MUSTER CORP\",\"facts\":{{\"dei\":{{\"EntityCommonStockSharesOutstanding\":{{\"units\":{{\"shares\":[{{\"end\":\"2026-01-20\",\"val\":10,\"form\":\"10-K\",\"filed\":\"2026-02-01\"}}]}}}}}},\"us-gaap\":{{\"Revenues\":{{\"units\":{{\"USD\":[{Rows(500)}]}}}},\"NetIncomeLoss\":{{\"units\":{{\"USD\":[{Rows(50)}]}}}}}}}}}}";
        }
    }

    /// <summary>Antwortet, statt einen kostenpflichtigen Dienst zu fragen, und merkt sich, was gesendet würde.</summary>
    private sealed class FakeAi : IAiAnalyst
    {
        public AiQuestion? Asked { get; private set; }
        public string Id => "probe";
        public string Name => "Probe";
        public string? Reject(string apiKey) => null;
        public Task<IReadOnlyList<AiModel>> ModelsAsync(string apiKey, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<AiModel>>([new("m", "M")]);

        public Task<AiReply> AskAsync(AiQuestion question, CancellationToken cancellationToken)
        {
            Asked = question;
            var json = JsonSerializer.Serialize(new
            {
                summary = "Neuer Auftrag.", ranges = new[] { 7, 14, 30, 60, 90 }.Select(days => new { days, low = -1.0, middle = 0.2, high = 1.4, reason = "r" }), factors = new[] { new { topic = "position", effect = "good", term = "long", text = "x", url = "" } },
                moves = Array.Empty<object>(), noise = new[] { "Ein Kursziel." }, signals = Array.Empty<object>(), risks = new[] { "r" }, events = Array.Empty<object>(), validUntil = "", validReason = "",
            });
            return Task.FromResult(new AiReply(json, "m", new(1, 1, 1), null, [], []));
        }
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            foreach (var name in KryptoSteuer.Api.Bitcoin.BitcoinSourceExtensions.ClientNames.Concat(KryptoSteuer.Api.Market.MarketSourceExtensions.ClientNames).Append(KryptoSteuer.Api.Prices.EcbRatesClient.HttpClientName))
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => _web);
            services.AddSingleton<IAiAnalyst>(_ai);
        }));
        _client = _factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IFundReportStore>().SaveAsync(new("acwi", Today.AddDays(-3),
        [
            new("MSTR", "MUSTER CORP", "Information Technology", "United States", 3, 100), new("LEER", "LEER INC", "Energy", "United States", 1, 20),
            new("FERN", "FERNOST LTD", "Industrials", "Japan", 0.5m, 10),
        ]), CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<IFundReportStore>().SaveAsync(new("ivv", Today.AddDays(-3), [new("MSTR", "MUSTER CORP", "Information Technology", "United States", 5, 100), new("LEER", "LEER INC", "Energy", "United States", 1, 20)]), CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>().SaveAsync(MarketIds.UsdPerEur, [new(Today, 1.25m)], CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private Task<JsonElement> Sheet(string id) => _client.GetFromJsonAsync<JsonElement>($"/api/equities/{id}");
    private Task<HttpResponseMessage> Save(string? contact) => _client.PutAsJsonAsync("/api/equities/contact", new { contact });
    private static JsonElement Question(JsonElement sheet, string id) => sheet.GetProperty("check").GetProperty("questions").EnumerateArray().Single(q => q.GetProperty("id").GetString() == id);

    [Fact]
    public async Task Ohne_Kontaktangabe_fragt_die_App_die_SEC_nie()
    {
        var list = await _client.GetFromJsonAsync<JsonElement>("/api/equities?q=must");
        list.GetProperty("total").GetInt32().Should().Be(3);
        list.GetProperty("sec").GetProperty("hasContact").GetBoolean().Should().BeFalse();
        var card = list.GetProperty("items")[0];
        (card.GetProperty("id").GetString(), card.GetProperty("priceEur").GetDecimal()).Should().Be(("muster", 80m));

        var sheet = await Sheet("muster");
        sheet.GetProperty("state").GetString().Should().Be("NoContact");
        Question(sheet, "Growth").GetProperty("missing").GetString().Should().Be("NoNumbers");
        Question(sheet, "Calm").GetProperty("position").GetDouble().Should().BeInRange(0, 100);
        _web.Requests.Should().NotContain(r => r.Host.EndsWith("sec.gov", StringComparison.Ordinal));
        (await _client.GetAsync("/api/equities/gibt-es-nicht")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Charts_nennen_den_Grund_wenn_es_keinen_gibt()
    {
        async Task<string> Gap(string path) => (await _client.GetFromJsonAsync<JsonElement>($"/api/charts/asset/{path}")).GetProperty("gap").GetString()!;
        (await Gap("equities/muster/1d")).Should().Be("TooFew");
        (await Gap("equities/leer/1d")).Should().Be("NoContract", "das Kürzel meint dort keine Aktie");
        (await Gap("equities/fernost-japan/1d")).Should().Be("NoContract");
        (await Gap("stocks/dax")).Should().Be("NoContract");
        foreach (var path in new[] { "asset/equities/gibt-es-nicht/1d", "asset/stocks/gold/1d", "asset/coins/BTC/1d", "asset/stocks/us/5m", "study/coins2" })
            (await _client.GetAsync($"/api/charts/{path}")).StatusCode.Should().Be(HttpStatusCode.NotFound, path);
        (await _client.GetFromJsonAsync<JsonElement>("/api/charts/study/equities")).GetProperty("coins").GetArrayLength().Should().BeGreaterThan(20);
    }

    [Fact]
    public async Task Ein_Kontrakt_mit_fremdem_Kurs_ergibt_keinen_Chart()
    {
        _web.ContractPrice = 40;
        (await _client.GetFromJsonAsync<JsonElement>("/api/charts/asset/equities/muster/1d")).GetProperty("gap").GetString().Should().Be("Mismatch");
    }

    [Fact]
    public async Task Mit_Kontaktangabe_kommen_die_Zahlen_und_die_Angabe_geht_nur_an_die_SEC()
    {
        (await Save(Contact)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var sheet = await Sheet("muster");

        sheet.GetProperty("state").GetString().Should().Be("Ready");
        sheet.GetProperty("cik").GetInt32().Should().Be(77);
        sheet.GetProperty("numbers").GetProperty("years").GetArrayLength().Should().Be(5);
        sheet.GetProperty("check").GetProperty("marketCapUsd").GetDecimal().Should().Be(1000);
        Question(sheet, "Growth").GetProperty("position").GetDouble().Should().BeInRange(50, 80);
        sheet.GetRawText().Should().NotContain(Contact);

        await Sheet("muster");
        _web.Requests.Count(r => r.Path.Contains("companyfacts", StringComparison.Ordinal)).Should().Be(1, "der Stand gilt einen Tag");
        _web.Requests.Where(r => r.Agent.Contains(Contact, StringComparison.Ordinal)).Select(r => r.Host).Distinct().Should().BeEquivalentTo("www.sec.gov", "data.sec.gov");
        using var scope = _factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<Application.Secrets.IServiceKeyStore>().EncryptedAsync("sec-contact", CancellationToken.None)).Should().NotBeNullOrEmpty().And.NotContain("beispiel");

        (await Sheet("leer")).GetProperty("state").GetString().Should().Be("NotListed", "die SEC hat dazu keine Zahlen");
        (await Sheet("fernost-japan")).GetProperty("state").GetString().Should().Be("NotListed");

        (await _client.DeleteAsync("/api/equities/contact")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Sheet("muster")).GetProperty("state").GetString().Should().Be("NoContact");
    }

    [Fact]
    public async Task Quartalstermine_und_Kaeufe_der_Fuehrung_kommen_aus_den_Meldungen_und_jede_wird_nur_einmal_gelesen()
    {
        var sheet = await Sheet("muster");
        sheet.GetProperty("forecast").GetProperty("ranges").GetArrayLength().Should().Be(4, "die Kursspanne braucht keine Kontaktangabe");
        (sheet.GetProperty("eventsState").GetString(), sheet.GetProperty("results").ValueKind).Should().Be(("NoContact", JsonValueKind.Null));

        await Save(Contact);
        sheet = await Sheet("muster");
        for (var i = 0; i < 20 && sheet.GetProperty("eventsState").GetString() == "Loading"; i++)
        {
            await Task.Delay(250);
            sheet = await Sheet("muster");
        }

        var results = sheet.GetProperty("results");
        results.GetProperty("last").GetDateTime().Should().Be(Today.AddDays(-30).ToDateTime(TimeOnly.MinValue));
        results.GetProperty("next").GetDateTime().Should().BeCloseTo(Today.AddDays(61).ToDateTime(TimeOnly.MinValue), TimeSpan.FromDays(1));
        var insider = sheet.GetProperty("insider");
        (insider.GetProperty("buyers").GetInt32(), insider.GetProperty("boughtUsd").GetDecimal(), insider.GetProperty("skipped").GetInt32()).Should().Be((1, 9950m, 1));
        sheet.GetRawText().Should().NotContain("Erika");

        using var scope = _factory.Services.CreateScope();
        var known = JsonSerializer.Deserialize<CompanyEvents>((await scope.ServiceProvider.GetRequiredService<IEquityStore>().LoadAsync("sec-events:77", CancellationToken.None))!.Value.Json);
        await scope.ServiceProvider.GetRequiredService<ISecSource>().EventsAsync(77, known, CancellationToken.None);
        _web.Requests.Count(r => r.Path.EndsWith("form4.xml", StringComparison.Ordinal)).Should().Be(1);
    }

    /// <summary>Liest einmal den alten Stand und kommt damit erst zurück, wenn der Abruf dahinter fertig ist.</summary>
    private sealed class LateStore(IEquityStore inner, LateStore.Moment moment) : IEquityStore
    {
        public sealed class Moment { public int Reads; public TaskCompletionSource Saved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously); }

        public async Task<(DateTimeOffset AtUtc, string Json)?> LoadAsync(string key, CancellationToken cancellationToken)
        {
            var known = await inner.LoadAsync(key, cancellationToken);
            if (key != "sec-events:77" || Interlocked.Increment(ref moment.Reads) != 2 || known is not null) return known;
            await moment.Saved.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            await Task.Delay(300, cancellationToken);
            return known;
        }

        public async Task SaveAsync(string key, string json, DateTimeOffset atUtc, CancellationToken cancellationToken)
        {
            if (key == "sec-events:77") await WaitForReader(cancellationToken);
            await inner.SaveAsync(key, json, atUtc, cancellationToken);
            if (key == "sec-events:77") moment.Saved.TrySetResult();
        }

        // Gespeichert wird erst, wenn der alte Stand gelesen ist; sonst gäbe es den Moment nicht.
        private async Task WaitForReader(CancellationToken cancellationToken)
        {
            for (var i = 0; i < 200 && Volatile.Read(ref moment.Reads) < 2; i++) await Task.Delay(50, cancellationToken);
        }

        public Task SaveDayAsync(DateOnly day, IReadOnlyDictionary<string, decimal> closes, DateTimeOffset atUtc, CancellationToken cancellationToken) => inner.SaveDayAsync(day, closes, atUtc, cancellationToken);
        public Task<IReadOnlyList<SeriesPoint>> ClosesAsync(string id, CancellationToken cancellationToken) => inner.ClosesAsync(id, cancellationToken);
    }

    [Fact]
    public async Task Wird_der_Abruf_genau_beim_Antworten_fertig_fragt_die_Seite_nach_statt_nicht_gelistet_zu_melden()
    {
        await Save(Contact);
        var moment = new LateStore.Moment();
        await using var factory = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddScoped<IEquityStore>(sp => new LateStore(ActivatorUtilities.CreateInstance<KryptoSteuer.Infrastructure.Persistence.EfEquityStore>(sp), moment))));

        var sheet = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/equities/muster");

        moment.Saved.Task.IsCompletedSuccessfully.Should().BeTrue();
        (sheet.GetProperty("eventsState").GetString(), sheet.GetProperty("refreshing").GetBoolean()).Should().Be(("Loading", true));
    }

    [Fact]
    public async Task Abgelehnte_und_unbrauchbare_Angaben_werden_nicht_gespeichert()
    {
        foreach (var bad in new[] { null, "", "kein Name", "a@b", "a@b.example\r\nX: y" })
            (await Save(bad)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _web.Requests.Should().BeEmpty();

        _web.Refuse = true;
        var refused = await Save(Contact);
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("abgelehnt");
        (await _client.GetFromJsonAsync<JsonElement>("/api/equities")).GetProperty("sec").GetProperty("hasContact").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Ein_Kontrakt_mit_anderem_Kurs_zaehlt_nicht_dann_gelten_die_eigenen_Aufzeichnungen()
    {
        _web.ContractPrice = 250;
        Question(await Sheet("muster"), "Calm").GetProperty("missing").GetString().Should().Be("NoPrices");

        using (var scope = _factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IEquityStore>();
            for (var i = 100; i > 0; i--) await store.SaveDayAsync(Today.AddDays(-i), new Dictionary<string, decimal> { ["muster"] = 100 + i % 2, ["leer"] = 5 }, DateTimeOffset.UtcNow, CancellationToken.None);
            (await store.ClosesAsync("muster", CancellationToken.None)).Should().HaveCount(100).And.BeInAscendingOrder(p => p.Day);
            (await store.ClosesAsync("fehlt", CancellationToken.None)).Should().BeEmpty();
        }

        Question(await Sheet("muster"), "Calm").GetProperty("position").ValueKind.Should().Be(JsonValueKind.Number);
    }

    [Fact]
    public async Task Die_Aktie_wird_mit_dem_Gesamtmarkt_und_der_Technologie_verglichen()
    {
        (await Sheet("muster")).GetProperty("influence").ValueKind.Should().Be(JsonValueKind.Null, "ohne Vergleich gibt es keine Aussage");
        _web.ContractPrice = 250;
        using (var scope = _factory.Services.CreateScope())
        {
            var (store, series) = (scope.ServiceProvider.GetRequiredService<IEquityStore>(), scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>());
            var (market, tech) = (new List<SeriesPoint>(), new List<SeriesPoint>());
            for (var i = 200; i > 0; i--)
            {
                var (day, m, t) = (Today.AddDays(-i), 100m + i * 7 % 5, 100m + i * 3 % 4);
                await store.SaveDayAsync(day, new Dictionary<string, decimal> { ["muster"] = m, ["fernost-japan"] = m }, DateTimeOffset.UtcNow, CancellationToken.None);
                if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                market.Add(new(day, m));
                tech.Add(new(day, t));
            }

            await series.SaveAsync(MarketIds.LargeCapEtf, market, CancellationToken.None);
            await series.SaveAsync(MarketIds.TechEtf, tech, CancellationToken.None);
        }

        var influence = (await Sheet("muster")).GetProperty("influence");
        influence.GetProperty("market").GetDouble().Should().BeApproximately(100, 0.1, "die erfundene Aktie folgt genau dem Markt");
        influence.GetProperty("beta").GetDouble().Should().BeApproximately(1, 0.01);
        (await Sheet("fernost-japan")).GetProperty("influence").ValueKind.Should().Be(JsonValueKind.Null, "der S&P 500 ist nicht ihr Heimatmarkt");
    }

    [Fact]
    public async Task Eine_KI_prueft_eine_einzelne_Aktie_und_ihre_Korrektur_steht_neben_der_Spanne_der_App()
    {
        (await _client.PutAsJsonAsync("/api/ai/probe/key", new { key = "test" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var plain = await Sheet("muster");
        plain.GetProperty("ai").ValueKind.Should().Be(JsonValueKind.Null);
        var shown = plain.GetProperty("forecast").GetProperty("ranges").EnumerateArray().Select(r => r.GetProperty("days").GetInt32()).ToArray();

        foreach (var unknown in new[] { "?kind=equities&id=gibt-es-nicht", "?kind=equities", "?kind=stocks&id=muster" }) (await _client.GetAsync("/api/ai" + unknown)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.PostAsJsonAsync("/api/ai/analyses", new { provider = "probe", posts = true, kind = "equities", id = "muster" })).StatusCode.Should().Be(HttpStatusCode.Accepted);
        JsonElement view;
        do
        {
            await Task.Delay(50);
            view = await _client.GetFromJsonAsync<JsonElement>("/api/ai?kind=equities&id=muster");
        }
        while (view.GetProperty("running").GetBoolean());

        view.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null, view.GetRawText());
        view.GetProperty("posts").ValueKind.Should().Be(JsonValueKind.Null);
        var report = view.GetProperty("analyses")[0].GetProperty("report");
        report.GetProperty("ranges").EnumerateArray().Select(r => r.GetProperty("days").GetInt32()).Should().BeSubsetOf(shown).And.NotBeEmpty();
        report.GetProperty("noise")[0].GetString().Should().Be("Ein Kursziel.");
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai?kind=equities&id=leer")).GetProperty("analyses").GetArrayLength().Should().Be(0);
        var input = await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=probe&posts=true&kind=equities&id=muster");
        (_ai.Asked!.Input, _ai.Asked.Instructions).Should().Be((input.GetProperty("input").GetString()!, input.GetProperty("instructions").GetString()!), "gezeigt wird genau, was hinausgeht");
        (await _client.GetAsync("/api/ai/input?provider=probe&posts=true&kind=equities&id=leer")).StatusCode.Should().Be(HttpStatusCode.NoContent, "ohne Kurse gibt es nichts zu prüfen");

        var blended = await Sheet("muster");
        blended.GetProperty("forecast").GetRawText().Should().Be(plain.GetProperty("forecast").GetRawText(), "die Rechnung der App bleibt daneben stehen");
        blended.GetProperty("ai").GetProperty("state").GetString().Should().Be("Active");
        blended.GetProperty("ai").GetProperty("stock").GetArrayLength().Should().Be(report.GetProperty("ranges").GetArrayLength());
    }

    [Fact]
    public async Task Eine_alte_Firmenliste_wird_im_Hintergrund_erneuert()
    {
        await Save(Contact);
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IEquityStore>();
        var old = (await store.LoadAsync("sec-list", CancellationToken.None))!.Value;
        await store.SaveAsync("sec-list", old.Json, DateTimeOffset.UtcNow.AddDays(-8), CancellationToken.None);
        // Wie nach einem Neustart: Die Liste kommt aus der Datenbank.
        var sec = ActivatorUtilities.CreateInstance<KryptoSteuer.Api.Equities.SecClient>(_factory.Services);

        (await sec.DirectoryAsync(CancellationToken.None))!.Count.Should().Be(2);
        for (var i = 0; i < 50 && (await store.LoadAsync("sec-list", CancellationToken.None))!.Value.AtUtc < DateTimeOffset.UtcNow.AddDays(-1); i++) await Task.Delay(100);
        (await store.LoadAsync("sec-list", CancellationToken.None))!.Value.AtUtc.Should().BeAfter(DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task Bei_einer_Stoerung_bleibt_der_letzte_Stand_und_die_Seite_nennt_sie()
    {
        await Save(Contact);
        _web.Refuse = true;
        var sheet = await Sheet("muster");

        sheet.GetProperty("state").GetString().Should().Be("Unreachable");
        sheet.GetProperty("sec").GetProperty("error").GetString().Should().Contain("lehnt");
    }
}
