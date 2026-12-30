using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.TaxEngine.Tests.IncomeTax;

/// <summary>Kinder, Rente, Versicherungen und Pauschbeträge. Erwartungswerte aus den Beträgen des Gesetzes, nicht aus dem Programm.</summary>
public sealed class FamilyAndPensionTests
{
    private static readonly IncomeTaxRules Rules = IncomeTaxRules.For(2025)!;

    private static IncomeTaxInput Wage(decimal wage) => new() { Year = 2025, GrossWage = wage };

    private static ChildInput Child(int year = 2018, int parts = 1) => new() { Born = new DateOnly(year, 5, 4), Months = 12, Parts = parts };

    private static IncomeTaxEstimate Run(IncomeTaxInput i) => IncomeTaxEstimator.Estimate(i)!;

    [Fact]
    public void Bei_niedrigem_Einkommen_bleibt_es_beim_Kindergeld()
    {
        var without = Run(Wage(40_000m));
        var e = Run(Wage(40_000m) with { Children = [Child()] });

        e.IncomeTax.Should().Be(without.IncomeTax, "das Kindergeld ist hier mehr als die Ersparnis durch den Freibetrag");
        e.ChildAllowances.Should().Be(0m);
        e.ChildBenefit.Should().Be(0m);
    }

    [Fact]
    public void Bei_hohem_Einkommen_zaehlt_der_Freibetrag_und_das_Kindergeld_wird_angerechnet()
    {
        // 120.000 − 1.230 − 36 = 118.734; halber Freibetrag 3.336 + 1.464 = 4.800, halbes Kindergeld 12 · 127,50 = 1.530
        var e = Run(Wage(120_000m) with { Children = [Child()] });

        e.TaxableIncome.Should().Be(118_734m);
        e.ChildAllowances.Should().Be(4_800m);
        e.ChildBenefit.Should().Be(1_530m);
        e.IncomeTax.Should().Be(Rules.Tax(113_934m) + 1_530m);
        // Soli rechnet immer mit den Freibeträgen, aber ohne das Kindergeld (§ 3 Abs. 2 SolzG).
        e.Solidarity.Should().Be(Rules.Solidarity(Rules.Tax(113_934m)));
    }

    [Fact]
    public void Kirchensteuer_rechnet_immer_mit_Freibetrag_auch_wenn_das_Kindergeld_guenstiger_ist()
    {
        var e = Run(Wage(40_000m) with { ChurchTaxRate = 0.09m, Children = [Child()] });
        e.ChildAllowances.Should().Be(0m);
        e.ChurchTax.Should().Be(Math.Floor(Rules.Tax(e.TaxableIncome - 4_800m) * 9m) / 100m);
    }

    [Fact]
    public void Angefangene_Jahre_zaehlen_nach_Monaten_und_ein_Paar_bekommt_den_vollen_Freibetrag()
    {
        var e = IncomeTaxEstimator.EstimateJoint(Wage(200_000m) with { Children = [Child(2025, 2) with { Months = 8 }] }, Wage(0m))!;
        e.ChildAllowances.Should().Be(6_400m);  // 9.600 · 8/12
        e.ChildBenefit.Should().Be(2_040m);     // 8 · 255
        e.IncomeTax.Should().Be(Rules.Split(e.TaxableIncome - 6_400m, 2) + 2_040m);
    }

    [Fact]
    public void Kinder_senken_die_zumutbare_Belastung()
    {
        // 40.000 − 1.230 = 38.770. Ein Kind: 2 % von 15.340 + 3 % von 23.430 = 1.009,70. Drei Kinder: 1 % = 387,70.
        var one = Wage(40_000m) with { MedicalCosts = 3_000m, Children = [Child()] };
        Run(one).ExtraordinaryBurden.Should().Be(1_990.30m);
        Run(one with { Children = [Child(), Child(2016), Child(2014)] }).ExtraordinaryBurden.Should().Be(2_612.30m);
    }

