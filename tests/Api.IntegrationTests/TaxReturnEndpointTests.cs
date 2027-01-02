using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Steuerprofile (Stammdaten nur verschlüsselt) und Steuererklärung mit ELSTER-Zeilen. Alle Personen- und Kontodaten sind erfunden.</summary>
public sealed class TaxReturnEndpointTests : IAsyncLifetime
{
    private const string TaxId = "86095742719";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private ApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private static object Person(string first = "Alex", string taxId = TaxId, object? accountIds = null) => new
    {
        kind = "Person",
        accountIds,
        data = new
        {
            firstName = first, lastName = "Muster", birthDate = "1990-05-17", taxId, taxNumber = "123/456/78901", taxOffice = "Musterstadt", street = "Musterweg",
            houseNumber = "1", postalCode = "12345", city = "Musterstadt", state = "BY", religion = "VD", maritalStatus = "single", iban = "DE89 3704 0044 0532 0130 00",
        },
    };

    private async Task<JsonElement> Json(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, body);
        return JsonDocument.Parse(body).RootElement;
    }

    private async Task<Guid> CreateProfile(object body) =>
        (await Json(await _client.PostAsJsonAsync("/api/tax-profiles", body), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private async Task<Guid> CreateReturn(Guid profileId, int year = 2025) =>
        (await Json(await _client.PostAsJsonAsync("/api/tax-returns", new { profileId, year }), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    /// <summary>Kauf und Verkauf innerhalb der Haltefrist mit 2.000 EUR Gewinn abzüglich 10 EUR Gebühren.</summary>
    private async Task<Guid> ImportTrades(string name)
    {
        var id = (await Json(await _client.PostAsJsonAsync("/api/accounts", new { name, type = "Exchange", platform = "Generic", country = "DE" }), HttpStatusCode.Created))
            .GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(
            "id,timestamp,type,asset,amount,counter_asset,counter_amount,fee_asset,fee\n" +
            $"{name}-1,2025-01-10T09:00:00Z,buy,BTC,0.1,EUR,3000,,\n{name}-2,2025-03-05T09:00:00Z,sell,EUR,5000,BTC,0.1,EUR,10\n")), "file", $"{name}.csv");
        form.Add(new StringContent(id.ToString()), "accountId");
        var import = await Json(await _client.PostAsync("/api/imports", form), HttpStatusCode.Created);
        await Json(await _client.PostAsync($"/api/imports/{import.GetProperty("id").GetGuid()}/commit", null));
        return id;
    }

    private static string? Line(JsonElement view, string form, string line) => view.GetProperty("forms").EnumerateArray()
        .Where(f => f.GetProperty("name").GetString() == form).SelectMany(f => f.GetProperty("lines").EnumerateArray())
        .Where(l => l.GetProperty("line").GetString() == line).Select(l => l.GetProperty("copy").GetString()).FirstOrDefault();

    [Fact]
    public async Task Stammdaten_liegen_nur_verschluesselt_in_der_Datenbank_und_gekuerzt_auf_der_Karte()
    {
        var id = await CreateProfile(Person());

        var overview = await _client.GetStringAsync("/api/tax-profiles");
        overview.Should().Contain("•••• 719").And.NotContain(TaxId).And.NotContain("DE8937");
        var detail = await _client.GetFromJsonAsync<JsonElement>($"/api/tax-profiles/{id}");
        detail.GetProperty("data").GetProperty("taxId").GetString().Should().Be(TaxId);

        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("select p::text from \"TaxProfiles\" p", connection);
        var row = (string)(await command.ExecuteScalarAsync())!;
        row.Should().NotContain(TaxId).And.NotContain("Musterweg").And.NotContain("DE8937");
    }

    [Fact]
    public async Task Falsche_Steuer_ID_wird_abgelehnt()
    {
        var response = await _client.PostAsJsonAsync("/api/tax-profiles", Person(taxId: "86095742718"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Steuer-ID").And.NotContain("86095742718");
    }

    [Fact]
    public async Task Steuererklaerung_mit_vorausgewaehlten_Bereichen_Zeilen_und_Schaetzung()
    {
        await ImportTrades("Börse A");
        var id = await CreateReturn(await CreateProfile(Person()));

        var view = await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}");
        view.GetProperty("areas").EnumerateArray().Where(a => a.GetProperty("selected").GetBoolean()).Select(a => a.GetProperty("area").GetString())
            .Should().Equal("CryptoSpot", "Employment", "Expenses");
        view.GetProperty("estimate").ValueKind.Should().Be(JsonValueKind.Null);
        Line(view, "Anlage SO", "48").Should().Be("5000");
        Line(view, "Anlage SO", "58").Should().Be("1990");

        view = await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", new
        {
            areas = new[] { "CryptoSpot", "Employment" }, inputs = new { grossWage = 40000, wageTax = 4300.55, commuteKilometres = 30, commuteDays = 200 },
        }));
        view.GetProperty("estimate").GetProperty("refund").GetDecimal().Should().NotBe(0m);
        view.GetProperty("benefits").EnumerateArray().Select(b => b.GetProperty("title").GetString()).Should().Contain("Werbungskosten über dem Pauschbetrag");
        view.GetProperty("deadline").GetProperty("likelyMandatory").GetBoolean().Should().BeTrue();
        view.GetProperty("deadline").GetProperty("mandatory").GetString().Should().Be("2026-07-31");

        var pdf = await _client.GetByteArrayAsync($"/api/tax-returns/{id}/pdf");
        Encoding.ASCII.GetString(pdf, 0, 4).Should().Be("%PDF");
        var filing = (await Json(await _client.PostAsync($"/api/tax-returns/{id}/documents", null))).GetProperty("id").GetGuid();
        (await _client.GetAsync($"/api/tax/filings/{filing}/zip")).StatusCode.Should().Be(HttpStatusCode.OK);
        // Ein unveränderter Krypto-Report wird wiederverwendet, statt einen zweiten anzulegen.
        (await Json(await _client.PostAsync($"/api/tax-returns/{id}/documents", null))).GetProperty("id").GetGuid().Should().Be(filing);
        (await _client.GetFromJsonAsync<JsonElement>("/api/tax/filings")).GetArrayLength().Should().Be(1);

        view = await Json(await _client.PostAsJsonAsync($"/api/tax-returns/{id}/submitted", new { submitted = true }));
        view.GetProperty("submittedAtUtc").ValueKind.Should().Be(JsonValueKind.String);
        view.GetProperty("filingId").GetGuid().Should().Be(filing);

        (await _client.DeleteAsync($"/api/tax/filings/{filing}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}")).GetProperty("filingId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private sealed class Sender : KryptoSteuer.Application.TaxReturns.IReturnSender
    {
        public int Sent { get; private set; }
        public string? Blocker => null;

        public Task<KryptoSteuer.Application.TaxReturns.SendReceipt> SendAsync(KryptoSteuer.Application.TaxReturns.TaxReturnView view, CancellationToken cancellationToken)
        {
            Sent++;
            return Task.FromResult(new KryptoSteuer.Application.TaxReturns.SendReceipt(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero), "erfunden-1"));
        }
    }

    [Fact]
    public async Task Direkt_senden_ist_gesperrt_und_nennt_den_Grund()
    {
        var id = await CreateReturn(await CreateProfile(Person()));
        var direct = (await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}")).GetProperty("direct");
        direct.GetProperty("available").GetBoolean().Should().BeFalse();
        direct.GetProperty("reason").GetString().Should().Contain("Hersteller-ID");
        (await Json(await _client.PostAsync($"/api/tax-returns/{id}/send", null), HttpStatusCode.Conflict)).GetProperty("detail").GetString().Should().Contain("Hersteller-ID");
        (await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}")).GetProperty("submittedAtUtc").ValueKind.Should().Be(JsonValueKind.Null);
        (await _client.PostAsync($"/api/tax-returns/{Guid.NewGuid()}/send", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Mit_Zulassung_sendet_die_App_nur_Vollstaendiges_und_nie_zweimal()
    {
        var sender = new Sender();
        await using var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<KryptoSteuer.Application.TaxReturns.IReturnSender>(sender)));
        var client = app.CreateClient();
        var id = await CreateReturn(await CreateProfile(Person()));
        await Json(await client.PostAsync($"/api/tax-returns/{id}/send", null), HttpStatusCode.BadRequest);
        sender.Sent.Should().Be(0, "ohne Lohn fehlt noch etwas");

        var ready = await Json(await client.PutAsJsonAsync($"/api/tax-returns/{id}", new { areas = new[] { "Employment" }, inputs = new { grossWage = 40000, wageTax = 4300, solidarityTax = 0, churchTax = 0 } }));
        ready.GetProperty("checks").EnumerateArray().Where(c => c.GetProperty("severity").GetString() == "Error").Should().BeEmpty();
        var view = await Json(await client.PostAsync($"/api/tax-returns/{id}/send", null));
        view.GetProperty("direct").GetProperty("receipt").GetProperty("ticket").GetString().Should().Be("erfunden-1");
        view.GetProperty("submittedAtUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero));

        await Json(await client.PostAsync($"/api/tax-returns/{id}/send", null), HttpStatusCode.Conflict);
        await Json(await client.PostAsJsonAsync($"/api/tax-returns/{id}/submitted", new { submitted = false }), HttpStatusCode.Conflict);
        sender.Sent.Should().Be(1);
    }

    [Fact]
    public async Task Antworten_der_gefuehrten_Fragen_bleiben_gespeichert_und_nennen_was_offen_ist()
    {
        var id = await CreateReturn(await CreateProfile(Person()));
        var view = await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", new
        {
            areas = new[] { "Employment", "Expenses" },
            inputs = new
            {
                grossWage = 40000, wageTax = 4300, homeOfficeDays = 50, otherIncomeKinds = new[] { "Rental", "Minijob" }, progress = 40,
                answers = new Dictionary<string, string> { ["donations"] = "no", ["medical"] = "later" },
            },
        }));

        view.GetProperty("inputs").GetProperty("answers").GetProperty("donations").GetString().Should().Be("no");
        view.GetProperty("work").GetProperty("total").GetDecimal().Should().Be(300m);
        view.GetProperty("work").GetProperty("allowance").GetDecimal().Should().Be(1230m);
        var checks = view.GetProperty("checks").EnumerateArray().Select(c => (Text: c.GetProperty("text").GetString()!, Question: c.GetProperty("question").GetString())).ToList();
        checks.Should().Contain(c => c.Text.Contains("Vermietung") && c.Text.Contains("Anlage V") && c.Question == "income");
        checks.Should().Contain(c => c.Text.Contains("für später") && c.Question == "medical");
        checks.Should().NotContain(c => c.Text.Contains("Minijob"));
        // Was mit Nein beantwortet ist, wird nicht noch einmal vorgeschlagen.
        view.GetProperty("ideas").EnumerateArray().Select(i => i.GetString()).Should().NotContain(i => i!.Contains("Spenden"));

        var card = (await _client.GetFromJsonAsync<JsonElement>("/api/tax-profiles")).GetProperty("profiles")[0].GetProperty("returns")[0];
        card.GetProperty("progress").GetInt32().Should().Be(40);
    }

    [Theory]
    [InlineData("""{"answers":{"donations":"vielleicht"}}""")]
    [InlineData("""{"progress":140}""")]
    public async Task Unbekannte_Antworten_werden_abgelehnt(string inputs)
    {
        var id = await CreateReturn(await CreateProfile(Person()));
        var response = await _client.PutAsync($"/api/tax-returns/{id}", new StringContent($$"""{"areas":["Employment"],"inputs":{{inputs}}}""", Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Kinder_und_Rente_zaehlen_mit_und_unklare_Angaben_werden_genannt()
    {
        var profile = await CreateProfile(new { kind = "Person", data = new { firstName = "Kim", lastName = "Muster", maritalStatus = "single" } });
        var id = await CreateReturn(profile);
        async Task<JsonElement> Save(object inputs) => await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", new { areas = new[] { "Employment", "Expenses" }, inputs }));
        static string[] Asked(JsonElement view) => view.GetProperty("checks").EnumerateArray().Where(c => c.GetProperty("question").ValueKind == JsonValueKind.String).Select(c => c.GetProperty("question").GetString()!).ToArray();

        var child = new { name = "Mia", birthDate = "2018-05-04", taxId = "86095742719", otherParent = "Elsewhere", childcare = 2000m };
        var view = await Save(new { grossWage = 120000m, wageTax = 34000m, children = new[] { child }, singleParent = true });
        var estimate = view.GetProperty("estimate");
        estimate.GetProperty("childAllowances").GetDecimal().Should().Be(4800m);
        view.GetProperty("benefits").EnumerateArray().Select(b => b.GetProperty("title").GetString()).Should().Contain(["Kinderfreibetrag", "Alleinerziehend", "Betreuung und Schulgeld"]);
        view.GetProperty("inputs").GetProperty("children")[0].GetProperty("name").GetString().Should().Be("Mia");
        Asked(view).Should().NotContain("children");

        view = await Save(new { grossWage = 40000m, children = new object[] { new { name = "Ben", birthDate = "2001-05-04", otherParent = "Elsewhere" }, new { name = "Lea", otherParent = "Spouse" }, new { name = " Ida ", birthDate = "2019-05-04", taxId = "123 456", otherParent = "Elsewhere" } }, otherIncomeKinds = new[] { "Pension" } });
        view.GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("text").GetString()).Should().Contain(t => t!.Contains("Steuer-ID von Ida stimmt nicht"), "eine halb getippte Nummer hält das Speichern nicht auf");
        Asked(view).Should().Contain(["children", "pension"]);
        view.GetProperty("estimate").GetProperty("childAllowances").GetDecimal().Should().Be(0m);

        view = await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", new { areas = new[] { "Expenses" }, inputs = new { otherIncomeKinds = new[] { "Pension" }, pensionGross = 30000m, pensionStartYear = 2020, transferPayments = 100m } }));
        view.GetProperty("estimate").GetProperty("taxableIncome").GetDecimal().Should().Be(23862m); // 30.000 · 80 % − 102 − 36
        view.GetProperty("deadline").GetProperty("likelyMandatory").GetBoolean().Should().BeTrue();
        Asked(view).Should().NotContain("pension");
    }

    [Theory]
    [InlineData("""{ "careGrade": 1 }""")]
    [InlineData("""{ "disabilityGrade": 10 }""")]
    [InlineData("""{ "pensionStartYear": 19 }""")]
    [InlineData("""{ "children": [{ "name": "Mia", "childcare": -5 }] }""")]
    public async Task Unmoegliche_Angaben_zu_Familie_und_Rente_werden_abgelehnt(string inputs)
    {
        var id = await CreateReturn(await CreateProfile(new { kind = "Person", data = new { firstName = "Kim" } }));
        var body = new StringContent($$"""{ "areas": ["Expenses"], "inputs": {{inputs}} }""", System.Text.Encoding.UTF8, "application/json");
        (await _client.PutAsync($"/api/tax-returns/{id}", body)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Jedes_Profil_rechnet_nur_mit_seinen_Konten()
    {
        var a = await ImportTrades("Börse A");
        await ImportTrades("Börse B");
        var first = await CreateProfile(Person(accountIds: new[] { a }));
        // Ein einziges Profil: das nicht zugeordnete Konto zählt mit.
        var id = await CreateReturn(first);
        Line(await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}"), "Anlage SO", "59").Should().Be("1990");

        var second = await CreateProfile(Person("Kim", "12345678903"));
        var view = await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}");
        Line(view, "Anlage SO", "58").Should().Be("1990");
        Line(view, "Anlage SO", "59").Should().BeNull();
        view.GetProperty("checks").EnumerateArray().Should().Contain(c => c.GetProperty("text").GetString()!.Contains("zu keinem Profil"));
        (await _client.GetFromJsonAsync<JsonElement>("/api/tax-profiles")).GetProperty("unassignedAccounts").GetArrayLength().Should().Be(1);

        // Die Unterlagen enthalten ebenfalls nur das eigene Konto.
        var filing = (await Json(await _client.PostAsync($"/api/tax-returns/{id}/documents", null))).GetProperty("id").GetGuid();
        using var zip = new System.IO.Compression.ZipArchive(await _client.GetStreamAsync($"/api/tax/filings/{filing}/zip"));
        zip.Entries.Select(e => e.FullName).Should().Contain(n => n.Contains("Rohdaten/")).And.NotContain(n => n.Contains("Börse B", StringComparison.Ordinal) || n.Contains("Börse-B", StringComparison.Ordinal));

        (await _client.DeleteAsync($"/api/tax-profiles/{second}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetFromJsonAsync<JsonElement>("/api/accounts")).GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task Unternehmen_werden_gespeichert_bekommen_aber_keine_Steuererklaerung()
    {
        var id = await CreateProfile(new { kind = "Company", data = new { companyName = "Muster GmbH", legalForm = "GmbH", taxNumber = "123/456/78901", taxOffice = "Musterstadt" } });
        var response = await _client.PostAsJsonAsync("/api/tax-returns", new { profileId = id, year = 2025 });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Betriebsverm");
    }

    [Fact]
    public async Task Je_Profil_und_Jahr_gibt_es_nur_eine_Steuererklaerung()
    {
        var profile = await CreateProfile(Person());
        var id = await CreateReturn(profile);
        (await _client.PostAsJsonAsync("/api/tax-returns", new { profileId = profile, year = 2025 })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var negative = await _client.PutAsJsonAsync($"/api/tax-returns/{id}", new { areas = new[] { "Employment" }, inputs = new { grossWage = -1 } });
        negative.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.DeleteAsync($"/api/tax-returns/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetAsync($"/api/tax-returns/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static object Spouse(string first, Guid? partnerId = null, string since = "2024-06-01", string? column = null) => new
    {
        kind = "Person",
        accountIds = Array.Empty<Guid>(),
        data = new
        {
            firstName = first, lastName = "Muster", birthDate = "1990-05-17", taxId = TaxId, street = "Musterweg", houseNumber = "1", postalCode = "12345", city = "Musterstadt",
            state = "BY", religion = "VD", maritalStatus = "married", marriedSince = since, partnerId, formColumn = column, iban = "DE89370400440532013000",
        },
    };

    private Task<JsonElement> View(Guid id) => _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}");

    private async Task<JsonElement> Wage(Guid id, decimal wage, decimal tax) =>
        await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", new { areas = new[] { "Employment" }, inputs = new { grossWage = wage, wageTax = tax } }));

    [Fact]
    public async Task Paar_erklaert_gemeinsam_oder_einzeln_und_die_Wahl_gilt_fuer_beide()
    {
        var kim = await CreateProfile(Spouse("Kim"));
        var alex = await CreateProfile(Spouse("Alex", kim));
        (await _client.GetFromJsonAsync<JsonElement>($"/api/tax-profiles/{kim}")).GetProperty("data").GetProperty("partnerId").GetGuid().Should().Be(alex, "die Verbindung steht in beiden Profilen");

        var a = await CreateReturn(alex);
        var view = await Wage(a, 80_000m, 20_000m);
        view.GetProperty("estimate").ValueKind.Should().Be(JsonValueKind.Null, "die Angaben von Kim fehlen noch");
        view.GetProperty("estimateNote").GetString().Should().Contain("Kim");
        view.GetProperty("couple").GetProperty("partnerReturnId").ValueKind.Should().Be(JsonValueKind.Null);

        var k = await CreateReturn(kim);
        (await Wage(k, 20_000m, 100m)).GetProperty("couple").GetProperty("partnerReturnId").GetGuid().Should().Be(a);
        view = await View(a);
        var joint = view.GetProperty("estimate");
        joint.GetProperty("persons").GetInt32().Should().Be(2);
        var couple = view.GetProperty("couple");
        joint.GetProperty("refund").GetDecimal().Should().BeGreaterThan(couple.GetProperty("ownRefund").GetDecimal() + couple.GetProperty("partnerRefund").GetDecimal());
        (await View(k)).GetProperty("estimate").GetProperty("refund").GetDecimal().Should().Be(joint.GetProperty("refund").GetDecimal());
        view.GetProperty("benefits").EnumerateArray().Select(b => b.GetProperty("title").GetString()).Should().Contain("Gemeinsame Steuererklärung");
        Line(view, "Anlage N · Kim", "5").Should().Be("20000");
        Line(view, "Anlage N · Alex", "5").Should().Be("80000");
        Line(view, "Hauptvordruck ESt 1 A", "22").Should().Be("Kim", "ohne eigene Angabe zählt das Alphabet");
        Line(await View(k), "Hauptvordruck ESt 1 A", "22").Should().Be("Kim", "die Reihenfolge ist auf beiden Seiten gleich");
        await Json(await _client.PutAsJsonAsync($"/api/tax-profiles/{kim}", Spouse("Kim", alex, column: "A")));
        view = await View(a);
        Line(view, "Hauptvordruck ESt 1 A", "22").Should().Be("Alex", "Kim steht jetzt als Person A in beiden Profilen");
        Encoding.ASCII.GetString(await _client.GetByteArrayAsync($"/api/tax-returns/{a}/pdf"), 0, 4).Should().Be("%PDF");

        view = await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{a}/assessment", new { separate = true }));
        view.GetProperty("estimate").GetProperty("persons").GetInt32().Should().Be(1);
        view.GetProperty("estimate").GetProperty("refund").GetDecimal().Should().Be(couple.GetProperty("ownRefund").GetDecimal());
        view.GetProperty("couple").GetProperty("joint").GetProperty("persons").GetInt32().Should().Be(2, "der Vergleich bleibt sichtbar");
        Line(view, "Anlage N", "5").Should().Be("80000");
        (await Wage(k, 20_000m, 100m)).GetProperty("couple").GetProperty("separate").GetBoolean().Should().BeTrue("die Wahl gilt für beide und übersteht das Speichern");
    }

    [Fact]
    public async Task Abgabe_zaehlt_fuer_beide_und_geloeschte_Profile_loesen_die_Verbindung()
    {
        var kim = await CreateProfile(Spouse("Kim"));
        var alex = await CreateProfile(Spouse("Alex", kim));
        var (a, k) = (await CreateReturn(alex), await CreateReturn(kim));
        await Json(await _client.PostAsJsonAsync($"/api/tax-returns/{a}/submitted", new { submitted = true }));
        (await View(k)).GetProperty("submittedAtUtc").ValueKind.Should().Be(JsonValueKind.String);

        (await _client.DeleteAsync($"/api/tax-profiles/{alex}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetFromJsonAsync<JsonElement>($"/api/tax-profiles/{kim}")).GetProperty("data").GetProperty("partnerId").ValueKind.Should().Be(JsonValueKind.Null);
        (await View(k)).GetProperty("couple").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Vor_dem_Jahr_der_Hochzeit_rechnet_jede_Person_fuer_sich()
    {
        var kim = await CreateProfile(Spouse("Kim", since: "2026-06-01"));
        await CreateProfile(Spouse("Alex", kim, "2026-06-01"));
        var view = await Wage(await CreateReturn(kim), 40_000m, 4_000m);
        view.GetProperty("couple").ValueKind.Should().Be(JsonValueKind.Null);
        view.GetProperty("estimate").GetProperty("persons").GetInt32().Should().Be(1);

        (await _client.PutAsJsonAsync($"/api/tax-profiles/{kim}", Spouse("Kim", kim))).StatusCode.Should().Be(HttpStatusCode.BadRequest, "niemand erklärt mit sich selbst");
    }

    private static readonly byte[] Pdf = [.. "%PDF-1.4 erfunden "u8, 1, 2, 3];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 9, 9];

    private async Task<JsonElement> SendReceipts(Guid id, string question, string label, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent { { new StringContent(question), "question" }, { new StringContent(label), "label" } };
        foreach (var (name, content) in files) form.Add(new ByteArrayContent(content), "files", name);
        return await Json(await _client.PostAsync($"/api/tax-returns/{id}/receipts", form));
    }

    [Fact]
    public async Task Belege_liegen_verschluesselt_bei_ihrer_Frage_und_kommen_als_ZIP_zurueck()
    {
        var id = await CreateReturn(await CreateProfile(Person()));
        var first = await SendReceipts(id, "donations", "Spenden", ("tierheim.pdf", Pdf), ("tierheim.png", Png), ("notiz.txt", "Hallo"u8.ToArray()));
        first.GetProperty("receipts").GetArrayLength().Should().Be(2);
        first.GetProperty("rejected").EnumerateArray().Single().GetString().Should().Contain("notiz.txt");
        (await SendReceipts(id, "donations", "Spenden", ("nochmal.pdf", Pdf))).GetProperty("rejected").EnumerateArray().Single().GetString().Should().Contain("schon da");
        // Dieselbe Rechnung darf bei einer anderen Frage noch einmal liegen; gleicher Name bekommt eine Nummer.
        await SendReceipts(id, "craftsmen", "Hand/werker", ("tierheim.pdf", Pdf));
        await SendReceipts(id, "donations", "Spenden", ("tierheim.pdf", [.. Pdf, 4]));

        await using (var db = new NpgsqlConnection(_postgres.GetConnectionString()))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT count(*) FROM \"TaxReceipts\" WHERE \"EncryptedData\" LIKE '%tierheim%' OR \"EncryptedFile\" LIKE '%erfunden%'", db);
            (await command.ExecuteScalarAsync()).Should().Be(0L);
        }

        using var zip = new System.IO.Compression.ZipArchive(await _client.GetStreamAsync($"/api/tax-returns/{id}/zip"));
        zip.Entries.Select(e => e.FullName).Should().BeEquivalentTo("Ausfuellhilfe.pdf", "Spenden/tierheim.pdf", "Spenden/tierheim.png", "werker/tierheim.pdf", "Spenden/tierheim-2.pdf");

        var one = first.GetProperty("receipts")[1].GetProperty("id").GetGuid();
        var file = await _client.GetAsync($"/api/tax-returns/{id}/receipts/{one}/file");
        file.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await file.Content.ReadAsByteArrayAsync()).Should().Equal(Png);
        (await _client.DeleteAsync($"/api/tax-returns/{id}/receipts/{one}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Json(await _client.GetAsync($"/api/tax-returns/{id}/receipts"))).GetArrayLength().Should().Be(3);
        (await _client.GetAsync($"/api/tax-returns/{Guid.NewGuid()}/receipts")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        // Beim Löschen der Steuererklärung gehen ihre Belege mit.
        (await _client.DeleteAsync($"/api/tax-returns/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Bescheid_wird_mit_den_Zahlen_bei_der_Abgabe_verglichen()
    {
        var profile = await CreateProfile(Person());
        var id = await CreateReturn(profile);
        object Job(decimal wage) => new { areas = new[] { "Employment" }, inputs = new { grossWage = wage, wageTax = 9000m } };
        var saved = await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", Job(50_000m)));
        var estimate = saved.GetProperty("estimate");
        var refund = estimate.GetProperty("refund").GetDecimal();
        await Json(await _client.PostAsJsonAsync($"/api/tax-returns/{id}/submitted", new { submitted = true }));

        // Nach der Abgabe geändert: Der Vergleich bleibt bei den abgegebenen Zahlen und sagt es.
        var changed = await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", Job(52_000m)));
        changed.GetProperty("changedSinceSubmission").GetBoolean().Should().BeTrue();
        var view = await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}/notice", new { issuedOn = "2026-06-03", incomeTax = estimate.GetProperty("incomeTax").GetDecimal() + 200m, result = refund - 200m }));
        var notice = view.GetProperty("notice");
        notice.GetProperty("matches").GetBoolean().Should().BeFalse();
        notice.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("difference").GetDecimal()).Should().Equal(200m, -200m);
        notice.GetProperty("objection").GetProperty("until").GetString().Should().Be("2026-07-08");

        var listed = (await Json(await _client.GetAsync("/api/tax-profiles"))).GetProperty("profiles")[0].GetProperty("returns")[0];
        listed.GetProperty("refund").GetDecimal().Should().Be(refund - 200m);
        listed.GetProperty("assessed").GetBoolean().Should().BeTrue();

        (await _client.PutAsJsonAsync($"/api/tax-returns/{id}/notice", new { issuedOn = "2026-06-03" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PostAsync($"/api/tax-returns/{id}/reset", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest, "abgegeben wird nicht versehentlich geleert");
        (await Json(await _client.DeleteAsync($"/api/tax-returns/{id}/notice"))).GetProperty("notice").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Uebertragene_Formulare_bleiben_abgehakt_bis_sich_Werte_aendern()
    {
        var id = await CreateReturn(await CreateProfile(Person()));
        object Job(decimal wage) => new { areas = new[] { "Employment" }, inputs = new { grossWage = wage, wageTax = 9000m } };
        await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", Job(50_000m)));
        static JsonElement Form(JsonElement view) => view.GetProperty("forms").EnumerateArray().First(f => f.GetProperty("name").GetString()!.StartsWith("Anlage N"));
        var name = Form(await Json(await _client.GetAsync($"/api/tax-returns/{id}"))).GetProperty("name").GetString();
        Form(await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}/transferred", new { form = name, done = true }))).GetProperty("done").GetBoolean().Should().BeTrue();

        var after = Form(await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}", Job(51_000m))));
        (after.GetProperty("done").GetBoolean(), after.GetProperty("changed").GetBoolean()).Should().Be((false, true));
        Form(await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{id}/transferred", new { form = name, done = false }))).GetProperty("changed").GetBoolean().Should().BeFalse();
        (await _client.PutAsJsonAsync($"/api/tax-returns/{id}/transferred", new { form = "Anlage X", done = true })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Neues_Jahr_uebernimmt_Bleibendes_und_laesst_sich_leeren()
    {
        var profile = await CreateProfile(Person());
        var last = await CreateReturn(profile, 2024);
        await Json(await _client.PutAsJsonAsync($"/api/tax-returns/{last}", new
        {
            areas = new[] { "Expenses" },
            inputs = new { donations = 90m, commuteKilometres = 12, children = new[] { new { name = "Mia", birthDate = "2016-02-03", otherParent = "Elsewhere", childcare = 500m } } },
        }));
        var id = await CreateReturn(profile);
        var view = await Json(await _client.GetAsync($"/api/tax-returns/{id}"));
        var inputs = view.GetProperty("inputs");
        inputs.GetProperty("commuteKilometres").GetInt32().Should().Be(12);
        inputs.GetProperty("donations").ValueKind.Should().Be(JsonValueKind.Null);
        inputs.GetProperty("children")[0].GetProperty("childcare").ValueKind.Should().Be(JsonValueKind.Null);
        inputs.GetProperty("answers").GetProperty("children").GetString().Should().Be("carried");
        view.GetProperty("areas").EnumerateArray().Single(a => a.GetProperty("area").GetString() == "Employment").GetProperty("selected").GetBoolean().Should().BeFalse();

        var empty = await Json(await _client.PostAsync($"/api/tax-returns/{id}/reset", null));
        empty.GetProperty("inputs").GetProperty("children").ValueKind.Should().Be(JsonValueKind.Null);
        (await Json(await _client.GetAsync($"/api/tax-profiles/{profile}"))).GetProperty("data").GetProperty("lastName").GetString().Should().Be("Muster");
    }
}
