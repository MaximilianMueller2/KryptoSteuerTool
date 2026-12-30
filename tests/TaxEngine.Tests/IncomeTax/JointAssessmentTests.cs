using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.TaxEngine.Tests.IncomeTax;

/// <summary>Zusammenveranlagung mit Splittingtarif. Erwartungswerte aus den Formeln des Gesetzes, nicht aus dem Programm.</summary>
public sealed class JointAssessmentTests
{
    private static readonly IncomeTaxRules Rules = IncomeTaxRules.For(2025)!;

    private static IncomeTaxInput Employee(decimal wage, decimal tax = 0m) => new() { Year = 2025, GrossWage = wage, WageTax = tax };

    private static IncomeTaxEstimate Joint(IncomeTaxInput a, IncomeTaxInput b) => IncomeTaxEstimator.EstimateJoint(a, b)!;

    private static IncomeTaxEstimate Alone(IncomeTaxInput i) => IncomeTaxEstimator.Estimate(i)!;

    [Fact]
    public void Splitting_ist_das_Doppelte_der_Steuer_auf_die_Haelfte()
    {
        Rules.Split(100_000m, 2).Should().Be(21_382m); // 2 · 10.691, siehe Grundtarif für 50.000
        Rules.Split(100_000m, 1).Should().Be(Rules.Tax(100_000m));
        Rules.Split(24_193m, 2).Should().Be(0m); // die Hälfte wird auf 12.096 abgerundet
    }

    [Fact]
    public void Gleiches_Einkommen_ergibt_gemeinsam_dasselbe_wie_einzeln()
    {
        var one = Employee(50_000m, 9_000m);
        var joint = Joint(one, one);

        joint.Persons.Should().Be(2);
        joint.WorkExpenses.Should().Be(2_460m, "der Pauschbetrag gilt je Person");
        joint.SpecialExpenses.Should().Be(72m);
        joint.IncomeTax.Should().Be(2 * Alone(one).IncomeTax);
        joint.Refund.Should().Be(2 * Alone(one).Refund);
    }

    [Fact]
    public void Ungleiches_Einkommen_ergibt_gemeinsam_weniger_Steuer()
    {
        var a = Employee(80_000m);
        var b = Employee(0m);
        var joint = Joint(a, b);

        joint.TaxableIncome.Should().Be(78_698m); // 80.000 − 1.230 − 72; ohne Lohn kein Pauschbetrag
        joint.IncomeTax.Should().Be(2 * Rules.Tax(39_349m));
        joint.IncomeTax.Should().BeLessThan(Alone(a).IncomeTax);
        Joint(b, a).Should().Be(joint, "die Reihenfolge der Personen ist egal");
    }

    [Fact]
    public void Kurzarbeitergeld_einer_Person_erhoeht_den_gemeinsamen_Steuersatz()
    {
        var joint = Joint(Employee(60_000m), Employee(20_000m) with { WageReplacement = 10_000m });
        var income = joint.TaxableIncome;
        var percent = Math.Floor(2 * Rules.Tax((income + 10_000m) / 2) / (income + 10_000m) * 1_000_000m) / 10_000m;
        joint.IncomeTax.Should().Be(Math.Floor(income * percent / 100m));
    }

    [Fact]
    public void Der_Sparer_Pauschbetrag_gilt_gemeinsam_und_Verluste_zaehlen_uebergreifend()
    {
        var a = Employee(60_000m) with { Capital = new CapitalInput { DomesticIncome = 3_000m, WithheldTax = 750m } };
        Joint(a, Employee(60_000m)).CapitalTaxable.Should().Be(1_000m, "3.000 abzüglich 2.000");
        Alone(a).CapitalTaxable.Should().Be(2_000m);

        var loser = Employee(60_000m) with { Capital = new CapitalInput { FuturesNet = -500m } };
        Joint(a, loser).CapitalTaxable.Should().Be(500m);
    }

