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

    /// <summary>Steuerpflichtiger Teil der Erträge aus Fonds ohne deutschen Steuerabzug, also nach der Teilfreistellung (§ 20 InvStG).</summary>
    public decimal ForeignFunds { get; init; }

    public decimal WithheldTax { get; init; }
    public decimal WithheldSoli { get; init; }
    public decimal WithheldChurchTax { get; init; }

    /// <summary>Anrechenbare, noch nicht angerechnete ausländische Quellensteuer.</summary>
    public decimal CreditableForeignTax { get; init; }

    /// <summary>Sparer-Pauschbetrag, der bei nicht erklärten Kapitalerträgen schon verbraucht ist.</summary>
    public decimal AllowanceUsedElsewhere { get; init; }
}

/// <summary>Angaben einer Person für die Schätzung, alles in EUR.</summary>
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

    /// <summary>Der Teil von <see cref="OtherIncome"/> aus § 23; nur dagegen zählt bei Zusammenveranlagung der Verlust der anderen Person.</summary>
    public decimal PrivateSaleGain { get; init; }
    /// <summary>Verlust aus § 23 im selben Jahr als positiver Betrag.</summary>
    public decimal PrivateSaleLoss { get; init; }

    public CapitalInput Capital { get; init; } = new();
}

/// <param name="Persons">1 = Einzelveranlagung, 2 = Zusammenveranlagung; dann sind alle Beträge gemeinsame Beträge.</param>
/// <param name="Refund">Voraussichtliche Erstattung; negativ = Nachzahlung.</param>
/// <param name="RefundWithoutTariff">Ergebnis ohne Günstigerprüfung.</param>
/// <param name="TariffForCapital">Die Günstigerprüfung führt zum persönlichen Steuersatz statt 25 %.</param>
public sealed record IncomeTaxEstimate(
    int Year, decimal WorkExpenses, bool UsesWorkAllowance, decimal Provisions, decimal SpecialExpenses, decimal ExtraordinaryBurden, decimal TaxableIncome,
    decimal CapitalTaxable, decimal StockLossCarry, decimal OtherCapitalLossCarry, bool TariffForCapital,
    decimal IncomeTax, decimal CapitalTax, decimal Solidarity, decimal ChurchTax, decimal Withheld, decimal Refund, decimal RefundWithoutTariff, int Persons = 1);

/// <summary>
/// Schätzt Einkommensteuer, Soli und Kirchensteuer einer Person oder eines zusammen veranlagten Paares (§§ 26b, 32a Abs. 5 EStG). Nicht enthalten: Kinder,
/// weitere Einkunftsarten, Verlustvorträge bei Kapitalerträgen und das besondere Kirchgeld. Maßgeblich ist allein der Steuerbescheid.
/// </summary>
public static class IncomeTaxEstimator
{
    public static IncomeTaxEstimate? Estimate(IncomeTaxInput input) => Estimate([input]);

    /// <summary>Zusammenveranlagung: Einkünfte je Person ermitteln, dann gemeinsam mit dem Splittingtarif versteuern.</summary>
    public static IncomeTaxEstimate? EstimateJoint(IncomeTaxInput a, IncomeTaxInput b) =>
        a.Year == b.Year ? Estimate([a, b]) : throw new ArgumentException("Beide Personen brauchen dasselbe Jahr.", nameof(b));

    /// <param name="Work">Werbungskosten samt Pauschbetrag.</param>
    /// <param name="Replacement">Lohnersatz für den Progressionsvorbehalt.</param>
    /// <param name="Other">Sonstige Einkünfte nach dem Ausgleich mit Verlusten der anderen Person.</param>
    /// <param name="Capital">Kapitalerträge der Person vor dem Pauschbetrag, mindestens 0; bestimmt nur ihren Anteil an der Summe.</param>
    private sealed record Person(IncomeTaxInput Input, decimal Work, bool UsesAllowance, decimal Replacement, decimal Other, decimal Capital)
    {
        public decimal Employment => Input.GrossWage - Work;
        public decimal Income => Employment + Other;
    }

