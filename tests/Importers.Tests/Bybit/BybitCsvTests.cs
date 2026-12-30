using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Kraken;
using KryptoSteuer.Importers.Tests.Exchanges;

namespace KryptoSteuer.Importers.Tests.Bybit;

public class BybitCsvTests
{
    private const string Preamble = "UID: 1000001,Company Name:,Country: ";
    private const string Header = "Uid,Currency,Contract,Type,Direction,Quantity,Position,Filled Price,Funding,Fee Paid,Cash Flow,Change,Wallet Balance,Action,Time(UTC)";

    // Der Abruf von Bybit hat ein eigenes Bündel; hier zählt nur, was die Datei ergibt.
    private readonly ExchangeFileTest _test = new(new BybitCsvImporter(), new KrakenApiImporter());

    [Fact]
    public async Task Liest_Kauf_und_Verkauf_mit_beiden_Seiten()
    {
        var run = await _test.FileAsync(Preamble, Header,
            "1000001,BTC,BTCUSDT,TRADE,BUY,0.01,0,50000,0,-0.00001,0.01,0.00999,0.00999,--,2024-03-05 10:00:00",
            "1000001,USDT,BTCUSDT,TRADE,BUY,-500,0,50000,0,0,-500,-500,1500,--,2024-03-05 10:00:00",
            "1000001,SOL,SOLEUR,TRADE,SELL,-2,0,100,0,0,-2,-2,0,--,2024-03-06 10:00:00",
            "1000001,EUR,SOLEUR,TRADE,SELL,200,0,100,0,-0.2,200,199.8,199.8,--,2024-03-06 10:00:00");

        _test.Lines().Should().Equal("Trade +0.01 BTC -500 USDT fee-0.00001 BTC", "Sell +200 EUR -2 SOL fee-0.2 EUR");
        run.Report.Errors.Should().BeEmpty();
        run.Report.RowsRead.Should().Be(4);
    }