    [Fact]
    public void Betreuung_und_Schulgeld_sind_Sonderausgaben_mit_Hoechstbetrag()
    {
        IncomeTaxEstimate Of(ChildInput c, int year = 2025) => Run(Wage(60_000m) with { Year = year, Children = [c] });
        Of(Child(parts: 2) with { Childcare = 3_000m }).SpecialExpenses.Should().Be(2_400m);
        Of(Child(parts: 2) with { Childcare = 9_000m }).SpecialExpenses.Should().Be(4_800m);
        Of(Child() with { Childcare = 9_000m }).SpecialExpenses.Should().Be(2_400m, "teilen sich zwei Eltern das Kind, gilt je der halbe Höchstbetrag");
        Of(Child(parts: 2) with { Childcare = 3_000m }, 2024).SpecialExpenses.Should().Be(2_000m);
        Of(Child(parts: 2) with { SchoolFees = 10_000m }).SpecialExpenses.Should().Be(3_000m);
        Of(Child(parts: 2) with { SchoolFees = 30_000m }).SpecialExpenses.Should().Be(5_000m);
    }

    [Fact]
    public void Alleinerziehende_bekommen_den_Entlastungsbetrag()
    {
        var plain = Wage(50_000m) with { Children = [Child(), Child(2016)] };
        Run(plain with { SingleParentMonths = 12 }).TaxableIncome.Should().Be(Run(plain).TaxableIncome - 4_500m); // 4.260 + 240
        Run(plain with { SingleParentMonths = 6 }).TaxableIncome.Should().Be(Run(plain).TaxableIncome - 2_250m);
    }

    [Fact]
    public void Auswaertige_Ausbildung_und_Behinderung_eines_Kindes_mindern_das_Einkommen()
    {
        var plain = Wage(60_000m) with { Children = [Child(2005, 2)] };
        Run(plain with { Children = [Child(2005, 2) with { AwayMonths = 6 }] }).ExtraordinaryBurden.Should().Be(600m);
        Run(plain with { Children = [Child(2005) with { AwayMonths = 12 }] }).ExtraordinaryBurden.Should().Be(600m);
        Run(plain with { Children = [Child(2005, 2) with { Disability = new(50) }] }).ExtraordinaryBurden.Should().Be(1_140m);
    }

    [Theory]
    [InlineData(2003, 50)]
    [InlineData(2005, 50)]
    [InlineData(2010, 60)]
    [InlineData(2020, 80)]
    [InlineData(2021, 81)]
    [InlineData(2022, 82)]
    [InlineData(2023, 82.5)]
    [InlineData(2025, 83.5)]
    [InlineData(2026, 84)]
    [InlineData(2070, 100)]
    public void Besteuerungsanteil_der_Rente(int start, double percent) => IncomeTaxRules.PensionShare(start).Should().Be((decimal)percent / 100m);

    [Fact]
    public void Rente_zaehlt_mit_dem_Anteil_des_ersten_Jahres_und_Erhoehungen_ganz()
    {
        // (20.000 − 2.000) · 80 % + 2.000 − 102 = 16.298; Kranken- und Pflegeversicherung ohne Abzug für Krankengeld
        var e = Run(new IncomeTaxInput { Year = 2025, Pension = 20_000m, PensionIncrease = 2_000m, PensionStartYear = 2020, HealthSelf = 1_600m, CareSelf = 700m });
        e.TaxableIncome.Should().Be(16_298m - 2_300m - 36m);
        e.WorkExpenses.Should().Be(0m);
    }

    [Theory]
    [InlineData("1960-12-31", 627)] // 64 am 30.12.2024: erstes Jahr 2025
    [InlineData("1961-01-01", 627)] // vollendet das 64. Lebensjahr am 31.12.2024
    [InlineData("1961-01-02", 0)]
    [InlineData("1955-06-01", 760)] // erstes Jahr 2020
    [InlineData("1938-06-01", 1900)]
    public void Altersentlastungsbetrag(string born, int expected) =>
        Rules.OldAgeRelief(DateOnly.Parse(born, System.Globalization.CultureInfo.InvariantCulture), 40_000m).Should().Be(expected);

