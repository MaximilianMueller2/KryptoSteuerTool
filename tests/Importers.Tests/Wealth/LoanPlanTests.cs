using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Wealth;

public class LoanPlanTests
{
    private static readonly DateOnly Start = new(2026, 1, 31);

    [Fact]
    public void Jede_Rate_zahlt_erst_die_Zinsen_dann_den_Kredit()
    {
        // 12 % im Jahr sind 1 % im Monat.
        LoanPlan.At(1_000m, Start, 12m, 500m, Start).Should().Be(new LoanState(1_000m, new(2026, 4, 30), 15.25m));
        LoanPlan.At(1_000m, Start, 12m, 500m, new(2026, 2, 27)).Remaining.Should().Be(1_000m);
        LoanPlan.At(1_000m, Start, 12m, 500m, new(2026, 2, 28)).Should().Be(new LoanState(510m, new(2026, 4, 30), 5.25m));
        LoanPlan.At(1_000m, Start, 12m, 500m, new(2026, 3, 31)).Remaining.Should().Be(15.10m);
        LoanPlan.At(1_000m, Start, 12m, 500m, new(2030, 1, 1)).Should().Be(new LoanState(0m, new(2026, 4, 30), 0m));
    }

    [Fact]
    public void Ohne_Zins_bleibt_nur_die_Tilgung() => LoanPlan.At(300m, Start, 0m, 100m, new(2026, 3, 31)).Should().Be(new LoanState(100m, new(2026, 4, 30), 0m));

    [Fact]
    public void Eine_Rate_unter_den_Zinsen_tilgt_nie()
    {
        LoanPlan.Repays(100_000m, 6m, 500m).Should().BeFalse("die Zinsen allein sind 500 €");
        LoanPlan.Repays(100_000m, 6m, 600m).Should().BeTrue();
        LoanPlan.Repays(100_000m, 0m, 0m).Should().BeFalse();
    }

    [Fact]
    public void Feingewicht_aus_Gewicht_Einheit_und_Feingehalt()
    {
        static Possession Of(decimal weight, WeightUnit unit, decimal fineness) =>
            new() { Name = "x", Class = WealthClass.Metals, ValueEur = 0, ValuedOn = Start, Metal = Metal.Gold, Weight = weight, Unit = unit, Fineness = fineness };
        Of(1m, WeightUnit.Ounce, 1000m).FineGrams().Should().Be(31.1034768m);
        Of(10m, WeightUnit.Gram, 585m).FineGrams().Should().Be(5.85m);
        new Possession { Name = "x", Class = WealthClass.Metals, ValueEur = 1, ValuedOn = Start }.FineGrams().Should().BeNull();
    }
}
