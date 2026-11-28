using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Übersicht für die Startseite: Stand der vier Schritte (Daten, Kurse, Prüfen, Steuerreport).</summary>
public sealed class OverviewEndpointTests : IAsyncLifetime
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

    private async Task<JsonElement> Overview()
    {
        var response = await _client.GetAsync("/api/overview");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Leere_Datenbank_liefert_einen_leeren_Stand()
    {
        var o = await Overview();

        o.GetProperty("accounts").GetInt32().Should().Be(0);
        o.GetProperty("transactions").GetInt32().Should().Be(0);
        o.GetProperty("years").GetArrayLength().Should().Be(0);
        o.GetProperty("imports").GetArrayLength().Should().Be(0);
        o.GetProperty("openFindings").GetInt32().Should().Be(0);
        o.GetProperty("missingPrices").GetInt32().Should().Be(0);
        o.GetProperty("prices").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Nach_einem_Import_zeigt_die_Uebersicht_Buchungen_Jahre_Importe_und_Befunde()
    {
        var created = await _client.PostAsJsonAsync("/api/accounts",
            new { name = "Trade Republic", type = "Broker", platform = "TradeRepublic", country = "DE" });
        var accountId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "traderepublic", "traderepublic-sample.csv"))), "file", "export.csv");
        form.Add(new StringContent(accountId.ToString()), "accountId");
        var importId = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Eine nicht festgeschriebene Vorschau erscheint als „offen“, zählt aber noch keine Buchungen.
        var pending = await Overview();
        pending.GetProperty("transactions").GetInt32().Should().Be(0);
        pending.GetProperty("imports")[0].GetProperty("status").GetString().Should().Be("Pending");

        (await _client.PostAsync($"/api/imports/{importId}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        var o = await Overview();

        o.GetProperty("accounts").GetInt32().Should().Be(1);
        o.GetProperty("transactions").GetInt32().Should().BeGreaterThan(0);
        o.GetProperty("years").EnumerateArray().Select(y => y.GetInt32()).Should().Contain(2024).And.BeInAscendingOrder();
        var import = o.GetProperty("imports")[0];
        import.GetProperty("fileName").GetString().Should().Be("export.csv");
        import.GetProperty("account").GetString().Should().Be("Trade Republic");
        import.GetProperty("status").GetString().Should().Be("Committed");
        import.GetProperty("new").GetInt32().Should().BeGreaterThan(0);
        o.GetProperty("openFindings").GetInt32().Should().BeGreaterThan(0);
        o.GetProperty("findingsByKind").GetProperty("UnmatchedTransferOut").GetInt32().Should().Be(1);
    }
}
