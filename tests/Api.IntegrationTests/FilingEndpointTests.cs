using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Konten anlegen/löschen, Prüfliste je Jahr und gespeicherte Steuermeldungen (Formularstrecke).</summary>
public sealed class FilingEndpointTests : IAsyncLifetime
{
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

    private Task<HttpResponseMessage> CreateAccount(string name, string platform = "TradeRepublic") =>
        _client.PostAsJsonAsync("/api/accounts", new { name, type = "Broker", platform, country = "DE" });

    private async Task<Guid> ImportTradeRepublic()
    {
        var accountId = (await (await CreateAccount("Trade Republic")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "traderepublic", "traderepublic-sample.csv"))), "file", "tr.csv");
        form.Add(new StringContent(accountId.ToString()), "accountId");
        var importId = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.PostAsync($"/api/imports/{importId}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        return accountId;
    }

    // ---- Konten ----

    [Fact]
    public async Task Ein_Konto_mit_gleichem_Namen_wird_nicht_doppelt_angelegt()
    {
        (await CreateAccount("Bitget", "Bitget")).StatusCode.Should().Be(HttpStatusCode.Created);
        var second = await CreateAccount(" bitget ", "Bitget");

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await second.Content.ReadAsStringAsync()).Should().Contain("existiert bereits");
        (await _client.GetFromJsonAsync<JsonElement>("/api/accounts")).GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Ein_leeres_Konto_laesst_sich_loeschen_ein_Konto_mit_Buchungen_nicht()
    {
        var empty = (await (await CreateAccount("Bitget", "Bitget")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var used = await ImportTradeRepublic();

        (await _client.DeleteAsync($"/api/accounts/{empty}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var conflict = await _client.DeleteAsync($"/api/accounts/{used}");
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await conflict.Content.ReadAsStringAsync()).Should().Contain("Buchungen");
        (await _client.DeleteAsync($"/api/accounts/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Die_Uebersicht_liefert_Kennzahlen_je_Konto()
    {
        await ImportTradeRepublic();
        await CreateAccount("Bitget", "Bitget");

        var o = await _client.GetFromJsonAsync<JsonElement>("/api/overview");
        var stats = o.GetProperty("accountStats").EnumerateArray().ToDictionary(a => a.GetProperty("name").GetString()!);

        stats["Bitget"].GetProperty("transactions").GetInt32().Should().Be(0);
        var tr = stats["Trade Republic"];
        tr.GetProperty("transactions").GetInt32().Should().BeGreaterThan(0);
        tr.GetProperty("years").EnumerateArray().Select(y => y.GetInt32()).Should().Contain(2024);
        tr.GetProperty("imports").GetInt32().Should().Be(1);
    }

    // ---- Prüfliste je Jahr ----

    [Fact]
    public async Task Die_Pruefliste_eines_Jahres_enthaelt_keine_Befunde_spaeterer_Jahre()
    {
        await ImportTradeRepublic();

        var all = await _client.GetFromJsonAsync<JsonElement>("/api/review");
        var y2024 = await _client.GetFromJsonAsync<JsonElement>("/api/review?year=2024");

        all.GetProperty("open").EnumerateArray().Should().Contain(i => i.GetProperty("kind").GetString() == "UnmatchedTransferOut");
        y2024.GetProperty("open").EnumerateArray().Should().NotContain(i => i.GetProperty("kind").GetString() == "UnmatchedTransferOut");
        y2024.GetProperty("open").EnumerateArray().Should().OnlyContain(i => i.GetProperty("taxYear").GetInt32() <= 2024);
    }

    // ---- Steuermeldungen ----

    [Fact]
    public async Task Vorschau_speichert_nichts_und_schluesselt_nach_Konten_auf()
    {
        await ImportTradeRepublic();

        var preview = await _client.PostAsJsonAsync("/api/tax/preview", new { year = 2024 });
        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        var byAccount = body.GetProperty("byAccount").EnumerateArray().ToList();
        byAccount.Should().ContainSingle();
        byAccount[0].GetProperty("account").GetString().Should().Be("Trade Republic");
        byAccount[0].GetProperty("disposals").GetInt32().Should().BeGreaterThan(0);
        byAccount[0].GetProperty("section23NetEur").GetDecimal().Should().Be(body.GetProperty("summary").GetProperty("section23").GetProperty("netEur").GetDecimal());

        (await _client.GetFromJsonAsync<JsonElement>("/api/tax/filings")).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Gespeicherte_Meldung_erscheint_in_der_Liste_laesst_sich_herunterladen_und_loeschen()
    {
        await ImportTradeRepublic();

        var saved = await _client.PostAsJsonAsync("/api/tax/filings", new
        {
            request = new { year = 2024, lossCarryForwardInEur = 10.5m },
            label = "Steuererklärung 2024",
            taxpayerName = "Erika Muster",
        });
        saved.StatusCode.Should().Be(HttpStatusCode.Created);
        var filing = await saved.Content.ReadFromJsonAsync<JsonElement>();
        var id = filing.GetProperty("id").GetGuid();
        filing.GetProperty("label").GetString().Should().Be("Steuererklärung 2024");

        var list = await _client.GetFromJsonAsync<JsonElement>("/api/tax/filings");
        list.GetArrayLength().Should().Be(1);
        var item = list[0];
        item.GetProperty("year").GetInt32().Should().Be(2024);
        item.GetProperty("taxpayerName").GetString().Should().Be("Erika Muster");
        item.GetProperty("isDraft").GetBoolean().Should().BeTrue();
        item.GetProperty("dataChanged").GetBoolean().Should().BeFalse();
        item.GetProperty("section23NetEur").GetDecimal().Should().NotBe(0);

        var detail = await _client.GetFromJsonAsync<JsonElement>($"/api/tax/filings/{id}");
        detail.GetProperty("request").GetProperty("lossCarryForwardInEur").GetDecimal().Should().Be(10.5m);
        detail.GetProperty("result").GetProperty("byAccount").GetArrayLength().Should().Be(1);

        var pdf = await _client.GetAsync($"/api/tax/filings/{id}/pdf");
        pdf.StatusCode.Should().Be(HttpStatusCode.OK);
        Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..5]).Should().Be("%PDF-");
        (await _client.GetAsync($"/api/tax/filings/{id}/xlsx")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _client.GetAsync($"/api/tax/filings/{id}/csv")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await _client.DeleteAsync($"/api/tax/filings/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetFromJsonAsync<JsonElement>("/api/tax/filings")).GetArrayLength().Should().Be(0);
        (await _client.GetAsync($"/api/tax/filings/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Eine_Meldung_merkt_wenn_sich_die_Daten_danach_geaendert_haben()
    {
        await ImportTradeRepublic();
        var id = (await (await _client.PostAsJsonAsync("/api/tax/filings", new { request = new { year = 2024 } })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Eine Prüfbuchung aus 2024 bestätigen ändert die Eingabe des Jahres.
        var review = await _client.GetFromJsonAsync<JsonElement>("/api/review?year=2024");
        var tx = review.GetProperty("open").EnumerateArray().First(i => i.GetProperty("kind").GetString() == "TransactionNeedsReview").GetProperty("transactionId").GetGuid();
        await _client.PutAsJsonAsync($"/api/review/transactions/{tx}/acknowledge", new { note = "Wertpapier" });

        var list = await _client.GetFromJsonAsync<JsonElement>("/api/tax/filings");
        list[0].GetProperty("dataChanged").GetBoolean().Should().BeTrue();
        (await _client.GetFromJsonAsync<JsonElement>($"/api/tax/filings/{id}")).GetProperty("dataChanged").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Ungueltige_Meldungen_werden_abgelehnt()
    {
        (await _client.PostAsJsonAsync("/api/tax/filings", new { request = new { year = 1900 } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync("/api/tax/preview", new { year = 1900 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.DeleteAsync($"/api/tax/filings/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Der_Bericht_einer_Meldung_zeigt_Verlustvortrag_und_andere_Verkaeufe()
    {
        await ImportTradeRepublic();
        var id = (await (await _client.PostAsJsonAsync("/api/tax/filings", new
        {
            request = new { year = 2024, lossCarryForwardInEur = 50m, otherPrivateSalesGainEur = 12.34m },
            taxpayerName = "Erika Muster",
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var xlsx = await _client.GetAsync($"/api/tax/filings/{id}/xlsx");
        using var wb = new ClosedXML.Excel.XLWorkbook(new MemoryStream(await xlsx.Content.ReadAsByteArrayAsync()));
        var cells = wb.Worksheet("Zusammenfassung").CellsUsed().ToList();
        decimal ValueRightOf(string label) => cells.First(c => c.GetString().StartsWith(label, StringComparison.Ordinal)).CellRight().GetValue<decimal>();

        ValueRightOf("Verlustvortrag aus dem Vorjahr").Should().Be(50m);
        ValueRightOf("Andere private Veräußerungsgeschäfte").Should().Be(12.34m);
        cells.Should().Contain(c => c.GetString().StartsWith("Verbleibender Verlustvortrag", StringComparison.Ordinal));
        wb.Worksheet("Deckblatt").CellsUsed().Select(c => c.GetString()).Should().Contain("Erika Muster");
    }
}
