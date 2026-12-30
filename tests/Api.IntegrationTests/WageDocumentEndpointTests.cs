using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Importers.Tests.TaxReturns.Wages;
using Npgsql;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Lohnbelege hochladen und in der Steuererklärung wiederfinden. Belege, Personen und Beträge sind erfunden.</summary>
public sealed class WageDocumentEndpointTests : IAsyncLifetime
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

    private static async Task<JsonElement> Json(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, body);
        return JsonDocument.Parse(body).RootElement;
    }

    private async Task<(Guid Profile, Guid Return)> Create(string? taxId = null)
    {
        var profile = (await Json(await _client.PostAsJsonAsync("/api/tax-profiles",
            new { kind = "Person", data = new { firstName = "Alex", lastName = "Muster", state = "BY", maritalStatus = "single", taxId } }), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        var id = (await Json(await _client.PostAsJsonAsync("/api/tax-returns", new { profileId = profile, year = 2025 }), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        return (profile, id);
    }

    private async Task<JsonElement> Upload(Guid id, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files) form.Add(new ByteArrayContent(content), "files", name);
        return await Json(await _client.PostAsync($"/api/tax-returns/{id}/wage-documents", form));
    }

    private async Task<JsonElement> View(Guid id) => await Json(await _client.GetAsync($"/api/tax-returns/{id}"));

    private static List<string?> Status(JsonElement upload) => upload.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("status").GetString()).ToList();

    private static string? Line(JsonElement view, string form, string line) => view.GetProperty("forms").EnumerateArray()
        .Where(f => f.GetProperty("name").GetString() == form).SelectMany(f => f.GetProperty("lines").EnumerateArray())
        .Where(l => l.GetProperty("line").GetString() == line).Select(l => l.GetProperty("copy").GetString()).FirstOrDefault();

    private static byte[] Slip(string month, int n) => WagePdf.Build(WagePdf.Datev(month, WagePdf.Usual, WagePdf.Usual.Times(n), taxId: TaxId));

    [Fact]
    public async Task Abrechnungen_fuellen_die_Steuererklaerung_und_nennen_fehlende_Monate()
    {
        var (profile, id) = await Create();
        var upload = await Upload(id, ("maerz.pdf", Slip("März 2025", 3)), ("notiz.txt", "Hallo"u8.ToArray()), ("rechnung.pdf", WagePdf.Build(p => p.Left(40, 40, "Rechnung"))));
        Status(upload).Should().Equal("Rejected", "Added", "NotRead");
        upload.GetProperty("profile").EnumerateArray().Select(p => p.GetString()).Should().Equal("Steuer-ID", "Geburtsdatum", "Konfession");

        var view = await View(id);
        var wages = view.GetProperty("wages");
        wages.GetProperty("missing").EnumerateArray().Select(m => m.GetInt32()).Should().Equal(4, 5, 6, 7, 8, 9, 10, 11, 12);
        wages.GetProperty("values").GetProperty("GrossWage").GetDecimal().Should().Be(9000m);
        Line(view, "Anlage N", "5").Should().Be("9000");
        // Eigene Angaben bleiben leer: Was aus dem Beleg stammt, ist als solches erkennbar.
        view.GetProperty("inputs").GetProperty("grossWage").ValueKind.Should().Be(JsonValueKind.Null);
        var checks = view.GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("text").GetString()).ToList();
        checks.Should().Contain(c => c!.StartsWith("Für April bis Dezember fehlt noch die Gehaltsabrechnung."));
        checks.Should().Contain(c => c!.StartsWith("Einen Lohnbeleg konnte die App nicht lesen."));
        (await Json(await _client.GetAsync($"/api/tax-profiles/{profile}"))).GetProperty("data").GetProperty("taxId").GetString().Should().Be(TaxId);

        // Bescheinigung für das ganze Jahr: nichts fehlt mehr, die Abrechnung zählt nicht zusätzlich.
        Status(await Upload(id, ("maerz-kopie.pdf", Slip("März 2025", 3)), ("lsb.pdf", WagePdf.Build(WagePdf.Certificate(2025, "01.01.-31.12.", WagePdf.FullYear, TaxId)))))
            .Should().Equal("Duplicate", "Added");
        view = await View(id);
        view.GetProperty("wages").GetProperty("missing").GetArrayLength().Should().Be(0);
        // Die Abrechnung und die fremde Datei sind damit entbehrlich und mahnen nicht mehr.
        view.GetProperty("wages").GetProperty("documents").EnumerateArray().Count(d => d.GetProperty("used").GetBoolean()).Should().Be(1);
        view.GetProperty("checks").EnumerateArray().Should().NotContain(c => c.GetProperty("text").GetString()!.Contains("Lohnbeleg"));
        Line(view, "Anlage N", "5").Should().Be("42000");
        Line(view, "Anlage N", "6").Should().Be("5210,12");
        Line(view, "Anlage Vorsorgeaufwand", "9").Should().Be("3907");
        view.GetProperty("estimate").ValueKind.Should().Be(JsonValueKind.Object);
    }

    [Fact]
    public async Task Foto_wird_gelesen_und_gilt_erst_nach_dem_Vergleichen_als_geprueft()
    {
        var (_, id) = await Create();
        var photo = await WagePdf.Picture(Slip("Dezember 2025", 12));
        Status(await Upload(id, ("dezember.png", photo), ("kaputt.jpg", [0xFF, 0xD8, 0xFF, 0x01]), ("handy.heic", [0, 0, 0, 24, .. "ftypheic0000"u8]))).Should().BeEquivalentTo("Added", "Rejected", "Rejected");

        var view = await View(id);
        view.GetProperty("wages").GetProperty("values").GetProperty("GrossWage").GetDecimal().Should().Be(36_000m);
        static IEnumerable<string?> Errors(JsonElement v) => v.GetProperty("checks").EnumerateArray().Where(c => c.GetProperty("severity").GetString() == "Error").Select(c => c.GetProperty("text").GetString());
        Errors(view).Should().Contain(t => t!.StartsWith("Ein Lohnbeleg stammt aus einem Bild"));

        var document = view.GetProperty("wages").GetProperty("documents")[0];
        var entry = document.GetProperty("entries")[0];
        (entry.GetProperty("scanned").GetBoolean(), entry.GetProperty("needsReview").GetBoolean()).Should().Be((true, true));
        var url = $"/api/tax-returns/{id}/wage-documents/{document.GetProperty("id").GetGuid()}";
        var file = await _client.GetAsync($"{url}/file");
        file.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await file.Content.ReadAsByteArrayAsync()).Should().Equal(photo);

        view = await Json(await _client.PutAsJsonAsync(url, new { entries = new[] { entry } }));
        Errors(view).Should().NotContain(t => t!.Contains("Bild"));
        view.GetProperty("wages").GetProperty("documents")[0].GetProperty("entries")[0].GetProperty("notes").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task Nicht_lesbarer_Beleg_laesst_sich_ausfuellen_herunterladen_und_entfernen()
    {
        var (_, id) = await Create();
        var scan = WagePdf.Build(_ => { });
        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        await using (var entry = archive.CreateEntry("2025/scan.pdf").Open())
            await entry.WriteAsync(scan);
        Status(await Upload(id, ("alles.zip", zip.ToArray()))).Should().Equal("NotRead");

        var document = (await View(id)).GetProperty("wages").GetProperty("documents")[0].GetProperty("id").GetGuid();
        var url = $"/api/tax-returns/{id}/wage-documents/{document}";
        (await _client.GetByteArrayAsync($"{url}/file")).Should().Equal(scan);

        object Entry(int month) => new { kind = "Payslip", year = 2025, fromMonth = month, toMonth = month, figures = new Dictionary<string, decimal> { ["GrossWage"] = 3000m, ["WageTax"] = 160m } };
        (await _client.PutAsJsonAsync(url, new { entries = new[] { Entry(13) } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var view = await Json(await _client.PutAsJsonAsync(url, new { entries = new[] { Entry(5) } }));
        view.GetProperty("wages").GetProperty("values").GetProperty("WageTax").GetDecimal().Should().Be(160m);
        view.GetProperty("wages").GetProperty("unrecognised").EnumerateArray().Select(f => f.GetString()).Should().Contain("PensionEmployee");
        view.GetProperty("wages").GetProperty("documents")[0].GetProperty("entries")[0].GetProperty("corrected").GetBoolean().Should().BeTrue();

        view = await Json(await _client.DeleteAsync(url));
        view.GetProperty("wages").GetProperty("documents").GetArrayLength().Should().Be(0);
        (await _client.DeleteAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Fremde_Steuer_ID_wird_abgelehnt_und_nichts_liegt_im_Klartext()
    {
        var (_, other) = await Create("65929970489");
        Status(await Upload(other, ("maerz.pdf", Slip("März 2025", 3)))).Should().Equal("Rejected");
        (await View(other)).GetProperty("wages").GetProperty("documents").GetArrayLength().Should().Be(0);

        var (profile, id) = await Create(TaxId);
        await Upload(id, ("Lohn-Alex.pdf", Slip("Januar 2024", 1)));
        // Ein Beleg aus einem anderen Jahr wird gespeichert, zählt hier aber nicht.
        (await View(id)).GetProperty("wages").GetProperty("values").EnumerateObject().Should().BeEmpty();

        await using var db = new NpgsqlConnection(_postgres.GetConnectionString());
        await db.OpenAsync();
        await using var read = new NpgsqlCommand("""SELECT w::text FROM "WageDocuments" w""", db);
        var row = (string)(await read.ExecuteScalarAsync())!;
        row.Should().NotContainAny(TaxId, "Lohn-Alex", "3000", "%PDF", Convert.ToBase64String("%PDF-1.4"u8.ToArray())[..8]);

        await _client.DeleteAsync($"/api/tax-profiles/{profile}");
        await using var count = new NpgsqlCommand("""SELECT count(*) FROM "WageDocuments" """, db);
        (await count.ExecuteScalarAsync()).Should().Be(0L);
    }
}