    [Fact]
    public void Altersentlastung_mindert_den_Lohn_aber_nicht_die_Rente()
    {
        var born = new DateOnly(1960, 6, 1); // 13,2 %, höchstens 627
        Run(Wage(30_000m) with { BirthDate = born }).TaxableIncome.Should().Be(30_000m - 1_230m - 627m - 36m);
        Run(Wage(2_000m) with { BirthDate = born }).TaxableIncome.Should().Be(2_000m - 1_230m - 264m - 36m);
        Run(new IncomeTaxInput { Year = 2025, BirthDate = born, Pension = 10_000m, PensionStartYear = 2005 }).TaxableIncome.Should().Be(5_000m - 102m - 36m);
    }

    [Fact]
    public void Versicherungen_zaehlen_nur_bis_zum_Hoechstbetrag()
    {
        // 96 % von 1.000 = 960; dazu 40 + 700 = 1.700, höchstens 1.900
        var low = Wage(20_000m) with { HealthEmployee = 1_000m };
        Run(low with { OtherInsurance = 700m }).Provisions.Should().Be(1_700m);
        Run(low with { OtherInsurance = 2_000m }).Provisions.Should().Be(1_900m);
        Run(low).ProvisionsRoom.Should().Be(900m, "960 und 40 sind verbraucht");
        Run(low with { HealthEmployee = 5_000m }).ProvisionsRoom.Should().Be(0m);
        Run(low with { HealthEmployee = 5_000m, OtherInsurance = 700m }).Provisions.Should().Be(4_800m);
    }

    [Fact]
    public void Ruerup_zaehlt_mit_der_gesetzlichen_Rente_bis_zum_Hoechstbetrag()
    {
        Run(Wage(50_000m) with { PensionEmployee = 4_650m, BasicPension = 6_000m }).Provisions.Should().Be(10_650m);
        Run(Wage(50_000m) with { PensionEmployee = 4_650m, BasicPension = 60_000m }).Provisions.Should().Be(29_344m - 4_650m);
    }

    [Theory]
    [InlineData(10, 0, 0, 0)]
    [InlineData(20, 0, 384, 0)]
    [InlineData(50, 0, 1140, 0)]
    [InlineData(70, 1, 1780, 900)]   // G
    [InlineData(80, 0, 2120, 900)]
    [InlineData(100, 2, 2840, 4500)] // aG
    [InlineData(100, 3, 7400, 4500)] // H, Bl, TBl oder Pflegegrad 4 und 5
    [InlineData(0, 3, 7400, 4500)]
    public void Pauschbetraege_bei_Behinderung(int grade, int mark, int allowance, int travel)
    {
        var d = new Disability(grade, (DisabilityMark)mark);
        d.Allowance.Should().Be(allowance);
        d.Travel.Should().Be(travel);
    }

    [Fact]
    public void Pauschbetraege_wirken_ohne_Eigenanteil_die_Fahrtkosten_erst_darueber()
    {
        var plain = Wage(40_000m);
        Run(plain with { Disability = new(50) }).ExtraordinaryBurden.Should().Be(1_140m);
        Run(plain with { CareGrade = 2 }).ExtraordinaryBurden.Should().Be(600m);
        Run(plain with { CareGrade = 3 }).ExtraordinaryBurden.Should().Be(1_100m);
        Run(plain with { CareGrade = 5 }).ExtraordinaryBurden.Should().Be(1_800m);
        // 2.120 fest; 900 Fahrten + 2.000 Krankheit − 2.172,80 zumutbar
        Run(plain with { Disability = new(80), MedicalCosts = 2_000m }).ExtraordinaryBurden.Should().Be(2_120m + 727.20m);
    }
}
