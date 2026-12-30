namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>Beträge, die eine Gehaltsabrechnung oder Lohnsteuerbescheinigung für die Steuererklärung liefert. In Klammern: Nummer der Bescheinigung.</summary>
public enum WageField
{
    GrossWage,             // 3
    WageTax,               // 4
    WageSoli,              // 5
    WageChurchTax,         // 6
    PensionEmployee,       // 23a
    HealthEmployee,        // 25
    CareEmployee,          // 26
    UnemploymentEmployee,  // 27
    PensionEmployer,       // 22a
    WageReplacement,       // 15
    CommuteTaxFree,        // 17
    CommuteFlatTaxed,      // 18
    HealthSubsidy,         // 24a
    CareSubsidy,           // 24c
}

public enum WageDocumentKind { Payslip, Certificate }

/// <summary>
/// Ein Beleg innerhalb einer Datei: eine Monatsabrechnung oder eine Lohnsteuerbescheinigung. Ein fehlendes Feld heißt „nicht erkannt“, nie 0;
/// 0 steht nur da, wo der Beleg das Feld leer lässt oder streicht.
/// </summary>
public sealed record WageEntry
{
    public required WageDocumentKind Kind { get; init; }
    public required int Year { get; init; }
    public required int FromMonth { get; init; }
    public required int ToMonth { get; init; }

    /// <summary>Beträge des Monats bzw. des bescheinigten Zeitraums.</summary>
    public IReadOnlyDictionary<WageField, decimal> Figures { get; init; } = new Dictionary<WageField, decimal>();

    /// <summary>Jahreswerte bis einschließlich dieses Monats, falls die Abrechnung sie nennt. Sie decken auch die Monate davor ab.</summary>
    public IReadOnlyDictionary<WageField, decimal>? YearFigures { get; init; }

    /// <summary>Personalnummer; unterscheidet mehrere Arbeitgeber.</summary>
    public string? EmployeeNumber { get; init; }
    public DateOnly? EntryDate { get; init; }

    /// <summary>Was die App nicht übernimmt oder nicht sicher lesen konnte.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>Die Beträge passen nicht zueinander: bitte mit dem Beleg vergleichen.</summary>
    public bool NeedsReview { get; init; }

    /// <summary>Aus einem Foto oder Scan gelesen: Ziffern können verwechselt sein, deshalb zählt der Beleg erst als geprüft, wenn der Nutzer die Beträge bestätigt.</summary>
    public bool Scanned { get; init; }

    /// <summary>Vom Nutzer eingetragen oder berichtigt.</summary>
    public bool Corrected { get; init; }
}

/// <summary>Angaben zur Person auf dem Beleg; füllen leere Felder im Steuerprofil.</summary>
public sealed record WagePerson(string? TaxId = null, DateOnly? BirthDate = null, string? Religion = null);

public sealed record WageReading(IReadOnlyList<WageEntry> Entries, WagePerson Person);

public static class WageFields
{
    public const string NotRecognised = "Nicht erkannt: ";
    public const string Mismatch = "Brutto, Abzüge und Netto passen nicht zueinander. Bitte mit der Abrechnung vergleichen.";

    public const string Scanned = "Aus einem Bild gelesen. Bitte jeden Betrag mit dem Beleg vergleichen und speichern.";

    /// <summary>Stehen auf jeder Abrechnung und jeder Bescheinigung; fehlt eines, muss der Nutzer nachsehen.</summary>
    public static readonly IReadOnlyList<WageField> Core =
    [
        WageField.GrossWage, WageField.WageTax, WageField.WageSoli, WageField.WageChurchTax,
        WageField.PensionEmployee, WageField.HealthEmployee, WageField.CareEmployee, WageField.UnemploymentEmployee,
    ];

    /// <summary>Alles, was vom Brutto zum gesetzlichen Netto abgezogen wird.</summary>
    public static readonly IReadOnlyList<WageField> Deductions = [.. Core.Skip(1)];

    public static string Label(WageField f) => f switch
    {
        WageField.GrossWage => "Bruttolohn",
        WageField.WageTax => "Lohnsteuer",
        WageField.WageSoli => "Solidaritätszuschlag",
        WageField.WageChurchTax => "Kirchensteuer",
        WageField.PensionEmployee => "Rentenversicherung",
        WageField.HealthEmployee => "Krankenversicherung",
        WageField.CareEmployee => "Pflegeversicherung",
        WageField.UnemploymentEmployee => "Arbeitslosenversicherung",
        WageField.PensionEmployer => "Rentenversicherung des Arbeitgebers",
        WageField.WageReplacement => "Kurzarbeitergeld und ähnliche Leistungen",
        WageField.CommuteTaxFree => "steuerfreier Fahrtkostenzuschuss",
        WageField.CommuteFlatTaxed => "pauschal versteuerter Fahrtkostenzuschuss",
        WageField.HealthSubsidy => "Zuschuss zur Krankenversicherung",
        _ => "Zuschuss zur Pflegeversicherung",
    };
}
