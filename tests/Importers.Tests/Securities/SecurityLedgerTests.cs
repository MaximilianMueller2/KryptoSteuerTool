using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Securities;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Scalable;
using KryptoSteuer.Importers.TradeRepublic;
using KryptoSteuer.TaxEngine.Securities;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Securities;

/// <summary>Von der Datei des Brokers bis zu den Buchungen der Rechnung. Alle Papiere und Beträge sind erfunden.</summary>
public class SecurityLedgerTests
{
    private readonly InMemoryImportStore _store = new();
    private readonly ImportService _service;
    private readonly List<SecurityDecision> _decisions = [];

    public SecurityLedgerTests() => _service = new ImportService(
        [new TradeRepublicCsvImporter(), new ScalableCsvImporter()], _store, new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)));

    private const string Header = "\"datetime\",\"date\",\"account_type\",\"category\",\"type\",\"asset_class\",\"name\",\"symbol\",\"shares\",\"price\",\"amount\",\"fee\",\"tax\",\"currency\",\"original_amount\",\"original_currency\",\"fx_rate\",\"description\",\"transaction_id\",\"counterparty_name\",\"counterparty_iban\",\"payment_reference\",\"mcc_code\"";

    private static string Row(string day, string category, string type, string cls, string name, string isin, string shares, string amount, string fee = "", string tax = "") =>
        $"\"{day}T09:00:00Z\",\"{day}\",\"DEFAULT\",\"{category}\",\"{type}\",\"{cls}\",\"{name}\",\"{isin}\",\"{shares}\",\"\",\"{amount}\",\"{fee}\",\"{tax}\",\"EUR\",\"\",\"\",\"\",\"\",\"{day}-{type}-{isin}-{shares}{amount}\",\"\",\"\",\"\",\"\"";

    private async Task Import(byte[] content)
    {
        var run = await _service.PreviewAsync(new ImportInput("x.csv", content), _store.AccountId, null, CancellationToken.None);
        await _service.CommitAsync(run.Id, CancellationToken.None);
    }

    private Task Trade(params string[] rows) => Import(Encoding.UTF8.GetBytes(Header + "\n" + string.Join("\n", rows)));

    private SecurityLedgerResult Build()
    {
        var rows = _store.RawRecords.Select(r => r.Source == ScalableCsvImporter.SourceName ? ScalableCsvImporter.SecurityRowOf(r) : TradeRepublicCsvImporter.SecurityRowOf(r))
            .OfType<SecurityRow>().ToDictionary(r => r.RecordId);
        return SecurityLedger.Build(_store.Transactions, _store.Assets.ToDictionary(a => a.Id), rows, new SecurityDecisions(_decisions));
    }

    private void Decide(string subject, SecurityValue value) =>
        _decisions.Add(new() { Subject = subject, ValueJson = JsonSerializer.Serialize(value, SecurityDecisions.Json), CreatedAtUtc = DateTimeOffset.UnixEpoch });

    private static SecurityResult Calculate(SecurityLedgerResult l, int year) =>
        SecurityCalculator.Calculate(new(l.Bookings, l.Papers.ToDictionary(p => p.Key, p => p.Value.Kind), year));

    [Fact]
    public async Task Kauf_Verkauf_Dividende_und_Steuer_ergeben_das_Jahr()
    {
        await Trade(
            Row("2025-01-10", "TRADING", "BUY", "STOCK", "Muster AG", "DE000TEST001", "10.0", "-1000.00", "-1.00"),
            Row("2025-05-10", "CASH", "DIVIDEND", "STOCK", "Muster AG", "DE000TEST001", "10.0", "20.00", "", "-5.27"),
            Row("2025-06-10", "TRADING", "SELL", "STOCK", "Muster AG", "DE000TEST001", "-10.0", "1200.00", "-1.00", "-52.22"),
            Row("2025-07-10", "CASH", "INTEREST_PAYMENT", "", "", "", "", "3.00"),
            Row("2025-08-10", "CASH", "TAX_OPTIMIZATION", "", "", "", "", "0.00", "", "1.00"));

        var l = Build();
        l.Questions.Should().BeEmpty();
        Calculate(l, 2025).Years.Single().Should().BeEquivalentTo(new { Dividends = 20m, Interest = 3m, StockGains = 198m, Income = 221m, TaxWithheld = 57.49m, TaxRefunded = 1m, Unknown = 0 });
    }

    [Fact]
    public async Task Krypto_bleibt_draussen()
    {
        await Trade(Row("2025-01-10", "TRADING", "BUY", "CRYPTO", "Bitcoin", "BTC", "0.1", "-1000.00"), Row("2025-06-10", "TRADING", "SELL", "CRYPTO", "Bitcoin", "BTC", "-0.1", "1200.00"));
        Build().Should().BeEquivalentTo(new { Bookings = Array.Empty<SecurityBooking>(), Questions = Array.Empty<SecurityQuestion>() });
    }

    [Fact]
    public async Task Ausschuettung_eines_Fonds_kennt_ihren_Fonds_aus_der_Rohzeile()
    {
        await Trade(Row("2025-01-10", "TRADING", "BUY", "FUND", "MSCI World USD (Dist)", "IE00TEST0001", "10.0", "-1000.00"),
            Row("2025-05-10", "CASH", "EARNINGS", "FUND", "MSCI World USD (Dist)", "IE00TEST0001", "", "20.00"));
        var l = Build();
        l.Papers.Values.Single().Should().BeEquivalentTo(new { Kind = SecurityKind.EquityFund, KindSource = KindSource.Named });
        Calculate(l, 2025).Years.Single().Income.Should().Be(14m, "30 % bleiben bei einem Aktienfonds steuerfrei");
    }

    [Fact]
    public async Task Dividende_eines_nie_gekauften_Papiers_geht_nicht_verloren()
    {
        await Trade(Row("2025-05-10", "CASH", "DIVIDEND", "STOCK", "Alte AG", "DE000TEST009", "1.0", "20.00"));
        var l = Build();
        l.Papers.Values.Single().Name.Should().Be("Alte AG");
        Calculate(l, 2025).Years.Single().Dividends.Should().Be(20);
    }

    [Theory]
    [InlineData(AssetClass.Etf, "Beispiel MSCI World UCITS ETF", SecurityKind.EquityFund, KindSource.Named)]
    [InlineData(AssetClass.Etf, "Beispiel Euro Government Bond UCITS ETF", SecurityKind.OtherFund, KindSource.Named)]
    [InlineData(AssetClass.Etf, "Beispiel EUR Overnight Rate Swap", SecurityKind.OtherFund, KindSource.Named)]
    [InlineData(AssetClass.Etf, "Beispiel Robotik UCITS ETF", SecurityKind.OtherFund, KindSource.Unknown)]
    [InlineData(AssetClass.Etn, "Beispiel Physical Gold ETC", SecurityKind.Note, KindSource.Unknown)]
    [InlineData(AssetClass.Derivative, "Beispiel Gold Inhaberschuldverschreibung", SecurityKind.Derivative, KindSource.Unknown)]
    [InlineData(AssetClass.Etf, "Beispiel Physical Silver", SecurityKind.Note, KindSource.Unknown)]
    [InlineData(AssetClass.Derivative, "Gold Turbo Open End", SecurityKind.Derivative, KindSource.Named)]
    [InlineData(AssetClass.Etf, "Beispiel Gold Miners UCITS ETF", SecurityKind.OtherFund, KindSource.Unknown)]
    [InlineData(AssetClass.Stock, "Muster AG", SecurityKind.Stock, KindSource.Named)]
    public void Nur_eindeutige_Namen_bestimmen_die_Art(AssetClass cls, string name, SecurityKind kind, KindSource source) =>
        SecurityLedger.KindByName(cls, name).Should().Be((kind, source));

    [Fact]
    public async Task Unklare_Fondsart_wird_gefragt_und_die_Antwort_gilt()
    {
        await Trade(Row("2025-01-10", "TRADING", "BUY", "FUND", "Beispiel Robotik", "IE00TEST0002", "10.0", "-1000.00"), Row("2025-05-10", "TRADING", "SELL", "FUND", "Beispiel Robotik", "IE00TEST0002", "-10.0", "1100.00"));
        Build().Questions.Single().Type.Should().Be(SecurityQuestionType.Kind);
        Calculate(Build(), 2025).Years.Single().Income.Should().Be(100, "ohne Angabe ohne Teilfreistellung");

        Decide("kind:IE00TEST0002", new() { Kind = SecurityKind.EquityFund });
        Build().Questions.Should().BeEmpty();
        Calculate(Build(), 2025).Years.Single().Income.Should().Be(70);
    }

    [Fact]
    public async Task Zurueckgenommene_Einbuchung_hebt_sich_auf_die_neue_wird_gefragt()
    {
        await Trade(
            Row("2025-09-08", "CORPORATE_ACTION", "SPIN_OFF", "STOCK", "Neue AG", "US00TEST0005", "2.0", ""),
            Row("2025-11-27", "CORPORATE_ACTION", "SPIN_OFF_CANCELLED", "STOCK", "Neue AG", "US00TEST0005", "-2.0", ""),
            Row("2025-11-28", "CORPORATE_ACTION", "SPIN_OFF", "STOCK", "Neue AG", "US00TEST0005", "2.0", ""));
        var l = Build();
        l.Actions.Should().HaveCount(2).And.OnlyContain(a => a.Action == SecurityAction.NoEffect && !a.Stated);
        var q = l.Questions.Should().ContainSingle().Subject;
        q.Should().BeEquivalentTo(new { Type = SecurityQuestionType.Action, Quantity = 2m, Event = "SPIN_OFF", On = new DateOnly(2025, 11, 28) });

        Decide(SecurityDecisions.ActionOf(q.TransactionId!.Value), new() { Action = SecurityAction.Allotment, AmountEur = 0 });
        Build().Questions.Should().BeEmpty();
        Calculate(Build(), 2025).Holdings.Single().Should().BeEquivalentTo(new { Quantity = 2m, CostEur = 0m });
    }

    [Fact]
    public async Task Ausgeuebter_Schein_findet_seine_Auszahlung()
    {
        await Trade(
            Row("2025-04-18", "TRADING", "BUY", "DERIVATIVE", "Call 100", "DE000TEST020", "40.0", "-12.00", "-1.00"),
            Row("2025-07-05", "CORPORATE_ACTION", "WARRANT_EXERCISE", "DERIVATIVE", "Call 100", "DE000TEST020", "-40.0", ""),
            Row("2025-07-06", "CASH", "TILG", "DERIVATIVE", "Call 100", "DE000TEST020", "", "0.10"));
        var l = Build();
        l.Questions.Should().BeEmpty();
        Calculate(l, 2025).Disposals.Single().Should().BeEquivalentTo(new { ProceedsEur = 0.10m, CostEur = 13m, GainEur = -12.90m });
    }

    [Fact]
    public async Task Ausbuchung_ohne_Auszahlung_gilt_nie_von_selbst_als_wertlos()
    {
        await Trade(Row("2025-04-18", "TRADING", "BUY", "DERIVATIVE", "Call 100", "DE000TEST020", "40.0", "-12.00"), Row("2025-07-05", "CORPORATE_ACTION", "WARRANT_EXERCISE", "DERIVATIVE", "Call 100", "DE000TEST020", "-40.0", ""));
        var q = Build().Questions.Single();
        q.Options[0].Should().Be(SecurityAction.Worthless);
        Calculate(Build(), 2025).Disposals.Should().BeEmpty();

        Decide(SecurityDecisions.ActionOf(q.TransactionId!.Value), new() { Action = SecurityAction.Worthless });
        Calculate(Build(), 2025).Disposals.Single().GainEur.Should().Be(-12);
    }

    [Fact]
    public async Task Umtausch_nimmt_den_Kaufpreis_des_alten_Papiers_mit()
    {
        await Trade(Row("2024-01-10", "TRADING", "BUY", "STOCK", "Alt AG", "DE000TEST001", "4.0", "-1000.00"), Row("2025-02-10", "CORPORATE_ACTION", "MERGER", "STOCK", "Neu AG", "DE000TEST002", "1.0", ""),
            Row("2025-06-10", "TRADING", "SELL", "STOCK", "Neu AG", "DE000TEST002", "-1.0", "1500.00"));
        var old = _store.Assets.Single(a => a.Symbol == "DE000TEST001").Id;
        Decide(SecurityDecisions.ActionOf(Build().Questions.Single().TransactionId!.Value), new() { Action = SecurityAction.Exchange, OtherAssetId = old, Quantity = 4 });
        Calculate(Build(), 2025).Disposals.Single().Should().BeEquivalentTo(new { CostEur = 1000m, GainEur = 500m });
    }

    [Fact]
    public async Task Eine_unvollstaendige_Antwort_laesst_die_Frage_offen()
    {
        await Trade(Row("2025-02-10", "CORPORATE_ACTION", "SPIN_OFF", "STOCK", "Neu AG", "DE000TEST002", "1.0", ""));
        Decide(SecurityDecisions.ActionOf(Build().Questions.Single().TransactionId!.Value), new() { Action = SecurityAction.Allotment });
        Build().Questions.Should().ContainSingle();
    }

    [Fact]
    public async Task Angegebener_Kauf_schliesst_die_Luecke()
    {
        await Trade(Row("2025-06-10", "TRADING", "SELL", "STOCK", "Muster AG", "DE000TEST001", "-10.0", "1200.00"));
        Calculate(Build(), 2025).Disposals.Single().Gap.Should().Be(SecurityGap.MissingPurchase);
        Decide($"purchase:{_store.AccountId:N}:DE000TEST001", new() { Purchases = [new(new DateOnly(2023, 3, 1), 10, 900)] });
        Calculate(Build(), 2025).Disposals.Single().Should().BeEquivalentTo(new { GainEur = 300m, AcquiredOn = new DateOnly(2023, 3, 1) });
    }

    [Fact]
    public async Task Die_Beispieldateien_beider_Broker_laufen_durch_und_nichts_verschwindet_still()
    {
        await Import(Fixtures.Read("traderepublic/traderepublic-sample.csv"));
        await Import(Fixtures.Read("scalable/scalable-sample.csv"));
        var l = Build();
        var r = Calculate(l, 2026);
        var used = l.Bookings.Select(b => b.Id).Concat(l.Actions.Select(a => a.TransactionId)).Concat(l.Questions.Where(q => q.TransactionId is not null).Select(q => q.TransactionId!.Value)).ToHashSet();
        _store.Transactions.Where(t => t.Legs.Any(x => SecurityLedger.IsSecurity(_store.Assets.Single(a => a.Id == x.AssetId).Class))).Should().OnlyContain(t => used.Contains(t.Id));
        r.Disposals.Where(d => d.Gap is null).Should().OnlyContain(d => d.CostEur != null && d.GainEur != null);
        l.Bookings.Count(b => b.Move == SecurityMove.Distribution).Should().Be(4);
    }

    [Fact]
    public async Task Ein_Handel_ohne_Eurobetrag_zaehlt_erst_mit_dem_Betrag_laut_Abrechnung()
    {
        await Trade(Row("2025-01-10", "TRADING", "BUY", "STOCK", "Muster AG", "DE000TEST001", "10.0", "-1000.00"), Row("2025-02-10", "TRADING", "SELL", "STOCK", "Muster AG", "DE000TEST001", "-10.0", "1300.00"));
        var sale = _store.Transactions.Single(t => t.Type == TransactionType.Sell);
        sale.Legs.RemoveAll(l => _store.Assets.Single(a => a.Id == l.AssetId).Class == AssetClass.Fiat);

        var open = Build();
        open.Questions.Should().ContainSingle(q => q.Type == SecurityQuestionType.Booking && q.AmountEur == null && q.Quantity == -10m);
        open.Bookings.Should().ContainSingle();

        Decide(SecurityDecisions.ActionOf(sale.Id), new() { Action = SecurityAction.NoEffect, AmountEur = 1250m });
        var l = Build();
        l.Questions.Should().BeEmpty();
        l.Actions.Should().ContainSingle(a => a.Stated && a.AmountEur == 1250m);
        Calculate(l, 2025).Years.Single().StockGains.Should().Be(250m);
    }
}
