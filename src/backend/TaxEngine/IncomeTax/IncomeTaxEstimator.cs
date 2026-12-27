namespace KryptoSteuer.TaxEngine.IncomeTax;

/// <summary>Kapitalerträge in EUR. Verluste sind positive Beträge in den Verlustfeldern; <see cref="FuturesNet"/> trägt sein Vorzeichen.</summary>
public sealed record CapitalInput
{
    /// <summary>Kapitalerträge laut Steuerbescheinigung (Zeile 7 der Anlage KAP) vor Sparer-Pauschbetrag, einschließlich Aktiengewinnen.</summary>
    public decimal DomesticIncome { get; init; }
    public decimal DomesticStockGains { get; init; }
    public decimal DomesticLossesOther { get; init; }
    public decimal DomesticLossesStocks { get; init; }

    public decimal FuturesNet { get; init; }
    public decimal ForeignIncome { get; init; }
    public decimal ForeignStockGains { get; init; }
    public decimal ForeignStockLosses { get; init; }

    /// <summary>Ausschüttungen und Gewinne ausländisch verwahrter Aktienfonds vor Teilfreistellung (30 % bleiben steuerfrei, § 20 InvStG).</summary>
    public decimal ForeignEquityFunds { get; init; }

    public decimal WithheldTax { get; init; }
    public decimal WithheldSoli { get; init; }
    public decimal WithheldChurchTax { get; init; }

    /// <summary>Anrechenbare, noch nicht angerechnete ausländische Quellensteuer.</summary>
    public decimal CreditableForeignTax { get; init; }

    /// <summary>Sparer-Pauschbetrag, der bei nicht erklärten Kapitalerträgen schon verbraucht ist.</summary>
    public decimal AllowanceUsedElsewhere { get; init; }
}

/// <summary>Angaben für die Schätzung (eine Person, Einzelveranlagung), alles in EUR.</summary>
public sealed record IncomeTaxInput
{
    public required int Year { get; init; }
    public decimal GrossWage { get; init; }
    public decimal WageTax { get; init; }
    public decimal WageSoli { get; init; }
    public decimal WageChurchTax { get; init; }
    public decimal PensionEmployee { get; init; }
    public decimal HealthEmployee { get; init; }
    public decimal CareEmployee { get; init; }
    public decimal UnemploymentEmployee { get; init; }
    /// <summary>Arbeitgeberanteil zur Rentenversicherung; <c>null</c> = gleich hoch wie der eigene.</summary>
    public decimal? PensionEmployer { get; init; }
    /// <summary>Steuerfreie Zuschüsse des Arbeitgebers zur gesetzlichen Kranken- und Pflegeversicherung freiwillig Versicherter.</summary>
    public decimal HealthSubsidy { get; init; }
    public decimal CareSubsidy { get; init; }
    /// <summary>Steuerfreie Lohnersatzleistungen mit Progressionsvorbehalt (§ 32b EStG), z. B. Kurzarbeitergeld.</summary>
    public decimal WageReplacement { get; init; }

    /// <summary>Tatsächliche Werbungskosten aus dem Job ohne Gewerkschaftsbeiträge.</summary>
    public decimal WorkExpenses { get; init; }
    public decimal UnionFees { get; init; }

    /// <summary>0 = nicht kirchensteuerpflichtig, sonst 0,08 oder 0,09.</summary>
    public decimal ChurchTaxRate { get; init; }
    /// <summary>Selbst gezahlte abzüglich erstatteter Kirchensteuer (ohne die auf Lohn und Kapitalerträge einbehaltene).</summary>
    public decimal ChurchTaxPaidExtra { get; init; }
    public decimal Donations { get; init; }
    public decimal MedicalCosts { get; init; }
    public decimal CraftsmenLabour { get; init; }
    public decimal HouseholdServices { get; init; }

