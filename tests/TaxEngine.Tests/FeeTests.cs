using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Rules;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>
/// Gebühren mindern den Gewinn und werden nicht mitversteuert: Kaufgebühren erhöhen die Anschaffungskosten (Anschaffungsnebenkosten),
/// Verkaufsgebühren mindern den Erlös (Veräußerungskosten). Für den Nachweis wird der Kaufgebühren-Anteil je Veräußerung ausgewiesen.
/// </summary>
public class FeeTests
{
    private static readonly Asset Btc = new() { Id = GoldenScenario.AssetId("BTC"), Symbol = "BTC", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Id = GoldenScenario.AssetId("EUR"), Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Guid A = GoldenScenario.AccountId("A");
    private static readonly Guid B = GoldenScenario.AccountId("B");
    private static int _n;

    private static DateTimeOffset T(string s) => DateTimeOffset.Parse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);
    private static TransactionLeg In(Asset a, decimal amt) => new() { AssetId = a.Id, Direction = LegDirection.In, Amount = amt };
    private static TransactionLeg Out(Asset a, decimal amt, bool fee = false) => new() { AssetId = a.Id, Direction = LegDirection.Out, Amount = amt, IsFee = fee };

    private static Transaction Tx(TransactionType type, Guid acc, string at, params TransactionLeg[] legs) =>
        new() { Id = Guid.NewGuid(), Type = type, TimestampUtc = T(at), AccountId = acc, Source = "t", ExternalId = $"f{++_n:D3}", Legs = [.. legs] };

    private static TaxEngineResult Run(TaxSettings? settings = null, params Transaction[] txs) =>
        TaxCalculator.Calculate(TaxEngineInput.Create(txs, [Btc, Eur], null, settings));

    [Fact]
    public void Kauf_und_Verkaufsgebuehr_in_Euro_mindern_den_Gewinn_und_die_Kaufgebuehr_wird_ausgewiesen()
    {
        var r = Run(null,
            Tx(TransactionType.Buy, A, "2025-01-10T10:00:00Z", In(Btc, 1), Out(Eur, 10_000), Out(Eur, 10, fee: true)),
            Tx(TransactionType.Sell, A, "2025-06-10T10:00:00Z", Out(Btc, 1), In(Eur, 12_000), Out(Eur, 12, fee: true)));

        var d = r.Disposals.Should().ContainSingle().Subject;
        d.CostEur.Should().Be(10_010);          // Kaufpreis plus Kaufgebühr
        d.AcquisitionFeeEur.Should().Be(10);    // davon Kaufgebühr
        d.FeeEur.Should().Be(12);               // Verkaufsgebühr
        d.GainEur.Should().Be(1_978);           // 12.000 − 10.010 − 12
    }

    [Fact]
    public void Gebuehr_in_der_gekauften_Coin_wird_anteilig_als_Kaufgebuehr_ausgewiesen()
    {
        var r = Run(null,
            Tx(TransactionType.Buy, A, "2025-01-10T10:00:00Z", In(Btc, 1), Out(Eur, 10_000), Out(Btc, 0.001m, fee: true)),
            Tx(TransactionType.Sell, A, "2025-06-10T10:00:00Z", Out(Btc, 0.999m), In(Eur, 12_000)));

        var d = r.Disposals.Should().ContainSingle().Subject;
        d.CostEur.Should().Be(10_000);
        d.AcquisitionFeeEur.Should().Be(10);    // 0,001 von 1 BTC zu 10.000 €
        d.GainEur.Should().Be(2_000);
    }

    [Fact]
    public void Der_Kaufgebuehren_Anteil_wandert_beim_Transfer_mit_und_wird_beim_Teilverkauf_anteilig_verbraucht()
    {
        var r = Run(null,
            Tx(TransactionType.Buy, A, "2025-01-10T10:00:00Z", In(Btc, 2), Out(Eur, 20_000), Out(Eur, 20, fee: true)),
            Tx(TransactionType.Withdrawal, A, "2025-02-01T10:00:00Z", Out(Btc, 2)),
            Tx(TransactionType.Deposit, B, "2025-02-01T11:00:00Z", In(Btc, 2)),
            Tx(TransactionType.Sell, B, "2025-06-10T10:00:00Z", Out(Btc, 0.5m), In(Eur, 6_000)));

        var d = r.Disposals.Should().ContainSingle().Subject;
        d.AccountId.Should().Be(B);
        d.CostEur.Should().Be(5_005);
        d.AcquisitionFeeEur.Should().Be(5);
        r.Lots.Single(l => l.AccountId == B).RemainingCostEur.Should().Be(15_015);
    }

    [Fact]
    public void Beim_Durchschnittsverfahren_wird_der_Kaufgebuehren_Anteil_ebenfalls_mitgefuehrt()
    {
        var r = Run(new TaxSettings { Method = ConsumptionMethod.AverageCost },
            Tx(TransactionType.Buy, A, "2025-01-10T10:00:00Z", In(Btc, 1), Out(Eur, 10_000), Out(Eur, 10, fee: true)),
            Tx(TransactionType.Buy, A, "2025-02-10T10:00:00Z", In(Btc, 1), Out(Eur, 20_000), Out(Eur, 30, fee: true)),
            Tx(TransactionType.Sell, A, "2025-06-10T10:00:00Z", Out(Btc, 1), In(Eur, 16_000)));

        r.Disposals.Sum(d => d.AcquisitionFeeEur).Should().Be(20); // Hälfte von 40
        r.Disposals.Sum(d => d.CostEur).Should().Be(15_020);
    }
}
