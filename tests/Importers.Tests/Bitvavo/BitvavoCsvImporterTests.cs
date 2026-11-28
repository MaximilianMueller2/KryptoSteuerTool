using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.GenericCsv;
using KryptoSteuer.Importers.TradeRepublic;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Bitvavo;

public class BitvavoCsvImporterTests
{
    private readonly InMemoryImportStore _store = new();
    private readonly ImportService _service;

    public BitvavoCsvImporterTests()
    {
        _service = new ImportService(
            [new TradeRepublicCsvImporter(), new BitgetCsvImporter(), new BitgetApiImporter(), new BitvavoCsvImporter(), new GenericCsvImporter()], _store,
            new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero)));
    }

    private Task<ImportRunInfo> Preview(byte[] content, string name = "bitvavo.csv") =>
        _service.PreviewAsync(new ImportInput(name, content), _store.AccountId, null, CancellationToken.None);

    private async Task<IReadOnlyList<Transaction>> Commit()
    {
        var run = await Preview(Fixtures.Read("bitvavo/bitvavo-sample.csv"));
        await _service.CommitAsync(run.Id, CancellationToken.None);
        return _store.Transactions;
    }

    private string Symbol(Guid assetId) => _store.Assets.Single(a => a.Id == assetId).Symbol;

    private Transaction ById(IReadOnlyList<Transaction> txs, string id) => txs.Single(t => t.ExternalId == $"bitvavo:{id}");

    private (string Symbol, LegDirection Direction, decimal Amount, bool Fee)[] Legs(Transaction t) =>
        t.Legs.Select(l => (Symbol(l.AssetId), l.Direction, l.Amount, l.IsFee)).OrderBy(l => l.Item4).ThenBy(l => l.Item1, StringComparer.Ordinal).ToArray();

    [Fact]
    public async Task Erkennt_den_Export_an_der_Kopfzeile_und_nur_diesen()
    {
        var bitvavo = new ImportInput("x.csv", Fixtures.Read("bitvavo/bitvavo-sample.csv"));

        new BitvavoCsvImporter().CanHandle(bitvavo).Should().BeTrue();
        new TradeRepublicCsvImporter().CanHandle(bitvavo).Should().BeFalse();
        new BitgetCsvImporter().CanHandle(bitvavo).Should().BeFalse();
        new GenericCsvImporter().CanHandle(bitvavo).Should().BeFalse();
        new BitvavoCsvImporter().CanHandle(new ImportInput("t.csv", Fixtures.Read("traderepublic/traderepublic-sample.csv"))).Should().BeFalse();
        new BitvavoCsvImporter().CanHandle(new ImportInput("b.csv", Fixtures.Read("bitget/futures-usdtm-mixed.csv"))).Should().BeFalse();

        (await Preview(Fixtures.Read("bitvavo/bitvavo-sample.csv"))).Source.Should().Be("bitvavo-csv");
    }

    [Fact]
    public async Task Vorschau_liest_alle_Zeilen_und_meldet_unbekannte_Typen()
    {
        var run = await Preview(Fixtures.Read("bitvavo/bitvavo-sample.csv"));

        run.Report.RowsRead.Should().Be(10);
        run.Report.Errors.Should().BeEmpty();
        run.Report.New.Should().Be(10);
        run.Report.NeedsReview.Should().Be(1);
        run.Report.UnknownTypes.Should().Equal("rebate");
    }

    [Fact]
    public async Task Kauf_kostet_den_bezahlten_Betrag_brutto_plus_Gebuehr_und_rechnet_Amsterdamer_Zeit_in_UTC_um()
    {
        var buy = ById(await Commit(), "buy-0001");

        buy.Type.Should().Be(TransactionType.Buy);
        buy.TimestampUtc.Should().Be(new DateTimeOffset(2024, 3, 1, 9, 5, 12, 345, TimeSpan.Zero)); // MEZ = UTC+1
        Legs(buy).Should().Equal(("BTC", LegDirection.In, 0.01m, false), ("EUR", LegDirection.Out, 580m, false), ("EUR", LegDirection.Out, 1.45m, true));
    }

    [Fact]
    public async Task Verkauf_hat_den_Erloes_vor_Gebuehr_und_die_Sommerzeit()
    {
        var sell = ById(await Commit(), "sell-0001");

        sell.Type.Should().Be(TransactionType.Sell);
        sell.TimestampUtc.Should().Be(new DateTimeOffset(2024, 7, 15, 12, 30, 0, TimeSpan.Zero)); // MESZ = UTC+2
        Legs(sell).Should().Equal(("BTC", LegDirection.Out, 0.004m, false), ("EUR", LegDirection.In, 240m, false), ("EUR", LegDirection.Out, 0.60m, true));
    }

    [Fact]
    public async Task Verkauf_gegen_Stablecoin_ist_ein_Tausch()
    {
        var swap = ById(await Commit(), "sell-0002");

        swap.Type.Should().Be(TransactionType.Trade);
        Legs(swap).Should().Equal(("SOL", LegDirection.Out, 0.5m, false), ("USDC", LegDirection.In, 100m, false), ("USDC", LegDirection.Out, 0.20m, true));
    }

    [Fact]
    public async Task Staking_Einzahlungen_und_Auszahlungen_werden_als_Zufluss_bzw_Transfer_gebucht()
    {
        var txs = await Commit();

        var staking = ById(txs, "stk-0001");
        staking.Type.Should().Be(TransactionType.Staking);
        Legs(staking).Should().Equal(("ETH", LegDirection.In, 0.0002m, false));

        ById(txs, "dep-0001").Type.Should().Be(TransactionType.Deposit);
        var solDeposit = ById(txs, "dep-0002");
        solDeposit.Type.Should().Be(TransactionType.Deposit);
        Legs(solDeposit).Should().Equal(("SOL", LegDirection.In, 1.1m, false));

        var withdrawal = ById(txs, "wd-0001");
        withdrawal.Type.Should().Be(TransactionType.Withdrawal);
        Legs(withdrawal).Should().Equal(("BTC", LegDirection.Out, 0.005m, false), ("BTC", LegDirection.Out, 0.00002m, true));
    }

    [Fact]
    public async Task Stornierte_Buchungen_werden_ignoriert_und_unbekannte_zur_Pruefung_vorgemerkt()
    {
        var txs = await Commit();

        ById(txs, "buy-0002").Status.Should().Be(TransactionStatus.Ignored);
        var rebate = ById(txs, "reb-0001");
        rebate.Status.Should().Be(TransactionStatus.NeedsReview);
        rebate.Type.Should().Be(TransactionType.Unknown);
    }

    [Fact]
    public async Task Silvester_23_30_in_Amsterdam_bleibt_im_alten_Jahr()
    {
        var buy = ById(await Commit(), "buy-0003");

        buy.TimestampUtc.Should().Be(new DateTimeOffset(2024, 12, 31, 22, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Erneuter_Import_erkennt_alle_Zeilen_als_vorhanden()
    {
        await Commit();
        var again = await Preview(Fixtures.Read("bitvavo/bitvavo-sample.csv"));

        again.Report.New.Should().Be(0);
        again.Report.Duplicates.Should().Be(10);
    }

    [Fact]
    public async Task Fehlerhafte_Zeilen_werden_mit_Zeilennummer_gemeldet()
    {
        var csv = string.Join('\n',
            "Timezone,Date,Time,Type,Currency,Amount,Quote Currency,Quote Price,Received / Paid Currency,Received / Paid Amount,Fee currency,Fee amount,Status,Transaction ID,Address",
            "Mars/Olympus,2024-03-01,10:00:00,buy,BTC,0.01,EUR,58000,EUR,-581.45,EUR,1.45,Completed,x-1,",
            "Europe/Amsterdam,2024-03-01,kaputt,buy,BTC,0.01,EUR,58000,EUR,-581.45,EUR,1.45,Completed,x-2,",
            "Europe/Amsterdam,2024-03-01,10:00:00,buy,BTC,abc,EUR,58000,EUR,-581.45,EUR,1.45,Completed,x-3,",
            "Europe/Amsterdam,2024-03-01,10:00:00,buy,BTC,0.01,EUR,58000,EUR,-581.45,EUR,1.45,Completed,x-4,");
        var run = await Preview(Encoding.UTF8.GetBytes(csv));

        run.Report.Errors.Select(e => e.LineNumber).Should().Equal(2, 3, 4);
        run.Report.Errors[0].Reason.Should().Contain("Mars/Olympus");
        run.Report.New.Should().Be(1);
    }
}
