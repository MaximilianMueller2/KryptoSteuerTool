using System.IO.Compression;
using System.Net;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>OECD, US-Energiebehörde und US-Landwirtschaftsministerium mit nachgestellten Antworten im Aufbau der echten.</summary>
public class StorySourceTests
{
    internal const string IndicatorHeader = "DATAFLOW,REF_AREA,FREQ,MEASURE,UNIT_MEASURE,ACTIVITY,ADJUSTMENT,TRANSFORMATION,TIME_PERIOD,OBS_VALUE,OBS_STATUS,UNIT_MULT,DECIMALS,BASE_PER";
    internal const string PriceHeader = "DATAFLOW,REF_AREA,FREQ,METHODOLOGY,MEASURE,UNIT_MEASURE,EXPENDITURE,ADJUSTMENT,TRANSFORMATION,TIME_PERIOD,OBS_VALUE,OBS_STATUS,UNIT_MULT,BASE_PER,DURABILITY,DECIMALS";

    internal static string Indicator(string area, string measure, string transformation, string period, string value) => $"OECD:X(4.0),{area},M,{measure},IX,_Z,_Z,{transformation},{period},{value},A,0,1,";
    internal static string Price(string area, string method, string period, string value) => $"OECD:Y(1.0),{area},M,{method},CPI,PA,_T,N,GY,{period},{value},A,,,,2";

    internal static string Stocks(params (string Month, string Week, string Value)[] rows) => "<table>" + string.Concat(rows.GroupBy(r => r.Month).Select(m =>
        $"<tr>\n <td class='B6'>&nbsp;&nbsp;{m.Key}</td>\n{string.Concat(m.Select(w => $" <td class='B5'>{w.Week}&nbsp;</td>\n <td class='B3'>{w.Value}&nbsp;&nbsp;&nbsp;</td>\n"))} <td class='B5'>&nbsp;</td>\n <td class='B3'>&nbsp;&nbsp;&nbsp;</td>\n </tr>")) + "</table>";

    internal static byte[] Crops(string name, string use, params (int Year, string Country, int Left, int Used)[] rows)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        using (var writer = new StreamWriter(zip.CreateEntry("psd.csv").Open()))
        {
            writer.WriteLine("Commodity_Code,Commodity_Description,Country_Code,Country_Name,Market_Year,Calendar_Year,Month,Attribute_ID,Attribute_Description,Unit_ID,Unit_Description,Value");
            foreach (var (year, country, left, used) in rows)
                foreach (var (kind, value) in new[] { ("Ending Stocks", left), (use, used), ("Exports", 5) })
                    writer.WriteLine($"0410000,\"{name}\",XX,\"{country}\",{year},{year},12,176,{kind},08,(1000 MT),{value}.0000");
        }

