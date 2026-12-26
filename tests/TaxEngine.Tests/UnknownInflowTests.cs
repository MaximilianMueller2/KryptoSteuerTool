using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Pricing;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>Coins, die mitten in den Daten ohne Kauf auftauchen: erklären, fragen, nie stillschweigend mit 0 EUR rechnen.</summary>
public class UnknownInflowTests
{
    private static readonly Asset Xrp = new() { Id = GoldenScenario.AssetId("XRP"), Symbol = "XRP", Class = AssetClass.Crypto };
    private static readonly Asset Eur = new() { Id = GoldenScenario.AssetId("EUR"), Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Guid Exchange = GoldenScenario.AccountId("Boerse");
    private static readonly DateTimeOffset Bought = T("2024-06-01T10:00:00Z"), Seen = T("2024-10-05T10:00:00Z"), Sold = T("2024-11-19T10:00:00Z");

    private static DateTimeOffset T(string s) => DateTimeOffset.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    private static TransactionLeg Leg(Asset a, decimal amount, LegDirection d) => new() { AssetId = a.Id, Direction = d, Amount = amount };

    private static Transaction Trade(DateTimeOffset at, params TransactionLeg[] legs) => new()
    {
        Id = Guid.NewGuid(), Type = TransactionType.Trade, TimestampUtc = at, AccountId = Exchange, Source = "t", ExternalId = $"{at:O}", Legs = [.. legs],
    };

    private static readonly Transaction Buy = Trade(Bought, Leg(Xrp, 200, LegDirection.In), Leg(Eur, 100, LegDirection.Out));
    private static Transaction Sell(decimal qty, DateTimeOffset? at = null) => Trade(at ?? Sold, Leg(Xrp, qty, LegDirection.Out), Leg(Eur, qty, LegDirection.In));

    private static TaxEngineResult Run(IReadOnlyList<OpeningBalance> openings, params Transaction[] txs) =>
        TaxCalculator.Calculate(TaxEngineInput.Create(txs, [Xrp, Eur], new InMemoryPriceBook().Add(Xrp.Id, Seen, 0.6m, "Kurs")) with { Openings = openings });

    private static OpeningBalance Inflow(OpeningPurchase? purchase = null, OpeningOrigin origin = OpeningOrigin.MissingRows) =>
        new(Exchange, Xrp.Id, 250, Seen, purchase, origin, Bought);

    [Fact]
    public void Gefragt_wird_erst_wenn_die_Coins_davor_nicht_reichen()
    {
        Run([Inflow()], Buy, Sell(200)).Findings.Should().BeEmpty();

        var f = Run([Inflow()], Buy, Sell(450)).Findings.Should().ContainSingle().Subject;
        f.Kind.Should().Be(FindingKind.UnknownInflow);
        f.Should().BeEquivalentTo(new { Quantity = (decimal?)250m, AtUtc = (DateTimeOffset?)Seen, AssetId = (Guid?)Xrp.Id });
        f.Message.Should().StartWith("Zwischen dem 01.06.2024 und dem 05.10.2024 stieg der Bestand laut Datei um 250 XRP");
    }

    [Fact]
    public void Mit_dem_Kurs_von_damals_wird_nach_FIFO_weitergerechnet()
    {
        var r = Run([Inflow(OpeningPurchase.Estimate)], Buy, Sell(450));
        r.Findings.Should().BeEmpty();
        r.Disposals.Select(d => (d.Quantity, d.CostEur)).Should().Equal((200, 100), (250, 150));
        r.Openings.Single().Origin.Should().Be(OpeningOrigin.MissingRows);
        r.Lots.Single(l => l.Kind == LotKind.Opening).SourceExternalId.Should().Be("Zugang ohne Beleg (geschätzt)");
    }

    [Fact]
    public void Ein_spaeterer_Zugang_deckt_keinen_frueheren_Verkauf()
    {
        var r = Run([Inflow(OpeningPurchase.Estimate)], Buy, Sell(300, T("2024-08-01T10:00:00Z")));
        r.Findings.Should().Contain(f => f.Kind == FindingKind.NegativeHolding);
    }

    [Fact]
    public void Ohne_jeden_Hinweis_nennt_der_Befund_die_fehlende_Menge_und_nimmt_die_Angabe_des_Nutzers()
    {
        var sale = Sell(450);
        var f = Run([], Buy, sale).Findings.Single(x => x.Kind == FindingKind.NegativeHolding);
        f.Should().BeEquivalentTo(new { Quantity = (decimal?)250m, AtUtc = (DateTimeOffset?)Sold, AccountId = (Guid?)Exchange });

        var stated = new OpeningBalance(Exchange, Xrp.Id, 250, Sold, new OpeningPurchase(null, 0m), OpeningOrigin.Unexplained);
        var r = Run([stated], Buy, sale);
        r.Findings.Should().BeEmpty();
        r.Disposals.Select(d => (d.Quantity, d.CostEur, d.WithinHoldingPeriod)).Should().Equal((200, 100, true), (250, 0, true));
    }

    [Fact]
    public void Die_Angabe_zum_Rest_bleibt_ohne_Wirkung_sobald_der_Kauf_doch_in_den_Daten_steht()
    {
        var stated = new OpeningBalance(Exchange, Xrp.Id, 250, Sold, new OpeningPurchase(null, 100m), OpeningOrigin.Unexplained);
        var found = Trade(Seen, Leg(Xrp, 250, LegDirection.In), Leg(Eur, 140, LegDirection.Out));

        var r = Run([stated], Buy, found, Sell(450));
        r.Openings.Should().BeEmpty();
        r.Disposals.Sum(d => d.CostEur).Should().Be(240);
    }

    [Fact]
    public void Angegebenes_Kaufdatum_ohne_Kurs_fragt_nach_dem_Kurs()
    {
        var stated = new OpeningBalance(Exchange, Xrp.Id, 250, Sold, new OpeningPurchase(T("2024-02-01T11:00:00Z"), null), OpeningOrigin.Unexplained);
        var f = Run([stated], Buy, Sell(450)).Findings.Where(x => x.Kind != FindingKind.AssetBlocked).Should().ContainSingle().Subject;
        f.Kind.Should().Be(FindingKind.MissingPrice);
        f.AtUtc.Should().Be(T("2024-02-01T11:00:00Z"));
    }
}
