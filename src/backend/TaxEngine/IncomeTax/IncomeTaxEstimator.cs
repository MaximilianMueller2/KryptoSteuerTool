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

    /// <summary>Gesetzliche Rente im Jahr (brutto), darin enthaltene Erhöhungen seit der Festsetzung und Jahr des Beginns.</summary>
    public decimal Pension { get; init; }
    public decimal PensionIncrease { get; init; }
    public int PensionStartYear { get; init; }
    /// <summary>Nur für den Altersentlastungsbetrag.</summary>
    public DateOnly? BirthDate { get; init; }

    /// <summary>Selbst gezahlte Basisbeiträge zur Kranken- und Pflegeversicherung nach Zuschüssen, ohne Anspruch auf Krankengeld (Rentner, privat Versicherte).</summary>
    public decimal HealthSelf { get; init; }
    public decimal CareSelf { get; init; }
    /// <summary>Haftpflicht, Unfall, Berufsunfähigkeit, Zusatzversicherungen: zählen nur, soweit der Höchstbetrag noch nicht verbraucht ist.</summary>
    public decimal OtherInsurance { get; init; }
    /// <summary>Beiträge zu einer Basisrente (Rürup).</summary>
    public decimal BasicPension { get; init; }

    public IReadOnlyList<ChildInput> Children { get; init; } = [];
    /// <summary>Monate mit Entlastungsbetrag für Alleinerziehende; bei Zusammenveranlagung immer 0.</summary>
    public int SingleParentMonths { get; init; }
    public Disability? Disability { get; init; }
    /// <summary>Pflegegrad einer Person, die unentgeltlich gepflegt wird.</summary>
    public int CareGrade { get; init; }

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
/// <param name="TaxableIncome">Zu versteuerndes Einkommen vor den Freibeträgen für Kinder.</param>
/// <param name="IncomeTax">Festzusetzende Einkommensteuer, einschließlich <paramref name="ChildBenefit"/>.</param>
/// <param name="ChildAllowances">Freibeträge der Kinder, bei denen sie günstiger sind als das Kindergeld.</param>
/// <param name="ChildBenefit">Kindergeld dieser Kinder, das der Steuer hinzugerechnet ist (§ 31 EStG).</param>
/// <param name="ChildGain">Was die Freibeträge mehr bringen als das Kindergeld.</param>
/// <param name="ProvisionsRoom">Was von Haftpflicht und anderen Versicherungen noch zählen würde.</param>
/// <param name="TariffForCapital">Die Günstigerprüfung führt zum persönlichen Steuersatz statt 25 %.</param>
public sealed record IncomeTaxEstimate(
    int Year, decimal WorkExpenses, bool UsesWorkAllowance, decimal Provisions, decimal SpecialExpenses, decimal ExtraordinaryBurden, decimal TaxableIncome,
    decimal CapitalTaxable, decimal StockLossCarry, decimal OtherCapitalLossCarry, bool TariffForCapital,
    decimal IncomeTax, decimal CapitalTax, decimal Solidarity, decimal ChurchTax, decimal Withheld, decimal Refund, decimal RefundWithoutTariff, int Persons = 1,
    decimal ChildAllowances = 0m, decimal ChildBenefit = 0m, decimal ChildGain = 0m, decimal ProvisionsRoom = 0m);

