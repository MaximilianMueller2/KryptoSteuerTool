using System.Globalization;
using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Übersetzt Angaben und Krypto-Ergebnis in die Schätzung und zeigt, welche gesetzlichen Möglichkeiten wie viel bringen.</summary>
public static class ReturnEstimate
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public sealed record WorkCosts(decimal Commute, decimal HomeOffice, decimal Total);

    /// <summary>Werbungskosten aus dem Job ohne Gewerkschaftsbeiträge.</summary>
    public static WorkCosts WorkExpenses(int year, ReturnInputs i)
    {
        var commute = IncomeTaxRules.For(year)?.Commute(i.CommuteKilometres ?? 0, i.CommuteDays ?? 0, i.CommuteByCar) ?? 0m;
        commute = Math.Max(0m, commute - (i.CommuteTaxFree ?? 0m) - (i.CommuteFlatTaxed ?? 0m));
        var homeOffice = IncomeTaxRules.HomeOffice(i.HomeOfficeDays ?? 0);
        return new WorkCosts(commute, homeOffice, commute + homeOffice + (i.WorkEquipment ?? 0m) + (i.Training ?? 0m) + (i.OtherWorkExpenses ?? 0m)
            + (i.HomeStudy ?? 0m) + (i.TravelCosts ?? 0m));
    }

    /// <summary>Kirchensteuersatz: 8 % in Bayern und Baden-Württemberg, sonst 9 %; 0 ohne Kirchenmitgliedschaft.</summary>
    public static decimal ChurchRate(ProfileData p) =>
        string.IsNullOrWhiteSpace(p.Religion) || p.Religion == "VD" ? 0m : p.State is "BY" or "BW" ? 0.08m : 0.09m;

    /// <summary>Behinderung, sobald ein Grad oder ein Merkzeichen angegeben ist.</summary>
    private static Disability? DisabilityOf(int? grade, DisabilityMark? mark) => grade > 0 || mark is not (null or DisabilityMark.None) ? new Disability(grade ?? 0, mark ?? DisabilityMark.None) : null;

    /// <summary>Kinder für die Rechnung einer Person oder, bei <paramref name="joint"/>, eines Paares.</summary>
    /// <param name="own">Kinder aus der eigenen Erklärung.</param>
    /// <param name="partner">Kinder aus der Erklärung der anderen Person; einzeln gerechnet zählen davon nur die gemeinsamen, und nur mit den Freibeträgen.</param>
    public static IReadOnlyList<ChildInput> Children(int year, bool joint, IReadOnlyList<ReturnChild>? own, IReadOnlyList<ReturnChild>? partner = null)
    {
        ChildInput Of(ReturnChild c, bool costs) => new()
        {
            Born = c.BirthDate!.Value, Months = c.Months(year), Parts = c.OtherParent == OtherParent.None || (joint && c.OtherParent == OtherParent.Spouse) ? 2 : 1,
            Childcare = costs && c.CareCounts(year) ? c.Childcare ?? 0m : 0m, SchoolFees = costs ? c.SchoolFees ?? 0m : 0m,
            AwayMonths = c.Adult(year) ? Math.Min(c.AwayMonths ?? 0, c.TrainingMonths ?? 0) : 0, Disability = DisabilityOf(c.DisabilityGrade, c.DisabilityMark),
        };
        var mine = (own ?? []).Where(c => c.Months(year) > 0).ToList();
        // Dasselbe gemeinsame Kind kann versehentlich bei beiden stehen; es zählt nur einmal.
        var theirs = (partner ?? []).Where(c => c.Months(year) > 0 && (joint || c.OtherParent == OtherParent.Spouse) && !mine.Any(m => Same(m, c))).ToList();
        return [.. mine.Select(c => Of(c, true)), .. theirs.Select(c => Of(c, joint))];
    }

    internal static bool Same(ReturnChild a, ReturnChild b) =>
        a.OtherParent == OtherParent.Spouse && b.OtherParent == OtherParent.Spouse && a.BirthDate == b.BirthDate && string.Equals(a.Name?.Trim(), b.Name?.Trim(), StringComparison.OrdinalIgnoreCase);

    public static IncomeTaxInput Input(int year, ProfileData p, IReadOnlySet<ReturnArea> areas, ReturnInputs i, CryptoFacts c)
    {
        var job = areas.Contains(ReturnArea.Employment);
        var expenses = areas.Contains(ReturnArea.Expenses);
        var sec = areas.Contains(ReturnArea.Securities);
        var foreign = sec ? ForeignCapital.Of(i, c) : ForeignCapital.None;
        decimal If(bool on, decimal? v) => on ? v ?? 0m : 0m;
        return new IncomeTaxInput
        {
            Year = year,
            GrossWage = If(job, i.GrossWage), WageTax = If(job, i.WageTax), WageSoli = If(job, i.WageSoli), WageChurchTax = If(job, i.WageChurchTax),
            PensionEmployee = If(job, i.PensionEmployee), HealthEmployee = If(job, i.HealthEmployee), CareEmployee = If(job, i.CareEmployee),
            UnemploymentEmployee = If(job, i.UnemploymentEmployee), PensionEmployer = job ? i.PensionEmployer : null,
            HealthSubsidy = If(job, i.HealthSubsidy), CareSubsidy = If(job, i.CareSubsidy), WageReplacement = If(job, i.WageReplacement) + (i.TransferPayments ?? 0m),
            WorkExpenses = job ? WorkExpenses(year, i).Total : 0m, UnionFees = If(job, i.UnionFees),
            ChurchTaxRate = ChurchRate(p),
            ChurchTaxPaidExtra = If(expenses, i.ChurchTaxPaid) - If(expenses, i.ChurchTaxRefunded),
            Donations = If(expenses, i.Donations),
            MedicalCosts = Math.Max(0m, If(expenses, i.MedicalCosts) - If(expenses, i.MedicalReimbursed)) + If(expenses, i.CareCosts) + If(expenses, i.FuneralCosts) + If(expenses, i.OtherBurdens),
            BirthDate = p.BirthDate,
            Pension = i.PensionStartYear is null ? 0m : i.PensionGross ?? 0m, PensionIncrease = i.PensionStartYear is null ? 0m : Math.Min(i.PensionIncrease ?? 0m, i.PensionGross ?? 0m),
            PensionStartYear = i.PensionStartYear ?? 0,
            HealthSelf = Math.Max(0m, (i.HealthSelf ?? 0m) + (i.CareSelf ?? 0m) - (i.HealthSelfSubsidy ?? 0m)) + Math.Max(0m, (i.PrivateHealth ?? 0m) + (i.PrivateCare ?? 0m) - (i.PrivateSubsidy ?? 0m)),
            OtherInsurance = (i.HealthExtra ?? 0m) + (i.LiabilityInsurance ?? 0m) + (i.DisabilityInsurance ?? 0m), BasicPension = i.BasicPension ?? 0m,
            Children = Children(year, false, i.Children), SingleParentMonths = i.SingleParent == true && p.MaritalStatus != "married" ? (i.Children ?? []).Select(k => k.Months(year)).DefaultIfEmpty().Max() : 0,
            Disability = expenses ? DisabilityOf(i.DisabilityGrade, i.DisabilityMark) : null, CareGrade = expenses ? i.CareGrade ?? 0 : 0,
            CraftsmenLabour = If(expenses, i.CraftsmenLabour), HouseholdServices = If(expenses, i.HouseholdServices),
            OtherIncome = If(areas.Contains(ReturnArea.CryptoSpot), c.Section23Taxable) + If(areas.Contains(ReturnArea.CryptoIncome), c.Section22Taxable),
            PrivateSaleGain = If(areas.Contains(ReturnArea.CryptoSpot), c.Section23Taxable),
            PrivateSaleLoss = If(areas.Contains(ReturnArea.CryptoSpot), Math.Max(0m, -c.Section23Total)),
            Capital = new CapitalInput
            {
                FuturesNet = If(areas.Contains(ReturnArea.Futures), c.FuturesNet),
                DomesticIncome = If(sec, i.DomesticIncome), DomesticStockGains = If(sec, i.DomesticStockGains),
                DomesticLossesOther = If(sec, i.DomesticLossesOther), DomesticLossesStocks = If(sec, i.DomesticLossesStocks),
                ForeignIncome = foreign.Income, ForeignStockGains = foreign.StockGains, ForeignStockLosses = foreign.StockLosses, ForeignFunds = foreign.FundsTaxable,
                WithheldTax = If(sec, i.WithheldTax), WithheldSoli = If(sec, i.WithheldSoli), WithheldChurchTax = If(sec, i.WithheldChurchTax),
                CreditableForeignTax = If(sec, i.CreditableForeignTax), AllowanceUsedElsewhere = If(sec, i.AllowanceUsedElsewhere),
            },
        };
    }

    /// <summary>Was in der Rechnung berücksichtigt ist, als Tatsache benannt und nie als Rat. Die Wirkung ist der Unterschied zur selben Rechnung ohne den jeweiligen Punkt.</summary>
    /// <param name="partner">Angaben der anderen Person, wenn gemeinsam gerechnet wird; <paramref name="estimate"/> ist dann das gemeinsame Ergebnis.</param>
    /// <param name="apart">Ergebnis beider Personen zusammen, wenn jede für sich erklärt.</param>
    public static IReadOnlyList<ReturnBenefit> Benefits(
        IncomeTaxInput input, IncomeTaxEstimate? estimate, IReadOnlySet<ReturnArea> areas, ReturnInputs i, CryptoFacts c, IncomeTaxInput? partner = null, decimal? apart = null)
    {
        var list = new List<ReturnBenefit>();
        IncomeTaxEstimate Run(IncomeTaxInput x) => (partner is null ? IncomeTaxEstimator.Estimate(x) : IncomeTaxEstimator.EstimateJoint(x, partner))!;
        decimal? Effect(IncomeTaxInput without) => estimate is null ? null : estimate.Refund - Run(without).Refund;
        void Add(string title, string text, string law, decimal? effect, bool evenWithoutEffect = false)
        {
            if (effect is > 0m || evenWithoutEffect || estimate is null) list.Add(new ReturnBenefit(title, text, law, effect is > 0m ? effect : null));
        }

        var alone = partner is null ? estimate : IncomeTaxEstimator.Estimate(input);
        if (estimate is not null && partner is not null && apart is not null)
            Add("Gemeinsame Steuererklärung", "Beide Einkommen werden zusammengezählt und mit dem Splittingtarif versteuert. Verglichen mit zwei einzelnen Erklärungen.",
                "§§ 26b, 32a Abs. 5 EStG", estimate.Refund - apart);

        var cap = input.Capital;
        if (cap.FuturesNet < 0m && cap.DomesticIncome > 0m)
            Add("Futures-Verluste und Broker-Erträge", $"{E(-cap.FuturesNet)} Verlust mindern die beim Broker versteuerten Erträge.",
                "§ 20 Abs. 6, § 32d Abs. 4 EStG", Effect(input with { Capital = cap with { FuturesNet = 0m } }));
        if (cap.WithheldTax > 0m && (i.AllowanceUsed ?? 0m) < 1000m)
            Add("Sparer-Pauschbetrag", $"Beim Broker sind erst {E(i.AllowanceUsed ?? 0m)} von 1.000 € genutzt.",
                "§ 20 Abs. 9 EStG", Effect(input with { Capital = cap with { AllowanceUsedElsewhere = Math.Min(1000m, cap.AllowanceUsedElsewhere + 1000m - (i.AllowanceUsed ?? 0m)) } }));
        if (estimate is { TariffForCapital: true })
            Add("Günstigerprüfung", "Dein persönlicher Steuersatz ist niedriger als 25 % auf Kapitalerträge.", "§ 32d Abs. 6 EStG", estimate.Refund - estimate.RefundWithoutTariff);
        if (alone is { UsesWorkAllowance: false })
            Add("Werbungskosten über dem Pauschbetrag", $"{E(alone.WorkExpenses)} statt pauschal 1.230 €.", "§ 9 EStG", Effect(input with { WorkExpenses = 0m, UnionFees = 0m }));
        if (input.CraftsmenLabour + input.HouseholdServices > 0m)
            Add("Handwerker und Haushaltshilfe", "20 % der Kosten gehen direkt von der Steuer ab.", "§ 35a EStG", Effect(input with { CraftsmenLabour = 0m, HouseholdServices = 0m }));
        if (input.Donations + input.ChurchTaxPaidExtra > 0m)
            Add("Spenden und Kirchensteuer", "Zählen als Sonderausgaben.", "§ 10, § 10b EStG", Effect(input with { Donations = 0m, ChurchTaxPaidExtra = 0m }));
        if (estimate is { ChildAllowances: > 0m })
            Add("Kinderfreibetrag", $"{E(estimate.ChildAllowances)} Freibetrag bringen mehr als {E(estimate.ChildBenefit)} Kindergeld, das dafür angerechnet wird.",
                "§§ 31, 32 Abs. 6 EStG", estimate.ChildGain);
        else if (input.Children.Count > 0)
            Add("Kinder", "Das Kindergeld bringt mehr als der Freibetrag und bleibt dir ganz. Bei Soli und Kirchensteuer zählt der Freibetrag trotzdem.", "§§ 31, 51a EStG", null, evenWithoutEffect: true);
        if (input.SingleParentMonths > 0)
            Add("Alleinerziehend", "Der Entlastungsbetrag mindert das Einkommen.", "§ 24b EStG", Effect(input with { SingleParentMonths = 0 }));
        if (input.Children.Any(k => k.Childcare + k.SchoolFees > 0m))
            Add("Betreuung und Schulgeld", input.Year >= 2025 ? "80 % der Betreuung bis 4.800 € und 30 % des Schulgelds bis 5.000 € je Kind." : "Zwei Drittel der Betreuung bis 4.000 € und 30 % des Schulgelds bis 5.000 € je Kind.",
                "§ 10 Abs. 1 Nr. 5 und 9 EStG", Effect(input with { Children = [.. input.Children.Select(k => k with { Childcare = 0m, SchoolFees = 0m })] }));
        if (input.OtherInsurance > 0m)
            Add("Versicherungen", "Haftpflicht, Berufsunfähigkeit und Zusatzversicherungen zählen, soweit die Krankenversicherung den Höchstbetrag nicht verbraucht.", "§ 10 Abs. 1 Nr. 3a EStG", Effect(input with { OtherInsurance = 0m }));
        if (input.BasicPension > 0m)
            Add("Rürup-Rente", "Die Beiträge zählen zusammen mit der gesetzlichen Rente bis zum Höchstbetrag.", "§ 10 Abs. 3 EStG", Effect(input with { BasicPension = 0m }));
        if (input.Disability is not null || input.CareGrade > 0)
            Add("Behinderung und Pflege", "Die Pauschbeträge zählen ohne einzelne Nachweise der Kosten.", "§ 33 Abs. 2a, § 33b EStG", Effect(input with { Disability = null, CareGrade = 0 }));
        if (input.MedicalCosts > 0m)
            Add("Krankheit und andere große Ausgaben", "Der Teil über der zumutbaren Belastung wird abgezogen.", "§ 33 EStG", Effect(input with { MedicalCosts = 0m }));
        if (areas.Contains(ReturnArea.CryptoSpot))
        {
            if (c.LossCarryUsed > 0m)
                Add("Krypto-Verluste aus Vorjahren", $"{E(c.LossCarryUsed)} Verlustvortrag mindern den Gewinn dieses Jahres.", "§ 23 Abs. 3 EStG",
                    Effect(input with { OtherIncome = input.OtherIncome + c.LossCarryUsed }), evenWithoutEffect: true);
            if (c.Section23BelowLimit && c.Section23Total > 0m)
                list.Add(BelowLimit(i, c));
            if (c.Section23Total < 0m)
                Add(c.OtherPrivateSales == 0m ? "Verlust aus Krypto-Verkäufen" : "Verlust aus privaten Verkäufen", $"{E(-c.Section23Total)} Verlust werden festgestellt und mindern Gewinne aus privaten Verkäufen anderer Jahre.", "§ 23 Abs. 3 Satz 7 und 8 EStG", null, evenWithoutEffect: true);
        }

        if (areas.Contains(ReturnArea.CryptoIncome) && c.Section22BelowLimit && c.Section22Income > 0m)
            Add("Staking und Boni bleiben steuerfrei", $"{E(c.Section22Income)} liegen unter der Freigrenze von 256 €.", "§ 22 Nr. 3 Satz 2 EStG", null, evenWithoutEffect: true);
        if (estimate is { OtherCapitalLossCarry: > 0m })
            Add("Verlust aus Futures", $"{E(estimate.OtherCapitalLossCarry)} werden festgestellt und mindern künftige Kapitalerträge.", "§ 20 Abs. 6 EStG", null, evenWithoutEffect: true);
        return list.OrderByDescending(b => b.EffectEur ?? 0m).ToList();
    }

    /// <summary>
    /// Nennt, was zur Freigrenze gezählt hat und was die Aussage noch ändern könnte. Aktien, Fonds und Futures fallen unter § 20 EStG und
    /// können sie nicht aufbrauchen, ein Verkauf auf einem Konto außerhalb der App schon.
    /// </summary>
    private static ReturnBenefit BelowLimit(ReturnInputs i, CryptoFacts c)
    {
        var coins = c.Disposals.Sum(d => d.GainEur);
        var stated = i.OtherPrivateSales ?? 0m;
        var papers = c.OtherPrivateSales - stated;
        var parts = new[] { (coins, "Coins"), (papers, "Gold-Papiere und Ähnliches aus deinen Depots"), (stated, "deine Angabe zu anderen Verkäufen") }.Where(p => p.Item1 != 0m).ToList();
        var asked = i.OtherPrivateSales is null && i.Answers?.GetValueOrDefault("othersales") is not Answer.No;
        var basis = c.Basis;
        var open = asked || basis is { Open: true } or { Behind.Count: > 0 };
        var name = parts is [(_, "Coins")] ? "Krypto-Gewinn" : "Gewinn aus privaten Verkäufen";
        var text = $"{E(c.Section23Total)}{(basis is null ? "" : $" von weniger als {basis.LimitEur.ToString("N0", De)} €")}{(parts.Count > 1 ? $": {string.Join(", ", parts.Select(p => $"{p.Item2} {E(p.Item1)}"))}" : "")}."
            + (basis is null ? "" : $" Gezählt {(basis.Accounts == 1 ? "ist 1 Konto" : $"sind {basis.Accounts} Konten")} in der App. Aktien, Fonds und Futures nutzen diese Grenze nicht.")
            + (basis is { Behind: { Count: > 0 } behind } ? $" Es fehlen noch Buchungen von {string.Join(", ", behind)}." : "")
            + (basis is { Empty: { Count: > 0 } empty } ? $" Ohne Buchungen: {string.Join(", ", empty)}." : "")
            + (asked ? " Offen ist, ob du außerhalb der App etwas verkauft hast, zum Beispiel Gold." : "");
        return new ReturnBenefit($"{name} {(open ? "liegt bisher unter der Freigrenze" : "bleibt steuerfrei")}", text, "§ 23 Abs. 3 Satz 5 EStG", null, asked ? "othersales" : null);
    }

    /// <summary>Felder, die bisher leer sind, mit der allgemeinen Regel dazu. Ob etwas zutrifft, entscheidet der Nutzer.</summary>
    public static IReadOnlyList<string> Ideas(IReadOnlySet<ReturnArea> areas, ReturnInputs i, CryptoFacts c)
    {
        var ideas = new List<string>();
        // Mit Nein beantwortet heißt geklärt und nicht vergessen.
        bool Open(params string[] questions) => questions.Any(q => i.Answers?.GetValueOrDefault(q) is not Answer.No);
        if (areas.Contains(ReturnArea.Employment) && i.CommuteDays is null && i.HomeOfficeDays is null && Open("commute", "homeoffice"))
            ideas.Add("Arbeitsweg und Homeoffice-Tage: Bis 1.230 € im Jahr gilt ohne Nachweis der Pauschbetrag, darüber zählen die Kosten selbst.");
        if (areas.Contains(ReturnArea.Employment) && i.UnionFees is null && Open("union")) ideas.Add("Gewerkschaftsbeitrag, falls du Mitglied bist.");
        if (i.CraftsmenLabour is null && i.HouseholdServices is null && Open("craftsmen", "household"))
            ideas.Add("Handwerker und Haushaltshilfe: Dazu gehören auch Hausmeister, Treppenreinigung und Wartung aus der Nebenkostenabrechnung (§ 35a EStG).");
        if (i.Donations is null && Open("donations")) ideas.Add("Spenden und Mitgliedsbeiträge an gemeinnützige Vereine.");
        if (areas.Contains(ReturnArea.Futures) && c.FuturesNet < 0m && i.DomesticIncome is null && Open("broker"))
            ideas.Add("Jahressteuerbescheinigung deines Brokers: Futures-Verluste werden mit Kapitalerträgen verrechnet, dafür braucht die Rechnung diese Zahlen.");
        return ideas;
    }

    private static string E(decimal v) => v.ToString("N2", De) + " €";
}
