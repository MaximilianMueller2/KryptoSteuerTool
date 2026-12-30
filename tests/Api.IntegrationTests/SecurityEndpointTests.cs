using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Wertpapiere über die API: von der Datei bis zum Ergebnis, mit Fragen, Antworten und Audit-Log. Alle Papiere und Beträge sind erfunden.</summary>
public sealed class SecurityEndpointTests : IAsyncLifetime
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

    private const string Header = "\"datetime\",\"date\",\"account_type\",\"category\",\"type\",\"asset_class\",\"name\",\"symbol\",\"shares\",\"price\",\"amount\",\"fee\",\"tax\",\"currency\",\"original_amount\",\"original_currency\",\"fx_rate\",\"description\",\"transaction_id\",\"counterparty_name\",\"counterparty_iban\",\"payment_reference\",\"mcc_code\"";

    private static string Row(string day, string category, string type, string cls, string name, string isin, string shares, string amount, string tax = "") =>
        $"\"{day}T09:00:00Z\",\"{day}\",\"DEFAULT\",\"{category}\",\"{type}\",\"{cls}\",\"{name}\",\"{isin}\",\"{shares}\",\"\",\"{amount}\",\"\",\"{tax}\",\"EUR\",\"\",\"\",\"\",\"\",\"{day}-{type}-{isin}-{shares}{amount}\",\"\",\"\",\"\",\"\"";

    private async Task<Guid> Import(string name, string country, params string[] rows)
    {
        var id = (await (await _client.PostAsJsonAsync("/api/accounts", new { name, type = "Broker", platform = "TradeRepublic", country })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(Header + "\n" + string.Join("\n", rows))), "file", "x.csv");
        form.Add(new StringContent(id.ToString()), "accountId");
        var import = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.PostAsync($"/api/imports/{import}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        return id;
    }

    private Task<JsonElement> Get(int year) => _client.GetFromJsonAsync<JsonElement>($"/api/tax/securities?year={year}");

    private Task<HttpResponseMessage> Answer(object body) => _client.PutAsJsonAsync("/api/tax/securities/answers", body);

    [Fact]
    public async Task Ohne_Wertpapiere_ist_die_Antwort_leer()
    {
        var v = await Get(2025);
        v.GetProperty("accounts").GetArrayLength().Should().Be(0);
        v.GetProperty("years").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Bei_einem_deutschen_Depot_ist_der_Vergleich_freiwillig_im_Ausland_wird_die_Angabe_gebraucht()
    {
        string[] rows = [Row("2025-01-10", "TRADING", "BUY", "FUND", "Beispiel Robotik", "IE00TEST0002", "10.0", "-1000.00"), Row("2025-05-10", "TRADING", "SELL", "FUND", "Beispiel Robotik", "IE00TEST0002", "-10.0", "1100.00", "-26.37")];
        await Import("Depot A", "DE", rows);
        var v = await Get(2025);
        var account = v.GetProperty("accounts")[0];
        account.GetProperty("withholdsTax").GetBoolean().Should().BeTrue();
        account.GetProperty("values").GetProperty("income").GetDecimal().Should().Be(100m);
        account.GetProperty("flatTaxEur").GetDecimal().Should().Be(26.375m);
        var q = v.GetProperty("questions").EnumerateArray().Single();
        q.GetProperty("needed").GetBoolean().Should().BeFalse();
        q.GetProperty("paper").GetString().Should().Be("Beispiel Robotik");
        var asset = q.GetProperty("question").GetProperty("assetId").GetGuid();

        (await Answer(new { type = "Kind", assetId = asset, value = new { kind = "EquityFund" } })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        v = await Get(2025);
        v.GetProperty("questions").GetArrayLength().Should().Be(0);
        v.GetProperty("accounts")[0].GetProperty("values").GetProperty("income").GetDecimal().Should().Be(70m);

        // Zurücknehmen stellt die Frage wieder her; beides steht im Audit-Log.
        (await Answer(new { type = "Kind", assetId = asset })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Get(2025)).GetProperty("questions").GetArrayLength().Should().Be(1);
        using var scope = _factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLog.CountAsync(a => a.EntityType == "SecurityDecision")).Should().Be(2);
    }

    [Fact]
    public async Task Auslandsdepot_mit_fehlendem_Kauf_und_Fondspreisen()
    {
        var id = await Import("Depot B", "NL", Row("2025-06-10", "TRADING", "SELL", "FUND", "MSCI World", "IE00TEST0001", "-10.0", "1500.00"));
        var v = await Get(2025);
        v.GetProperty("accounts")[0].GetProperty("values").GetProperty("unknown").GetInt32().Should().Be(1);
        var q = v.GetProperty("questions").EnumerateArray().Single();
        q.GetProperty("needed").GetBoolean().Should().BeTrue();
        q.GetProperty("question").GetProperty("type").GetString().Should().Be("Purchase");
        var asset = q.GetProperty("question").GetProperty("assetId").GetGuid();

        (await Answer(new { type = "Purchase", accountId = id, assetId = asset, value = new { purchases = new[] { new { on = "2024-01-15", quantity = 10, costEur = 1000 } } } })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        q = (await Get(2025)).GetProperty("questions").EnumerateArray().Single();
        q.GetProperty("question").GetProperty("type").GetString().Should().Be("FundPrice");
        q.GetProperty("question").GetProperty("year").GetInt32().Should().Be(2024);

        // 2024: 100 € × 70 % × 2,29 % × 10 Stück = 16,03 €, im Kaufjahr voll, weil im Januar gekauft.
        (await Answer(new { type = "FundPrice", assetId = asset, year = 2024, value = new { start = 100, end = 130 } })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        v = await Get(2025);
        v.GetProperty("questions").GetArrayLength().Should().Be(0);
        v.GetProperty("sales")[0].GetProperty("gainEur").GetDecimal().Should().Be(483.97m);
        v.GetProperty("accounts")[0].GetProperty("values").GetProperty("income").GetDecimal().Should().Be(350m);

        var csv = await _client.GetStringAsync("/api/tax/securities/csv?year=2025");
        csv.Should().Contain("Aktienfonds").And.Contain("483,97").And.Contain("Vorabpauschale;Depot B");
    }

    [Fact]
    public async Task Unvollstaendige_oder_unbekannte_Antworten_werden_abgelehnt()
    {
        await Import("Depot A", "DE", Row("2025-01-10", "TRADING", "BUY", "STOCK", "Muster AG", "DE000TEST001", "1.0", "-10.00"));
        (await Answer(new { type = "Kind", assetId = Guid.NewGuid(), value = new { kind = "Stock" } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Answer(new { type = "Action", transactionId = Guid.NewGuid(), value = new { action = "Allotment" } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.GetAsync("/api/tax/securities?year=1800")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Verlust_hier_und_Gewinn_dort_wird_genannt()
    {
        await Import("Depot A", "DE", Row("2025-01-10", "TRADING", "BUY", "STOCK", "Muster AG", "DE000TEST001", "1.0", "-100.00"), Row("2025-02-10", "TRADING", "SELL", "STOCK", "Muster AG", "DE000TEST001", "-1.0", "40.00"));
        (await Get(2025)).GetProperty("lossOffsetOpen").GetBoolean().Should().BeFalse();
        await Import("Depot B", "DE", Row("2025-01-11", "TRADING", "BUY", "STOCK", "Andere AG", "DE000TEST002", "1.0", "-100.00"), Row("2025-02-11", "TRADING", "SELL", "STOCK", "Andere AG", "DE000TEST002", "-1.0", "180.00"));
        (await Get(2025)).GetProperty("lossOffsetOpen").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Die_Steuererklaerung_uebernimmt_nur_Depots_ohne_deutschen_Steuerabzug()
    {
        await Import("Depot A", "DE", Row("2025-01-10", "TRADING", "BUY", "STOCK", "Muster AG", "DE000TEST001", "1.0", "-100.00"), Row("2025-02-10", "TRADING", "SELL", "STOCK", "Muster AG", "DE000TEST001", "-1.0", "400.00", "-79.12"));
        await Import("Depot B", "NL", Row("2025-01-11", "TRADING", "BUY", "STOCK", "Andere AG", "DE000TEST002", "1.0", "-100.00"), Row("2025-02-11", "TRADING", "SELL", "STOCK", "Andere AG", "DE000TEST002", "-1.0", "180.00"),
            Row("2025-03-11", "CASH", "EARNINGS", "FUND", "MSCI World", "IE00TEST0001", "", "12.00"));
        var profile = (await (await _client.PostAsJsonAsync("/api/tax-profiles", new
        {
            kind = "Person",
            data = new { firstName = "Alex", lastName = "Muster", birthDate = "1990-05-17", taxId = "86095742719", state = "BY", religion = "VD", maritalStatus = "single" },
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var id = (await (await _client.PostAsJsonAsync("/api/tax-returns", new { profileId = profile, year = 2025 })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var view = await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}");
        string? Line(string form, string line) => view.GetProperty("forms").EnumerateArray().Where(f => f.GetProperty("name").GetString() == form).SelectMany(f => f.GetProperty("lines").EnumerateArray())
            .Where(l => l.GetProperty("line").GetString() == line).Select(l => l.GetProperty("copy").GetString()).FirstOrDefault();
        Line("Anlage KAP", "19").Should().Be("80");
        Line("Anlage KAP", "20").Should().Be("80");
        Line("Anlage KAP", "7").Should().BeNull("das deutsche Depot zählt nur über die Steuerbescheinigung");
        Line("Anlage KAP-INV", "4").Should().Be("12");
        view.GetProperty("securities").GetProperty("domesticIncome").GetDecimal().Should().Be(300m);
        view.GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("text").GetString()).Should().Contain(t => t!.Contains("Depot B"));
    }

    [Fact]
    public async Task Gold_mit_Lieferanspruch_und_eigene_Angabe_teilen_sich_die_Freigrenze()
    {
        await Import("Depot A", "DE", Row("2025-01-10", "TRADING", "BUY", "DERIVATIVE", "Beispiel Gold", "DE000TEST0G1", "10.0", "-1000.00"), Row("2025-05-10", "TRADING", "SELL", "DERIVATIVE", "Beispiel Gold", "DE000TEST0G1", "-10.0", "1700.00"));
        var q = (await Get(2025)).GetProperty("questions").EnumerateArray().Single();
        q.GetProperty("needed").GetBoolean().Should().BeTrue("ein Verkauf mit Lieferanspruch steht auf keiner Steuerbescheinigung");
        var asset = q.GetProperty("question").GetProperty("assetId").GetGuid();
        (await Answer(new { type = "Kind", assetId = asset, value = new { kind = "DeliveryNote" } })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var profile = (await (await _client.PostAsJsonAsync("/api/tax-profiles", new { kind = "Person", data = new { firstName = "Alex", lastName = "Muster", maritalStatus = "single" } })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var id = (await (await _client.PostAsJsonAsync("/api/tax-returns", new { profileId = profile, year = 2025 })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var view = await _client.GetFromJsonAsync<JsonElement>($"/api/tax-returns/{id}");
        view.GetProperty("areas").EnumerateArray().Single(a => a.GetProperty("area").GetString() == "CryptoSpot").GetProperty("selected").GetBoolean().Should().BeTrue("auch ohne Coins gehört der Verkauf in die Anlage SO");
        var benefit = view.GetProperty("benefits").EnumerateArray().Single(b => b.GetProperty("legalBasis").GetString() == "§ 23 Abs. 3 Satz 5 EStG");
        benefit.GetProperty("text").GetString().Should().StartWith("700,00 € von weniger als 1.000 €").And.Contain("1 Konto");
        benefit.GetProperty("question").GetString().Should().Be("othersales");

        // 400 € mehr aus Münzen: zusammen 1.100 € und damit ganz steuerpflichtig.
        view = await (await _client.PutAsJsonAsync($"/api/tax-returns/{id}", new { areas = new[] { "CryptoSpot" }, inputs = new { otherPrivateSales = 400 } })).Content.ReadFromJsonAsync<JsonElement>();
        view.GetProperty("forms").EnumerateArray().Single(f => f.GetProperty("name").GetString() == "Anlage SO").GetProperty("lines").EnumerateArray().Single().GetProperty("copy").GetString().Should().Be("1100");
        view.GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("text").GetString()).Should().Contain(t => t!.Contains("700,00 € aus deinen Depots hinzu"));
    }
}
