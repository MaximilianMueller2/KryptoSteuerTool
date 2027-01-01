using System.Globalization;
using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Importers.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Bitget;

/// <summary>Bitget "Export spot transactions": jede Buchung ist eine Zeile je Coin, ein Trade also zwei Zeilen. Alle Daten sind synthetisch.</summary>
public class BitgetSpotCsvTests
{
    private const string Header = "order,Date,Coin,Type,Amount,Fee,Available";
    private readonly InMemoryImportStore _store = new();
    private readonly ImportService _service;

    public BitgetSpotCsvTests() =>
        _service = new ImportService([new BitgetCsvImporter(), new BitgetApiImporter()], _store,
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero)));

    private static DateTimeOffset Utc(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    /// <summary>Zeile wie im Export (Zeit in UTC+1, Nummer mit Tabulator und enthaltener Zeit).</summary>
    private static string Row(string utc, int seq, string coin, string type, string amount, string fee, string available)
    {
        var time = Utc(utc);
        var id = ((time - BitgetOrderId.Epoch).Ticks / TimeSpan.TicksPerMillisecond << 22) + seq;
        return $"\t{id},{time.AddHours(1):yyyy-MM-dd HH:mm:ss},{coin},{type},{amount},{fee},{available}";
    }

    /// <summary>Export: neueste Zeile zuerst.</summary>
    private static ImportInput File(params string[] chronological) =>
        new("Export spot transactions.csv", Encoding.UTF8.GetBytes("\uFEFF" + Header + "\r\n" + string.Join("\r\n", chronological.Reverse()) + "\r\n"));

    private async Task<ImportReport> Import(ImportInput file)
    {
        var run = await _service.PreviewAsync(file, _store.AccountId, null, CancellationToken.None);
        return (await _service.CommitAsync(run.Id, CancellationToken.None)).Report;
    }

    private string Symbol(TransactionLeg leg) => _store.Assets.Single(a => a.Id == leg.AssetId).Symbol;

    private string Legs(Transaction t) => string.Join(" ", t.Legs
        .OrderBy(l => l.IsFee).ThenBy(l => l.Direction)
        .Select(l => $"{(l.IsFee ? "fee" : l.Direction == LegDirection.In ? "+" : "-")}{l.Amount.ToString("0.########", CultureInfo.InvariantCulture)}{Symbol(l)}"));

    [Fact]
    public async Task Kauf_und_Verkauf_werden_aus_zwei_Zeilen_zu_einer_Buchung_mit_Gebuehr_und_Zeitzone_aus_der_Nummer()
    {
        var report = await Import(File(
            Row("2026-01-05T10:00:00", 1, "USDT", "Deposit", "1000", "0", "1000"),
            Row("2026-01-05T11:00:00", 1, "USDT", "Sell", "-100", "0", "900"),
            Row("2026-01-05T11:00:00", 2, "XRP", "Buy", "50", "-0.05", "49.95"),
            Row("2026-07-05T11:00:00", 1, "USDT", "Buy", "60", "-0.06", "959.94"),
            Row("2026-07-05T11:00:00", 2, "XRP", "Sell", "-20", "0", "29.95")));

        report.RowsRead.Should().Be(5);
        report.New.Should().Be(3);
        report.Errors.Should().BeEmpty();
        report.NeedsReview.Should().Be(0);
        report.Warnings.Should().ContainSingle().Which.Should().Contain("UTC+01:00");

        var buy = _store.Transactions.Single(t => t.Type == TransactionType.Buy);
        Legs(buy).Should().Be("+50XRP -100USDT fee0.05XRP");
        buy.TimestampUtc.Should().Be(Utc("2026-01-05T11:00:00"));
        var sell = _store.Transactions.Single(t => t.Type == TransactionType.Sell);
        Legs(sell).Should().Be("+60USDT -20XRP fee0.06USDT");
        sell.TimestampUtc.Should().Be(Utc("2026-07-05T11:00:00"), "die Verschiebung ist im Export das ganze Jahr gleich");
        _store.RawRecords.Single(r => r.Id == buy.RawRecordIds.Single()).Payload.Split('\n').Should().HaveCount(3, "Kopfzeile und beide Originalzeilen");
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3, 4 })] // abwechselnd
    [InlineData(new[] { 1, 3, 2, 4 })] // erst beide Zugänge, dann beide Abgänge
    public async Task Mehrere_Ausfuehrungen_in_derselben_Sekunde_werden_richtig_gepaart(int[] seq)
    {
        await Import(File(
            Row("2026-01-05T10:00:00", 1, "XRP", "Deposit", "100", "0", "100"),
            Row("2026-01-05T11:00:00", seq[0], "USDT", "Buy", "10", "-0.01", "9.99"),
            Row("2026-01-05T11:00:00", seq[1], "XRP", "Sell", "-5", "0", "95"),
            Row("2026-01-05T11:00:00", seq[2], "USDT", "Buy", "40", "-0.04", "49.95"),
            Row("2026-01-05T11:00:00", seq[3], "XRP", "Sell", "-20", "0", "75")));

        _store.Transactions.Where(t => t.Type == TransactionType.Sell).Select(Legs)
            .Should().BeEquivalentTo("+10USDT -5XRP fee0.01USDT", "+40USDT -20XRP fee0.04USDT");
    }

    [Fact]
    public async Task Euro_gegen_Stablecoin_ist_ein_Kauf_auch_wenn_die_Gutschrift_Sekunden_spaeter_kommt()
    {
        var report = await Import(File(
            Row("2026-03-01T10:00:00", 1, "EUR", "Deposit", "300", "0", "300"),
            Row("2026-03-01T10:01:00", 1, "EUR", "Fiat", "-200", "0", "100"),
            Row("2026-03-01T10:01:15", 1, "USDT", "Fiat", "230", "0", "230"),
            Row("2026-03-01T10:05:00", 1, "USDT", "Buy", "30", "-0.03", "259.97"),
            Row("2026-03-01T10:05:00", 2, "EUR", "Sell", "-26", "0", "74")));

        report.NeedsReview.Should().Be(0);
        var buys = _store.Transactions.Where(t => t.Type == TransactionType.Buy).OrderBy(t => t.TimestampUtc).ToList();
        buys.Select(Legs).Should().Equal("+230USDT -200EUR", "+30USDT -26EUR fee0.03USDT");
        buys[0].TimestampUtc.Should().Be(Utc("2026-03-01T10:01:00"), "maßgeblich ist die Belastung, nicht die Gutschrift");
    }

    [Fact]
    public async Task Kauf_ueber_Guthaben_wird_mit_der_folgenden_Stablecoin_Gutschrift_verbunden_und_gemeldet()
    {
        var report = await Import(File(
            Row("2026-03-01T10:00:00", 1, "EUR", "Deposit", "200", "0", "200"),
            Row("2026-03-01T10:01:00", 1, "EUR", "Deduction from balance to buy/sell", "-200", "0", "0"),
            Row("2026-03-01T10:02:20", 1, "USDT", "Deposit", "230", "0", "230")));

        Legs(_store.Transactions.Single(t => t.Type == TransactionType.Buy)).Should().Be("+230USDT -200EUR");
        _store.Transactions.Count(t => t.Type == TransactionType.Deposit).Should().Be(1, "nur die Euro-Einzahlung");
        report.NeedsReview.Should().Be(0);
        report.Warnings.Should().Contain(w => w.Contains("230 USDT") && w.Contains("200 EUR"));
    }

    [Fact]
    public async Task Belastung_ohne_plausible_Gutschrift_bleibt_zur_Pruefung()
    {
        var report = await Import(File(
            Row("2026-03-01T10:00:00", 1, "EUR", "Deposit", "200", "0", "200"),
            Row("2026-03-01T10:01:00", 1, "EUR", "Deduction from balance to buy/sell", "-200", "0", "0"),
            Row("2026-03-01T10:02:20", 1, "USDT", "Deposit", "5000", "0", "5000")));

        report.NeedsReview.Should().Be(1);
        _store.Transactions.Count(t => t.Type == TransactionType.Deposit).Should().Be(2);
        _store.Transactions.Should().NotContain(t => t.Type == TransactionType.Buy);
    }

    [Fact]
    public async Task Transfers_Airdrops_Token_Umstellung_und_Unbekanntes()
    {
        var report = await Import(File(
            Row("2026-03-01T10:00:00", 1, "FTM", "Deposit", "200", "0", "200"),
            Row("2026-03-02T10:00:00", 1, "FTM", "Reduce exchange rate", "-200", "0", "0"),
            Row("2026-03-02T10:00:00", 2, "S", "Increase exchange rate", "200", "0", "200"),
            Row("2026-03-03T10:00:00", 1, "USDT", "Airdrop Reward-A", "0.25", "0", "0.25"),
            Row("2026-03-04T10:00:00", 1, "USDT", "Transfer out", "-0.25", "0", "0"),
            Row("2026-03-05T10:00:00", 1, "S", "Withdrawal", "-10", "-1", "189"),
            Row("2026-03-06T10:00:00", 1, "BGB", "Mystery", "3", "0", "3")));

        var swap = _store.Transactions.Single(t => t.Type == TransactionType.Trade);
        Legs(swap).Should().Be("+200S -200FTM");
        swap.Note.Should().Contain("Token-Umstellung");
        report.Warnings.Should().Contain(w => w.Contains("Token-Umstellung") && w.Contains("FTM"));
        Legs(_store.Transactions.Single(t => t.Type == TransactionType.Airdrop)).Should().Be("+0.25USDT");
        Legs(_store.Transactions.Single(t => t.Type == TransactionType.Withdrawal)).Should().Be("-10S fee1S");
        _store.Transactions.Single(t => t.Status == TransactionStatus.Ignored).Note.Should().Contain("Transfer out");
        report.UnknownTypes.Should().Equal("Mystery");
        report.NeedsReview.Should().Be(1);
    }

    [Fact]
    public async Task Einzelne_Trade_Zeile_ohne_Gegenbuchung_geht_zur_Pruefung_statt_verloren()
    {
        var report = await Import(File(Row("2026-01-05T11:00:00", 2, "XRP", "Buy", "50", "-0.05", "49.95")));

        report.NeedsReview.Should().Be(1);
        _store.Transactions.Single().Note.Should().Contain("Gegenbuchung");
    }

    [Fact]
    public async Task Anfangsbestand_und_fehlende_Zeilen_werden_gemeldet()
    {
        var report = await Import(File(
            Row("2026-01-05T10:00:00", 1, "SHIB", "Deposit", "5", "0", "1005"),
            Row("2026-01-06T10:00:00", 1, "SHIB", "Deposit", "5", "0", "1010"),
            Row("2026-01-07T10:00:00", 1, "SHIB", "Deposit", "5", "0", "1500")));

        report.Warnings.Should().Contain(w => w.Contains("1000 SHIB") && w.Contains("05.01.2026") && w.Contains("älteren Export"));
        report.Warnings.Should().Contain(w => w.Contains("nicht lückenlos") && w.Contains("SHIB"));
    }

    [Fact]
    public async Task Erneuter_Upload_ergibt_nur_Duplikate_und_behaelt_den_Zeitraum()
    {
        var file = File(
            Row("2026-01-05T11:00:00", 1, "USDT", "Sell", "-100", "0", "0"),
            Row("2026-01-05T11:00:00", 2, "XRP", "Buy", "50", "-0.05", "49.95"));
        await Import(file);

        var second = (await _service.PreviewAsync(file, _store.AccountId, null, CancellationToken.None)).Report;

        second.New.Should().Be(0);
        second.Duplicates.Should().Be(1);
        second.PeriodToUtc.Should().Be(Utc("2026-01-05T11:00:00"));
    }

    [Fact]
    public async Task Ohne_erkennbare_Zeitzone_wird_nachgefragt_statt_geraten()
    {
        var file = new ImportInput("x.csv", Encoding.UTF8.GetBytes(Header + "\n1,2026-01-05 11:00:00,USDT,Deposit,5,0,5\n"));

        var report = (await _service.PreviewAsync(file, _store.AccountId, null, CancellationToken.None)).Report;

        report.New.Should().Be(0);
        report.Errors.Should().ContainSingle().Which.Reason.Should().Contain("timeZone");
    }

    [Fact]
    public async Task Einzahlung_aus_API_und_CSV_zaehlt_einmal_obwohl_die_Gutschrift_spaeter_gebucht_ist()
    {
        await Import(File(Row("2026-01-05T10:00:46", 1, "SOL", "Deposit", "1.5", "0", "1.5")));
        var ms = Utc("2026-01-05T10:00:00").ToUnixTimeMilliseconds();
        var bundle = $$"""
            {"format":"{{BitgetBundle.Format}}","sections":[{"kind":"{{BitgetBundle.Deposits}}","items":[
              {"orderId":"77","coin":"SOL","size":"1.5","status":"success","cTime":"{{ms}}"}]}]}
            """;

        var report = (await _service.PreviewAsync(new ImportInput("api.json", Encoding.UTF8.GetBytes(bundle)), _store.AccountId, null, CancellationToken.None)).Report;

        report.New.Should().Be(0);
        report.Duplicates.Should().Be(1);
    }

    [Theory]
    [InlineData("Date,Type,Order Id,Trading pair,Base Asset,Quote Asset,Direction,Price,Order amount,Executed,Average Price,Trading volume,Status", false)]
    [InlineData("Date,Trading pair,Base Asset,Quote Asset,Direction,Price,Amount,Total,Fee,Fee Coin", false)]
    [InlineData("Date,Direction,Coin,Futures,Transaction amount,Average Price,Trading volume,Realized P/L,NetProfits,Fee", false)]
    [InlineData("Futures,Opening time,Average entry price,Average closing price,Closed amount,Closed value,Position Pnl,Realized PnL,Fees,Opening fee,Closing fee,Closed time", false)]
    [InlineData("Product name,Amount,Profit type,Date,Type,Status", true)]
    [InlineData("Time,Pair,Coin,Type,Amount,fee,Balance", true)]
    [InlineData("Order ID,Date,Trade Type,Coin,Trading Pair,Transaction Type,Amount,Fee,Balance Changes,Balance", true)]
    public void Weitere_Bitget_Dateien_werden_benannt(string header, bool problem)
    {
        var input = new ImportInput("x.csv", Encoding.UTF8.GetBytes(header + "\n" + new string(',', header.Count(c => c == ',')).Replace(",", "1,") + "1\n"));

        new BitgetCsvImporter().CanHandle(input).Should().BeFalse();
        new BitgetCsvImporter().Describe(input)!.IsProblem.Should().Be(problem);
    }

    [Theory]
    [InlineData("Spot", false)]
    [InlineData("Futures", true)]
    public void Einzahlungsliste_ist_nur_fuer_das_Spot_Konto_durch_die_Transaktionen_abgedeckt(string account, bool problem)
    {
        var input = new ImportInput("x.csv", Encoding.UTF8.GetBytes(
            $"Date,Type,Funding account,Coin,Quantity,Address,TxID,Status\n2026-01-01 10:00:00,Deposit,{account},SOL,1,a,b,Successful,\n"));

        new BitgetCsvImporter().Describe(input)!.IsProblem.Should().Be(problem);
    }

    [Fact]
    public async Task Anfangsbestand_je_Coin_gilt_vor_der_ersten_Zeile_und_verschwindet_mit_einem_aelteren_Export()
    {
        var reader = new BitgetOpeningBalances();
        await Import(File(
            Row("2026-02-01T10:00:00", 1, "USDT", "Sell", "-100", "0", "150"),
            Row("2026-02-01T10:00:00", 2, "XRP", "Buy", "50", "-0.05", "79.95"),
            Row("2026-02-02T10:00:00", 1, "XRP", "Sell", "-79.95", "0", "0"),
            Row("2026-02-02T10:00:00", 2, "USDT", "Buy", "160", "-0.16", "309.84")));

        reader.Read([.. _store.RawRecords.Where(r => r.Source == reader.Source && r.ExternalId!.StartsWith(reader.ExternalIdPrefix, StringComparison.Ordinal))], [])
            .Should().BeEquivalentTo([new { Symbol = "USDT", Quantity = 250m }, new { Symbol = "XRP", Quantity = 30m }]);

        await Import(File(
            Row("2026-01-01T10:00:00", 1, "USDT", "Deposit", "300", "0", "300"),
            Row("2026-01-02T10:00:00", 1, "USDT", "Sell", "-50", "0", "250"),
            Row("2026-01-02T10:00:00", 2, "XRP", "Buy", "30", "0", "30")));

        reader.Read(_store.RawRecords, []).Should().BeEmpty("der ältere Export erklärt beide Bestände");
    }

    private IReadOnlyList<CoinOpening> Openings() => new BitgetOpeningBalances().Read(_store.RawRecords, []);

    [Fact]
    public async Task Steigt_der_Bestand_zwischen_zwei_Zeilen_fehlt_dort_ein_Zugang()
    {
        await Import(File(
            Row("2026-01-01T10:00:00", 1, "XRP", "Deposit", "200", "0", "200"),
            Row("2026-02-01T10:00:00", 1, "XRP", "Sell", "-450", "0", "0"),
            Row("2026-02-01T10:00:00", 2, "USDT", "Buy", "500", "0", "500")));

        var o = Openings().Should().ContainSingle().Subject;
        o.Should().BeEquivalentTo(new { Symbol = "XRP", Quantity = 250m, Origin = OpeningOrigin.MissingRows });
        o.PreviousRawRecordId.Should().NotBeNull();
    }

    [Fact]
    public async Task Umbuchung_aus_einem_anderen_Bereich_zaehlt_nur_ueber_das_hinaus_was_vorher_dorthin_ging()
    {
        await Import(File(
            Row("2026-01-01T10:00:00", 1, "XRP", "Deposit", "100", "0", "100"),
            Row("2026-01-02T10:00:00", 1, "XRP", "Transfer out", "-100", "0", "0"),
            Row("2026-01-03T10:00:00", 1, "XRP", "Transfer in", "100", "0", "100"),
            Row("2026-01-04T10:00:00", 1, "XRP", "Transfer in", "250", "0", "350")));

        Openings().Should().ContainSingle().Which.Should().BeEquivalentTo(new { Quantity = 250m, Origin = OpeningOrigin.OtherArea });
    }

    [Fact]
    public async Task Verschwundene_Coins_die_spaeter_zurueckkommen_sind_kein_neuer_Zugang()
    {
        await Import(File(
            Row("2026-01-01T10:00:00", 1, "XRP", "Deposit", "100", "0", "100"),
            Row("2026-01-02T10:00:00", 1, "XRP", "Deposit", "10", "0", "60"),
            Row("2026-01-03T10:00:00", 1, "XRP", "Deposit", "10", "0", "120")));

        Openings().Should().BeEmpty("50 XRP fehlten zwischendurch und sind wieder da");
    }

    [Fact]
    public async Task Verschieden_viele_Teilausfuehrungen_eines_Kaufs_ergeben_einen_Trade()
    {
        await Import(File(
            Row("2026-01-01T10:00:00", 1, "USDT", "Deposit", "500", "0", "500"),
            Row("2026-02-01T10:00:00", 1, "USDT", "Sell", "-300", "0", "200"),
            Row("2026-02-01T10:00:00", 2, "XRP", "Buy", "100", "-0.1", "99.9"),
            Row("2026-02-01T10:00:01", 1, "XRP", "Buy", "50", "-0.05", "149.85")));

        var trade = _store.Transactions.Single(t => t.Type == TransactionType.Buy);
        trade.Status.Should().Be(TransactionStatus.Ok);
        trade.Legs.Select(l => (l.Amount, l.Direction, l.IsFee)).Should().BeEquivalentTo(
            [(150m, LegDirection.In, false), (300m, LegDirection.Out, false), (0.15m, LegDirection.Out, true)]);
        trade.RawRecordIds.Should().ContainSingle();
    }
}
