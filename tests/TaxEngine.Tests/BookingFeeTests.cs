using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Pricing;
using KryptoSteuer.TaxEngine.Rules;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>Gebühren und Transfers, bei denen früher etwas still verschwand. Alle Erwartungen sind von Hand gerechnet.</summary>
public class BookingFeeTests
{
    private static readonly Asset Btc = new() { Id = GoldenScenario.AssetId("BTC"), Symbol = "BTC", Class = AssetClass.Crypto };
    private static readonly Asset Sol = new() { Id = GoldenScenario.AssetId("SOL"), Symbol = "SOL", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Id = GoldenScenario.AssetId("EUR"), Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Guid A = GoldenScenario.AccountId("A");
    private static readonly Guid B = GoldenScenario.AccountId("B");
    private static int _n;

    private static DateTimeOffset T(string s) => DateTimeOffset.Parse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);
    private static TransactionLeg In(Asset a, decimal amt) => new() { AssetId = a.Id, Direction = LegDirection.In, Amount = amt };
    private static TransactionLeg Out(Asset a, decimal amt, bool fee = false) => new() { AssetId = a.Id, Direction = LegDirection.Out, Amount = amt, IsFee = fee };

    private static Transaction Tx(TransactionType type, Guid acc, string at, params TransactionLeg[] legs) =>
        new() { Id = Guid.NewGuid(), Type = type, TimestampUtc = T(at), AccountId = acc, Source = "t", ExternalId = $"g{++_n:D3}", Legs = [.. legs] };

    private static Transaction Buy(string at, Asset coin, decimal amount, decimal eur) => Tx(TransactionType.Buy, A, at, In(coin, amount), Out(Eur, eur));

    /// <summary>1 BTC kostet 30.000 €, 1 SOL kostet 100 €.</summary>
    private static TaxEngineResult Run(TaxSettings? settings, params Transaction[] txs)
    {
        var prices = new InMemoryPriceBook();
        for (var day = T("2025-01-01T00:00:00Z"); day.Month < 4; day = day.AddDays(1)) prices.Add(Btc.Id, day, 30_000m, "p").Add(Sol.Id, day, 100m, "p");
        return TaxCalculator.Calculate(TaxEngineInput.Create(txs, [Btc, Sol, Eur], prices, settings));
    }

    [Fact]
    public void Fehlt_nur_der_Coin_der_Gebuehr_zaehlt_der_Handel_trotzdem()
    {
        var r = Run(null,
            Buy("2025-01-10T10:00:00Z", Btc, 2, 20_000),
            Tx(TransactionType.Sell, A, "2025-02-10T10:00:00Z", Out(Btc, 1), In(Eur, 12_000), Out(Sol, 1, fee: true)),
            Tx(TransactionType.Sell, A, "2025-03-10T10:00:00Z", Out(Btc, 1), In(Eur, 13_000), Out(Sol, 2, fee: true)));

        r.Disposals.Select(d => d.GainEur).Should().Equal(1_900m, 2_800m); // 12.000 − 10.000 − 100 und 13.000 − 10.000 − 200
        r.BlockedAssets.Should().Equal(Sol.Id);
        r.Findings.Should().ContainSingle(f => f.Kind == FindingKind.NegativeHolding && f.AssetId == Sol.Id);
        r.Holdings[(A, Btc.Id)].Should().Be(0);
    }

    [Fact]
    public void Gebuehren_beim_Bezahlen_zaehlen_in_jeder_Waehrung()
    {
        var r = Run(null,
            Buy("2025-01-10T10:00:00Z", Btc, 1, 20_000),
            Buy("2025-01-10T11:00:00Z", Sol, 5, 400),
            Tx(TransactionType.Spend, A, "2025-02-01T10:00:00Z", Out(Btc, 0.1m), Out(Btc, 0.01m, fee: true)),
            Tx(TransactionType.Spend, A, "2025-02-02T10:00:00Z", Out(Btc, 0.1m), Out(Eur, 5, fee: true)),
            Tx(TransactionType.Spend, A, "2025-02-03T10:00:00Z", Out(Btc, 0.1m), Out(Sol, 1, fee: true)));

        r.Disposals.Where(d => d.AssetId == Btc.Id).Select(d => (d.Quantity, d.GainEur)).Should().Equal(
            (0.11m, 800m),   // 3.000 − 0,11 × 20.000
            (0.1m, 995m),    // 3.000 − 2.000 − 5
            (0.1m, 900m));   // 3.000 − 2.000 − 100
        r.Disposals.Should().ContainSingle(d => d.AssetId == Sol.Id).Which.GainEur.Should().Be(20m); // 100 − 80
        r.Findings.Should().BeEmpty();
    }

