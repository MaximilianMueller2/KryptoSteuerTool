using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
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
}
