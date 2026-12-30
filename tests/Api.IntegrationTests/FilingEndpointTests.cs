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

    /// <summary>Eine Prüfbuchung mit Krypto-Bezug (unbekannter Typ in USDT, 2024): macht das Jahr zum Entwurf.</summary>
    private async Task ImportCryptoReviewItem()
    {
        var accountId = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Testbörse", type = "Exchange", platform = "Generic", country = "DE" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(
            "id,timestamp,type,asset,amount,counter_asset,counter_amount,fee_asset,fee\nr-1,2024-08-01T09:30:00Z,margin_rebate,USDT,3.2,,,,\n")), "file", "review.csv");
        form.Add(new StringContent(accountId.ToString()), "accountId");
        var importId = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.PostAsync($"/api/imports/{importId}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Pruefpunkte_nennen_Coin_Menge_Datum_und_Konto_und_Folgefehler_zaehlen_nicht_als_offen()
    {
        var accountId = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Testbörse", type = "Exchange", platform = "Generic", country = "DE" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(
            "id,timestamp,type,asset,amount,counter_asset,counter_amount,fee_asset,fee\n" +
            "a,2025-02-10T09:00:00Z,buy,USDT,2000,EUR,1900,,\nb,2025-02-12T09:00:00Z,buy,SOL,5,USDT,900,,\n" +
            "c,2025-06-05T09:00:00Z,withdrawal,SOL,2,,,,\nd,2025-08-01T09:00:00Z,sell,USDT,700,SOL,3,,\n")), "files", "test.csv");
        form.Add(new StringContent(accountId.ToString()), "accountId");
        // Dateityp und Zeitzone lassen sich auch beim Sammel-Upload vorgeben.
        form.Add(new StringContent("generic-csv"), "source");
        form.Add(new StringContent("UTC"), "timeZone");
        var result = (await (await _client.PostAsync("/api/imports/batch", form)).Content.ReadFromJsonAsync<JsonElement>())[0];
        result.GetProperty("source").GetString().Should().Be("generic-csv");
        (await _client.PostAsync($"/api/imports/{result.GetProperty("run").GetProperty("id").GetGuid()}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        var open = (await _client.GetFromJsonAsync<JsonElement>("/api/review?year=2025")).GetProperty("open").EnumerateArray().ToList();
        var transfer = open.Single(i => i.GetProperty("kind").GetString() == "UnmatchedTransferOut");
        transfer.GetProperty("symbol").GetString().Should().Be("SOL");
        transfer.GetProperty("quantity").GetDecimal().Should().Be(2m);
        transfer.GetProperty("account").GetString().Should().Be("Testbörse");
        transfer.GetProperty("atUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2025, 6, 5, 9, 0, 0, TimeSpan.Zero));
        open.Where(i => i.GetProperty("kind").GetString() == "MissingPrice").Should().OnlyContain(i => i.GetProperty("symbol").ValueKind == JsonValueKind.String);

        var solvable = open.Count(i => i.GetProperty("kind").GetString() != "AssetBlocked");
        solvable.Should().BeLessThan(open.Count, "das Beispiel erzeugt auch Folgefehler");
        var preview = await (await _client.PostAsJsonAsync("/api/tax/preview", new { year = 2025 })).Content.ReadFromJsonAsync<JsonElement>();
        preview.GetProperty("counts").GetProperty("findings").GetInt32().Should().Be(solvable);
        preview.GetProperty("isDraft").GetBoolean().Should().BeTrue();
        await _client.PostAsJsonAsync("/api/tax/filings", new { request = new { year = 2025 } });
        (await _client.GetFromJsonAsync<JsonElement>("/api/tax/filings"))[0].GetProperty("findings").GetInt32().Should().Be(solvable);
    }

    [Fact]
    public async Task Ab_2026_stehen_Summen_zum_Abgleich_und_besondere_Vorgaenge_im_Report()
    {
        var accountId = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Testbörse", type = "Exchange", platform = "Generic", country = "DE" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(
            "id,timestamp,type,asset,amount,counter_asset,counter_amount,fee_asset,fee,note\n" +
            "a,2026-02-10T09:00:00Z,buy,SOL,5,EUR,900,EUR,1,\nb,2026-03-12T09:00:00Z,sell,EUR,400,SOL,2,,,\nc,2026-04-05T09:00:00Z,airdrop,ZZZ,7,,,,,Hard Fork\n")), "file", "test.csv");
        form.Add(new StringContent(accountId.ToString()), "accountId");
        var importId = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.PostAsync($"/api/imports/{importId}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        async Task<Guid> Save(int year) => (await (await _client.PostAsJsonAsync("/api/tax/filings", new { request = new { year } })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var filing = await Save(2026);

        var rows = (await _client.GetFromJsonAsync<JsonElement>($"/api/tax/filings/{filing}/reported")).EnumerateArray()
            .Select(r => (r.GetProperty("asset").GetString(), r.GetProperty("kind").GetString(), r.GetProperty("count").GetInt32(), r.GetProperty("quantity").GetDecimal(),
                r.GetProperty("valueEur").ValueKind == JsonValueKind.Null ? (decimal?)null : r.GetProperty("valueEur").GetDecimal()));
        rows.Should().Equal(("SOL", "BoughtForFiat", 1, 5m, 900m), ("SOL", "SoldForFiat", 1, 2m, 400m), ("ZZZ", "AirdropIn", 1, 7m, null));

        using var wb = await Xlsx($"/api/tax/filings/{filing}/xlsx");
        Column(wb.Worksheet("Abgleich Meldungen"), "Summe EUR").Should().Contain("unbekannt");
        Column(wb.Worksheet("Besondere Vorgänge"), "Vorgang").Should().Contain("Hard Fork");
        var method = wb.Worksheet("Verfahren").CellsUsed().Select(c => c.GetString()).ToList();
        method.Should().Contain(v => v.Contains("Airdrops ohne Gegenleistung", StringComparison.Ordinal) && v.Contains("Anschaffungskosten von 0 EUR", StringComparison.Ordinal));
        method.Should().Contain(v => v.Contains("Betriebsvermögen", StringComparison.Ordinal));
        (await _client.GetAsync($"/api/tax/filings/{filing}/pdf")).StatusCode.Should().Be(HttpStatusCode.OK);

        // Vor 2026 meldet niemand; ohne gespeicherten Report gibt es nichts zu vergleichen.
        (await _client.GetFromJsonAsync<JsonElement>($"/api/tax/filings/{await Save(2025)}/reported")).GetArrayLength().Should().Be(0);
        (await _client.GetAsync($"/api/tax/filings/{Guid.NewGuid()}/reported")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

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
        await ImportCryptoReviewItem();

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
        await ImportCryptoReviewItem();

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
        await ImportCryptoReviewItem();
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

    // ---- Dokumente je Börse ----

    private async Task<(Guid Filing, Guid Tr, Guid Bitvavo)> FilingWithTwoExchanges()
    {
        var tr = await ImportTradeRepublic();
        var bitvavo = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Bitvavo", type = "Exchange", platform = "Bitvavo", country = "NL" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using (var form = new MultipartFormDataContent())
        {
            form.Add(new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "bitvavo", "bitvavo-sample.csv"))), "file", "bitvavo.csv");
            form.Add(new StringContent(bitvavo.ToString()), "accountId");
            var importId = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            (await _client.PostAsync($"/api/imports/{importId}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var filing = (await (await _client.PostAsJsonAsync("/api/tax/filings", new { request = new { year = 2024 }, taxpayerName = "Erika Muster" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        return (filing, tr, bitvavo);
    }

    private async Task<ClosedXML.Excel.XLWorkbook> Xlsx(string url)
    {
        var response = await _client.GetAsync(url);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return new ClosedXML.Excel.XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
    }

    private static List<string> Column(ClosedXML.Excel.IXLWorksheet ws, string header)
    {
        var col = ws.Row(1).CellsUsed().First(c => c.GetString() == header).Address.ColumnNumber;
        return ws.RowsUsed().Skip(1).Select(r => r.Cell(col).GetString()).Where(v => v.Length > 0).ToList();
    }

    [Fact]
    public async Task Je_Boerse_gibt_es_ein_eigenes_Dokument_nur_mit_deren_Buchungen()
    {
        var (filing, tr, bitvavo) = await FilingWithTwoExchanges();

        using var total = await Xlsx($"/api/tax/filings/{filing}/xlsx");
        Column(total.Worksheet("Veräußerungen"), "Konto").Distinct().Should().BeEquivalentTo("Trade Republic", "Bitvavo");
        var konten = total.Worksheet("Konten");
        Column(konten, "Konto").Should().BeEquivalentTo("Trade Republic", "Bitvavo", "Summe");

        using var onlyBitvavo = await Xlsx($"/api/tax/filings/{filing}/xlsx?account={bitvavo}");
        Column(onlyBitvavo.Worksheet("Veräußerungen"), "Konto").Distinct().Should().Equal("Bitvavo");
        onlyBitvavo.Worksheet("Deckblatt").CellsUsed().Select(c => c.GetString()).Should().Contain(v => v.Contains("Bitvavo", StringComparison.Ordinal));
        onlyBitvavo.Worksheet("Quellen").RowsUsed().Skip(1).Select(r => r.Cell(1).GetString()).Should().OnlyContain(s => s == "bitvavo-csv");
        Column(onlyBitvavo.Worksheet("Laufende Einkünfte"), "Konto").Should().NotContain("Trade Republic");

        var pdf = await _client.GetAsync($"/api/tax/filings/{filing}/pdf?account={tr}");
        pdf.StatusCode.Should().Be(HttpStatusCode.OK);
        pdf.Content.Headers.ContentDisposition!.FileNameStar.Should().Contain("Trade-Republic");
        (await _client.GetAsync($"/api/tax/filings/{filing}/pdf?account={Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Kaufgebuehren_werden_in_der_Einzelaufstellung_ausgewiesen()
    {
        var (filing, _, bitvavo) = await FilingWithTwoExchanges();

        using var wb = await Xlsx($"/api/tax/filings/{filing}/xlsx?account={bitvavo}");
        var sheet = wb.Worksheet("Veräußerungen");
        var feeCol = sheet.Row(1).CellsUsed().First(c => c.GetString() == "davon Kaufgebühren EUR").Address.ColumnNumber;
        // BTC: 0,004 von 0,01 BTC mit 1,45 € Kaufgebühr = 0,58 €
        sheet.RowsUsed().Skip(1).First(r => r.Cell(1).GetString() == "BTC").Cell(feeCol).GetValue<decimal>().Should().Be(0.58m);

        var csv = Encoding.UTF8.GetString(await (await _client.GetAsync($"/api/tax/filings/{filing}/csv?account={bitvavo}")).Content.ReadAsByteArrayAsync());
        csv.Should().Contain("davon Kaufgebühren EUR");
        csv.Should().Contain(";0,58;");
    }

    [Fact]
    public async Task Alle_Dokumente_einer_Meldung_als_ZIP_mit_Anschreiben_Rohdaten_und_Pruefsummen()
    {
        var (filing, _, _) = await FilingWithTwoExchanges();

        var response = await _client.GetAsync($"/api/tax/filings/{filing}/zip");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        zip.Entries.Select(e => e.FullName).Where(n => n.StartsWith("Datenbestand/", StringComparison.Ordinal)).Should()
            .SatisfyRespectively(
                b => b.Should().StartWith("Datenbestand/Datenbestand-Bitvavo-bis-").And.EndWith(".csv"),
                t => t.Should().StartWith("Datenbestand/Datenbestand-Trade-Republic-bis-").And.EndWith(".csv"));
        zip.Entries.Select(e => e.FullName).Where(n => !n.StartsWith("Datenbestand/", StringComparison.Ordinal)).Should().BeEquivalentTo(
            "01-Anschreiben-2024.pdf", "02-Steuerreport-2024-Gesamt.pdf",
            "03-Kontonachweis-2024-Bitvavo.pdf", "04-Kontonachweis-2024-Trade-Republic.pdf",
            "05-Verfahrensdokumentation-Software.pdf",
            "Tabellen/Steuerreport-2024-Gesamt.xlsx", "Tabellen/Einzelaufstellung-2024-Gesamt.csv",
            "Rohdaten/Trade-Republic/tr.csv", "Rohdaten/Bitvavo/bitvavo.csv",
            "Pruefsummen-SHA256.txt");
        zip.Entries.Where(e => e.FullName.EndsWith(".pdf", StringComparison.Ordinal)).Should().OnlyContain(e => e.Length > 1000);

        // Die Beschreibung der Software nennt Regelsatz und Kennung des Rechenkerns und verschweigt ihre Grenzen nicht.
        using var software = UglyToad.PdfPig.PdfDocument.Open(Read(zip, "05-Verfahrensdokumentation-Software.pdf"));
        var words = string.Join(' ', software.GetPages().SelectMany(p => p.GetWords()).Select(w => w.Text));
        words.Should().Contain(KryptoSteuer.Application.Reports.SoftwareDocumentation.EngineId).And.Contain("Steuerreport 2024")
            .And.Contain("Regelsatz").And.Contain("kein versiegelter Speicher").And.Contain("weder zertifiziert noch amtlich geprüft");

        // Rohdaten unverändert, Prüfsummen für jede Datei
        var raw = Read(zip, "Rohdaten/Bitvavo/bitvavo.csv");
        raw.Should().Equal(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "bitvavo", "bitvavo-sample.csv")));
        var sums = Encoding.UTF8.GetString(Read(zip, "Pruefsummen-SHA256.txt"));
        foreach (var entry in zip.Entries.Where(e => e.FullName != "Pruefsummen-SHA256.txt"))
            sums.Should().Contain($"{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Read(zip, entry.FullName)))}  {entry.FullName}");
    }

    private static byte[] Read(System.IO.Compression.ZipArchive zip, string name)
    {
        using var stream = zip.GetEntry(name)!.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    // ---- Unterlagen fürs Finanzamt ----

    [Fact]
    public async Task Konto_Kennung_laesst_sich_pflegen_und_steht_im_Kontenverzeichnis()
    {
        var (filing, tr, bitvavo) = await FilingWithTwoExchanges();
        var patch = await _client.PatchAsJsonAsync($"/api/accounts/{bitvavo}", new { identifier = "Kunden-ID 4711", country = "nl" });
        patch.StatusCode.Should().Be(HttpStatusCode.OK);
        (await patch.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("identifier").GetString().Should().Be("Kunden-ID 4711");
        (await _client.PatchAsJsonAsync($"/api/accounts/{Guid.NewGuid()}", new { identifier = "x" })).StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var wb = await Xlsx($"/api/tax/filings/{filing}/xlsx");
        var sheet = wb.Worksheet("Kontenverzeichnis");
        Column(sheet, "Konto").Should().BeEquivalentTo("Bitvavo", "Trade Republic");
        Column(sheet, "Kennung").Should().Contain("Kunden-ID 4711");
        Column(sheet, "Land").Should().Contain("NL");
        Column(sheet, "Daten von").Should().NotBeEmpty();
    }

    [Fact]
    public async Task Konto_laesst_sich_mit_allen_Angaben_anlegen_und_bearbeiten()
    {
        var created = await _client.PostAsJsonAsync("/api/accounts",
            new { name = "Ledger", type = "Wallet", platform = "Ledger", country = "", identifier = " bc1qxyz " });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetGuid();
        body.GetProperty("identifier").GetString().Should().Be("bc1qxyz");
        await CreateAccount("Bitget", "Bitget");

        var patch = await _client.PatchAsJsonAsync($"/api/accounts/{id}", new { name = "Ledger Nano", type = "Wallet", subAccount = "Konto 1", country = "ch" });
        patch.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await patch.Content.ReadFromJsonAsync<JsonElement>();
        updated.GetProperty("name").GetString().Should().Be("Ledger Nano");
        updated.GetProperty("subAccount").GetString().Should().Be("Konto 1");
        updated.GetProperty("country").GetString().Should().Be("CH");
        updated.GetProperty("identifier").GetString().Should().Be("bc1qxyz", "nicht übergebene Felder bleiben unverändert");

        var duplicate = await _client.PatchAsJsonAsync($"/api/accounts/{id}", new { name = " bitget " });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await duplicate.Content.ReadAsStringAsync()).Should().Contain("existiert bereits");
        (await _client.PatchAsJsonAsync($"/api/accounts/{id}", new { name = "  " })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // gleicher Name in anderer Schreibweise ist keine Kollision mit sich selbst
        (await _client.PatchAsJsonAsync($"/api/accounts/{id}", new { name = "LEDGER NANO" })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Bestandsentwicklung_zeigt_Anfang_Zugaenge_Abgaenge_und_Ende_je_Konto_und_Coin()
    {
        var (filing, _, _) = await FilingWithTwoExchanges();

        using var wb = await Xlsx($"/api/tax/filings/{filing}/xlsx");
        var sheet = wb.Worksheet("Bestandsentwicklung");
        var row = sheet.RowsUsed().Skip(1).First(r => r.Cell(1).GetString() == "Bitvavo" && r.Cell(2).GetString() == "BTC");
        decimal V(string header) => row.Cell(sheet.Row(1).CellsUsed().First(c => c.GetString() == header).Address.ColumnNumber).GetValue<decimal>();
        V("Anfang 01.01.").Should().Be(0m);
        V("Käufe/Tausch +").Should().Be(0.01m);
        V("Verkäufe/Tausch −").Should().Be(0.004m);
        V("Auszahlungen −").Should().Be(0.005m);
        V("Gebühren −").Should().Be(0.00002m);
        V("Ende 31.12.").Should().Be(0.00098m);
    }

    [Fact]
    public async Task Eigene_Transfers_Anschaffungs_IDs_und_verwendete_Kurse_sind_dokumentiert()
    {
        var (_, tr, _) = await FilingWithTwoExchanges();
        var review = await _client.GetFromJsonAsync<JsonElement>("/api/review?year=2024");
        var withdrawal = review.GetProperty("open").EnumerateArray().First(i => i.GetProperty("kind").GetString() == "UnmatchedTransferOut")
            .GetProperty("transactionId").GetGuid();
        (await _client.PutAsJsonAsync($"/api/review/transfers/{withdrawal}/own-account", new { targetAccountId = tr, note = "eigene Hardware-Wallet" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await _client.PutAsJsonAsync("/api/prices", new { symbol = "USDC", at = "2024-12-31T00:00:00Z", eurPrice = 0.96, source = "Handeingabe" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var filing = (await (await _client.PostAsJsonAsync("/api/tax/filings", new { request = new { year = 2024 } }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var wb = await Xlsx($"/api/tax/filings/{filing}/xlsx");
        var transfers = wb.Worksheet("Transfers");
        Column(transfers, "Von").Should().Equal("Bitvavo");
        Column(transfers, "Nach").Should().Equal("Trade Republic");
        Column(transfers, "Zuordnung").Single().Should().Contain("Entscheidung");

        // Der per Entscheidung zugeordnete Eingang zählt im Zielkonto als Einzahlung; Bestand und Berechnung stimmen überein.
        var movements = wb.Worksheet("Bestandsentwicklung");
        var trBtc = movements.RowsUsed().Skip(1).First(r => r.Cell(1).GetString() == "Trade Republic" && r.Cell(2).GetString() == "BTC");
        trBtc.Cell(6).GetValue<decimal>().Should().Be(0.00502m);
        trBtc.Cell(11).GetValue<decimal>().Should().Be(trBtc.Cell(12).GetValue<decimal>());

        var sales = wb.Worksheet("Veräußerungen");
        Column(sales, "Anschaffung (ID)").Should().Contain("bitvavo:buy-0001");

        var prices = wb.Worksheet("Kurse");
        Column(prices, "Asset").Should().Contain("USDC");
        Column(prices, "Quelle").Should().Contain("Handeingabe");

        var method = wb.Worksheet("Verfahren").CellsUsed().Select(c => c.GetString()).ToList();
        method.Should().Contain(v => v.Contains("FIFO", StringComparison.Ordinal));
        method.Should().Contain(v => v.Contains("Europe/Berlin", StringComparison.Ordinal));
    }
}
