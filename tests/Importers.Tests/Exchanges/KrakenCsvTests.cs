using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Kraken;

namespace KryptoSteuer.Importers.Tests.Exchanges;

public class KrakenCsvTests
{
    private const string Header = "\"txid\",\"refid\",\"time\",\"type\",\"subtype\",\"aclass\",\"asset\",\"wallet\",\"amount\",\"fee\",\"balance\"";
    private static readonly string[] Trade =
    [
        "\"LA1\",\"TA1\",\"2024-03-05 10:00:00\",\"trade\",\"\",\"currency\",\"ZEUR\",\"spot / main\",-500.0000,1.2500,100.0000",
        "\"LA2\",\"TA1\",\"2024-03-05 10:00:00\",\"trade\",\"\",\"currency\",\"XXBT\",\"spot / main\",0.0100000000,0.0000000000,0.0100000000",
    ];

    private readonly ExchangeFileTest _test = new(new KrakenCsvImporter(), new KrakenApiImporter());

    [Fact]
    public async Task Das_Kontobuch_wird_zu_denselben_Buchungen_wie_beim_Abruf()
    {
        var run = await _test.FileAsync([Header, .. Trade,
            "\"LB1\",\"RB1\",\"2024-03-06 08:00:00\",\"deposit\",\"\",\"currency\",\"SOL\",\"spot / main\",5,0,5",
            "\"LC1\",\"RC1\",\"2024-03-07 08:00:00\",\"withdrawal\",\"\",\"currency\",\"SOL\",\"spot / main\",-2,0.01,2.99",
            "\"LD1\",\"RD1\",\"2024-03-08 08:00:00\",\"erfunden\",\"\",\"currency\",\"SOL\",\"spot / main\",1,0,3.99"]);

        _test.Lines().Should().Equal("Buy +0.01 BTC -500 EUR fee-1.25 EUR", "Deposit +5 SOL", "Withdrawal -2 SOL fee-0.01 SOL", "?Unknown +1 SOL");
        run.Report.RowsRead.Should().Be(5);
        run.Report.Errors.Should().BeEmpty();
        _test.Store.Transactions.Min(t => t.TimestampUtc).Should().Be(new DateTimeOffset(2024, 3, 5, 10, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Dieselbe_Datei_ein_zweites_Mal_bringt_nichts_Neues()
    {
        await _test.FileAsync([Header, .. Trade]);
        var again = await _test.FileAsync([Header, .. Trade]);

        again.Report.New.Should().Be(0);
        again.Report.Duplicates.Should().Be(1);
        _test.Lines().Should().HaveCount(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Datei_und_Abruf_zaehlen_nie_doppelt(bool fileFirst)
    {
        var at = new DateTimeOffset(2024, 3, 5, 10, 0, 0, TimeSpan.Zero);
        var ledger = new Dictionary<string, JsonElement>
        {
            ["LA1"] = BundleTest.Json($$"""{"refid":"TA1","time":{{at.ToUnixTimeSeconds()}}.4711,"type":"trade","subtype":"","aclass":"currency","asset":"ZEUR","amount":"-500.0000","fee":"1.2500"}"""),
            ["LA2"] = BundleTest.Json($$"""{"refid":"TA1","time":{{at.ToUnixTimeSeconds()}}.4711,"type":"trade","subtype":"","aclass":"currency","asset":"XXBT","amount":"0.0100000000","fee":"0"}"""),
        };
        var groups = KrakenApiImporter.Group(ledger, at.AddYears(1));

        if (fileFirst) await _test.FileAsync([Header, .. Trade]);
        await _test.ApiAsync(groups);
        if (!fileFirst) await _test.FileAsync([Header, .. Trade]);

        _test.Lines().Should().Equal("Buy +0.01 BTC -500 EUR fee-1.25 EUR");
    }

    [Fact]
    public async Task Eine_vorlaeufige_Zeile_zaehlt_nicht_neben_der_endgueltigen()
    {
        var run = await _test.FileAsync(Header,
            "\"\",\"RB1\",\"2024-03-06 07:50:00\",\"deposit\",\"\",\"currency\",\"SOL\",\"spot / main\",5,0,\"\"",
            "\"LB1\",\"RB1\",\"2024-03-06 08:00:00\",\"deposit\",\"\",\"currency\",\"SOL\",\"spot / main\",5,0,5",
            "\"\",\"RB2\",\"2024-03-09 07:50:00\",\"deposit\",\"\",\"currency\",\"SOL\",\"spot / main\",7,0,\"\"");

        _test.Lines().Should().Equal("Deposit +5 SOL");
        run.Report.Warnings.Should().ContainSingle(w => w.Contains("Zeile 4") && w.Contains("noch nicht abgeschlossen"));
    }

    [Fact]
    public async Task Unlesbare_Betraege_werden_gemeldet_statt_verschluckt()
    {
        var run = await _test.FileAsync(Header, "\"LB1\",\"RB1\",\"gestern\",\"deposit\",\"\",\"currency\",\"SOL\",\"spot / main\",5,0,5", "\"LB2\",\"RB2\"");

        _test.Lines().Should().BeEmpty();
        run.Report.Errors.Should().HaveCount(2);
    }

    [Fact]
    public void Erkennt_nur_das_Kontobuch_und_erklaert_die_Handelsuebersicht()
    {
        var importer = new KrakenCsvImporter();
        var trades = new ImportInput("trades.csv", Encoding.UTF8.GetBytes("\"txid\",\"ordertxid\",\"pair\",\"time\",\"type\",\"ordertype\",\"price\",\"cost\",\"fee\",\"vol\",\"margin\",\"misc\",\"ledgers\"\n"));

        importer.CanHandle(new ImportInput("ledgers.csv", Encoding.UTF8.GetBytes(Header + "\n"))).Should().BeTrue();
        importer.CanHandle(trades).Should().BeFalse();
        importer.Describe(trades)!.MissingReason.Should().Contain("Ledgers");
        importer.CanHandle(new ImportInput("bitvavo.csv", Fixtures.Read("bitvavo/bitvavo-sample.csv"))).Should().BeFalse();
    }
}
