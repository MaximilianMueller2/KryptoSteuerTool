using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Pricing;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>Futures werden in Coins abgerechnet: Verluste, Gebühren und Funding nehmen Coins vom Konto, Gewinne bringen welche dazu.</summary>
public class FuturesHoldingTests
{
    private static readonly Asset Usdt = new() { Id = GoldenScenario.AssetId("USDT"), Symbol = "USDT", Class = AssetClass.Stablecoin };
    private static readonly Asset Btc = new() { Id = GoldenScenario.AssetId("BTC"), Symbol = "BTC", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Id = GoldenScenario.AssetId("EUR"), Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Guid A = GoldenScenario.AccountId("Boerse");
    private static int _n;

    private static DateTimeOffset T(string s) => DateTimeOffset.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    private static TransactionLeg In(Asset a, decimal amt) => new() { AssetId = a.Id, Direction = LegDirection.In, Amount = amt };
    private static TransactionLeg Out(Asset a, decimal amt, bool fee = false) => new() { AssetId = a.Id, Direction = LegDirection.Out, Amount = amt, IsFee = fee };

    private static Transaction Tx(TransactionType type, string at, params TransactionLeg[] legs) => new()
    {
        Id = Guid.NewGuid(), Type = type, TimestampUtc = T(at), AccountId = A, Source = "t", ExternalId = $"f{++_n:D4}", Legs = [.. legs],
    };

    private static TaxEngineResult Run(IReadOnlyList<OpeningBalance> openings, params Transaction[] txs) => TaxCalculator.Calculate(TaxEngineInput.Create(txs, [Usdt, Btc, Eur],
        new InMemoryPriceBook().Add(Usdt.Id, T("2025-01-01T00:00:00Z"), 0.9m, "EZB").Add(Usdt.Id, T("2025-03-01T00:00:00Z"), 0.8m, "EZB").Add(Usdt.Id, T("2025-03-03T00:00:00Z"), 0.85m, "EZB"))
        with { Openings = openings });

    private static TaxEngineResult Run(params Transaction[] txs) => Run([], txs);

    private static Transaction Buy(decimal usdt = 1000) => Tx(TransactionType.Buy, "2025-01-02T10:00:00Z", In(Usdt, usdt), Out(Eur, usdt * 0.9m));

    [Fact]
    public void Verlust_Gebuehr_und_Funding_mindern_den_Bestand_zum_Marktwert()
    {
        var r = Run(Buy(),
            Tx(TransactionType.FuturesPnL, "2025-03-01T10:00:00Z", Out(Usdt, 300), Out(Usdt, 5, fee: true)),
            Tx(TransactionType.FundingFee, "2025-03-01T16:00:00Z", Out(Usdt, 15)));

        r.Findings.Should().BeEmpty();
        r.Holdings[(A, Usdt.Id)].Should().Be(680);
        var d = r.Disposals.Should().ContainSingle("ein Tag ergibt einen Abgang").Subject;
        d.Should().BeEquivalentTo(new { Quantity = 320m, ProceedsEur = 256m, CostEur = 288m, GainEur = -32m, WithinHoldingPeriod = true });
        d.Note.Should().Contain("Futures");
        r.Futures.Sum(f => f.AmountEur - f.FeeEur).Should().Be(-256m, "das Ergebnis der Futures selbst bleibt unverändert und getrennt");
    }

    [Fact]
    public void Gewinn_ist_ein_neuer_Zugang_mit_eigener_Haltefrist()
    {
        var r = Run(Buy(), Tx(TransactionType.FuturesPnL, "2025-03-01T10:00:00Z", In(Usdt, 200), Out(Usdt, 10, fee: true)));

        r.Holdings[(A, Usdt.Id)].Should().Be(1190);
        r.Disposals.Should().BeEmpty();
        var lot = r.Lots.Single(l => l.Kind == LotKind.Futures);
        lot.Should().BeEquivalentTo(new { Quantity = 190m, CostEur = 152m, AcquiredBerlinDate = new DateOnly(2025, 3, 1), TaxFreeFrom = new DateOnly(2026, 3, 2) });
    }

    [Fact]
    public void Gewinn_und_Verlust_eines_Tages_werden_verrechnet_ueber_Tage_nicht()
    {
        var r = Run(Buy(),
            Tx(TransactionType.FuturesPnL, "2025-03-01T10:00:00Z", In(Usdt, 100)),
            Tx(TransactionType.FuturesPnL, "2025-03-01T12:00:00Z", Out(Usdt, 100)),
            Tx(TransactionType.FuturesPnL, "2025-03-03T10:00:00Z", In(Usdt, 100)),
            Tx(TransactionType.FuturesPnL, "2025-03-04T10:00:00Z", Out(Usdt, 40)));

        r.Holdings[(A, Usdt.Id)].Should().Be(1060);
        r.Disposals.Should().ContainSingle().Which.Quantity.Should().Be(40);
        r.Lots.Count(l => l.Kind == LotKind.Futures).Should().Be(1);
    }

    [Fact]
    public void Ein_Gewinn_vom_Vormittag_deckt_den_Tausch_am_Mittag()
    {
        var r = Run(
            Tx(TransactionType.FuturesPnL, "2025-03-01T08:00:00Z", In(Usdt, 100)),
            Tx(TransactionType.Trade, "2025-03-01T12:00:00Z", In(Btc, 0.001m), Out(Usdt, 100)),
            Tx(TransactionType.Buy, "2025-03-01T14:00:00Z", In(Usdt, 50), Out(Eur, 40)),
            Tx(TransactionType.FuturesPnL, "2025-03-01T18:00:00Z", Out(Usdt, 50)));

        r.BlockedAssets.Should().BeEmpty("der Gewinn war mittags schon da, auch wenn der Tag am Ende null ergibt");
        r.Holdings[(A, Usdt.Id)].Should().Be(0);
        r.Holdings[(A, Btc.Id)].Should().Be(0.001m);
    }

    [Fact]
    public void Reichen_die_Coins_nicht_wird_nichts_angehalten_aber_gesagt_wie_viel_fehlt()
    {
        var r = Run(Buy(100),
            Tx(TransactionType.FuturesPnL, "2025-03-01T10:00:00Z", Out(Usdt, 130)),
            Tx(TransactionType.Liquidation, "2025-03-03T10:00:00Z", Out(Usdt, 20)),
            Tx(TransactionType.Buy, "2025-03-05T10:00:00Z", In(Usdt, 10), Out(Eur, 9)));

        r.BlockedAssets.Should().BeEmpty();
        r.Holdings[(A, Usdt.Id)].Should().Be(10);
        r.Disposals.Sum(d => d.Quantity).Should().Be(100, "für Coins ohne Zugang gibt es weder Gewinn noch Verlust");
        var f = r.Findings.Should().ContainSingle().Subject;
        f.Should().BeEquivalentTo(new { Kind = FindingKind.FuturesUncovered, AssetId = (Guid?)Usdt.Id, Quantity = (decimal?)50m, TaxYear = (int?)2025 });
    }

    [Fact]
    public void Bei_Bitcoin_ohne_bekannten_Kauf_wird_gefragt_weil_der_Kaufpreis_viel_ausmacht()
    {
        var pnl = Tx(TransactionType.FuturesPnL, "2025-03-01T10:00:00Z", Out(Btc, 0.01m));
        var r = TaxCalculator.Calculate(TaxEngineInput.Create([pnl], [Usdt, Btc, Eur], new InMemoryPriceBook().Add(Btc.Id, T("2025-03-01T00:00:00Z"), 80_000m, "Kurs")));

        r.Findings.Should().ContainSingle().Which.Kind.Should().Be(FindingKind.NegativeHolding);
        r.Disposals.Should().BeEmpty();
        r.Futures.Should().ContainSingle("das Ergebnis der Futures zählt trotzdem").Which.AmountEur.Should().Be(-800m);
    }

    [Fact]
    public void Im_Futures_Bereich_verschwundene_Coins_gehen_ab_ohne_als_Verkauf_zu_zaehlen()
    {
        var lost = new OpeningBalance(A, Usdt.Id, -400, T("2025-03-01T10:00:00Z"), null, OpeningOrigin.FuturesLost, T("2025-01-05T10:00:00Z"));
        var r = Run([lost], Buy(), Tx(TransactionType.FuturesPnL, "2025-03-01T10:00:00Z", Out(Usdt, 100)));

        r.Holdings[(A, Usdt.Id)].Should().Be(500);
        r.Disposals.Should().ContainSingle().Which.Quantity.Should().Be(100);
        r.Openings.Should().BeEmpty();
        var f = r.Findings.Should().ContainSingle().Subject;
        f.Should().BeEquivalentTo(new { Kind = FindingKind.MissingFutures, Quantity = (decimal?)400m, AccountId = (Guid?)A, TaxYear = (int?)2025 });
        f.Message.Should().Contain("05.01.2025").And.Contain("01.03.2025");
    }

    [Fact]
    public void Mehrere_Stellen_eines_Jahres_ergeben_einen_Hinweis_je_Jahr()
    {
        OpeningBalance Lost(string from, string until, decimal quantity) => new(A, Usdt.Id, -quantity, T(until), null, OpeningOrigin.FuturesLost, T(from));
        var r = Run([Lost("2025-02-01T10:00:00Z", "2025-03-01T10:00:00Z", 1), Lost("2025-04-01T10:00:00Z", "2025-05-01T10:00:00Z", 2), Lost("2026-01-05T10:00:00Z", "2026-02-01T10:00:00Z", 4)], Buy());

        r.Findings.Select(f => (f.TaxYear, f.Quantity, Places: f.Spans!.Count)).Should().Equal((2025, 3m, 2), (2026, 4m, 1));
        r.Findings[0].Message.Should().StartWith("Zwischen dem 01.02.2025 und dem 01.05.2025 gingen im Futures-Bereich an 2 Stellen zusammen 3 USDT ab");
    }
}
