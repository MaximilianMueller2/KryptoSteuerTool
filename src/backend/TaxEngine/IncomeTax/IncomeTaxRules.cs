namespace KryptoSteuer.TaxEngine.IncomeTax;

/// <summary>
/// Jahreswerte für die Schätzung der Einkommensteuer, je Person: Tarif § 32a EStG, Solidaritätszuschlag, Pauschalen und Höchstbeträge.
/// Quellen und Prüfstand: docs/08-steuererklaerung.md.
/// </summary>
public sealed record IncomeTaxRules
{
    public required int Year { get; init; }

    // § 32a Abs. 1 EStG: Zonengrenzen und Konstanten.
    public required decimal BasicAllowance { get; init; }
    public required decimal Zone2End { get; init; }
    public required decimal Zone3End { get; init; }
    public decimal Zone4End { get; init; } = 277_825m;
    public required decimal Zone2Factor { get; init; }
    public required decimal Zone3Factor { get; init; }
    public required decimal Zone3Base { get; init; }
    public required decimal Zone4Offset { get; init; }
    public required decimal Zone5Offset { get; init; }

    /// <summary>§ 3 Abs. 3 SolzG: bis zu dieser Einkommensteuer fällt kein Solidaritätszuschlag an.</summary>
    public required decimal SolidarityThreshold { get; init; }

    /// <summary>§ 10 Abs. 3 EStG: Höchstbetrag der Altersvorsorge (Arbeitnehmer- und Arbeitgeberanteil).</summary>
    public required decimal PensionCap { get; init; }

    /// <summary>§ 9 Abs. 1 Nr. 4 EStG: Entfernungspauschale bis zum 20. und ab dem 21. Kilometer.</summary>
    public required decimal CommuteNear { get; init; }
    public decimal CommuteFar { get; init; } = 0.38m;

    /// <summary>Ab 2026 wirken Gewerkschaftsbeiträge zusätzlich zum Arbeitnehmer-Pauschbetrag.</summary>
    public bool UnionFeesOnTop { get; init; }

    /// <summary>§ 32 Abs. 6 EStG: Kinderfreibetrag je Elternteil; dazu kommen 1.464 EUR für Betreuung, Erziehung und Ausbildung.</summary>
    public required decimal ChildAllowance { get; init; }
    public decimal ChildAllowanceTotal => ChildAllowance + 1464m;

    /// <summary>§ 66 EStG: Kindergeld im Monat für beide Eltern zusammen.</summary>
    public required decimal ChildBenefit { get; init; }

    /// <summary>§ 10 Abs. 1 Nr. 5 EStG: abziehbarer Teil der Betreuungskosten und Höchstbetrag je Kind.</summary>
    public decimal ChildcareCap => Year >= 2025 ? 4800m : 4000m;
    public decimal Childcare(decimal costs, bool shared) => Math.Min(Year >= 2025 ? costs * 0.80m : costs * 2m / 3m, shared ? ChildcareCap / 2m : ChildcareCap);

    /// <summary>§ 10 Abs. 1 Nr. 9 EStG: 30 % des Schulgelds, höchstens 5.000 EUR je Kind.</summary>
    public static decimal SchoolFees(decimal costs, bool shared) => Math.Min(costs * 0.30m, shared ? 2500m : 5000m);

    /// <summary>§ 24b EStG: Entlastungsbetrag für Alleinerziehende, je weiterem Kind 240 EUR mehr.</summary>
    public static decimal SingleParent(int children, int months) => children == 0 ? 0m : (4260m + (240m * (children - 1))) * months / 12m;

    public decimal WorkAllowance => 1230m;
    /// <summary>§ 9a Satz 1 Nr. 3 EStG: Werbungskosten-Pauschbetrag bei Renten.</summary>
    public const decimal PensionExpenses = 102m;
    public decimal SpecialExpensesAllowance => 36m;
    public decimal SaverAllowance => 1000m;
    public decimal OtherProvisionsCap => 1900m;
    public const decimal HomeOfficePerDay = 6m;
    public const int HomeOfficeMaxDays = 210;
    public const decimal CommuteCapWithoutCar = 4500m;

    private static readonly Dictionary<int, IncomeTaxRules> ByYear = new IncomeTaxRules[]
    {
        new()
        {
            Year = 2024, ChildAllowance = 3_306m, ChildBenefit = 250m, BasicAllowance = 11_784m, Zone2End = 17_005m, Zone3End = 66_760m, Zone2Factor = 954.80m, Zone3Factor = 181.19m, Zone3Base = 991.21m,
            Zone4Offset = 10_636.31m, Zone5Offset = 18_971.06m, SolidarityThreshold = 18_130m, PensionCap = 27_566m, CommuteNear = 0.30m,
        },
        new()
        {
            Year = 2025, ChildAllowance = 3_336m, ChildBenefit = 255m, BasicAllowance = 12_096m, Zone2End = 17_443m, Zone3End = 68_480m, Zone2Factor = 932.30m, Zone3Factor = 176.64m, Zone3Base = 1_015.13m,
            Zone4Offset = 10_911.92m, Zone5Offset = 19_246.67m, SolidarityThreshold = 19_950m, PensionCap = 29_344m, CommuteNear = 0.30m,
        },
        new()
        {
            Year = 2026, ChildAllowance = 3_414m, ChildBenefit = 259m, BasicAllowance = 12_348m, Zone2End = 17_799m, Zone3End = 69_878m, Zone2Factor = 914.51m, Zone3Factor = 173.10m, Zone3Base = 1_034.87m,
            Zone4Offset = 11_135.63m, Zone5Offset = 19_470.38m, SolidarityThreshold = 20_350m, PensionCap = 30_826m, CommuteNear = 0.38m, UnionFeesOnTop = true,
        },
    }.ToDictionary(r => r.Year);