    private static IncomeTaxEstimate? Estimate(IReadOnlyList<IncomeTaxInput> inputs)
    {
        if (IncomeTaxRules.For(inputs[0].Year) is not { } rules) return null;
        var n = inputs.Count;
        var people = inputs.Select((i, at) => Prepare(rules, i, n == 2 ? inputs[1 - at] : null)).ToList();
        decimal Sum(Func<IncomeTaxInput, decimal> of) => inputs.Sum(of);

        // Vorsorge (§ 10 EStG): Rente voll bis zum Höchstbetrag, Krankenversicherung ohne 4 % für das Krankengeld, übrige nur bis 1.900 EUR je Person.
        var employer = Sum(i => i.PensionEmployer ?? i.PensionEmployee);
        var pension = Math.Max(0m, Math.Min(Sum(i => i.PensionEmployee) + employer, rules.PensionCap * n) - employer);
        var ownHealth = Sum(i => Math.Max(0m, i.HealthEmployee - i.HealthSubsidy));
        var basicHealth = (ownHealth * 0.96m) + Sum(i => Math.Max(0m, i.CareEmployee - i.CareSubsidy));
        var health = Math.Max(basicHealth, Math.Min(rules.OtherProvisionsCap * n, basicHealth + (ownHealth * 0.04m) + Sum(i => i.UnemploymentEmployee)));
        var provisions = pension + health;

        // Härteausgleich (§ 46 Abs. 3 und 5 EStG, § 70 EStDV): Nebeneinkünfte bis 410 EUR frei, bis 820 EUR gemildert; für ein Paar derselbe Betrag.
        var employment = people.Sum(p => p.Employment);
        var otherIncome = people.Sum(p => p.Other);
        var other = otherIncome;
        if (Sum(i => i.GrossWage) > 0m && other > 0m)
            other -= other <= 410m ? other : other < 820m ? 820m - other : 0m;

        var totalIncome = employment + otherIncome;
        var donations = Math.Min(Sum(i => i.Donations), Math.Max(0m, totalIncome) * 0.20m);
        var special = Math.Max(rules.SpecialExpensesAllowance * n, Sum(i => i.WageChurchTax + i.ChurchTaxPaidExtra) + donations);
        var burden = Math.Max(0m, Sum(i => i.MedicalCosts) - ReasonableBurden(totalIncome, n));
        var taxable = Math.Floor(Math.Max(0m, employment + other - provisions - special - burden));

        // Kapitalerträge: Aktienverluste nur gegen Aktiengewinne, übrige Verluste gegen alles, bei Paaren auch übergreifend (§ 20 Abs. 6 EStG, seit 2022).
        // Danach der Sparer-Pauschbetrag, den ein Paar gemeinsam nutzt (§ 20 Abs. 9 EStG).
        var stocks = Sum(i => Stocks(i.Capital));
        var stockLossCarry = Math.Max(0m, -stocks);
        var beforeAllowance = Math.Max(0m, stocks) + Sum(i => Rest(i.Capital));
        var otherLossCarry = Math.Max(0m, -beforeAllowance);
        var allowance = Math.Max(0m, (rules.SaverAllowance * n) - Sum(i => i.Capital.AllowanceUsedElsewhere));
        var capital = Math.Max(0m, beforeAllowance - allowance);
        var positive = people.Sum(p => p.Capital);
        decimal Share(Person p) => p.Capital == positive ? capital : capital * p.Capital / positive;

        // § 35a EStG: Die Höchstbeträge gelten je Haushalt, nicht je Person.
        var reliefs = Math.Min(Sum(i => i.CraftsmenLabour) * 0.20m, 1200m) + Math.Min(Sum(i => i.HouseholdServices) * 0.20m, 4000m);
        var replacement = people.Sum(p => p.Replacement);
        decimal Tariff(decimal income) => rules.Tax(income, replacement, n);

        // Variante 1: Abgeltungsteuer je Person (§ 32d Abs. 1 EStG, mit Ermäßigung bei Kirchensteuer). Variante 2: Günstigerprüfung zum Tarif.
        var flat = people.Select(p => IncomeTaxRules.Cent(Math.Max(0m, ((positive == 0m ? 0m : Share(p)) - (4m * p.Input.Capital.CreditableForeignTax)) / (4m + p.Input.ChurchTaxRate)))).ToList();
        var foreignTax = Sum(i => i.Capital.CreditableForeignTax);
        var separate = Assess(rules, people, people.Select(p => p.Income).ToList(), Math.Max(0m, Math.Floor(Tariff(taxable) - reliefs)), flat);
        var together = Assess(rules, people, people.Select(p => p.Income + (positive == 0m ? 0m : Share(p))).ToList(),
            Math.Max(0m, Math.Floor(Tariff(taxable + capital) - foreignTax - reliefs)), [.. people.Select(_ => 0m)]);
        var useTariff = capital > 0m && together.Total < separate.Total;
        var best = useTariff ? together : separate;

        var withheld = Sum(i => i.WageTax + i.WageSoli + i.WageChurchTax + i.Capital.WithheldTax + i.Capital.WithheldSoli + i.Capital.WithheldChurchTax);
        return new IncomeTaxEstimate(rules.Year, people.Sum(p => p.Work), people.All(p => p.UsesAllowance), provisions, special, burden, taxable, capital, stockLossCarry, otherLossCarry, useTariff,
            best.IncomeTax, best.Flat, best.Soli, best.Church, withheld, withheld - best.Total, withheld - separate.Total, n);
    }