    /// <summary>Steuerpflichtige sonstige Einkünfte (§ 22 Nr. 3 und § 23) nach Freigrenzen und Verlustvortrag.</summary>
    public decimal OtherIncome { get; init; }

    public CapitalInput Capital { get; init; } = new();
}

/// <param name="Refund">Voraussichtliche Erstattung; negativ = Nachzahlung.</param>
/// <param name="RefundWithoutTariff">Ergebnis ohne Günstigerprüfung.</param>
/// <param name="TariffForCapital">Die Günstigerprüfung führt zum persönlichen Steuersatz statt 25 %.</param>
public sealed record IncomeTaxEstimate(
    int Year, decimal WorkExpenses, bool UsesWorkAllowance, decimal Provisions, decimal SpecialExpenses, decimal ExtraordinaryBurden, decimal TaxableIncome,
    decimal CapitalTaxable, decimal StockLossCarry, decimal OtherCapitalLossCarry, bool TariffForCapital,
    decimal IncomeTax, decimal CapitalTax, decimal Solidarity, decimal ChurchTax, decimal Withheld, decimal Refund, decimal RefundWithoutTariff);

/// <summary>
/// Schätzt Einkommensteuer, Soli und Kirchensteuer einer einzeln veranlagten Person. Nicht enthalten: Kinder, Ehegattensplitting,
/// weitere Einkunftsarten und Verlustvorträge bei Kapitalerträgen. Maßgeblich ist allein der Steuerbescheid.
/// </summary>
public static class IncomeTaxEstimator
{
    public static IncomeTaxEstimate? Estimate(IncomeTaxInput i)
    {
        if (IncomeTaxRules.For(i.Year) is not { } rules) return null;

        // Arbeitslohn: tatsächliche Werbungskosten oder Pauschbetrag (nie mehr als der Lohn).
        var actual = rules.UnionFeesOnTop ? i.WorkExpenses : i.WorkExpenses + i.UnionFees;
        var usesAllowance = actual <= rules.WorkAllowance;
        var work = i.GrossWage <= 0m ? 0m : (usesAllowance ? Math.Min(rules.WorkAllowance, i.GrossWage) : actual) + (rules.UnionFeesOnTop ? i.UnionFees : 0m);
        var employment = i.GrossWage - work;

        // Vorsorge (§ 10 EStG): Rente voll bis zum Höchstbetrag, Krankenversicherung ohne 4 % für das Krankengeld, übrige nur bis 1.900 EUR.
        var employer = i.PensionEmployer ?? i.PensionEmployee;
        var pension = Math.Max(0m, Math.Min(i.PensionEmployee + employer, rules.PensionCap) - employer);
        var ownHealth = Math.Max(0m, i.HealthEmployee - i.HealthSubsidy);
        var basicHealth = (ownHealth * 0.96m) + Math.Max(0m, i.CareEmployee - i.CareSubsidy);
        var health = Math.Max(basicHealth, Math.Min(rules.OtherProvisionsCap, basicHealth + (ownHealth * 0.04m) + i.UnemploymentEmployee));
        var provisions = pension + health;

        // Härteausgleich (§ 46 Abs. 3 und 5 EStG, § 70 EStDV): Nebeneinkünfte bis 410 EUR frei, bis 820 EUR gemildert.
        var other = i.OtherIncome;
        if (i.GrossWage > 0m && other > 0m)
            other -= other <= 410m ? other : other < 820m ? 820m - other : 0m;

        var totalIncome = employment + i.OtherIncome;
        var churchDeduction = i.WageChurchTax + i.ChurchTaxPaidExtra;
        var donations = Math.Min(i.Donations, Math.Max(0m, totalIncome) * 0.20m);
        var special = Math.Max(rules.SpecialExpensesAllowance, churchDeduction + donations);
        var burden = Math.Max(0m, i.MedicalCosts - ReasonableBurden(totalIncome));
        var taxable = Math.Floor(Math.Max(0m, employment + other - provisions - special - burden));

        // Kapitalerträge: Aktienverluste nur gegen Aktiengewinne, übrige Verluste gegen alles; danach der Sparer-Pauschbetrag.
        var c = i.Capital;
        var stocks = c.DomesticStockGains - c.DomesticLossesStocks + c.ForeignStockGains - c.ForeignStockLosses;
        var rest = c.DomesticIncome - c.DomesticStockGains - c.DomesticLossesOther + c.FuturesNet + c.ForeignIncome + (c.ForeignEquityFunds * 0.70m);
        var stockLossCarry = Math.Max(0m, -stocks);
        var beforeAllowance = Math.Max(0m, stocks) + rest;
        var otherLossCarry = Math.Max(0m, -beforeAllowance);
        var allowance = Math.Max(0m, rules.SaverAllowance - c.AllowanceUsedElsewhere);
        var capital = Math.Max(0m, beforeAllowance - allowance);

        var reliefs = Math.Min(i.CraftsmenLabour * 0.20m, 1200m) + Math.Min(i.HouseholdServices * 0.20m, 4000m);

        // Progressionsvorbehalt (§ 32b EStG): Steuersatz aus Einkommen samt Lohnersatz, angewendet nur auf das Einkommen. Der Pauschbetrag mindert die
        // Leistung, soweit ihn der Lohn nicht ausgeschöpft hat.
        var replacement = Math.Max(0m, i.WageReplacement - (usesAllowance ? rules.WorkAllowance - Math.Min(rules.WorkAllowance, Math.Max(0m, i.GrossWage)) : 0m));
        decimal Tariff(decimal income) => rules.Tax(income, replacement);

        // Variante 1: Abgeltungsteuer (§ 32d Abs. 1 EStG, mit Ermäßigung bei Kirchensteuer). Variante 2: Günstigerprüfung zum Tarif.
        var flat = IncomeTaxRules.Cent(Math.Max(0m, (capital - (4m * c.CreditableForeignTax)) / (4m + i.ChurchTaxRate)));
        var separate = Assess(rules, i.ChurchTaxRate, Math.Max(0m, Math.Floor(Tariff(taxable) - reliefs)), flat);
        var together = Assess(rules, i.ChurchTaxRate, Math.Max(0m, Math.Floor(Tariff(taxable + capital) - c.CreditableForeignTax - reliefs)), 0m);
        var useTariff = capital > 0m && together.Total < separate.Total;
        var best = useTariff ? together : separate;

        var withheld = i.WageTax + i.WageSoli + i.WageChurchTax + c.WithheldTax + c.WithheldSoli + c.WithheldChurchTax;
        return new IncomeTaxEstimate(i.Year, work, usesAllowance, provisions, special, burden, taxable, capital, stockLossCarry, otherLossCarry, useTariff,
            best.IncomeTax, best.Flat, best.Soli, best.Church, withheld, withheld - best.Total, withheld - separate.Total);
    }

    private sealed record Assessment(decimal IncomeTax, decimal Flat, decimal Soli, decimal Church)
    {
        public decimal Total => IncomeTax + Flat + Soli + Church;
    }

    private static Assessment Assess(IncomeTaxRules rules, decimal churchRate, decimal incomeTax, decimal flat) =>
        new(incomeTax, flat, rules.Solidarity(incomeTax) + IncomeTaxRules.Cent(flat * 0.055m), IncomeTaxRules.Cent((incomeTax + flat) * churchRate));

    /// <summary>Zumutbare Belastung ohne Kinder und Splitting (§ 33 Abs. 3 EStG): 5, 6 und 7 %, stufenweise.</summary>
    private static decimal ReasonableBurden(decimal totalIncome)
    {
        var g = Math.Max(0m, totalIncome);
        return (Math.Min(g, 15_340m) * 0.05m) + (Math.Max(0m, Math.Min(g, 51_130m) - 15_340m) * 0.06m) + (Math.Max(0m, g - 51_130m) * 0.07m);
    }
}