    /// <summary>Regelsatz des Jahres oder <c>null</c>, wenn die Werte nicht hinterlegt sind (dann wird nichts geschätzt).</summary>
    public static IncomeTaxRules? For(int year) => ByYear.GetValueOrDefault(year);

    /// <summary>Tarifliche Einkommensteuer: Einkommen und Ergebnis auf volle Euro abgerundet (§ 32a Abs. 1 Satz 6 EStG).</summary>
    public decimal Tax(decimal taxableIncome) => Math.Floor(Exact(Math.Floor(Math.Max(0m, taxableIncome))));

    /// <summary>Splittingverfahren (§ 32a Abs. 5 EStG): das Zweifache der Steuer auf die Hälfte des gemeinsamen Einkommens. Mit einer Person der Grundtarif.</summary>
    public decimal Split(decimal taxableIncome, int persons) => persons * Tax(Math.Floor(Math.Max(0m, taxableIncome)) / persons);

    /// <summary>Tarif mit Progressionsvorbehalt (§ 32b EStG); der besondere Steuersatz wird auf vier Dezimalstellen abgerundet.</summary>
    public decimal Tax(decimal taxableIncome, decimal progression, int persons = 1)
    {
        var income = Math.Floor(Math.Max(0m, taxableIncome));
        if (progression <= 0m || income == 0m) return Split(income, persons);
        var total = Math.Floor(income + progression);
        var percent = Math.Floor(Split(total, persons) / total * 1_000_000m) / 10_000m;
        return Math.Floor(income * percent / 100m);
    }

    /// <summary>Formelwert ohne Rundung des Ergebnisses.</summary>
    public decimal Exact(decimal x)
    {
        if (x <= BasicAllowance) return 0m;
        if (x <= Zone2End)
        {
            var y = (x - BasicAllowance) / 10_000m;
            return ((Zone2Factor * y) + 1_400m) * y;
        }

        if (x <= Zone3End)
        {
            var z = (x - Zone2End) / 10_000m;
            return (((Zone3Factor * z) + 2_397m) * z) + Zone3Base;
        }

        return x <= Zone4End ? (0.42m * x) - Zone4Offset : (0.45m * x) - Zone5Offset;
    }

    /// <summary>Solidaritätszuschlag auf die tarifliche Steuer: 5,5 %, höchstens 11,9 % des Betrags über der Freigrenze (§ 4 SolzG), die beim Splitting doppelt gilt.</summary>
    public decimal Solidarity(decimal incomeTax, int persons = 1)
    {
        var over = incomeTax - (SolidarityThreshold * persons);
        return over <= 0m ? 0m : Cent(Math.Min(incomeTax * 0.055m, over * 0.119m));
    }

    /// <summary>Entfernungspauschale für ganze Kilometer; ohne eigenes Auto höchstens 4.500 EUR.</summary>
    public decimal Commute(int kilometres, int days, bool ownCar)
    {
        var amount = days * ((Math.Min(kilometres, 20) * CommuteNear) + (Math.Max(kilometres - 20, 0) * CommuteFar));
        return ownCar ? amount : Math.Min(amount, CommuteCapWithoutCar);
    }

    /// <summary>Tagespauschale Homeoffice: 6 EUR je Tag, höchstens 210 Tage.</summary>
    public static decimal HomeOffice(int days) => Math.Min(days, HomeOfficeMaxDays) * HomeOfficePerDay;

    /// <summary>§ 22 Nr. 1 Satz 3 Buchst. a EStG: steuerpflichtiger Anteil der gesetzlichen Rente nach dem Jahr des Beginns.</summary>
    public static decimal PensionShare(int startYear) => startYear switch
    {
        <= 2005 => 0.50m,
        <= 2020 => 0.50m + (0.02m * (startYear - 2005)),
        <= 2022 => 0.80m + (0.01m * (startYear - 2020)),
        _ => Math.Min(1m, 0.825m + (0.005m * (startYear - 2023))),
    };

    /// <summary>Altersentlastungsbetrag (§ 24a EStG) auf Lohn und andere positive Einkünfte ohne Renten. Satz und Höchstbetrag richten sich nach dem Jahr nach dem 64. Geburtstag.</summary>
    public decimal OldAgeRelief(DateOnly born, decimal income)
    {
        // Ein Lebensjahr ist mit dem Tag vor dem Geburtstag vollendet.
        var first = born.AddDays(-1).Year + 65;
        if (Year < first || income <= 0m) return 0m;
        var (percent, cap) = first switch
        {
            <= 2005 => (40m, 1900m),
            <= 2020 => (40m - (1.6m * (first - 2005)), 1900m - (76m * (first - 2005))),
            <= 2022 => (16m - (0.8m * (first - 2020)), 760m - (38m * (first - 2020))),
            _ => (14m - (0.4m * (first - 2023)), 665m - (19m * (first - 2023))),
        };
        return Math.Min(cap, Math.Ceiling(income * percent / 100m));
    }

    /// <summary>Pflege-Pauschbetrag (§ 33b Abs. 6 EStG) nach dem Pflegegrad der gepflegten Person.</summary>
    public static decimal CareAllowance(int grade) => grade switch { 2 => 600m, 3 => 1100m, 4 or 5 => 1800m, _ => 0m };

    /// <summary>Steuerbeträge mit Cent werden abgerundet.</summary>
    internal static decimal Cent(decimal v) => Math.Floor(v * 100m) / 100m;
}
