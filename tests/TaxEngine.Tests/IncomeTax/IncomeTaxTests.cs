using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.TaxEngine.Tests.IncomeTax;

/// <summary>Einkommensteuertarif und Schätzung der Erstattung. Erwartungswerte von Hand mit den Formeln aus § 32a EStG gerechnet.</summary>
public sealed class IncomeTaxTests
{
    [Theory]
    [InlineData(2024)]
    [InlineData(2025)]
    [InlineData(2026)]
    public void Die_Tarifzonen_gehen_nahtlos_ineinander_ueber(int year)
    {
        // Ein Zahlendreher in einer Konstante erzeugt an der Zonengrenze einen Sprung.
        var r = IncomeTaxRules.For(year)!;
        foreach (var border in new[] { r.BasicAllowance, r.Zone2End, r.Zone3End, r.Zone4End })
        {
            var step = r.Exact(border + 1) - r.Exact(border);
            step.Should().BeInRange(0m, 0.5m, "am Übergang bei {0} EUR darf die Steuer nur um den Grenzsteuersatz steigen", border);
        }
    }

    [Theory]
    [InlineData(2025, 12096, 0)]
    [InlineData(2025, 50000, 10691)]   // z = 3,2557: (176,64·z + 2397)·z + 1015,13 = 10.691,35
    [InlineData(2025, 100000, 31088)]  // 0,42·100000 − 10.911,92
    [InlineData(2026, 12348, 0)]
    [InlineData(2026, 100000, 30864)]  // 0,42·100000 − 11.135,63
    public void Tarif_nach_Formel(int year, int taxable, int expected) =>
        IncomeTaxRules.For(year)!.Tax(taxable).Should().Be(expected);

    [Fact]
    public void Unbekannte_Jahre_haben_keinen_Regelsatz() => IncomeTaxRules.For(2031).Should().BeNull();

    [Fact]
    public void Soli_erst_ueber_der_Freigrenze_und_in_der_Milderungszone_gedeckelt()
    {
        var r = IncomeTaxRules.For(2025)!;
        r.Solidarity(19950m).Should().Be(0m);
        r.Solidarity(20950m).Should().Be(119.00m);  // 11,9 % von 1.000 statt 5,5 % von 20.950
        r.Solidarity(60000m).Should().Be(3300m);
    }

    [Theory]
    [InlineData(2025, 30, 200, true, 1960)]   // 200 · (20·0,30 + 10·0,38)
    [InlineData(2026, 30, 200, true, 2280)]   // 200 · 30 · 0,38
    [InlineData(2025, 100, 220, false, 4500)] // ohne Auto höchstens 4.500
    public void Entfernungspauschale(int year, int km, int days, bool car, int expected) =>
        IncomeTaxRules.For(year)!.Commute(km, days, car).Should().Be(expected);

    private static IncomeTaxInput Employee => new()
    {
        Year = 2025, GrossWage = 40000m, PensionEmployee = 3720m, HealthEmployee = 3420m, CareEmployee = 960m, UnemploymentEmployee = 520m,
        WageTax = 4300m,
    };

    [Fact]
    public void Arbeitnehmer_ohne_weitere_Angaben_bekommt_Pauschbetraege()
    {
        var e = IncomeTaxEstimator.Estimate(Employee)!;

        e.WorkExpenses.Should().Be(1230m);
        e.UsesWorkAllowance.Should().BeTrue();
        // Vorsorge: Rente 3.720 + Kranken 96 % = 3.283,20 + Pflege 960 = 7.963,20 (über 1.900, Arbeitslosenversicherung wirkt nicht)
        e.Provisions.Should().Be(7963.20m);
        e.TaxableIncome.Should().Be(30770m);        // 40.000 − 1.230 − 7.963,20 − 36, abgerundet
        e.IncomeTax.Should().Be(IncomeTaxRules.For(2025)!.Tax(30770m));
        e.Refund.Should().Be(4300m - e.IncomeTax);
    }

    [Fact]
    public void Werbungskosten_wirken_nur_ueber_dem_Pauschbetrag_Gewerkschaft_ab_2026_zusaetzlich()
    {
        IncomeTaxEstimator.Estimate(Employee with { WorkExpenses = 1000m, UnionFees = 200m })!.WorkExpenses.Should().Be(1230m);
        IncomeTaxEstimator.Estimate(Employee with { WorkExpenses = 2000m, UnionFees = 200m })!.WorkExpenses.Should().Be(2200m);
        IncomeTaxEstimator.Estimate(Employee with { Year = 2026, WorkExpenses = 1000m, UnionFees = 200m })!.WorkExpenses.Should().Be(1430m);
    }

    [Fact]
    public void Verluste_aus_Futures_mindern_versteuerte_Kapitalertraege_beim_Broker()
    {
        // 3.000 EUR Gewinn beim Broker, Pauschbetrag 1.000 dort genutzt, 500 EUR Steuer einbehalten; 1.500 EUR Verlust mit Futures.
        var domestic = Employee with { Capital = new CapitalInput { DomesticIncome = 3000m, WithheldTax = 500m, WithheldSoli = 27.50m } };
        var with = IncomeTaxEstimator.Estimate(domestic with { Capital = domestic.Capital with { FuturesNet = -1500m } })!;
        var without = IncomeTaxEstimator.Estimate(domestic)!;

        without.CapitalTaxable.Should().Be(2000m);
        with.CapitalTaxable.Should().Be(500m);
        with.Refund.Should().BeGreaterThan(without.Refund + 370m);
    }

