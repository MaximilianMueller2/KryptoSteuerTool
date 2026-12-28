using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>
/// Datenbestand je Konto (lückenlos bis, zuletzt aktualisiert, fortlaufende CSV) und Sammel-Upload mehrerer Dateien bzw. eines ZIP.
/// </summary>
public sealed class LedgerAndBatchImportTests : IAsyncLifetime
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

    private const string BitvavoHeader =
        "Timezone,Date,Time,Type,Currency,Amount,Quote Currency,Quote Price,Received / Paid Currency,Received / Paid Amount,Fee currency,Fee amount,Status,Transaction ID,Address\n";

    /// <summary>Erster Export: 2023 bis Anfang 2025.</summary>
    private const string BitvavoPart1 = BitvavoHeader +
        "Europe/Amsterdam,2023-01-10,10:00:00,deposit,EUR,5000,,,,,EUR,0,Completed,dep-1,NL00***00\n" +
        "Europe/Amsterdam,2023-02-01,10:00:00,buy,BTC,0.1,EUR,30000,EUR,-3000,EUR,0,Completed,buy-1,\n" +
        "Europe/Amsterdam,2023-06-01,10:00:00,sell,BTC,-0.1,EUR,20000,EUR,2000,EUR,0,Completed,sell-1,\n" +
        "Europe/Amsterdam,2025-01-10,10:00:00,buy,BTC,0.01,EUR,50000,EUR,-500,EUR,0,Completed,buy-3,\n";

    /// <summary>Späterer Export: überschneidet sich mit dem ersten und hat eine neue Buchung.</summary>
    private const string BitvavoPart2 = BitvavoHeader +
        "Europe/Amsterdam,2023-06-01,10:00:00,sell,BTC,-0.1,EUR,20000,EUR,2000,EUR,0,Completed,sell-1,\n" +
        "Europe/Amsterdam,2025-01-10,10:00:00,buy,BTC,0.01,EUR,50000,EUR,-500,EUR,0,Completed,buy-3,\n" +
        "Europe/Amsterdam,2025-06-02,10:00:00,buy,ETH,0.5,EUR,2000,EUR,-1000,EUR,0,Completed,buy-4,\n";

    private static byte[] Fixture(string path) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", path));

    private static byte[] Zip(params (string Name, byte[] Content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, content) in entries)
            {
                using var stream = zip.CreateEntry(name).Open();
                stream.Write(content);
            }

        return buffer.ToArray();
    }

    private async Task<List<JsonElement>> Batch(Guid? accountId, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files)
            form.Add(new ByteArrayContent(content), "files", name);
        if (accountId is { } id) form.Add(new StringContent(id.ToString()), "accountId");
        var response = await _client.PostAsync("/api/imports/batch", form);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
    }

    private async Task<List<JsonElement>> CommitAll(IEnumerable<JsonElement> results)
    {
        var ids = results.Where(r => r.GetProperty("run").ValueKind == JsonValueKind.Object)
            .Select(r => r.GetProperty("run").GetProperty("id").GetGuid()).ToList();
        var response = await _client.PostAsJsonAsync("/api/imports/batch/commit", new { runIds = ids });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("committed").EnumerateArray().ToList();
    }

    private async Task<List<JsonElement>> Ledger() =>
        (await _client.GetFromJsonAsync<JsonElement>("/api/ledger")).EnumerateArray().ToList();

    private static JsonElement ByName(IEnumerable<JsonElement> results, string fileName) =>
        results.Single(r => r.GetProperty("fileName").GetString() == fileName);

    [Fact]
    public async Task Ein_ZIP_wird_entpackt_jede_Datei_ihrem_Broker_zugeordnet_und_fehlende_Konten_angelegt()
    {
        var zip = Zip(
            ("bitvavo/teil1.csv", Encoding.UTF8.GetBytes(BitvavoPart1)),
            ("traderepublic/tr.csv", Fixture("traderepublic/traderepublic-sample.csv")),
            ("kopie/teil1.csv", Encoding.UTF8.GetBytes(BitvavoPart1)),
            ("liesmich.pdf", "%PDF"u8.ToArray()),
            ("__MACOSX/._teil1.csv", "x"u8.ToArray()),
            ("notizen.txt", "nur ein Text"u8.ToArray()));

        var results = await Batch(null, ("export.zip", zip));

        var bitvavo = ByName(results, "export.zip/bitvavo/teil1.csv");
        bitvavo.GetProperty("source").GetString().Should().Be("bitvavo-csv");
        bitvavo.GetProperty("account").GetString().Should().Be("Bitvavo");
        bitvavo.GetProperty("accountCreated").GetBoolean().Should().BeTrue();
        bitvavo.GetProperty("run").GetProperty("report").GetProperty("new").GetInt32().Should().Be(4);

        var tr = ByName(results, "export.zip/traderepublic/tr.csv");
        tr.GetProperty("account").GetString().Should().Be("Trade Republic");
        tr.GetProperty("run").GetProperty("status").GetString().Should().Be("Pending");

        ByName(results, "export.zip/kopie/teil1.csv").GetProperty("skipped").GetString().Should().Contain("mehrfach");
        ByName(results, "export.zip/liesmich.pdf").GetProperty("skipped").GetString().Should().Contain("Dateityp");
        ByName(results, "export.zip/notizen.txt").GetProperty("error").GetString().Should().Contain("Dieses Dateiformat");
        results.Should().NotContain(r => r.GetProperty("fileName").GetString()!.Contains("__MACOSX"));

        var accounts = await _client.GetFromJsonAsync<JsonElement>("/api/accounts");
        accounts.EnumerateArray().Select(a => (a.GetProperty("name").GetString(), a.GetProperty("platform").GetString(), a.GetProperty("country").GetString()))
            .Should().BeEquivalentTo([("Bitvavo", "Bitvavo", "NL"), ("Trade Republic", "TradeRepublic", "DE")]);

        var committed = await CommitAll(results);
        committed.Should().HaveCount(2).And.OnlyContain(r => r.GetProperty("status").GetString() == "Committed");
    }

    [Fact]
    public async Task Neue_Exporte_haengen_nur_neue_Buchungen_an_und_der_Datenbestand_zeigt_bis_wann_er_lueckenlos_ist()
    {
        await CommitAll(await Batch(null, ("bitvavo-2025-01.csv", Encoding.UTF8.GetBytes(BitvavoPart1))));

        var before = (await Ledger()).Single();
        before.GetProperty("account").GetString().Should().Be("Bitvavo");
        before.GetProperty("transactionCount").GetInt32().Should().Be(4);
        before.GetProperty("state").GetString().Should().Be("Complete");
        before.GetProperty("basis").GetString().Should().Be("File");
        before.GetProperty("completeUntilUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2025, 1, 10, 9, 0, 0, TimeSpan.Zero));
        before.GetProperty("lastUpdatedUtc").ValueKind.Should().Be(JsonValueKind.String);

        // Mehrere Dateien auf einmal (z. B. ein Ordner): die bekannte Plattform landet im vorhandenen Konto, Doppeltes wird übersprungen.
        var second = await Batch(null, ("Exporte/bitvavo-2025-06.csv", Encoding.UTF8.GetBytes(BitvavoPart2)));
        var file = second.Single();
        file.GetProperty("accountCreated").GetBoolean().Should().BeFalse();
        file.GetProperty("run").GetProperty("report").GetProperty("new").GetInt32().Should().Be(1);
        file.GetProperty("run").GetProperty("report").GetProperty("duplicates").GetInt32().Should().Be(2);
        await CommitAll(second);

        var after = (await Ledger()).Single();
        after.GetProperty("transactionCount").GetInt32().Should().Be(5);
        after.GetProperty("firstTransactionUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2023, 1, 10, 9, 0, 0, TimeSpan.Zero));
        after.GetProperty("completeUntilUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2025, 6, 2, 8, 0, 0, TimeSpan.Zero));
        after.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("fileName").GetString())
            .Should().Equal("Exporte/bitvavo-2025-06.csv", "bitvavo-2025-01.csv");
        after.GetProperty("api").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Ein_Export_ohne_Neues_und_eine_Bestaetigung_gelten_als_aktueller_Stand()
    {
        await CommitAll(await Batch(null, ("bitvavo-2025-01.csv", Encoding.UTF8.GetBytes(BitvavoPart1))));
        var first = (await Ledger()).Single();
        first.GetProperty("checkedAtUtc").ValueKind.Should().Be(JsonValueKind.Null);

        await CommitAll(await Batch(null, ("noch-einmal.csv", Encoding.UTF8.GetBytes(BitvavoPart1))));
        var checkedAt = (await Ledger()).Single().GetProperty("checkedAtUtc").GetDateTimeOffset();
        checkedAt.Should().BeAfter(first.GetProperty("lastUpdatedUtc").GetDateTimeOffset());

        (await _client.PostAsync($"/api/ledger/{first.GetProperty("accountId").GetGuid()}/checked", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Ledger()).Single().GetProperty("checkedAtUtc").GetDateTimeOffset().Should().BeAfter(checkedAt);
        (await _client.PostAsync($"/api/ledger/{Guid.NewGuid()}/checked", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Die_fortlaufende_CSV_enthaelt_jede_Buchung_mit_Herkunft_und_wird_beim_Hochladen_erkannt()
    {
        await CommitAll(await Batch(null, ("bitvavo-2025-01.csv", Encoding.UTF8.GetBytes(BitvavoPart1))));
        await CommitAll(await Batch(null, ("bitvavo-2025-06.csv", Encoding.UTF8.GetBytes(BitvavoPart2))));
        var accountId = (await Ledger()).Single().GetProperty("accountId").GetGuid();

        var response = await _client.GetAsync($"/api/ledger/{accountId}/csv");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.FileNameStar.Should().Be("Datenbestand-Bitvavo-bis-2025-06-02.csv");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
        var lines = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split("\r\n");

        lines[0].Should().Be("Datenbestand;Bitvavo");
        lines[1].Should().Be("Plattform;Bitvavo");
        lines.Should().Contain(l => l.StartsWith("Zuletzt aktualisiert am;", StringComparison.Ordinal) && l.EndsWith(" Uhr", StringComparison.Ordinal));
        lines.Should().Contain("Lückenlos bis;02.06.2025 (letzte Buchung der hochgeladenen Dateien)");
        lines.Should().Contain("Buchungen;5 vom 10.01.2023 bis 02.06.2025");
        lines.Should().Contain("Quellen;2 Dateien");
        var header = Array.IndexOf(lines, string.Join(';', KryptoSteuer.Application.Ledger.LedgerCsv.Columns));
        header.Should().BePositive();
        var rows = lines.Skip(header + 1).Where(l => l.Length > 0).Select(l => l.Split(';')).ToList();
        rows.Should().HaveCount(5);
        rows.Select(r => r[1]).Should().Equal("2023", "2023", "2023", "2025", "2025");
        rows[1][5].Should().Be("Kauf");
        rows[1][7].Should().Be("0,1");
        rows[1][8].Should().Be("BTC");
        rows[1][14].Should().Be("bitvavo-2025-01.csv");
        rows[4][14].Should().Be("bitvavo-2025-06.csv");

        // Lädt jemand den Datenbestand wieder hoch, wird er erkannt und nicht doppelt importiert.
        var again = await Batch(null, ("Datenbestand.csv", bytes));
        again.Single().GetProperty("skipped").GetString().Should().Contain("Datenbestand-Export");
    }

    [Fact]
    public async Task Der_Sammelexport_von_Bitget_nutzt_die_Transaktionen_und_ueberspringt_leere_Dateien_und_Uebersichten()
    {
        // Synthetische Nummern mit enthaltenem Zeitpunkt (docs/04-importe.md), Zeiten in UTC+1.
        static string Id(DateTimeOffset utc, int seq) =>
            (((long)(utc - KryptoSteuer.Importers.Bitget.BitgetOrderId.Epoch).TotalMilliseconds << 22) + seq).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 5, 11, 0, 0, TimeSpan.Zero);
        const string spotHeader = "order,Date,Coin,Type,Amount,Fee,Available\n";
        const string details = "Date,Trading pair,Base Asset,Quote Asset,Direction,Price,Amount,Total,Fee,Fee Coin\n2026-01-05 12:00:00,XRP/USDT,XRP,USDT,Buy,2,50,100,0.05,XRP,\n";
        const string earn = "Product name,Amount,Profit type,Date,Type,Status\n";
        byte[] Text(string t) => Encoding.UTF8.GetBytes("\uFEFF" + t);
        var spot = spotHeader + $"\t{Id(at, 2)},2026-01-05 12:00:00,XRP,Buy,50,-0.05,49.95\n\t{Id(at, 1)},2026-01-05 12:00:00,USDT,Sell,-100,0,0\n";

        var results = await Batch(null, ("bitget.zip", Zip(
            ("Export spot transactions 1.csv", Text(spot)),
            ("Export spot order details 1.csv", Text(details)),
            ("Export Earn flexible profit 1.csv", Text(earn)),
            ("Export Earn flexible redemption 1.csv", Text(earn)),
            ("Export Earn flexible subscription 1.csv", Text(earn + "USDT,5,x,2026-01-01,y,z\n")))));

        var run = ByName(results, "bitget.zip/Export spot transactions 1.csv").GetProperty("run");
        run.GetProperty("report").GetProperty("new").GetInt32().Should().Be(1);
        ByName(results, "bitget.zip/Export spot order details 1.csv").GetProperty("skipped").GetString().Should().Contain("Nicht nötig");
        ByName(results, "bitget.zip/Export Earn flexible profit 1.csv").GetProperty("skipped").GetString().Should().Contain("keine Buchungen");
        ByName(results, "bitget.zip/Export Earn flexible redemption 1.csv").GetProperty("skipped").GetString().Should().Contain("keine Buchungen");
        ByName(results, "bitget.zip/Export Earn flexible subscription 1.csv").GetProperty("error").GetString().Should().Contain("noch nicht auswerten");

        await CommitAll(results);
        (await Ledger()).Single().GetProperty("transactionCount").GetInt32().Should().Be(1);

        // Nur die Übersicht ohne die Transaktionen: Hinweis, welche Datei fehlt.
        var alone = await Batch(null, ("details.csv", Text(details)));
        alone.Single().GetProperty("error").GetString().Should().Contain("Export spot transactions");
    }

    [Fact]
    public async Task Beginnt_die_frueheste_Datei_mit_Bestand_fehlt_die_Historie_bis_ein_aelterer_Export_kommt()
    {
        static string Row(DateTimeOffset utc, string amount, string available) =>
            $"{(long)(utc - KryptoSteuer.Importers.Bitget.BitgetOrderId.Epoch).TotalMilliseconds << 22},{utc.AddHours(1):yyyy-MM-dd HH:mm:ss},XRP,Deposit,{amount},0,{available}\n";
        const string header = "order,Date,Coin,Type,Amount,Fee,Available\n";
        var older = Row(new DateTimeOffset(2024, 3, 1, 9, 0, 0, TimeSpan.Zero), "100", "100");
        var newer = Row(new DateTimeOffset(2025, 3, 1, 9, 0, 0, TimeSpan.Zero), "5", "105");

        await CommitAll(await Batch(null, ("neu.csv", Encoding.UTF8.GetBytes(header + newer))));

        var before = (await Ledger()).Single();
        before.GetProperty("state").GetString().Should().Be("Warning");
        before.GetProperty("historyMissingBeforeUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2025, 3, 1, 9, 0, 0, TimeSpan.Zero));
        before.GetProperty("hints").EnumerateArray().Single().GetString().Should().Contain("Am 01.03.2025").And.Contain("Spot").And.Contain("älteren Export");

        await CommitAll(await Batch(null, ("alt.csv", Encoding.UTF8.GetBytes(header + newer + older))));

        var after = (await Ledger()).Single();
        after.GetProperty("state").GetString().Should().Be("Complete");
        after.GetProperty("historyMissingBeforeUtc").ValueKind.Should().Be(JsonValueKind.Null);
        after.GetProperty("transactionCount").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task Ein_beschaedigtes_ZIP_wird_gemeldet_ohne_den_Rest_abzubrechen()
    {
        var results = await Batch(null,
            ("kaputt.zip", [(byte)'P', (byte)'K', 3, 4, 1, 2, 3, 4, 5]),
            ("bitvavo.csv", Encoding.UTF8.GetBytes(BitvavoPart1)));

        ByName(results, "kaputt.zip").GetProperty("error").GetString().Should().Contain("beschädigt");
        ByName(results, "bitvavo.csv").GetProperty("run").GetProperty("report").GetProperty("new").GetInt32().Should().Be(4);
    }

    [Fact]
    public async Task Derselbe_Export_ein_zweites_Mal_wird_nicht_erneut_gespeichert()
    {
        await CommitAll(await Batch(null, ("bitvavo.csv", Encoding.UTF8.GetBytes(BitvavoPart1))));
        var again = await Batch(null, ("bitvavo-kopie.csv", Encoding.UTF8.GetBytes(BitvavoPart1)));
        var runId = again.Single().GetProperty("run").GetProperty("id").GetGuid();

        var response = await _client.PostAsJsonAsync("/api/imports/batch/commit", new { runIds = new[] { runId } });
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();

        result.GetProperty("committed").GetArrayLength().Should().Be(0);
        result.GetProperty("unchanged").EnumerateArray().Select(u => u.GetString()).Should().Equal("bitvavo-kopie.csv");
        var ledger = (await Ledger()).Single();
        ledger.GetProperty("files").GetArrayLength().Should().Be(1, "eine Datei ohne neue Buchungen erscheint nicht als Quelle");
        (await _client.GetAsync($"/api/imports/{runId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Allgemeines_CSV_braucht_ein_gewaehltes_Konto()
    {
        var generic = Fixture("generic-csv/valid.csv");

        var without = await Batch(null, ("eigene.csv", generic));
        without.Single().GetProperty("error").GetString().Should().Contain("Konto");

        var wallet = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Ledger Nano", type = "Wallet", platform = "Wallet" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var with = await Batch(wallet, ("eigene.csv", generic));
        with.Single().GetProperty("account").GetString().Should().Be("Ledger Nano");
        with.Single().GetProperty("run").GetProperty("report").GetProperty("new").GetInt32().Should().Be(6);
    }

    [Fact]
    public async Task Leere_und_unbekannte_Konten_liefern_einen_leeren_Bestand_bzw_404()
    {
        await _client.PostAsJsonAsync("/api/accounts", new { name = "Bitget", type = "Exchange", platform = "Bitget", country = "SC" });

        var empty = (await Ledger()).Single();
        empty.GetProperty("state").GetString().Should().Be("Empty");
        empty.GetProperty("transactionCount").GetInt32().Should().Be(0);
        empty.GetProperty("lastUpdatedUtc").ValueKind.Should().Be(JsonValueKind.Null);

        (await _client.GetAsync($"/api/ledger/{Guid.NewGuid()}/csv")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var csv = Encoding.UTF8.GetString(await _client.GetByteArrayAsync($"/api/ledger/{empty.GetProperty("accountId").GetGuid()}/csv"));
        csv.Should().Contain("Zuletzt aktualisiert am;noch nie").And.Contain("Lückenlos bis;keine Daten");
    }
}
