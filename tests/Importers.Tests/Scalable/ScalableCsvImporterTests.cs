using System.Text;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.GenericCsv;
using KryptoSteuer.Importers.Scalable;
using KryptoSteuer.Importers.TradeRepublic;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Scalable;

public class ScalableCsvImporterTests
{
    private const string Header = "date;time;status;reference;description;assetType;type;isin;shares;price;amount;fee;tax;currency\n";

    private readonly InMemoryImportStore _store = new();
    private readonly ImportService _service;

    public ScalableCsvImporterTests() => _service = new ImportService(
        [new TradeRepublicCsvImporter(), new BitvavoCsvImporter(), new ScalableCsvImporter(), new GenericCsvImporter()], _store,
        new FakeTimeProvider(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero)));

    private async Task<ImportRunInfo> Import(byte[] content)
    {
        var run = await _service.PreviewAsync(new ImportInput("scalable.csv", content), _store.AccountId, null, CancellationToken.None);
        return await _service.CommitAsync(run.Id, CancellationToken.None);
    }

    private Task<ImportRunInfo> Sample() => Import(Fixtures.Read("scalable/scalable-sample.csv"));

    private Transaction ByReference(int n) => _store.Transactions.Single(t => t.ExternalId!.StartsWith($"scalable:SCALTEST{n:00000000}:") && !t.ExternalId.EndsWith(":tax"));

    private decimal Amount(Transaction t, LegDirection direction, bool fee = false) => t.Legs.Single(l => l.Direction == direction && l.IsFee == fee).Amount;

    [Fact]
    public async Task Erkennt_den_Export_und_liest_alle_Zeilen()
    {
        var run = await Sample();

        run.Source.Should().Be("scalable-csv");
        run.Report.RowsRead.Should().Be(11);
        run.Report.Errors.Should().BeEmpty();
        new GenericCsvImporter().CanHandle(new ImportInput("x.csv", Fixtures.Read("scalable/scalable-sample.csv"))).Should().BeFalse();
    }

    [Fact]
    public async Task Kauf_Sparplan_und_Verkauf_mit_deutschen_Zahlen_und_deutscher_Zeit()
    {
        await Sample();

        var buy = ByReference(1);
        buy.Type.Should().Be(TransactionType.Buy);
        buy.TimestampUtc.Should().Be(new DateTimeOffset(2025, 3, 3, 9, 15, 30, TimeSpan.Zero));
        Amount(buy, LegDirection.In).Should().Be(10m);
        Amount(buy, LegDirection.Out).Should().Be(1005m);
        Amount(buy, LegDirection.Out, fee: true).Should().Be(0.99m);
        _store.Assets.Single(a => a.Isin == "IE00TEST0001").Class.Should().Be(AssetClass.Etf);

        ByReference(2).Type.Should().Be(TransactionType.Buy);

        // Gutgeschrieben 184,01 nach 0,99 Gebühr und 15 Steuer: brutto sind es 4 mal 50.
        var sell = ByReference(3);
        sell.Status.Should().Be(TransactionStatus.Ok);
        Amount(sell, LegDirection.In).Should().Be(200m);
        _store.Transactions.Single(t => t.ExternalId!.Contains("00000003") && t.Type == TransactionType.Tax).Legs.Single().Amount.Should().Be(15m);
    }

    [Fact]
    public async Task Ausschuettung_Ein_und_Auszahlung()
    {
        await Sample();

        ByReference(4).Type.Should().Be(TransactionType.Dividend);
        ByReference(5).Type.Should().Be(TransactionType.Deposit);
        Amount(ByReference(5), LegDirection.In).Should().Be(2000m);
        ByReference(6).Type.Should().Be(TransactionType.Withdrawal);
    }

    [Fact]
    public async Task Nicht_ausgefuehrte_Auftraege_werden_ignoriert_und_eine_spaetere_Ausfuehrung_gilt_nicht_als_Duplikat()
    {
        await Sample();
        ByReference(7).Status.Should().Be(TransactionStatus.Ignored);
        ByReference(8).Status.Should().Be(TransactionStatus.Ignored);

        var later = Encoding.UTF8.GetString(Fixtures.Read("scalable/scalable-sample.csv")).Replace("Pending", "Executed");
        var run = await Import(Encoding.UTF8.GetBytes(later));

        run.Report.New.Should().Be(1);
        _store.Transactions.Count(t => t.ExternalId!.Contains("00000008") && t.Type == TransactionType.Buy).Should().Be(1);
    }

    [Fact]
    public async Task Krypto_Produkte_erzeugen_einen_Hinweis_und_direkter_Krypto_Handel_muss_geprueft_werden()
    {
        var run = await Sample();

        run.Report.Warnings.Should().ContainSingle(w => w.Contains("Krypto-Produkten"));
        _store.Assets.Single(a => a.Isin == "XS0000TEST03").Class.Should().Be(AssetClass.Etn);
        ByReference(10).Status.Should().Be(TransactionStatus.NeedsReview);
        run.Report.UnknownTypes.Should().Contain("Crypto/Buy");
    }

    [Fact]
    public async Task Passt_der_Betrag_nicht_zu_Menge_mal_Kurs_muss_die_Buchung_geprueft_werden()
    {
        await Sample();

        ByReference(11).Status.Should().Be(TransactionStatus.NeedsReview);
        ByReference(11).Note.Should().Contain("passt nicht");
    }

    [Theory]
    [InlineData("2025-13-01;10:00:00;Executed;R1;X;Cash;Deposit;;;;5,00;0;0;EUR", "Datum")]
    [InlineData("2025-01-01;10:00:00;Executed;R1;X;Cash;Deposit;;;;abc;0;0;EUR", "amount")]
    [InlineData("2025-01-01;10:00:00;Executed;R1;X;Cash;Deposit;;;;5,00;0;0;USD", "USD")]
    [InlineData("2025-01-01;10:00:00;Executed;R1;X;Security;Buy;;1;5;-5,00;0;0;EUR", "ISIN")]
    [InlineData("2025-01-01;10:00:00;Executed;R1", "Spalten")]
    public async Task Fehlerhafte_Zeilen_werden_mit_Grund_gemeldet(string line, string reason)
    {
        var run = await Import(Encoding.UTF8.GetBytes(Header + line + "\n"));

        run.Report.New.Should().Be(0);
        run.Report.Errors.Single().Reason.Should().Contain(reason);
    }
}
