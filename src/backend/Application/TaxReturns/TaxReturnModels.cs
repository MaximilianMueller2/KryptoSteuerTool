using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Stammdaten eines Steuerprofils. Werden als Ganzes verschlüsselt gespeichert und in jede Steuererklärung übernommen.</summary>
public sealed record ProfileData
{
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? Occupation { get; init; }
    /// <summary>Steuerliche Identifikationsnummer (11 Ziffern).</summary>
    public string? TaxId { get; init; }
    public string? TaxNumber { get; init; }
    public string? TaxOffice { get; init; }
    public string? Street { get; init; }
    public string? HouseNumber { get; init; }
    public string? PostalCode { get; init; }
    public string? City { get; init; }
    /// <summary>Bundesland als Kürzel (BY, NW …); bestimmt den Kirchensteuersatz.</summary>
    public string? State { get; init; }
    /// <summary>Religionsschlüssel des Vordrucks: EV, RK, VD (nicht kirchensteuerpflichtig) …</summary>
    public string? Religion { get; init; }
    /// <summary>single, married, separated, divorced, widowed.</summary>
    public string? MaritalStatus { get; init; }
    /// <summary>Hochzeit oder Verpartnerung; ab diesem Jahr dürfen beide gemeinsam erklären (§ 26 EStG).</summary>
    public DateOnly? MarriedSince { get; init; }
    /// <summary>Steuerprofil der anderen Person. Steht immer in beiden Profilen.</summary>
    public Guid? PartnerId { get; init; }
    /// <summary>Spalte im Vordruck: „A“ oder „B“; leer heißt nach Alphabet. Bei Mann und Frau ist der Ehemann Person A.</summary>
    public string? FormColumn { get; init; }
    public string? Iban { get; init; }

    // Unternehmen
    public string? CompanyName { get; init; }
    public string? LegalForm { get; init; }
    public string? VatId { get; init; }
    public string? BusinessId { get; init; }
}

public sealed record SaveProfileRequest(TaxProfileKind Kind, ProfileData Data, string? DisplayName = null, IReadOnlyList<Guid>? AccountIds = null);

/// <summary>Karte auf der Seite „Steuererklärung“; Steuer-ID und Steuernummer nur gekürzt.</summary>
public sealed record ProfileCard(
    Guid Id, TaxProfileKind Kind, string DisplayName, bool Readable, string? MaskedTaxId, string? MaskedTaxNumber, string? TaxOffice, string? LegalForm,
    IReadOnlyList<string> Missing, IReadOnlyList<ProfileAccount> Accounts, IReadOnlyList<ReturnListItem> Returns);

public sealed record ProfileAccount(Guid Id, string Name, string Platform);

/// <param name="Progress">Anteil der beantworteten Fragen in Prozent; <c>null</c>, solange niemand damit begonnen hat.</param>
/// <param name="Refund">Laut Steuerbescheid, sonst wie abgegeben; <c>null</c>, solange nichts abgegeben ist.</param>
/// <param name="Assessed">Der Steuerbescheid ist eingetragen.</param>
public sealed record ReturnListItem(Guid Id, int Year, DateTimeOffset UpdatedAtUtc, DateTimeOffset? SubmittedAtUtc, int? Progress = null, decimal? Refund = null, bool Assessed = false, bool Joint = false);

public sealed record ProfileOverview(IReadOnlyList<ProfileCard> Profiles, IReadOnlyList<ProfileAccount> UnassignedAccounts, IReadOnlyList<int> Years);

public sealed record ProfileDetail(Guid Id, TaxProfileKind Kind, string DisplayName, ProfileData Data, IReadOnlyList<Guid> AccountIds);

/// <summary>Bereiche, die in die Steuererklärung kommen.</summary>
public enum ReturnArea { CryptoSpot, CryptoIncome, Futures, Securities, Employment, Expenses }

/// <summary>Einnahmen, die keinen eigenen Bereich haben. Bis auf den Minijob gehören sie in die Steuererklärung, die App rechnet sie aber nicht.</summary>
public enum OtherIncomeKind { Minijob, Pension, Freelance, Business, Rental, Farming }