    private static Person Prepare(IncomeTaxRules rules, IncomeTaxInput i, IncomeTaxInput? partner)
    {
        // Arbeitslohn: tatsächliche Werbungskosten oder Pauschbetrag (nie mehr als der Lohn), auch bei Paaren für jede Person einzeln.
        var actual = rules.UnionFeesOnTop ? i.WorkExpenses : i.WorkExpenses + i.UnionFees;
        var usesAllowance = actual <= rules.WorkAllowance;
        var work = i.GrossWage <= 0m ? 0m : (usesAllowance ? Math.Min(rules.WorkAllowance, i.GrossWage) : actual) + (rules.UnionFeesOnTop ? i.UnionFees : 0m);

        // Progressionsvorbehalt (§ 32b EStG): Der Pauschbetrag mindert die Leistung, soweit ihn der Lohn nicht ausgeschöpft hat.
        var replacement = Math.Max(0m, i.WageReplacement - (usesAllowance ? rules.WorkAllowance - Math.Min(rules.WorkAllowance, Math.Max(0m, i.GrossWage)) : 0m));

        // Verluste aus privaten Verkäufen mindern steuerpflichtige Gewinne der anderen Person (BMF 05.10.2000, Rz. 41). Die Freigrenze gilt je Person.
        var other = i.OtherIncome - Math.Min(i.PrivateSaleGain, partner?.PrivateSaleLoss ?? 0m);
        return new Person(i, work, usesAllowance, replacement, other, Math.Max(0m, Math.Max(0m, Stocks(i.Capital)) + Rest(i.Capital)));
    }

    private static decimal Stocks(CapitalInput c) => c.DomesticStockGains - c.DomesticLossesStocks + c.ForeignStockGains - c.ForeignStockLosses;

    private static decimal Rest(CapitalInput c) => c.DomesticIncome - c.DomesticStockGains - c.DomesticLossesOther + c.FuturesNet + c.ForeignIncome + c.ForeignFunds;

    private sealed record Assessment(decimal IncomeTax, decimal Flat, decimal Soli, decimal Church)
    {
        public decimal Total => IncomeTax + Flat + Soli + Church;
    }

    private static Assessment Assess(IncomeTaxRules rules, IReadOnlyList<Person> people, IReadOnlyList<decimal> incomes, decimal incomeTax, IReadOnlyList<decimal> flat)
    {
        var onFlat = people.Select((p, at) => flat[at] * p.Input.ChurchTaxRate).Sum();
        return new(incomeTax, flat.Sum(), rules.Solidarity(incomeTax, people.Count) + flat.Sum(f => IncomeTaxRules.Cent(f * 0.055m)),
            IncomeTaxRules.Cent((incomeTax * ChurchRate(rules, people, incomes)) + onFlat));
    }

    /// <summary>
    /// Kirchensteuersatz auf die gemeinsame Steuer. Gehören beide einer Kirche an, zählt jede Person zur Hälfte. Gehört nur eine Person einer Kirche an, zählt der Teil
    /// der Steuer, der im Verhältnis der Steuerbeträge nach dem Grundtarif auf ihr Einkommen entfällt.
    /// </summary>
    private static decimal ChurchRate(IncomeTaxRules rules, IReadOnlyList<Person> people, IReadOnlyList<decimal> incomes)
    {
        if (people.Count == 1 || people.All(p => p.Input.ChurchTaxRate > 0m)) return people.Sum(p => p.Input.ChurchTaxRate) / people.Count;
        var taxes = incomes.Select(rules.Tax).ToList();
        return taxes.Sum() == 0m ? 0m : people.Select((p, at) => p.Input.ChurchTaxRate * taxes[at]).Sum() / taxes.Sum();
    }

    /// <summary>Zumutbare Belastung ohne Kinder (§ 33 Abs. 3 EStG), stufenweise: 5, 6 und 7 %, beim Splitting 4, 5 und 6 %.</summary>
    private static decimal ReasonableBurden(decimal totalIncome, int persons)
    {
        var g = Math.Max(0m, totalIncome);
        var less = persons == 2 ? 0.01m : 0m;
        return (Math.Min(g, 15_340m) * (0.05m - less)) + (Math.Max(0m, Math.Min(g, 51_130m) - 15_340m) * (0.06m - less)) + (Math.Max(0m, g - 51_130m) * (0.07m - less));
    }
}
