using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Pricing;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>Bestand, der vor der ersten Buchung schon auf dem Konto lag: nie mit 0 EUR, sondern geschätzt, nach eigener Angabe oder als Frage.</summary>
public class OpeningBalanceTests
{
    private static readonly Asset Sol = new() { Id = GoldenScenario.AssetId("SOL"), Symbol = "SOL", Class = AssetClass.Crypto };
    private static readonly Asset Usdt = new() { Id = GoldenScenario.AssetId("USDT"), Symbol = "USDT", Class = AssetClass.Stablecoin };
    private static readonly Asset Eur = new() { Id = GoldenScenario.AssetId("EUR"), Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Guid Exchange = GoldenScenario.AccountId("Boerse");
    private static readonly DateTimeOffset HeldAt = T("2025-01-10T10:00:00Z");
    private static int _n;

    private static DateTimeOffset T(string s) => DateTimeOffset.Parse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);

    private static Transaction Trade(string at, params TransactionLeg[] legs) => new()
    {
        Id = Guid.NewGuid(), Type = TransactionType.Trade, TimestampUtc = T(at), AccountId = Exchange, Source = "t", ExternalId = $"o{++_n:D3}", Legs = [.. legs],
    };

    private static TransactionLeg In(Asset a, decimal amt) => new() { AssetId = a.Id, Direction = LegDirection.In, Amount = amt };
    private static TransactionLeg Out(Asset a, decimal amt) => new() { AssetId = a.Id, Direction = LegDirection.Out, Amount = amt };

    private static TaxEngineResult Calculate(IPriceBook prices, IReadOnlyList<OpeningBalance> openings, params Transaction[] txs) =>
        TaxCalculator.Calculate(TaxEngineInput.Create(txs, [Sol, Usdt, Eur], prices) with { Openings = openings });

    private static InMemoryPriceBook Prices() => new InMemoryPriceBook().Add(Sol.Id, HeldAt, 200m, "Kurs A").Add(Usdt.Id, HeldAt, 0.9m, "EZB");

    [Fact]
    public void Geschaetzt_gilt_der_Kurs_am_ersten_bekannten_Tag_als_Anschaffung()
    {
        var sale = Trade("2025-02-01T10:00:00Z", Out(Sol, 2), In(Eur, 500));
        var r = Calculate(Prices(), [new(Exchange, Sol.Id, 3, HeldAt, OpeningPurchase.Estimate)], sale);

        r.Findings.Should().BeEmpty();
        var d = r.Disposals.Should().ContainSingle().Subject;
        d.CostEur.Should().Be(400);
        d.GainEur.Should().Be(100);
        d.AcquiredAtUtc.Should().Be(HeldAt);
        d.WithinHoldingPeriod.Should().BeTrue("das wirkliche Kaufdatum ist unbekannt, deshalb beginnt die Frist erst am ersten bekannten Tag");
        r.Lots.Single().Kind.Should().Be(LotKind.Opening);
        var o = r.Openings.Should().ContainSingle().Subject;
        o.Should().BeEquivalentTo(new { Quantity = 3m, CostEur = 600m, AcquiredAtUtc = HeldAt, PriceSource = "Kurs A" });
    }

    [Fact]
    public void Anfangsbestand_wird_vor_spaeteren_Kaeufen_verbraucht()
    {
        var buy = Trade("2025-01-12T10:00:00Z", In(Sol, 1), Out(Eur, 300));
        var sale = Trade("2025-02-01T10:00:00Z", Out(Sol, 1), In(Eur, 500));
        var r = Calculate(Prices(), [new(Exchange, Sol.Id, 1, HeldAt, OpeningPurchase.Estimate)], buy, sale);

        r.Disposals.Single().CostEur.Should().Be(200);
    }

    [Fact]
    public void Eigene_Angaben_zu_Kaufdatum_und_Preis_gelten()
    {
        var sale = Trade("2025-02-01T10:00:00Z", Out(Sol, 2), In(Eur, 500));
        var r = Calculate(Prices(), [new(Exchange, Sol.Id, 2, HeldAt, new OpeningPurchase(T("2024-01-05T11:00:00Z"), 80))], sale);

        var d = r.Disposals.Single();
        d.CostEur.Should().Be(80);
        d.Treatment.Should().Be(TaxTreatment.TaxFreeAfterHoldingPeriod);
        r.Openings.Single().PriceSource.Should().BeNull("der Betrag stammt vom Nutzer, nicht aus einem Kurs");
    }

    [Fact]
    public void Nur_mit_Kaufdatum_gilt_der_Kurs_dieses_Tages_und_fehlt_er_nennt_der_Befund_den_Zeitpunkt()
    {
        var bought = T("2024-06-05T10:00:00Z");
        var sale = Trade("2025-02-01T10:00:00Z", Out(Sol, 2), In(Eur, 500));
        OpeningBalance[] openings = [new(Exchange, Sol.Id, 2, HeldAt, new OpeningPurchase(bought, null))];

        var missing = Calculate(Prices(), openings, sale).Findings.Single(f => f.Kind == FindingKind.MissingPrice);
        missing.AtUtc.Should().Be(bought);
        missing.AssetId.Should().Be(Sol.Id);
        missing.Quantity.Should().Be(2);

        Calculate(Prices().Add(Sol.Id, bought, 100m, "Kurs B"), openings, sale).Disposals.Single().CostEur.Should().Be(200);
    }

    [Fact]
    public void Ohne_Angabe_fragt_die_App_erst_wenn_der_Coin_verkauft_wird_und_rechnet_mit_dem_Erhaltenen_weiter()
    {
        OpeningBalance[] openings = [new(Exchange, Sol.Id, 2, HeldAt)];
        Calculate(Prices(), openings).Findings.Should().BeEmpty();

        var swap = Trade("2025-01-10T10:00:00Z", Out(Sol, 1), In(Usdt, 210));
        var again = Trade("2025-01-11T10:00:00Z", Out(Sol, 1), In(Usdt, 220));
        var sale = Trade("2025-01-12T10:00:00Z", Out(Usdt, 430), In(Eur, 400));
        var r = Calculate(Prices(), openings, swap, again, sale);

        var f = r.Findings.Should().ContainSingle(x => x.Kind != FindingKind.AssetBlocked).Subject;
        f.Kind.Should().Be(FindingKind.UnknownAcquisition);
        f.Should().BeEquivalentTo(new { AssetId = (Guid?)Sol.Id, AccountId = (Guid?)Exchange, Quantity = (decimal?)2m, AtUtc = (DateTimeOffset?)HeldAt });
        r.Disposals.Should().OnlyContain(d => d.AssetId == Usdt.Id, "die erhaltenen USDT sind mit bekanntem Wert angeschafft");
        r.Disposals.Sum(d => d.Quantity).Should().Be(430);
    }
}