/// <summary>Wer der andere Elternteil ist; danach richtet sich, ob die Freibeträge halb oder ganz zählen.</summary>
public enum OtherParent
{
    /// <summary>Die Person, mit der man verheiratet oder verpartnert ist.</summary>
    Spouse,
    /// <summary>Jemand anderes; beide haben je die Hälfte der Freibeträge.</summary>
    Elsewhere,
    /// <summary>Verstorben oder nicht feststellbar: Die Freibeträge zählen ganz (§ 32 Abs. 6 Satz 3 EStG).</summary>
    None,
}

/// <summary>Ein Kind in der Steuererklärung. Gemeinsame Kinder eines Paares stehen nur bei einer Person.</summary>
public sealed record ReturnChild
{
    public string? Name { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? TaxId { get; init; }
    public OtherParent OtherParent { get; init; }
    /// <summary>Monate des Jahres, in denen ein volljähriges Kind in Schule, Ausbildung oder Studium war.</summary>
    public int? TrainingMonths { get; init; }
    /// <summary>Davon Monate mit eigener Wohnung am Ausbildungsort.</summary>
    public int? AwayMonths { get; init; }
    public decimal? Childcare { get; init; }
    public decimal? SchoolFees { get; init; }
    public int? DisabilityGrade { get; init; }
    public DisabilityMark? DisabilityMark { get; init; }

    /// <summary>Monate mit Anspruch auf Kindergeld: bis zur Volljährigkeit immer, danach bis 25 nur in Ausbildung (§ 32 Abs. 3 und 4 EStG).</summary>
    public int Months(int year)
    {
        if (BirthDate is not { } born) return 0;
        var minor = Before(born, year, 18);
        var young = Before(born, year, 25);
        return minor + Math.Min(TrainingMonths ?? 0, young - minor);
    }

    /// <summary>Volljährig in mindestens einem Monat des Jahres.</summary>
    public bool Adult(int year) => BirthDate is { } born && Before(born, year, 18) < Before(born, year, 200);

    /// <summary>Betreuungskosten zählen bis zum 14. Geburtstag (§ 10 Abs. 1 Nr. 5 EStG).</summary>
    public bool CareCounts(int year) => BirthDate is { } born && Before(born, year, 14) > 0;

    /// <summary>Monate des Jahres ab der Geburt, zu deren Beginn das Lebensjahr noch nicht vollendet war.</summary>
    private static int Before(DateOnly born, int year, int age)
    {
        var from = born.Year == year ? born.Month : 1;
        if (born.Year > year) return 0;
        // Vollendet ist es am Tag vor dem Geburtstag.
        var done = born.AddYears(age).AddDays(-1);
        return Enumerable.Range(from, 13 - from).Count(m => new DateOnly(year, m, 1) <= done);
    }
}

/// <summary>Antwort auf eine der geführten Fragen.</summary>
public static class Answer
{
    /// <summary>Für später vorgemerkt, etwa weil der Beleg noch fehlt.</summary>
    public const string Later = "later";
    public const string No = "no";
    /// <summary>Aus dem Vorjahr übernommen und noch nicht bestätigt.</summary>
    public const string Carried = "carried";
    /// <summary>yes = trifft zu, done = ausgefüllt.</summary>
    public static readonly IReadOnlySet<string> All = new HashSet<string> { "yes", No, "done", Later, Carried };
}

/// <summary>
/// Angaben zur Steuererklärung, alles in EUR und freiwillig: <c>null</c> heißt „nicht angegeben“. Verluste und Abzüge sind positive Beträge.
/// Die Nummern im Kommentar sind die Felder der Lohnsteuerbescheinigung bzw. die Zeilen der Steuerbescheinigung.
/// </summary>
public sealed record ReturnInputs
{
    /// <summary>Antworten der geführten Fragen je Kennung. Sie steuern nur, was noch gefragt wird; gerechnet wird mit den Beträgen darunter.</summary>
    public IReadOnlyDictionary<string, string>? Answers { get; init; }
    /// <summary>Anteil der beantworteten Fragen in Prozent, für die Übersicht der Jahre.</summary>
    public int? Progress { get; init; }
    public IReadOnlyList<OtherIncomeKind>? OtherIncomeKinds { get; init; }

