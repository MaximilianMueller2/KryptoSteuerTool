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
public sealed record ReturnListItem(Guid Id, int Year, DateTimeOffset UpdatedAtUtc, DateTimeOffset? SubmittedAtUtc, int? Progress = null);

public sealed record ProfileOverview(IReadOnlyList<ProfileCard> Profiles, IReadOnlyList<ProfileAccount> UnassignedAccounts, IReadOnlyList<int> Years);

public sealed record ProfileDetail(Guid Id, TaxProfileKind Kind, string DisplayName, ProfileData Data, IReadOnlyList<Guid> AccountIds);

/// <summary>Bereiche, die in die Steuererklärung kommen.</summary>
public enum ReturnArea { CryptoSpot, CryptoIncome, Futures, Securities, Employment, Expenses }

/// <summary>Einnahmen, die keinen eigenen Bereich haben. Bis auf den Minijob gehören sie in die Steuererklärung, die App rechnet sie aber nicht.</summary>
public enum OtherIncomeKind { Minijob, Pension, Freelance, Business, Rental, Farming }

/// <summary>Antwort auf eine der geführten Fragen.</summary>
public static class Answer
{
    /// <summary>Für später vorgemerkt, etwa weil der Beleg noch fehlt.</summary>
    public const string Later = "later";
    public const string No = "no";
    /// <summary>yes = trifft zu, done = ausgefüllt.</summary>
    public static readonly IReadOnlySet<string> All = new HashSet<string> { "yes", No, "done", Later };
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

public sealed record ElsterForm(string Name, string Title, IReadOnlyList<ElsterLine> Lines, string? Note = null);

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

    public decimal Section23Total => Disposals.Sum(d => d.GainEur) + OtherPrivateSales;
}

/// <param name="Target">Wohin der Hinweis führt: profile, partner, inputs, data, securities oder null.</param>
/// <param name="Question">Kennung der Frage, die den Punkt klärt; so landet niemand vor dem ganzen Formular.</param>
public sealed record ReturnCheck(CheckSeverity Severity, string Text, string? Target = null, string? Question = null);

/// <summary>Kosten für den Job im Vergleich zum Pauschbetrag, der ohne Nachweis gilt.</summary>
public sealed record WorkCostView(decimal Total, decimal Allowance);

/// <param name="EffectEur">Geschätzte Wirkung auf die Erstattung; <c>null</c>, wenn sie sich nicht beziffern lässt.</param>
public sealed record ReturnBenefit(string Title, string Text, string LegalBasis, decimal? EffectEur);

public sealed record AreaInfo(ReturnArea Area, bool Selected, bool HasData, string Summary);

public sealed record ReturnDeadline(DateOnly Mandatory, DateOnly Voluntary, bool LikelyMandatory, bool MandatoryPassed, string Reason);

public sealed record TaxReturnView(
    Guid Id, Guid ProfileId, string ProfileName, int Year, IReadOnlyList<AreaInfo> Areas, ReturnInputs Inputs,
    IReadOnlyList<ReturnCheck> Checks, IncomeTaxEstimate? Estimate, string? EstimateNote,
    IReadOnlyList<ReturnBenefit> Benefits, IReadOnlyList<string> Ideas, IReadOnlyList<ElsterForm> Forms, bool LinesVerified,
    WageView Wages, ReturnDeadline Deadline, Guid? FilingId, DateTimeOffset? SubmittedAtUtc, DateTimeOffset UpdatedAtUtc, SecurityFacts? Securities, CoupleView? Couple = null, WorkCostView? Work = null);

/// <summary>Fachlicher Fehler mit Klartext für die Oberfläche.</summary>
public sealed class TaxReturnException(string message, bool conflict = false) : Exception(message)
{
    public bool Conflict { get; } = conflict;
}