/// <summary>
/// Schätzt Einkommensteuer, Soli und Kirchensteuer einer Person oder eines zusammen veranlagten Paares (§§ 26b, 32a Abs. 5 EStG). Nicht enthalten:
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
    /// <param name="Reliefs">Altersentlastungsbetrag und Entlastungsbetrag für Alleinerziehende.</param>
    private sealed record Person(IncomeTaxInput Input, decimal Work, bool UsesAllowance, decimal Replacement, decimal Other, decimal Capital, decimal Reliefs)
    {
        public decimal Employment => Input.GrossWage - Work;
        public decimal Income => Employment + Other - Reliefs;
    }

    private static IncomeTaxEstimate? Estimate(IReadOnlyList<IncomeTaxInput> inputs)
    {
        if (IncomeTaxRules.For(inputs[0].Year) is not { } rules) return null;
        var n = inputs.Count;
        var people = inputs.Select((i, at) => Prepare(rules, i, n == 2 ? inputs[1 - at] : null)).ToList();
        decimal Sum(Func<IncomeTaxInput, decimal> of) => inputs.Sum(of);

        // Vorsorge (§ 10 EStG): Rente voll bis zum Höchstbetrag, Krankenversicherung ohne 4 % für das Krankengeld, übrige nur bis 1.900 EUR je Person.
        var employer = Sum(i => i.PensionEmployer ?? i.PensionEmployee);
        var pension = Math.Max(0m, Math.Min(Sum(i => i.PensionEmployee + i.BasicPension) + employer, rules.PensionCap * n) - employer);
        var ownHealth = Sum(i => Math.Max(0m, i.HealthEmployee - i.HealthSubsidy));
        var basicHealth = (ownHealth * 0.96m) + Sum(i => Math.Max(0m, i.CareEmployee - i.CareSubsidy) + i.HealthSelf + i.CareSelf);
        var counted = basicHealth + (ownHealth * 0.04m) + Sum(i => i.UnemploymentEmployee);
        var cap = rules.OtherProvisionsCap * n;
        var health = Math.Max(basicHealth, Math.Min(cap, counted + Sum(i => i.OtherInsurance)));
        var provisions = pension + health;

        // Härteausgleich (§ 46 Abs. 3 und 5 EStG, § 70 EStDV): Nebeneinkünfte bis 410 EUR frei, bis 820 EUR gemildert; für ein Paar derselbe Betrag.
        var employment = people.Sum(p => p.Employment);
        var otherIncome = people.Sum(p => p.Other);
        var other = otherIncome;
        if (Sum(i => i.GrossWage) > 0m && other > 0m)
            other -= other <= 410m ? other : other < 820m ? 820m - other : 0m;

        var reliefs24 = people.Sum(p => p.Reliefs);
        var totalIncome = employment + otherIncome - reliefs24;
        // Kinder in der Reihenfolge ihres Alters: Die Günstigerprüfung beginnt beim ältesten (§ 31 EStG).
        var children = inputs.SelectMany(i => i.Children).Where(c => c.Months > 0).OrderBy(c => c.Born).ToList();
        var donations = Math.Min(Sum(i => i.Donations), Math.Max(0m, totalIncome) * 0.20m);
        var special = Math.Max(rules.SpecialExpensesAllowance * n, Sum(i => i.WageChurchTax + i.ChurchTaxPaidExtra) + donations
            + children.Sum(c => rules.Childcare(c.Childcare, c.Shared) + IncomeTaxRules.SchoolFees(c.SchoolFees, c.Shared)));
        var lumpSums = Sum(i => (i.Disability?.Allowance ?? 0m) + IncomeTaxRules.CareAllowance(i.CareGrade)) + children.Sum(c => c.LumpSums);
        var burden = lumpSums + Math.Max(0m, Sum(i => i.MedicalCosts + (i.Disability?.Travel ?? 0m)) + children.Sum(c => c.Travel) - ReasonableBurden(totalIncome, n, children.Count));
        var taxable = Math.Floor(Math.Max(0m, employment + other - reliefs24 - provisions - special - burden));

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
        var separate = Assess(rules, people, people.Select(p => p.Income).ToList(), Settle(taxable, reliefs), flat);
        var together = Assess(rules, people, people.Select(p => p.Income + (positive == 0m ? 0m : Share(p))).ToList(), Settle(taxable + capital, foreignTax + reliefs), [.. people.Select(_ => 0m)]);

        // Familienleistungsausgleich (§ 31 EStG): je Kind Freibetrag oder Kindergeld, was mehr bringt. Soli und Kirchensteuer rechnen immer mit den Freibeträgen (§ 51a Abs. 2 EStG).
        Settled Settle(decimal income, decimal credits)
        {
            decimal used = 0m, benefit = 0m, all = 0m, gain = 0m;
            foreach (var child in children)
            {
                var allowance = rules.ChildAllowanceTotal * child.Parts * child.Months / 12m;
                var paid = rules.ChildBenefit * child.Months * child.Parts / 2m;
                all += allowance;
                var more = Tariff(income - used) - Tariff(income - used - allowance) - paid;
                if (more <= 0m) continue;
                gain += more;
                used += allowance;
                benefit += paid;
            }

            decimal After(decimal allowances) => Math.Max(0m, Math.Floor(Tariff(income - allowances) - credits));
            return new Settled(Math.Floor(After(used) + benefit), After(all), used, benefit, gain);
        }

        var useTariff = capital > 0m && together.Total < separate.Total;
        var best = useTariff ? together : separate;

        var withheld = Sum(i => i.WageTax + i.WageSoli + i.WageChurchTax + i.Capital.WithheldTax + i.Capital.WithheldSoli + i.Capital.WithheldChurchTax);
        return new IncomeTaxEstimate(rules.Year, people.Sum(p => p.Work), people.All(p => p.UsesAllowance), provisions, special, burden, taxable, capital, stockLossCarry, otherLossCarry, useTariff,
            best.IncomeTax, best.Flat, best.Soli, best.Church, withheld, withheld - best.Total, withheld - separate.Total, n,
            best.Children.Allowances, best.Children.Benefit, best.Children.Gain, Math.Max(0m, cap - counted));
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
        // Renten bekommen keinen Altersentlastungsbetrag, deshalb kommen sie erst danach dazu.
        var reliefs = (i.BirthDate is { } born ? rules.OldAgeRelief(born, i.GrossWage + Math.Max(0m, other)) : 0m) + IncomeTaxRules.SingleParent(i.Children.Count(c => c.Months > 0), i.SingleParentMonths);
        var pension = ((i.Pension - i.PensionIncrease) * IncomeTaxRules.PensionShare(i.PensionStartYear)) + i.PensionIncrease;
        other += Math.Max(0m, pension - IncomeTaxRules.PensionExpenses);
        return new Person(i, work, usesAllowance, replacement, other, Math.Max(0m, Math.Max(0m, Stocks(i.Capital)) + Rest(i.Capital)), reliefs);
    }

    private static decimal Stocks(CapitalInput c) => c.DomesticStockGains - c.DomesticLossesStocks + c.ForeignStockGains - c.ForeignStockLosses;

    private static decimal Rest(CapitalInput c) => c.DomesticIncome - c.DomesticStockGains - c.DomesticLossesOther + c.FuturesNet + c.ForeignIncome + c.ForeignFunds;

    /// <param name="Tax">Einkommensteuer samt hinzugerechnetem Kindergeld.</param>
    /// <param name="Surcharge">Bemessungsgrundlage für Soli und Kirchensteuer.</param>
    private sealed record Settled(decimal Tax, decimal Surcharge, decimal Allowances, decimal Benefit, decimal Gain);

    private sealed record Assessment(decimal IncomeTax, decimal Flat, decimal Soli, decimal Church, Settled Children)
    {
        public decimal Total => IncomeTax + Flat + Soli + Church;
    }

    private static Assessment Assess(IncomeTaxRules rules, IReadOnlyList<Person> people, IReadOnlyList<decimal> incomes, Settled tax, IReadOnlyList<decimal> flat)
    {
        var onFlat = people.Select((p, at) => flat[at] * p.Input.ChurchTaxRate).Sum();
        return new(tax.Tax, flat.Sum(), rules.Solidarity(tax.Surcharge, people.Count) + flat.Sum(f => IncomeTaxRules.Cent(f * 0.055m)),
            IncomeTaxRules.Cent((tax.Surcharge * ChurchRate(rules, people, incomes)) + onFlat), tax);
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

    /// <summary>Zumutbare Belastung (§ 33 Abs. 3 EStG), stufenweise: 5, 6 und 7 %, beim Splitting 4, 5 und 6 %, mit ein oder zwei Kindern 2, 3 und 4 %, ab drei Kindern 1, 1 und 2 %.</summary>
    private static decimal ReasonableBurden(decimal totalIncome, int persons, int children)
    {
        var g = Math.Max(0m, totalIncome);
        var (low, middle, high) = children switch { >= 3 => (0.01m, 0.01m, 0.02m), >= 1 => (0.02m, 0.03m, 0.04m), _ when persons == 2 => (0.04m, 0.05m, 0.06m), _ => (0.05m, 0.06m, 0.07m) };
        return (Math.Min(g, 15_340m) * low) + (Math.Max(0m, Math.Min(g, 51_130m) - 15_340m) * middle) + (Math.Max(0m, g - 51_130m) * high);
    }
}