    // Job
    public decimal? GrossWage { get; init; }            // Nr. 3
    public decimal? WageTax { get; init; }              // Nr. 4
    public decimal? WageSoli { get; init; }             // Nr. 5
    public decimal? WageChurchTax { get; init; }        // Nr. 6
    public decimal? PensionEmployee { get; init; }      // Nr. 23
    public decimal? HealthEmployee { get; init; }       // Nr. 25
    public decimal? CareEmployee { get; init; }         // Nr. 26
    public decimal? UnemploymentEmployee { get; init; } // Nr. 27
    /// <summary>Arbeitgeberanteil zur Rentenversicherung; ohne Angabe gleich hoch wie der eigene.</summary>
    public decimal? PensionEmployer { get; init; }      // Nr. 22 a
    /// <summary>Kurzarbeitergeld und ähnliche steuerfreie Leistungen, die den Steuersatz erhöhen (§ 32b EStG).</summary>
    public decimal? WageReplacement { get; init; }      // Nr. 15
    /// <summary>Zuschüsse zum Arbeitsweg; sie mindern die Entfernungspauschale.</summary>
    public decimal? CommuteTaxFree { get; init; }       // Nr. 17
    public decimal? CommuteFlatTaxed { get; init; }     // Nr. 18
    /// <summary>Steuerfreie Zuschüsse des Arbeitgebers bei freiwilliger Versicherung; sie mindern die eigenen Beiträge.</summary>
    public decimal? HealthSubsidy { get; init; }        // Nr. 24 a
    public decimal? CareSubsidy { get; init; }          // Nr. 24 c
    /// <summary>Monate, in denen es keinen Arbeitslohn gab; für sie fehlt keine Abrechnung.</summary>
    public IReadOnlyList<int>? MonthsWithoutJob { get; init; }
    public int? CommuteKilometres { get; init; }
    public int? CommuteDays { get; init; }
    public bool CommuteByCar { get; init; } = true;
    public int? HomeOfficeDays { get; init; }
    public decimal? WorkEquipment { get; init; }
    public decimal? Training { get; init; }
    public decimal? UnionFees { get; init; }
    public decimal? OtherWorkExpenses { get; init; }
    /// <summary>Arbeitszimmer als Mittelpunkt der Arbeit: Jahrespauschale von 1.260 EUR oder echte Kosten.</summary>
    public decimal? HomeStudy { get; init; }
    public decimal? TravelCosts { get; init; }
    /// <summary>Vermögenswirksame Leistungen: Antrag auf die Arbeitnehmer-Sparzulage.</summary>
    public bool? SavingsBonus { get; init; }

    // Lohnersatz und Rente
    /// <summary>Elterngeld, Krankengeld, Arbeitslosengeld und Ähnliches, das nicht vom Arbeitgeber kam (§ 32b EStG).</summary>
    public decimal? TransferPayments { get; init; }
    public decimal? PensionGross { get; init; }
    /// <summary>In der Rente enthaltene Erhöhungen seit der Festsetzung des steuerfreien Teils (Rentenanpassungsbetrag).</summary>
    public decimal? PensionIncrease { get; init; }
    public int? PensionStartYear { get; init; }

    // Versicherungen
    public decimal? HealthSelf { get; init; }
    public decimal? CareSelf { get; init; }
    public decimal? HealthSelfSubsidy { get; init; }
    public decimal? PrivateHealth { get; init; }
    public decimal? PrivateCare { get; init; }
    public decimal? PrivateSubsidy { get; init; }
    public decimal? HealthExtra { get; init; }
    public decimal? LiabilityInsurance { get; init; }
    public decimal? DisabilityInsurance { get; init; }
    public decimal? BasicPension { get; init; }

    // Familie und Gesundheit
    public IReadOnlyList<ReturnChild>? Children { get; init; }
    /// <summary>Allein mit Kind im Haushalt, ohne eine andere erwachsene Person (§ 24b EStG).</summary>
    public bool? SingleParent { get; init; }
    public int? DisabilityGrade { get; init; }
    public DisabilityMark? DisabilityMark { get; init; }
    /// <summary>Pflegegrad einer Person, die unentgeltlich gepflegt wird.</summary>
    public int? CareGrade { get; init; }
    public decimal? CareCosts { get; init; }
    public decimal? FuneralCosts { get; init; }
    public decimal? OtherBurdens { get; init; }

