using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Coinbase;

namespace KryptoSteuer.Importers.Tests.Exchanges;

public class CoinbaseCsvTests
{
    private const string Header = "ID,Timestamp,Transaction Type,Asset,Quantity Transacted,Price Currency,Price at Transaction,Subtotal,Total (inclusive of fees and/or spread),Fees and/or Spread,Notes";
    private static readonly string[] Preamble = ["", "Transactions", "User,Kim Muster,00000000-0000-0000-0000-000000000000"];

    private readonly ExchangeFileTest _test = new(new CoinbaseCsvImporter(), new CoinbaseApiImporter());

    [Fact]
    public async Task Liest_Kauf_Verkauf_Umtausch_und_Bewegungen_unter_dem_Vorspann()
    {
        var run = await _test.FileAsync([.. Preamble, Header,
            "c1,2024-03-05 10:00:00 UTC,Buy,BTC,0.01,EUR,€50000.00,€500.00,€507.50,€7.50,Bought 0.01 BTC for 507.50 EUR",
            "c2,2024-03-06 10:00:00 UTC,Sell,BTC,-0.004,EUR,€60000.00,€240.00,€236.00,€4.00,Sold 0.004 BTC for 236.00 EUR",
            "c3,2024-03-07 10:00:00 UTC,Convert,BTC,-0.002,EUR,€60000.00,€118.00,€120.00,€2.00,Converted 0.002 BTC to 0.04 ETH",
            "c4,2024-03-08 10:00:00 UTC,Staking Income,ETH,0.001,EUR,€3000.00,€3.00,€3.00,€0.00,",
            "c5,2024-03-09 10:00:00 UTC,Send,ETH,-0.02,EUR,€3000.00,-€60.00,-€60.00,€0.00,Sent 0.02 ETH to an external account",
            "c6,2024-03-10 10:00:00 UTC,Receive,SOL,3,EUR,€100.00,€300.00,€300.00,€0.00,Received 3 SOL from an external account",
            "c7,2024-03-11 10:00:00 UTC,Erfundene Art,SOL,-1,EUR,€100.00,€100.00,€100.00,€0.00,"]);

        _test.Lines().Should().Equal(
            "Buy +0.01 BTC -500 EUR fee-7.5 EUR", "Sell +240 EUR -0.004 BTC fee-4 EUR", "Trade +0.04 ETH -0.002 BTC", "Staking +0.001 ETH",
            "Withdrawal -0.02 ETH", "Deposit +3 SOL", "?Unknown -1 SOL");
        run.Report.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Liest_auch_den_aelteren_Aufbau_mit_positiven_Mengen()
    {
        await _test.FileAsync(
            "Timestamp,Transaction Type,Asset,Quantity Transacted,Spot Price Currency,Spot Price at Transaction,Subtotal,Total (inclusive of fees and/or spread),Fees and/or Spread,Notes",
            "2021-03-05T10:00:00Z,Advanced Trade Sell,ETH,2,EUR,1500,3000,2990,10,Sold 2 ETH for 2990 EUR",
            "2021-03-06T10:00:00Z,Convert,ETH,1,EUR,1500,1480,1500,20,\"Converted 1 ETH to 1,480.5 USDC\"");

        _test.Lines().Should().Equal("Sell +3000 EUR -2 ETH fee-10 EUR", "Trade +1480.5 USDC -1 ETH");
    }

    [Fact]
    public async Task Was_die_Datei_nicht_eindeutig_sagt_geht_zur_Pruefung()
    {
        await _test.FileAsync(Header,
            "c1,2024-03-05 10:00:00 UTC,Convert,BTC,-0.002,EUR,€60000.00,€118.00,€120.00,€2.00,",
            "c2,2024-03-06 10:00:00 UTC,Buy,BTC,0.01,EUR,€50000.00,€500.00,€600.00,€7.50,Bought 0.01 BTC for 600 EUR",
            "c3,2024-03-07 10:00:00 UTC,Advanced Trade Buy,BTC,0.01,EUR,€50000.00,€500.00,€503.00,€3.00,Bought 0.01 BTC for 540 USDC on BTC-USDC");

        _test.Lines().Should().Equal("?Unknown -0.002 BTC", "?Buy +0.01 BTC -500 EUR fee-7.5 EUR", "?Trade +0.01 BTC -540 USDC");
    }

    [Fact]
    public async Task Fehlende_oder_mehrdeutige_Zahlen_sind_Fehler_und_nie_null()
    {
        var run = await _test.FileAsync(Header,
            "c1,2024-03-05 10:00:00 UTC,Buy,BTC,0.01,EUR,,,,,Bought 0.01 BTC",
            "c2,2024-03-05 10:00:00 UTC,Send,BTC,\"0,01\",EUR,,,,,");

        _test.Lines().Should().BeEmpty();
        run.Report.Errors.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Datei_und_Abruf_zaehlen_nie_doppelt_obwohl_sie_die_Gebuehr_anders_zeigen(bool fileFirst)
    {
        // Die Schnittstelle nennt den Betrag samt Gebühr, die Datei beides getrennt; auch die Nummern unterscheiden sich.
        var groups = CoinbaseApiImporter.Group(
        [
            BundleTest.Json("""{"id":"x1","type":"buy","status":"completed","amount":{"amount":"0.01","currency":"BTC"},"native_amount":{"amount":"507.50","currency":"EUR"},"created_at":"2024-03-05T10:00:00Z","buy":{"id":"b9"}}"""),
            BundleTest.Json("""{"id":"x2","type":"trade","status":"completed","amount":{"amount":"-0.002","currency":"BTC"},"created_at":"2024-03-07T10:00:00Z","trade":{"id":"c9"}}"""),
            BundleTest.Json("""{"id":"x3","type":"trade","status":"completed","amount":{"amount":"0.04","currency":"ETH"},"created_at":"2024-03-07T10:00:00Z","trade":{"id":"c9"}}"""),
        ], new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        string[] file = [.. Preamble, Header,
            "c1,2024-03-05 10:00:00 UTC,Buy,BTC,0.01,EUR,€50000.00,€500.00,€507.50,€7.50,Bought 0.01 BTC for 507.50 EUR",
            "c3,2024-03-07 10:00:00 UTC,Convert,BTC,-0.002,EUR,€60000.00,€118.00,€120.00,€2.00,Converted 0.002 BTC to 0.04 ETH"];

        if (fileFirst) await _test.FileAsync(file);
        await _test.ApiAsync(groups);
        if (!fileFirst) await _test.FileAsync(file);

        _test.Lines().Should().Equal(fileFirst
            ? ["Buy +0.01 BTC -500 EUR fee-7.5 EUR", "Trade +0.04 ETH -0.002 BTC"]
            : ["Buy +0.01 BTC -507.5 EUR", "Deposit +507.5 EUR", "Trade +0.04 ETH -0.002 BTC"]);
    }

    [Fact]
    public async Task Zwei_gleiche_Zeilen_ohne_Nummer_sind_zwei_Buchungen_aber_nur_einmal_je_Datei()
    {
        const string Old = "Timestamp,Transaction Type,Asset,Quantity Transacted,Spot Price Currency,Spot Price at Transaction,Subtotal,Total (inclusive of fees and/or spread),Fees and/or Spread,Notes";
        const string Row = "2021-03-05T10:00:00Z,Receive,ETH,2,EUR,1500,,,,Received 2 ETH";

        await _test.FileAsync(Old, Row, Row);
        await _test.FileAsync(Old, Row, Row);

        _test.Lines().Should().Equal("Deposit +2 ETH", "Deposit +2 ETH");
    }

    [Fact]
    public void Erkennt_nur_den_Bericht_von_Coinbase()
    {
        var importer = new CoinbaseCsvImporter();
        importer.CanHandle(new ImportInput("x.csv", Encoding.UTF8.GetBytes(string.Join('\n', [.. Preamble, Header])))).Should().BeTrue();
        importer.CanHandle(new ImportInput("b.csv", Fixtures.Read("bitvavo/bitvavo-sample.csv"))).Should().BeFalse();
        importer.CanHandle(new ImportInput("t.csv", Fixtures.Read("traderepublic/traderepublic-sample.csv"))).Should().BeFalse();
    }
}