    [Fact]
    public async Task Mehrere_Ausfuehrungen_in_einer_Sekunde_finden_ueber_den_Kurs_zusammen()
    {
        await _test.FileAsync(Header,
            "1,BTC,BTCUSDT,TRADE,BUY,0.01,0,50000,0,0,0.01,0.01,0.01,--,2024-03-05 10:00:00",
            "1,BTC,BTCUSDT,TRADE,BUY,0.02,0,50010,0,0,0.02,0.02,0.03,--,2024-03-05 10:00:00",
            "1,USDT,BTCUSDT,TRADE,BUY,-1000.2,0,50010,0,0,-1000.2,-1000.2,1000,--,2024-03-05 10:00:00",
            "1,USDT,BTCUSDT,TRADE,BUY,-500,0,50000,0,0,-500,-500,500,--,2024-03-05 10:00:00");

        _test.Lines().Should().Equal("Trade +0.01 BTC -500 USDT", "Trade +0.02 BTC -1000.2 USDT");
        _test.Store.Transactions.Select(t => t.ExternalId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Futures_trennen_Ergebnis_Gebuehr_und_Funding()
    {
        await _test.FileAsync(Header,
            "1,USDT,ETHUSDT,TRADE,SELL,-1,0,3000,0,-1.5,40,38.5,1038.5,CLOSE,2024-03-05 10:00:00",
            "1,USDT,ETHUSDT,TRADE,BUY,1,1,3000,0,-1.5,0,-1.5,1037,OPEN,2024-03-05 11:00:00",
            "1,USDT,ETHUSDT,SETTLEMENT,BUY,1,1,3000,-0.3,0,0,-0.3,1036.7,--,2024-03-05 16:00:00",
            "1,BTC,BTCUSD,TRADE,SELL,-100,0,50000,0,-0.000001,0.0002,0.000199,1,CLOSE,2024-03-05 17:00:00");

        _test.Lines().Should().Equal(
            "FuturesPnL +40 USDT fee-1.5 USDT", "Fee -1.5 USDT", "FundingFee -0.3 USDT", "FuturesPnL +0.0002 BTC fee-0.000001 BTC");
    }

    [Theory]
    [InlineData("-1.5", "38.5")]
    [InlineData("1.5", "38.5")]
    [InlineData("0.5", "40.5")]
    public async Task Das_Vorzeichen_der_Gebuehr_ergibt_sich_aus_der_Summe(string fee, string change)
    {
        await _test.FileAsync(Header, $"1,USDT,ETHUSDT,TRADE,SELL,-1,0,3000,0,{fee},40,{change},1038.5,CLOSE,2024-03-05 10:00:00");

        _test.Lines().Should().Equal(change == "40.5" ? "FuturesPnL +40.5 USDT" : "FuturesPnL +40 USDT fee-1.5 USDT");
    }

    [Fact]
    public async Task Umtausch_Ueberweisung_und_Unbekanntes()
    {
        var run = await _test.FileAsync(Header,
            "1,USDT,,TRANSFER_IN,--,0,0,0,0,0,100,100,100,--,2024-03-05 09:00:00",
            "1,USDT,,CURRENCY_SELL,--,0,0,0,0,0,-60,-60,40,--,2024-03-05 10:00:00",
            "1,SOL,,CURRENCY_BUY,--,0,0,0,0,0,0.5,0.5,0.5,--,2024-03-05 10:00:00",
            "1,SOL,,ERFUNDEN,--,0,0,0,0,0,0.1,0.1,0.6,--,2024-03-05 12:00:00");

        _test.Lines().Should().Equal("~Unknown", "Trade +0.5 SOL -60 USDT", "?Unknown +0.1 SOL");
        run.Report.Warnings.Should().ContainSingle(w => w.StartsWith("1 Überträge"));
    }

    [Fact]
    public async Task Widerspruechliches_und_Einseitiges_wird_gemeldet_oder_geprueft()
    {
        var run = await _test.FileAsync(Header,
            "1,USDT,ETHUSDT,TRADE,SELL,-1,0,3000,0,-1.5,40,99,1038.5,CLOSE,2024-03-05 10:00:00",
            "1,ETH,ETHUSDT,TRADE,BUY,1,0,3000,0,0,1,1,1,--,2024-03-05 12:00:00");

        run.Report.Errors.Should().ContainSingle();
        _test.Lines().Should().Equal("?Unknown +1 ETH");
    }

    [Fact]
    public async Task Ein_zweites_Hochladen_verdoppelt_nichts()
    {
        string[] file = [Preamble, Header, "1,USDT,ETHUSDT,TRADE,SELL,-1,0,3000,0,-1.5,40,38.5,1038.5,CLOSE,2024-03-05 10:00:00"];
        await _test.FileAsync(file);
        (await _test.FileAsync(file)).Report.New.Should().Be(0);
        _test.Lines().Should().HaveCount(1);
    }

    [Fact]
    public async Task Was_der_Abruf_schon_brachte_zaehlt_nicht_noch_einmal()
    {
        const long At = 1709632800123;
        var log = BundleTest.Json($$"""{"id":"L1","symbol":"ETHUSDT","category":"linear","side":"Sell","transactionTime":"{{At}}","type":"TRADE","qty":"1","size":"0","currency":"USDT","tradePrice":"3000","funding":"","fee":"1.5","cashFlow":"40","change":"38.5","tradeId":"T1"}""");
        var bundle = BybitBundle.Build(DateTimeOffset.UnixEpoch, DateTimeOffset.UtcNow, new BybitFetchResult([log], [], [], [], [], []), BybitSite.Global);
        var imports = new ImportService([new BybitApiImporter()], _test.Store, TimeProvider.System);
        await imports.SyncAsync(new ImportInput("b.json", Encoding.UTF8.GetBytes(bundle)), _test.Store.AccountId, BybitApiImporter.SourceName, CancellationToken.None);

        await _test.FileAsync(Header, "1,USDT,ETHUSDT,TRADE,SELL,-1,0,3000,0,-1.5,40,38.5,1038.5,CLOSE,2024-03-05 10:00:00");

        _test.Lines().Should().Equal("FuturesPnL +40 USDT fee-1.5 USDT");
    }

    [Fact]
    public void Erkennt_die_Datei_auch_ohne_Vorspann_und_ohne_Uid()
    {
        var importer = new BybitCsvImporter();
        importer.CanHandle(new ImportInput("a.csv", Encoding.UTF8.GetBytes(Preamble + "\n" + Header))).Should().BeTrue();
        importer.CanHandle(new ImportInput("a.csv", Encoding.UTF8.GetBytes(Header[4..]))).Should().BeTrue();
        importer.CanHandle(new ImportInput("b.csv", Fixtures.Read("bitget/futures-usdtm-mixed.csv"))).Should().BeFalse();
    }
}
