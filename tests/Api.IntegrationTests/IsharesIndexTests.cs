using System.Globalization;
using System.Net;
using System.Text.Json;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Indizes aus den deutschen Fondsseiten, mit nachgestellten Antworten im Aufbau der echten.</summary>
public class IsharesIndexTests
{
    private static readonly DateOnly Day = new(2026, 12, 22);

    private static string D(DateOnly day) => day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    private static string Wrap(string component, string container, string data) => "{\"componentsByNameMap\":{\"" + component + "\":{\"containersByNameMap\":{\"" + container + "\":{\"dataPointsByNameMap\":" + data + "}}}}}";

    /// <summary>Zwei Tage Verlauf oder zwei Aktien samt Bargeld.</summary>
    internal static string Page(string component, DateOnly day) => component == "performance"
        ? Wrap("performance", "chart", $$$"""{"performanceData":{"asOfDate":[{{{D(day.AddDays(-1))}}},{{{D(day)}}}],"value":["10000.0","10100.0"]}}""")
        : Wrap("holdings", "all", $$$"""
            {"asOfDate":{"value":{{{D(day)}}}},"assetClass":{"value":["Aktien","Geldmarkt","Aktien"]},"ticker":{"value":["AIR","EUR","SAP"]},"issueName":{"value":["AIRBUS","EUR CASH","SAP"]},
            "sectorName":{"value":["Industrie","Cash","IT"]},"countryOfRisk":{"value":["Frankreich",null,"Deutschland"]},"holdingPercent":{"value":[40.5,0.5,59]}}
            """);

    private sealed class Web(bool holdings = true) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var component = System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query)["component"]!;
            return Task.FromResult(component == "holdings" && !holdings ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : new(HttpStatusCode.OK) { Content = new StringContent(Page(component, Day)) });
        }
    }

    private sealed class Ecb(string csv) : IEcbRateSource
    {
        public int Asked { get; private set; }
        public Task<string> FetchCsvAsync(CancellationToken cancellationToken)
        {
            Asked++;
            return Task.FromResult(csv);
        }
    }

    private static readonly Ecb Rates = new("Date,USD,GBP\n2026-12-22,1.2,0.8\n2026-12-21,1.25,0.5\n");

    private static IsharesIndex Source(string currency, Ecb? ecb = null, bool holdings = true) => new(new(new Web(holdings)) { BaseAddress = new("https://quelle.example") }, new(ecb ?? Rates), "probe", 1, currency);

    [Theory]
    [InlineData("EUR", 12500, 12120)]
    [InlineData("USD", 10000, 10100)]
    [InlineData("GBP", 25000, 15150)]
    public async Task Verlauf_kommt_in_Dollar_egal_worin_der_Fonds_rechnet(string currency, int first, int second)
    {
        var series = await Source(currency).FetchAsync(null, CancellationToken.None);

        series["index-probe"].Should().Equal(new SeriesPoint(Day.AddDays(-1), first), new SeriesPoint(Day, second));
    }

    [Fact]
    public async Task Tage_nach_dem_letzten_Wechselkurs_warten_auf_ihn()
    {
        var series = await Source("EUR", new("Date,USD\n2026-12-21,1.25\n")).FetchAsync(null, CancellationToken.None);
        series["index-probe"].Should().ContainSingle().Which.Day.Should().Be(Day.AddDays(-1));
    }

    [Fact]
    public async Task Aktien_stehen_mit_denselben_Bezeichnungen_da_wie_in_den_uebrigen_Dateien()
    {
        var source = Source("EUR");
        await source.FetchAsync(null, CancellationToken.None);

        source.Report!.Day.Should().Be(Day);
        source.Report.Holdings.Should().Equal(new FundHolding("SAP", "SAP", "Information Technology", "Germany", 59m, null), new FundHolding("AIR", "AIRBUS GROUP", "Industrials", "France", 40.5m, null));
    }

    [Fact]
    public async Task Fehlt_die_Zusammensetzung_bleibt_der_Verlauf()
    {
        var source = Source("EUR", holdings: false);
        (await source.FetchAsync(Day.AddDays(30), CancellationToken.None))["index-probe"].Should().BeEmpty("alles davon ist schon bekannt");
        source.Report.Should().BeNull();
    }

    [Fact]
    public async Task Mehrere_Quellen_teilen_sich_einen_Abruf_der_Wechselkurse()
    {
        var ecb = new Ecb("Date,USD,GBP\n2026-12-22,1.2,0.8\n");
        var sheet = new EcbSheet(ecb);
        await Task.WhenAll(sheet.PerEuroAsync("USD", CancellationToken.None), sheet.PerEuroAsync("GBP", CancellationToken.None));
        ecb.Asked.Should().Be(1);
    }

    [Fact]
    public void Jeder_Index_des_Katalogs_hat_eine_Quelle() =>
        IsharesIndex.All.Select(i => KryptoSteuer.Application.Market.MarketIds.Index(i.Id)).Should().BeEquivalentTo(AssetCatalog.Stocks.Select(a => a.Series).Where(s => s.StartsWith("index-", StringComparison.Ordinal)));
}
