using System.IO.Compression;
using System.Net;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Weltbank und CFTC mit nachgestellten Antworten.</summary>
public class FactorSourceTests
{
    private const string File = "https://thedocs.worldbank.org/en/doc/abc-0050012027/related/CMO-Historical-Data-Monthly.xlsx";
    internal const string Page = $"<a href=\"{File}\">Monthly prices</a>";
    private static readonly string[] Columns = ["Crude oil, Brent", "Natural gas, US", "Cocoa", "Coffee, Arabica", "Soybeans", "Maize", "Wheat, US HRW", "Sugar, world", "Aluminum", "Copper", "Gold", "Platinum", "Silver **"];

    /// <summary>Aufbau wie die echte Datei: verstecktes erstes Blatt, Texte in eigener Datei, fehlende Preise als „…“.</summary>
    internal static byte[] Prices(params string[] periods)
    {
        string[] texts = [.. Columns, .. periods, "…", "World Bank Commodity Price Data"];
        string Cell(char column, int row, string value) => $"<c r=\"{column}{row}\"{(Array.IndexOf(texts, value) is >= 0 and var i ? $" t=\"s\"><v>{i}" : $"><v>{value}")}</v></c>";
        const string main = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
        var rows = $"<row>{Cell('A', 1, "World Bank Commodity Price Data")}</row><row><c r=\"A5\"/>{string.Concat(Columns.Select((c, i) => Cell((char)('B' + i), 5, c)))}</row>"
            + string.Concat(periods.Select((p, r) => $"<row>{Cell('A', r + 6, p)}{string.Concat(Columns.Select((_, i) => Cell((char)('B' + i), r + 6, r == 0 && i == 0 ? "…" : $"{i + 1}.5")))}</row>"));
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            foreach (var (name, text) in new[]
            {
                ("xl/workbook.xml", $"<workbook {main} xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Mismatch Details\" r:id=\"rId1\"/><sheet name=\"Monthly Prices\" r:id=\"rId2\"/></sheets></workbook>"),
                ("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\"/></Relationships>"),
                ("xl/sharedStrings.xml", $"<sst {main}>{string.Concat(texts.Select(t => $"<si><t>{t}</t></si>"))}</sst>"), ("xl/worksheets/sheet2.xml", $"<worksheet {main}><sheetData>{rows}</sheetData></worksheet>"),
            })
                using (var writer = new StreamWriter(zip.CreateEntry(name).Open())) writer.Write(text);
        return stream.ToArray();
    }

    internal static string Report(params (string Code, string Day, int Open, int Long, int Short)[] rows) => "[" + string.Join(',', rows.Select(r =>
        $$"""{"cftc_contract_market_code":"{{r.Code}}","report_date_as_yyyy_mm_dd":"{{r.Day}}T00:00:00.000","open_interest_all":"{{r.Open}}","noncomm_positions_long_all":"{{r.Long}}","noncomm_positions_short_all":"{{r.Short}}"}""")) + "]";

    private sealed class Web(Func<Uri, HttpContent> answer) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = answer(request.RequestUri!) });
        }
    }

    [Fact]
    public async Task Weltbank_folgt_dem_Verweis_zur_Datei_des_Jahres()
    {
        var web = new Web(u => u.Host == "thedocs.worldbank.org" ? new ByteArrayContent(Prices("1960M01", "2026M11")) : new StringContent(Page));
        var source = new WorldBankPrices(new HttpClient(web) { BaseAddress = new("https://www.worldbank.org") });
        var series = await source.FetchAsync(null, CancellationToken.None);
        web.Asked.Select(u => u.ToString()).Should().Equal("https://www.worldbank.org/en/research/commodity-markets", File);
        series.Keys.Should().BeEquivalentTo(source.Series);
        series["wb-gold"].Should().Equal(new SeriesPoint(new(1960, 1, 1), 11.5m), new SeriesPoint(new(2026, 11, 1), 11.5m));
        series["wb-silver"].Should().HaveCount(2, "Sterne hinter dem Namen sind nur Fußnoten");
        series["wb-oil"].Should().Equal(new SeriesPoint(new(2026, 11, 1), 1.5m));
    }

    [Fact]
    public async Task Weltbank_ohne_Verweis_oder_mit_fremder_Datei_scheitert_laut()
    {
        var source = new WorldBankPrices(new HttpClient(new Web(_ => new StringContent("umgebaut"))) { BaseAddress = new("https://www.worldbank.org") });
        await source.Invoking(s => s.FetchAsync(null, CancellationToken.None)).Should().ThrowAsync<FormatException>().WithMessage("*verweist nicht mehr*");
        var direct = new Web(_ => new ByteArrayContent(Prices("2026M11")));
        await new WorldBankPrices(new HttpClient(direct) { BaseAddress = new("https://www.worldbank.org") }, File).FetchAsync(null, CancellationToken.None);
        direct.Asked.Should().ContainSingle("eine feste Adresse aus den Einstellungen braucht die Seite nicht");
    }

    [Fact]
    public async Task Positionen_sind_Kaeufe_minus_Verkaeufe_der_Spekulanten_gemessen_an_allen_Kontrakten()
    {
        var web = new Web(_ => new StringContent(Report(("088691", "2026-12-14", 200, 100, 40), ("088691", "2026-12-21", 400, 100, 200), ("067651", "2026-12-21", 0, 1, 1), ("999999", "2026-12-21", 1, 1, 1))));
        var source = new FuturesPositions(new HttpClient(web) { BaseAddress = new("https://publicreporting.cftc.gov") });
        var series = await source.FetchAsync(new(2026, 12, 14), CancellationToken.None);
        series.Keys.Should().BeEquivalentTo(source.Series);
        series["cot-gold"].Should().Equal(new SeriesPoint(new(2026, 12, 14), 30), new SeriesPoint(new(2026, 12, 21), -25));
        series["cot-oil"].Should().BeEmpty("ohne offene Kontrakte gibt es keinen Anteil");
        Uri.UnescapeDataString(web.Asked.Single().Query).Should().Contain("report_date_as_yyyy_mm_dd >= '2026-11-16'").And.Contain("'088691'");
    }
}