    [Fact]
    public void Aktienverluste_mindern_nur_Aktiengewinne()
    {
        var e = IncomeTaxEstimator.Estimate(Employee with { Capital = new CapitalInput { FuturesNet = 3000m, ForeignStockLosses = 2000m } })!;
        e.CapitalTaxable.Should().Be(2000m);          // 3.000 − 1.000 Pauschbetrag, Aktienverlust bleibt außen vor
        e.StockLossCarry.Should().Be(2000m);
    }

    [Fact]
    public void Guenstigerpruefung_greift_bei_niedrigem_Einkommen_und_nicht_bei_hohem()
    {
        var capital = new CapitalInput { DomesticIncome = 6000m, WithheldTax = 1250m, WithheldSoli = 68.75m };
        var low = IncomeTaxEstimator.Estimate(new IncomeTaxInput { Year = 2025, GrossWage = 8000m, Capital = capital })!;
        var high = IncomeTaxEstimator.Estimate(Employee with { GrossWage = 90000m, Capital = capital })!;

        low.TariffForCapital.Should().BeTrue();
        low.IncomeTax.Should().Be(0m);
        low.Refund.Should().Be(1318.75m);
        high.TariffForCapital.Should().BeFalse();
        high.CapitalTax.Should().Be(1250m);
    }

    [Fact]
    public void Kirchensteuer_ermaessigt_die_Abgeltungsteuer_und_zaehlt_als_Sonderausgabe()
    {
        var e = IncomeTaxEstimator.Estimate(Employee with
        {
            GrossWage = 90000m, ChurchTaxRate = 0.09m, WageChurchTax = 1000m, Capital = new CapitalInput { FuturesNet = 5000m },
        })!;
        e.CapitalTax.Should().Be(977.99m);            // 4.000 / 4,09, auf Cent abgerundet
        e.SpecialExpenses.Should().Be(1000m);
    }

    [Fact]
    public void Nebeneinkuenfte_bis_410_Euro_bleiben_beim_Arbeitnehmer_ohne_Steuer()
    {
        var none = IncomeTaxEstimator.Estimate(Employee)!;
        IncomeTaxEstimator.Estimate(Employee with { OtherIncome = 400m })!.IncomeTax.Should().Be(none.IncomeTax);
        // 500 EUR: Härteausgleich 820 − 500 = 320, es bleiben 180 EUR
        IncomeTaxEstimator.Estimate(Employee with { OtherIncome = 500m })!.TaxableIncome.Should().Be(none.TaxableIncome + 180m);
    }

    [Fact]
    public void Handwerker_und_Haushaltshilfe_mindern_die_Steuer_bis_zum_Hoechstbetrag()
    {
        var none = IncomeTaxEstimator.Estimate(Employee)!;
        IncomeTaxEstimator.Estimate(Employee with { CraftsmenLabour = 1000m, HouseholdServices = 500m })!.IncomeTax.Should().Be(none.IncomeTax - 300m);
        IncomeTaxEstimator.Estimate(Employee with { CraftsmenLabour = 50000m })!.IncomeTax.Should().Be(none.IncomeTax - 1200m);
    }

    [Fact]
    public void Krankheitskosten_erst_ueber_der_zumutbaren_Belastung()
    {
        // Gesamtbetrag der Einkünfte 38.770: 5 % von 15.340 + 6 % von 23.430 = 2.172,80
        IncomeTaxEstimator.Estimate(Employee with { MedicalCosts = 2000m })!.ExtraordinaryBurden.Should().Be(0m);
        IncomeTaxEstimator.Estimate(Employee with { MedicalCosts = 3000m })!.ExtraordinaryBurden.Should().Be(827.20m);
    }

    [Fact]
    public void Kurzarbeitergeld_erhoeht_nur_den_Steuersatz()
    {
        // Steuer auf 34.770 = 5.698, das sind 16,3876 %; davon 30.770 = 5.042,46
        var e = IncomeTaxEstimator.Estimate(Employee with { WageReplacement = 4000m })!;
        e.TaxableIncome.Should().Be(30770m);
        e.IncomeTax.Should().Be(5042m);
        // Der nicht verbrauchte Pauschbetrag mindert die Leistung: 1.000 Lohn lassen 230 übrig.
        IncomeTaxRules.For(2025)!.Tax(0m, 20000m).Should().Be(0m);
    }

    [Fact]
    public void Arbeitgeberanteil_und_Zuschuesse_mindern_den_Abzug()
    {
        var high = Employee with { GrossWage = 160000m, PensionEmployee = 15000m };
        var same = IncomeTaxEstimator.Estimate(high)!;
        IncomeTaxEstimator.Estimate(high with { PensionEmployer = 14000m })!.Provisions.Should().BeGreaterThan(same.Provisions);
        // Freiwillig versichert: Nur der eigene Teil zählt, 96 % von 4.500 Zuschuss und die ganzen 900.
        var voluntary = Employee with { HealthEmployee = 9000m, CareEmployee = 1800m };
        var without = IncomeTaxEstimator.Estimate(voluntary)!;
        IncomeTaxEstimator.Estimate(voluntary with { HealthSubsidy = 4500m, CareSubsidy = 900m })!.Provisions.Should().Be(without.Provisions - 4320m - 900m);
    }

    [Fact]
    public void Ohne_Regelsatz_keine_Schaetzung() => IncomeTaxEstimator.Estimate(Employee with { Year = 2031 }).Should().BeNull();
}