    // Private Ausgaben
    public decimal? CraftsmenLabour { get; init; }
    public decimal? HouseholdServices { get; init; }
    public decimal? Donations { get; init; }
    public decimal? MedicalCosts { get; init; }
    public decimal? MedicalReimbursed { get; init; }
    public decimal? ChurchTaxPaid { get; init; }
    public decimal? ChurchTaxRefunded { get; init; }

    // Broker mit deutscher Steuerbescheinigung (Zeilen der Anlage KAP)
    public decimal? DomesticIncome { get; init; }       // 7
    public decimal? DomesticStockGains { get; init; }   // 8
    public decimal? DomesticLossesOther { get; init; }  // 12
    public decimal? DomesticLossesStocks { get; init; } // 13
    public decimal? AllowanceUsed { get; init; }        // 16
    public decimal? AllowanceUsedElsewhere { get; init; } // 17
    public decimal? WithheldTax { get; init; }          // 37
    public decimal? WithheldSoli { get; init; }         // 38
    public decimal? WithheldChurchTax { get; init; }    // 39
    public decimal? CreditedForeignTax { get; init; }   // 40
    public decimal? CreditableForeignTax { get; init; } // 41

    // Depot im Ausland ohne deutschen Steuerabzug
    public decimal? ForeignIncome { get; init; }
    public decimal? ForeignStockGains { get; init; }
    public decimal? ForeignStockLosses { get; init; }
    public decimal? ForeignFundDistributions { get; init; }
    /// <summary>Gewinn oder (negativ) Verlust aus Aktienfonds/ETF im Ausland.</summary>
    public decimal? ForeignFundGains { get; init; }

    // Krypto
    /// <summary>Verlustvortrag § 23 laut Feststellungsbescheid.</summary>
    public decimal? AssessedLossCarry { get; init; }
    public decimal? OtherPrivateSales { get; init; }
    public decimal? Section22Expenses { get; init; }
}

public sealed record SaveReturnRequest(IReadOnlyList<ReturnArea> Areas, ReturnInputs Inputs);

/// <param name="Separate">Einzelveranlagung statt der gemeinsamen; gilt immer für beide Personen.</param>
public sealed record AssessmentRequest(bool Separate);

/// <summary>Die andere Person eines Paares und der Vergleich beider Wege.</summary>
/// <param name="PartnerReturnId">Ihre Angaben für dasselbe Jahr; <c>null</c>, solange sie fehlen.</param>
/// <param name="Joint">Gemeinsames Ergebnis, auch wenn einzeln gewählt ist.</param>
/// <param name="PartnerOpen">Offene Punkte bei der anderen Person.</param>
public sealed record CoupleView(
    Guid PartnerProfileId, string PartnerName, Guid? PartnerReturnId, bool Separate, IncomeTaxEstimate? Joint, decimal? OwnRefund, decimal? PartnerRefund, int PartnerOpen);

/// <summary>Eine Eintragung im Vordruck. <paramref name="Line"/> fehlt, wenn die Zeilen des Jahres noch nicht mit dem amtlichen Vordruck abgeglichen sind.</summary>
/// <param name="Copy">Wert zum Einfügen in Mein ELSTER (ohne Tausenderpunkt).</param>
public sealed record ElsterLine(string? Line, string Label, string Value, string Copy, string? Hint = null);

public sealed record ElsterForm(string Name, string Title, IReadOnlyList<ElsterLine> Lines, string? Note = null)
{
    /// <summary>Vom Nutzer als übertragen abgehakt.</summary>
    public bool Done { get; init; }
    /// <summary>War abgehakt, seitdem haben sich Werte geändert.</summary>
    public bool Changed { get; init; }
}

public sealed record TransferredRequest(string Form, bool Done);

public enum CheckSeverity { Error, Warning, Info }

/// <summary>Was die Steuer-Engine für die Konten des Profils im Jahr ergibt. Verluste in <see cref="FuturesLosses"/> positiv.</summary>
public sealed record CryptoFacts
{
    /// <summary>Steuerpflichtige Veräußerungen (innerhalb der Haltefrist), je Zeile auf Cent gerundet.</summary>
    public IReadOnlyList<Tax.DisposalRow> Disposals { get; init; } = [];
    public decimal OtherPrivateSales { get; init; }
    public bool Section23BelowLimit { get; init; }
    public decimal Section23Taxable { get; init; }
    public decimal LossCarryIn { get; init; }
    public decimal LossCarryUsed { get; init; }
    public decimal LossCarryOut { get; init; }
    public decimal Section22Income { get; init; }
    public decimal Section22Expenses { get; init; }
    public bool Section22BelowLimit { get; init; }
    public decimal Section22Taxable { get; init; }
    public decimal FuturesNet { get; init; }
    public decimal FuturesLosses { get; init; }

