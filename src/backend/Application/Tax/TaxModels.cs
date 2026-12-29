using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Rules;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Tax;

/// <summary>Anfrage für einen Berechnungslauf: Steuerjahr, Einstellungen und Angaben des Nutzers.</summary>
public sealed record TaxRunRequest
{
    public required int Year { get; init; }

    /// <summary>Berechnung für das laufende Steuerjahr; es wechselt um Mitternacht in Berlin, nicht in UTC.</summary>
    public static TaxRunRequest Current(TimeProvider clock) => new() { Year = BerlinTime.DateOf(clock.GetUtcNow()).Year };

    public bool ApplyReform2027 { get; init; }
    public ConsumptionMethod Method { get; init; } = ConsumptionMethod.Fifo;
    public RegimeOrder RegimeOrder { get; init; } = RegimeOrder.Fifo;
    public NetworkFeeTreatment NetworkFees { get; init; } = NetworkFeeTreatment.NeutralWithoutProceeds;
    public AirdropTreatment Airdrops { get; init; } = AirdropTreatment.WithoutConsideration;
    /// <summary>Symbole, die keine Tauschkryptowerte sind.</summary>
    public IReadOnlyList<string> NotTauschkrypto { get; init; } = [];
    public decimal OtherPrivateSalesGainEur { get; init; }
    public decimal LossCarryForwardInEur { get; init; }
    public decimal Section22ExpensesEur { get; init; }
    public bool JointAssessment { get; init; }

    /// <summary>Nur diese Konten rechnen (Konten eines Steuerprofils); <c>null</c> = alle. Fehlt im JSON, damit Prüfsummen älterer Meldungen gleich bleiben.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Guid>? AccountIds { get; init; }

    /// <summary>Gehört das Konto zu dieser Berechnung?</summary>
    public bool Includes(Guid accountId) => AccountIds is null || AccountIds.Contains(accountId);

    public TaxSettings ToSettings() => new()
    {
        ApplyReform2027 = ApplyReform2027, Method = Method, RegimeOrder = RegimeOrder, NetworkFees = NetworkFees, Airdrops = Airdrops,
        NotTauschkrypto = new HashSet<string>(NotTauschkrypto, StringComparer.OrdinalIgnoreCase),
    };

    public YearInputs ToYearInputs() => new(Year, OtherPrivateSalesGainEur, LossCarryForwardInEur, Section22ExpensesEur, JointAssessment);
}

/// <summary>Eine Änderung gegenüber der vorherigen Berechnung desselben Jahres.</summary>
public sealed record TaxRunDiffEntry(string Path, string? Before, string? After);

public sealed record TaxRunCounts(int Lots, int Disposals, int Incomes, int FuturesRecords, int Transfers, int Findings, int Transactions);

public sealed record TaxRunResult(
    Guid Id,
    int Year,
    DateTimeOffset CreatedAtUtc,
    string RuleSet,
    string InputHash,
    bool InputUnchanged,
    TaxRunCounts Counts,
    YearSummary Summary,
    IReadOnlyList<ReviewFinding> Findings,
    IReadOnlyList<TaxRunDiffEntry>? DiffToPrevious,
    bool IsDraft,
    IReadOnlyList<AccountBreakdown> ByAccount,
    IReadOnlyList<NonCryptoRow>? NonCrypto = null);

/// <summary>Ergebnis eines Steuerjahres je Konto (Broker/Börse), damit sichtbar ist, was jeder Anbieter zur Gesamtrechnung beiträgt. Beträge ungerundet.</summary>
public sealed record AccountBreakdown(
    Guid AccountId, string Account, int Disposals, decimal Section23NetEur, int Incomes, decimal IncomeEur, int FuturesRecords, decimal FuturesNetEur);

/// <summary>Speichern eines Krypto-Reports aus der Formularstrecke.</summary>
public sealed record SaveFilingRequest(TaxRunRequest Request, string? Label, string? TaxpayerName);

/// <summary>Gespeicherter Stand eines Krypto-Reports (aus dem Ergebnis-Snapshot beim Speichern).</summary>
public sealed record FilingResult(YearSummary Summary, TaxRunCounts Counts, IReadOnlyList<AccountBreakdown> ByAccount, int Findings, bool IsDraft);

public sealed record FilingListItem(
    Guid Id, int Year, string? Label, string? TaxpayerName, DateTimeOffset CreatedAtUtc, bool IsDraft, int Findings,
    decimal Section23NetEur, decimal Section23TaxableEur, decimal Section22TaxableEur, decimal FuturesNetEur, int Accounts, bool DataChanged);

public sealed record FilingDetail(
    Guid Id, int Year, string? Label, string? TaxpayerName, DateTimeOffset CreatedAtUtc, TaxRunRequest Request, string RuleSet, string InputHash,
    bool DataChanged, FilingResult Result);

/// <summary>Ein Vorjahr in der Fortschreibung des Verlustvortrags § 23. Beträge ungerundet.</summary>
/// <param name="FromFiling">Der Vortrag zu Jahresbeginn stammt aus einem gespeicherten Krypto-Report (von Hand eingetragen).</param>
public sealed record LossCarryYear(
    int Year, decimal CarryInEur, bool FromFiling, decimal CryptoNetEur, decimal OtherPrivateSalesEur, decimal TotalGainEur,
    bool BelowFreigrenze, decimal UsedEur, decimal CarryOutEur, int OpenFindings);

/// <summary>Aus den Daten berechneter Verlustvortrag zu Beginn von <see cref="Year"/> mit der Herleitung je Vorjahr.</summary>
public sealed record LossCarryResult(int Year, decimal CarryInEur, int? FirstDataYear, IReadOnlyList<LossCarryYear> Years, int OpenFindings);
