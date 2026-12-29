using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Wealth;

/// <summary>Sparpläne in der Lücke zwischen zwei Exporten; alle Daten sind erfunden.</summary>
public class PendingMovesTests
{
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };
    private static readonly Asset World = new() { Symbol = "WELT", Class = AssetClass.Etf, Isin = "IE0000000001" };
    private static readonly Asset Other = new() { Symbol = "ANDERE", Class = AssetClass.Etf, Isin = "IE0000000002" };
    private static readonly Dictionary<Guid, Asset> Assets = new[] { Eur, World, Other }.ToDictionary(a => a.Id);

    private static Transaction Buy(Asset asset, decimal eur, string day) => new()
    {
        Type = TransactionType.Buy, TimestampUtc = new(DateOnly.Parse(day), new TimeOnly(9, 0), TimeSpan.Zero), AccountId = Account, Source = "test",
        Legs = [new() { AssetId = asset.Id, Amount = 1m, Direction = LegDirection.In }, new() { AssetId = Eur.Id, Amount = eur, Direction = LegDirection.Out }],
    };

    private static BankMove Move(decimal amount, string day) => new(Account, DateOnly.Parse(day), amount, "EUR");

    private static IReadOnlyList<SavingsPlan> Plans(params Transaction[] transactions) => PendingMoves.PlansOf(transactions, Assets);

    [Fact]
    public void Drei_gleiche_Kaeufe_im_Monatsabstand_sind_ein_Sparplan()
    {
        Plans(Buy(World, 100m, "2026-09-02"), Buy(World, 35m, "2026-09-20"), Buy(World, 100.01m, "2026-10-02"), Buy(World, 99.99m, "2026-11-04"))
            .Should().BeEquivalentTo([new { AssetId = World.Id, Amount = 99.99m, Months = 1, Last = new DateOnly(2026, 11, 4) }]);
        Plans(Buy(World, 25m, "2026-11-02"), Buy(World, 25m, "2026-11-09"), Buy(World, 25m, "2026-11-16")).Should().ContainSingle().Which.Days.Should().Be(7);
    }

    [Fact]
    public void Zu_wenige_unregelmaessige_oder_beendete_Kaeufe_sind_keiner()
    {
        Plans(Buy(World, 100m, "2026-10-02"), Buy(World, 100m, "2026-11-02")).Should().BeEmpty();
        Plans(Buy(World, 100m, "2026-08-02"), Buy(World, 100m, "2026-10-02"), Buy(World, 100m, "2026-10-20")).Should().BeEmpty();
        Plans(Buy(World, 100m, "2026-07-02"), Buy(World, 100m, "2026-08-03"), Buy(World, 100m, "2026-09-02"), Buy(Other, 5m, "2026-11-20")).Should().BeEmpty("im Oktober fiel er schon aus");
    }

    [Fact]
    public void Abbuchung_am_Termin_gilt_als_Sparplan_der_Rest_bleibt_offen()
    {
        var (bought, open) = PendingMoves.Explain([Move(-100m, "2026-12-03"), Move(-100m, "2026-12-15"), Move(-12.5m, "2026-12-03"), Move(300m, "2026-12-01")],
            [new(World.Id, 100m, 1, 0, new(2026, 11, 2))], new(2026, 12, 29));

        bought.Should().Equal(new EstimatedBuy(Account, World.Id, 100m, new(2026, 12, 3)));
        open.Select(m => m.Amount).Should().BeEquivalentTo([300m, -12.5m, -100m]);
    }

    [Fact]
    public void Gleich_hohe_Plaene_zaehlen_nur_wenn_alle_Abbuchungen_da_sind()
    {
        SavingsPlan[] plans = [new(World.Id, 50m, 1, 0, new(2026, 11, 2)), new(Other.Id, 50m, 1, 0, new(2026, 11, 2))];
        PendingMoves.Explain([Move(-50m, "2026-12-02"), Move(-50m, "2026-12-02")], plans, new(2026, 12, 29)).Bought.Select(b => b.AssetId).Should().BeEquivalentTo([World.Id, Other.Id]);

        var (bought, open) = PendingMoves.Explain([Move(-50m, "2026-12-02")], plans, new(2026, 12, 29));
        bought.Should().BeEmpty("welcher von beiden lief, ist nicht zu erkennen");
        open.Should().ContainSingle();
    }

    [Fact]
    public void Mehrere_Monate_ohne_Export_ergeben_mehrere_Ausfuehrungen()
    {
        var (bought, open) = PendingMoves.Explain([Move(-100m, "2026-10-02"), Move(-100m, "2026-11-03"), Move(-100m, "2026-12-02")], [new(World.Id, 100m, 1, 0, new(2026, 9, 2))], new(2026, 12, 5));
        bought.Should().HaveCount(3);
        open.Should().BeEmpty();
    }
}