    /// <summary>Beitrag der Wertpapiere; <c>null</c> ohne Buchungen im Jahr.</summary>
    public SecurityFacts? Securities { get; init; }

    /// <summary>Worauf die Aussage zur Freigrenze nach § 23 beruht; <c>null</c>, wenn sie niemand braucht.</summary>
    public Section23Basis? Basis { get; init; }

    public decimal Section23Total => Disposals.Sum(d => d.GainEur) + OtherPrivateSales;
}

/// <summary>Die Freigrenze gilt je Person für alle privaten Verkäufe zusammen. Sicher ist sie nur, wenn alle Konten bis zum Jahresende bekannt sind.</summary>
/// <param name="Behind">Konten, deren Buchungen nicht bis zum Jahresende reichen oder im Jahr eine Lücke haben.</param>
/// <param name="Empty">Konten, zu denen es nur einen Stand oder noch gar nichts gibt.</param>
/// <param name="Open">Es sind noch Punkte offen, oder das Jahr läuft noch.</param>
public sealed record Section23Basis(decimal LimitEur, int Accounts, IReadOnlyList<string> Behind, IReadOnlyList<string> Empty, bool Open);

/// <param name="Target">Wohin der Hinweis führt: profile, partner, inputs, data, accounts, securities oder null.</param>
/// <param name="Question">Kennung der Frage, die den Punkt klärt; so landet niemand vor dem ganzen Formular.</param>
public sealed record ReturnCheck(CheckSeverity Severity, string Text, string? Target = null, string? Question = null);

/// <summary>Kosten für den Job im Vergleich zum Pauschbetrag, der ohne Nachweis gilt.</summary>
public sealed record WorkCostView(decimal Total, decimal Allowance);

/// <param name="EffectEur">Geschätzte Wirkung auf die Erstattung; <c>null</c>, wenn sie sich nicht beziffern lässt.</param>
/// <param name="Question">Kennung einer noch offenen Frage, an der die Aussage hängt.</param>
public sealed record ReturnBenefit(string Title, string Text, string LegalBasis, decimal? EffectEur, string? Question = null);

public sealed record AreaInfo(ReturnArea Area, bool Selected, bool HasData, string Summary);

public sealed record ReturnDeadline(DateOnly Mandatory, DateOnly Voluntary, bool LikelyMandatory, bool MandatoryPassed, string Reason);

public sealed record TaxReturnView(
    Guid Id, Guid ProfileId, string ProfileName, int Year, IReadOnlyList<AreaInfo> Areas, ReturnInputs Inputs,
    IReadOnlyList<ReturnCheck> Checks, IncomeTaxEstimate? Estimate, string? EstimateNote,
    IReadOnlyList<ReturnBenefit> Benefits, IReadOnlyList<string> Ideas, IReadOnlyList<ElsterForm> Forms, bool LinesVerified,
    WageView Wages, ReturnDeadline Deadline, Guid? FilingId, DateTimeOffset? SubmittedAtUtc, DateTimeOffset UpdatedAtUtc, SecurityFacts? Securities, CoupleView? Couple = null, WorkCostView? Work = null,
    NoticeView? Notice = null, bool ChangedSinceSubmission = false, DirectSendView? Direct = null);

/// <summary>Fachlicher Fehler mit Klartext für die Oberfläche.</summary>
public sealed class TaxReturnException(string message, bool conflict = false) : Exception(message)
{
    public bool Conflict { get; } = conflict;
}