    [Fact]
    public void Aktienverluste_mindern_auch_beim_Paar_nur_Aktiengewinne()
    {
        var a = Employee(60_000m) with { Capital = new CapitalInput { ForeignIncome = 5_000m } };
        var b = Employee(60_000m) with { Capital = new CapitalInput { ForeignStockLosses = 1_500m } };
        Joint(a, b).Should().Match<IncomeTaxEstimate>(e => e.CapitalTaxable == 3_000m && e.StockLossCarry == 1_500m);

        var gains = a with { Capital = new CapitalInput { ForeignStockGains = 5_000m } };
        Joint(gains, b).Should().Match<IncomeTaxEstimate>(e => e.CapitalTaxable == 1_500m && e.StockLossCarry == 0m);
    }

    [Fact]
    public void Verlust_aus_privaten_Verkaeufen_mindert_nur_solche_Gewinne_der_anderen_Person()
    {
        var gain = Employee(60_000m) with { OtherIncome = 5_000m, PrivateSaleGain = 3_000m };
        var loss = Employee(60_000m) with { PrivateSaleLoss = 4_000m };
        var plain = Joint(gain, Employee(60_000m)).TaxableIncome;
        Joint(gain, loss).TaxableIncome.Should().Be(plain - 3_000m, "die übrigen 2.000 sind keine privaten Verkäufe");
        Alone(gain with { PrivateSaleLoss = 4_000m }).TaxableIncome.Should().Be(Alone(gain).TaxableIncome);
    }

    [Fact]
    public void Soli_und_Haushaltshoechstbetraege()
    {
        Rules.Solidarity(39_900m, 2).Should().Be(0m);
        Rules.Solidarity(40_900m, 2).Should().Be(119.00m);

        var a = Employee(80_000m) with { CraftsmenLabour = 6_000m };
        var without = Joint(Employee(80_000m), Employee(80_000m)).IncomeTax;
        Joint(a, a).IncomeTax.Should().Be(without - 1_200m, "der Höchstbetrag gilt je Haushalt");
    }

    [Fact]
    public void Kirchensteuer_bei_zwei_einer_und_keiner_Mitgliedschaft()
    {
        var member = Employee(60_000m) with { ChurchTaxRate = 0.09m };
        var other = Employee(60_000m);
        var both = Joint(member, member);
        both.ChurchTax.Should().Be(Math.Floor(both.IncomeTax * 9m) / 100m);
        var half = Joint(member, other);
        half.ChurchTax.Should().Be(Math.Floor(half.IncomeTax * 4.5m) / 100m, "gleiches Einkommen, also die Hälfte der Steuer");
        Joint(Employee(0m) with { ChurchTaxRate = 0.09m }, other).ChurchTax.Should().Be(0m, "das besondere Kirchgeld rechnet die App nicht");
        Joint(other, other).ChurchTax.Should().Be(0m);
    }

    [Fact]
    public void Zumutbare_Belastung_ist_beim_Paar_niedriger()
    {
        // Gesamtbetrag der Einkünfte 50.000: 15.340 · 4 % + 34.660 · 5 % = 2.346,60
        var joint = Joint(Employee(51_230m) with { MedicalCosts = 5_000m }, Employee(0m));
        joint.ExtraordinaryBurden.Should().Be(2_653.40m);
    }

    [Fact]
    public void Haerteausgleich_gilt_fuer_ein_Paar_nur_einmal()
    {
        var a = Employee(40_000m) with { OtherIncome = 300m };
        var none = Joint(Employee(40_000m), Employee(40_000m)).TaxableIncome;
        Joint(a, Employee(40_000m)).TaxableIncome.Should().Be(none);
        Joint(a, a).TaxableIncome.Should().Be(none + 380m, "600 liegen in der Milderung: 600 − 220");
    }

    [Fact]
    public void Verschiedene_Jahre_passen_nicht_zusammen() =>
        FluentActions.Invoking(() => Joint(Employee(1m), Employee(1m) with { Year = 2024 })).Should().Throw<ArgumentException>();
}