        return stream.ToArray();
    }

    private sealed class Web(Func<Uri, HttpContent> answer) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = answer(request.RequestUri!) });
        }
    }

    private static HttpClient Client(Web web) => new(web) { BaseAddress = new("https://quelle.example") };

    [Fact]
    public async Task OECD_liefert_alle_Laender_in_zwei_Abrufen_und_ergaenzt_die_Inflation()
    {
        var web = new Web(u => new StringContent(u.AbsolutePath.Contains("DF_KEI", StringComparison.Ordinal)
            ? string.Join('\n', IndicatorHeader, Indicator("DEU", "LI", "_Z", "2026-11", "101.05"), Indicator("DEU", "LI", "_Z", "2026-10", "100.9"), Indicator("FRA", "CP", "GY", "2025-12", "0.8"), Indicator("FRA", "CP", "G1", "2025-12", "0.1"),
                Indicator("EA20", "IRLT", "_Z", "2026-11", "4.01"), Indicator("SWE", "UNEMP", "_Z", "2026-10", "NaN"))
            : string.Join('\n', PriceHeader, Price("FRA", "N", "2025-12", "0.9"), Price("FRA", "N", "2026-11", "2.843"), Price("FRA", "HICP", "2026-11", "3.1"), Price("EA", "HICP", "2026-11", "3.8"))));
        var series = await new OecdCountries(Client(web)).FetchAsync(new(2026, 11, 1), CancellationToken.None);

        web.Asked.Should().HaveCount(2).And.OnlyContain(u => u.Query.Contains("startPeriod=2023-11", StringComparison.Ordinal), "drei Jahre werden neu geladen, weil die OECD sie ändert");
        series["oecd-li-deu"].Should().Equal(new SeriesPoint(new(2026, 10, 1), 100.9m), new SeriesPoint(new(2026, 11, 1), 101.05m));
        series["oecd-cp-fra"].Should().Equal([new(new(2025, 12, 1), 0.9m), new(new(2026, 11, 1), 2.843m)], "die neuere Reihe gilt, und zwar in der nationalen Berechnung");
        series["oecd-cp-ea20"].Should().ContainSingle();
        series["oecd-irlt-ea20"].Should().ContainSingle();
        series.Should().NotContainKey("oecd-unemp-swe", "„NaN“ ist keine Zahl");
    }

    [Fact]
    public void OECD_nennt_nur_Reihen_die_bis_heute_laufen() =>
        new OecdCountries(new()).Series.Should().HaveCount(15).And.Contain("oecd-li-chn").And.OnlyContain(s => Countries.Codes.Any(c => s == StoryIds.Oecd(StoryIds.Leading, c)));

    [Fact]
    public async Task Energielager_kommen_aus_der_Tabelle_mit_einer_Zeile_je_Monat()
    {
        var web = new Web(_ => new StringContent(Stocks(("1982-Aug", "08/20", "338,764"), ("2026-Dec", "12/11", "420,100"), ("2026-Dec", "12/18", "419,000"))));
        var series = await new EnergyStocks(Client(web)).FetchAsync(new(2026, 12, 11), CancellationToken.None);
        series[StoryIds.OilStocks].Should().Equal(new SeriesPoint(new(2026, 12, 11), 420_100), new SeriesPoint(new(2026, 12, 18), 419_000));
        series.Keys.Should().BeEquivalentTo(StoryIds.OilStocks, StoryIds.GasStocks, StoryIds.DieselStocks, StoryIds.PetrolStocks);
        FluentActions.Invoking(() => EnergyStocks.Parse("<html>Wartung</html>")).Should().Throw<FormatException>("eine leere Seite ist kein leeres Lager");
    }

    [Fact]
    public async Task Erdgas_unter_der_Erde_kommt_aus_der_Tabelle_mit_einer_Zeile_je_Jahr()
    {
        static string Row(int year, params string[] months) => $"<tr><td class='B4'>&nbsp;&nbsp;{year}</td>{string.Concat(months.Select(m => $"<td class='B3'>{m}</td>"))}</tr>";
        var web = new Web(_ => new StringContent("<table>" + Row(2020, "1,000", "NA", "3,000") + Row(2026, "7,000", "8,000", "&nbsp;") + "</table>"));
        var source = new GasStorage(Client(web));
        (await source.FetchAsync(null, CancellationToken.None))[StoryIds.GasStorage].Should().Equal(new SeriesPoint(new(2020, 1, 1), 1000), new SeriesPoint(new(2020, 3, 1), 3000), new SeriesPoint(new(2026, 1, 1), 7000), new SeriesPoint(new(2026, 2, 1), 8000));
        (await source.FetchAsync(new(2026, 1, 1), CancellationToken.None))[StoryIds.GasStorage].Should().HaveCount(2, "berichtigt werden nur die letzten Jahre");
        FluentActions.Invoking(() => GasStorage.Parse("<html>Wartung</html>")).Should().Throw<FormatException>();
    }

    [Fact]
    public async Task Vorraete_der_Welt_sind_die_Summe_der_Laender()
    {
        var web = new Web(u => new ByteArrayContent(u.AbsolutePath switch
        {
            var p when p.Contains("grains", StringComparison.Ordinal) => Crops("Wheat", "Domestic Consumption", (2025, "Egypt", 10, 50), (2025, "Korea, South", 20, 50), (2026, "Egypt", 40, 100)),
            var p when p.Contains("oilseeds", StringComparison.Ordinal) => Crops("Oilseed, Soybean", "Domestic Consumption", (2026, "Brazil", 25, 100)),
            var p when p.Contains("sugar", StringComparison.Ordinal) => Crops("Sugar, Centrifugal", "Human Dom. Consumption", (2026, "Brazil", 20, 100)),
            _ => Crops("Coffee, Green", "Domestic Consumption", (2026, "Brazil", 15, 100)),
        }));
        var series = await new CropReserves(Client(web)).FetchAsync(null, CancellationToken.None);
        web.Asked.Should().HaveCount(4, "Weizen und Mais stehen in einer Datei");
        series["usda-wheat"].Should().Equal(new SeriesPoint(new(2025, 1, 1), 30), new SeriesPoint(new(2026, 1, 1), 40));
        series["usda-soy"].Should().Equal([new(new(2026, 1, 1), 25)], "ein Komma im Namen trennt keine Spalten");
        series["usda-corn"].Should().BeEmpty();
        series["usda-coffee"].Should().ContainSingle();
        series["usda-sugar"].Should().ContainSingle();
    }

    [Fact]
    public void Fondsdatei_nennt_nur_Aktien_mit_Anteil()
    {
        string[] header = ["Ticker", "Name", "Sector", "Asset Class", "Market Value", "Weight (%)", "Price", "Location"];
        var sheets = new Dictionary<string, List<string[]>>
        {
            ["Holdings"] = [["iShares"], ["Fund Holdings as of", "Dec 24, 2026"], header, ["B", "B AG", "Industrials", "Equity", "1", "11.13816", "282.09", "Germany"], ["A", "A AG", "Energy", "Equity", "1", "20.5", "--", "Germany"], ["USD", "USD CASH", "Cash", "Cash", "1", "0.4", "100", "United States"], ["fußnote"]],
        };
        var report = IsharesFund.ReportOf("ewg", sheets)!;
        report.Day.Should().Be(new DateOnly(2026, 12, 24));
        report.Holdings.Should().Equal(new FundHolding("A", "A AG", "Energy", "Germany", 20.5m, null), new FundHolding("B", "B AG", "Industrials", "Germany", 11.13816m, 282.09m));
        sheets["Holdings"][2] = [.. header.Select(h => h == "Weight (%)" ? "Market Weight" : h)];
        IsharesFund.ReportOf("ivv", sheets)!.Holdings.Should().HaveCount(2, "die Datei zum S&P 500 nennt den Anteil anders");
        IsharesFund.ReportOf("ewg", new Dictionary<string, List<string[]>> { ["Holdings"] = [["Ticker", "Name"]] }).Should().BeNull("ein anderer Aufbau hält den Kurs nicht auf");
    }
}
