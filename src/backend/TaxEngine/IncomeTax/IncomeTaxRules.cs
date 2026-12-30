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

    public decimal WorkAllowance => 1230m;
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
            Year = 2024, BasicAllowance = 11_784m, Zone2End = 17_005m, Zone3End = 66_760m, Zone2Factor = 954.80m, Zone3Factor = 181.19m, Zone3Base = 991.21m,
            Zone4Offset = 10_636.31m, Zone5Offset = 18_971.06m, SolidarityThreshold = 18_130m, PensionCap = 27_566m, CommuteNear = 0.30m,
        },
        new()
        {
            Year = 2025, BasicAllowance = 12_096m, Zone2End = 17_443m, Zone3End = 68_480m, Zone2Factor = 932.30m, Zone3Factor = 176.64m, Zone3Base = 1_015.13m,
            Zone4Offset = 10_911.92m, Zone5Offset = 19_246.67m, SolidarityThreshold = 19_950m, PensionCap = 29_344m, CommuteNear = 0.30m,
        },
        new()
        {
            Year = 2026, BasicAllowance = 12_348m, Zone2End = 17_799m, Zone3End = 69_878m, Zone2Factor = 914.51m, Zone3Factor = 173.10m, Zone3Base = 1_034.87m,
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

    /// <summary>Steuerbeträge mit Cent werden abgerundet.</summary>
    internal static decimal Cent(decimal v) => Math.Floor(v * 100m) / 100m;
}