    [Fact]
    public void Gebuehr_auf_einen_Zufluss_mindert_den_Bestand_aber_nicht_die_Einnahme()
    {
        var r = Run(null, Tx(TransactionType.Staking, A, "2025-02-01T10:00:00Z", In(Sol, 10), Out(Sol, 1, fee: true)));

        r.Incomes.Should().ContainSingle().Which.ValueEur.Should().Be(1_000m);
        r.Lots.Should().ContainSingle().Which.Should().Match<LotRecord>(l => l.Quantity == 9m && l.CostEur == 900m);
    }

    [Fact]
    public void Gebuehr_auf_einen_Eingang_mindert_was_im_Zielkonto_ankommt()
    {
        var r = Run(null,
            Buy("2025-01-10T10:00:00Z", Btc, 1, 10_000),
            Tx(TransactionType.Withdrawal, A, "2025-02-01T10:00:00Z", Out(Btc, 1)),
            Tx(TransactionType.Deposit, B, "2025-02-01T11:00:00Z", In(Btc, 1), Out(Btc, 0.01m, fee: true)));

        r.Holdings[(B, Btc.Id)].Should().Be(0.99m);
        r.NetworkFees.Should().ContainSingle().Which.Quantity.Should().Be(0.01m);
        r.Findings.Should().BeEmpty();
    }

    [Theory]
    [InlineData(NetworkFeeTreatment.NeutralWithoutProceeds, 0)]
    [InlineData(NetworkFeeTreatment.DisposalAtMarketValue, 1)]
    public void Netzwerkgebuehr_in_einem_anderen_Coin_geht_vom_Bestand_ab(NetworkFeeTreatment treatment, int disposals)
    {
        var r = Run(new TaxSettings { NetworkFees = treatment },
            Buy("2025-01-10T10:00:00Z", Btc, 1, 10_000),
            Buy("2025-01-10T11:00:00Z", Sol, 5, 400),
            Tx(TransactionType.Withdrawal, A, "2025-02-01T10:00:00Z", Out(Btc, 1), Out(Sol, 1, fee: true)),
            Tx(TransactionType.Deposit, B, "2025-02-01T11:00:00Z", In(Btc, 1)));

        r.Holdings[(A, Sol.Id)].Should().Be(4m);
        r.Holdings[(B, Btc.Id)].Should().Be(1m);
        r.NetworkFees.Should().ContainSingle(f => f.AssetId == Sol.Id && f.Quantity == 1m);
        r.Disposals.Select(d => d.GainEur).Should().Equal(Enumerable.Repeat(20m, disposals)); // 100 − 80
        r.Findings.Should().BeEmpty();
    }

    [Fact]
    public void Durchschnitt_gilt_auch_wenn_ein_Kauf_viel_teurer_war()
    {
        var r = Run(new TaxSettings { Method = ConsumptionMethod.AverageCost },
            Buy("2025-01-10T10:00:00Z", Btc, 1, 300),
            Buy("2025-01-11T10:00:00Z", Btc, 1, 10),
            Tx(TransactionType.Sell, A, "2025-02-01T10:00:00Z", Out(Btc, 1), In(Eur, 200)),
            Tx(TransactionType.Sell, A, "2025-02-02T10:00:00Z", Out(Btc, 1), In(Eur, 200)));

        // (300 + 10) / 2 = 155 € je Stück, bei jedem Verkauf.
        r.Disposals.GroupBy(d => d.TransactionId).Select(g => g.Sum(d => d.CostEur)).Should().Equal(155m, 155m);
        r.Lots.Sum(l => l.RemainingCostEur).Should().Be(0m);
    }

    [Fact]
    public void Coins_die_ueber_Silvester_unterwegs_sind_bleiben_eigene_Coins()
    {
        var transactions = new[]
        {
            Buy("2025-01-10T10:00:00Z", Btc, 1, 10_000),
            Tx(TransactionType.Withdrawal, A, "2025-12-31T20:00:00Z", Out(Btc, 1)),
        };
        var arrival = Tx(TransactionType.Deposit, B, "2026-01-01T06:00:00Z", In(Btc, 0.999m));
        var stranger = Tx(TransactionType.Deposit, B, "2026-01-01T07:00:00Z", In(Sol, 3));
        var r = TaxCalculator.Calculate(TaxEngineInput.Create(transactions, [Btc, Sol, Eur]) with { Arrivals = [arrival, stranger] });

        r.Findings.Should().BeEmpty("auch der fremde Eingang im neuen Jahr gehört nicht in dieses Jahr");
        r.Transfers.Should().ContainSingle().Which.InTransactionId.Should().Be(arrival.Id);
        r.Holdings[(B, Btc.Id)].Should().Be(0.999m);
        r.Holdings.Should().NotContainKey((B, Sol.Id));
    }
}
