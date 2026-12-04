using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Verlustvortrag aus den Vorjahren der importierten Daten und getrennte Liste der Nicht-Krypto-Buchungen.</summary>
public sealed class LossCarryAndNonCryptoTests : IAsyncLifetime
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

    /// <summary>2023: 1.000 EUR Verlust (BTC), 2024: 1.500 EUR Gewinn (ETH), 2025: nur ein Kauf.</summary>
    private const string ThreeYears =
        "Timezone,Date,Time,Type,Currency,Amount,Quote Currency,Quote Price,Received / Paid Currency,Received / Paid Amount,Fee currency,Fee amount,Status,Transaction ID,Address\n" +
        "Europe/Amsterdam,2023-01-10,10:00:00,deposit,EUR,5000,,,,,EUR,0,Completed,dep-1,NL00***00\n" +
        "Europe/Amsterdam,2023-02-01,10:00:00,buy,BTC,0.1,EUR,30000,EUR,-3000,EUR,0,Completed,buy-1,\n" +
        "Europe/Amsterdam,2023-06-01,10:00:00,sell,BTC,-0.1,EUR,20000,EUR,2000,EUR,0,Completed,sell-1,\n" +
        "Europe/Amsterdam,2024-03-01,10:00:00,buy,ETH,1,EUR,1000,EUR,-1000,EUR,0,Completed,buy-2,\n" +
        "Europe/Amsterdam,2024-05-01,10:00:00,sell,ETH,-1,EUR,2500,EUR,2500,EUR,0,Completed,sell-2,\n" +
        "Europe/Amsterdam,2025-01-10,10:00:00,buy,BTC,0.01,EUR,50000,EUR,-500,EUR,0,Completed,buy-3,\n";

    private async Task<Guid> Import(string name, string type, string platform, string fileName, byte[] content)
    {
        var accountId = (await (await _client.PostAsJsonAsync("/api/accounts", new { name, type, platform, country = "DE" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(content), "file", fileName);
        form.Add(new StringContent(accountId.ToString()), "accountId");
        var importId = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.PostAsync($"/api/imports/{importId}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        return accountId;
    }

    private Task<Guid> ImportThreeYears() => Import("Bitvavo", "Exchange", "Bitvavo", "bitvavo.csv", Encoding.UTF8.GetBytes(ThreeYears));

    private Task<Guid> ImportTradeRepublic() => Import("Trade Republic", "Broker", "TradeRepublic", "tr.csv",
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "traderepublic", "traderepublic-sample.csv")));

    private async Task<JsonElement> LossCarry(int year)
    {
        var response = await _client.PostAsJsonAsync("/api/tax/loss-carry", new { year });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    // ---- Verlustvortrag ----

    [Fact]
    public async Task Der_Verlust_des_Vorjahres_wird_aus_den_Daten_berechnet()
    {
        await ImportThreeYears();

        var y2024 = await LossCarry(2024);
        y2024.GetProperty("carryInEur").GetDecimal().Should().Be(1000m);
        y2024.GetProperty("firstDataYear").GetInt32().Should().Be(2023);
        var years = y2024.GetProperty("years").EnumerateArray().ToList();
        years.Should().ContainSingle();
        years[0].GetProperty("year").GetInt32().Should().Be(2023);
        years[0].GetProperty("totalGainEur").GetDecimal().Should().Be(-1000m);
        years[0].GetProperty("carryOutEur").GetDecimal().Should().Be(1000m);

        // 2024: 1.500 EUR Gewinn über der Freigrenze, der Vortrag von 1.000 EUR wird verbraucht
        var y2025 = await LossCarry(2025);
        y2025.GetProperty("carryInEur").GetDecimal().Should().Be(0m);
        var y2024Row = y2025.GetProperty("years").EnumerateArray().Single(y => y.GetProperty("year").GetInt32() == 2024);
        y2024Row.GetProperty("carryInEur").GetDecimal().Should().Be(1000m);
        y2024Row.GetProperty("usedEur").GetDecimal().Should().Be(1000m);
        y2025.GetProperty("openFindings").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Ohne_Vorjahresdaten_gibt_es_keinen_Vortrag()
    {
        await ImportThreeYears();

        var y2023 = await LossCarry(2023);

        y2023.GetProperty("carryInEur").GetDecimal().Should().Be(0m);
        y2023.GetProperty("years").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Ein_in_einer_gespeicherten_Meldung_erfasster_Vortrag_wird_fortgeschrieben()
    {
        await ImportThreeYears();
        // Für 2023 wurde ein Vortrag aus der Zeit vor den Daten (Feststellungsbescheid) eingetragen.
        (await _client.PostAsJsonAsync("/api/tax/filings", new { request = new { year = 2023, lossCarryForwardInEur = 400m } }))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var y2024 = await LossCarry(2024);

        y2024.GetProperty("carryInEur").GetDecimal().Should().Be(1400m);
        var row = y2024.GetProperty("years").EnumerateArray().Single();
        row.GetProperty("carryInEur").GetDecimal().Should().Be(400m);
        row.GetProperty("fromFiling").GetBoolean().Should().BeTrue();
    }

    // ---- Nicht-Krypto-Buchungen ----

    [Fact]
    public async Task Wertpapier_Pruefbuchungen_blockieren_die_Krypto_Meldung_nicht_und_werden_getrennt_aufgelistet()
    {
        await ImportTradeRepublic();

        var preview = await (await _client.PostAsJsonAsync("/api/tax/preview", new { year = 2024 })).Content.ReadFromJsonAsync<JsonElement>();

        preview.GetProperty("findings").EnumerateArray().Select(f => f.GetProperty("message").GetString())
            .Should().NotContain(m => m!.Contains("Kapitalmaßnahme") || m.Contains("Tilgung"));
        var rows = preview.GetProperty("nonCrypto").EnumerateArray().ToList();
        rows.Should().OnlyContain(r => r.GetProperty("account").GetString() == "Trade Republic");
        var categories = rows.Select(r => r.GetProperty("category").GetString()).ToList();
        categories.Should().Contain("Wertpapiere: Käufe und Verkäufe")
            .And.Contain("Zinsen")
            .And.Contain("Zur Prüfung (z. B. Kapitalmaßnahmen)")
            .And.Contain("Ignoriert (z. B. Kartenzahlungen)");
        rows.Should().OnlyContain(r => r.GetProperty("count").GetInt32() > 0);
    }

    [Fact]
    public async Task Der_Bericht_hat_ein_eigenes_Blatt_fuer_Nicht_Krypto_Buchungen()
    {
        await ImportTradeRepublic();
        await ImportThreeYears();

        var response = await _client.GetAsync("/api/reports/2024/xlsx");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var wb = new ClosedXML.Excel.XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        var ws = wb.Worksheet("Nicht-Krypto");
        var header = ws.Row(1).CellsUsed().Select(c => c.GetString()).ToList();
        header.Should().StartWith(["Konto", "Bereich", "Buchungen"]);
        var accounts = ws.RowsUsed().Skip(1).Select(r => r.Cell(1).GetString()).ToList();
        accounts.Should().Contain("Trade Republic");
        // Bitvavo hat 2024 nur Krypto-Buchungen (die Euro-Einzahlung war 2023)
        accounts.Should().NotContain("Bitvavo");
    }
}
