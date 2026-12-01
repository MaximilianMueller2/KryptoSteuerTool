using KryptoSteuer.Application.Tax;
using KryptoSteuer.TaxEngine.Model;

namespace KryptoSteuer.Application.Reports;

public sealed record ReportCover(
    string? TaxpayerName, int Year, DateTimeOffset CreatedAtUtc, string RuleSet, string Method, bool Reform2027,
    IReadOnlyList<string> PriceSources, bool IsDraft, int OpenFindings, string InputHash);

/// <summary>Anlage SO, private Veräußerungsgeschäfte (andere Wirtschaftsgüter): Summen der steuerpflichtigen Zeilen der Einzelaufstellung (gerundet, auf den Cent gleich).</summary>
public sealed record AnlageSo23(
    decimal ProceedsEur, decimal CostEur, decimal FeesEur, decimal GainEur, decimal FreigrenzeEur, bool BelowFreigrenze, decimal TaxableEur,
    decimal OtherPrivateSalesEur = 0, decimal LossCarryInEur = 0, decimal LossUsedEur = 0, decimal LossCarryOutEur = 0,
    /// <summary>In <see cref="CostEur"/> enthaltene Kaufgebühren.</summary>
    decimal AcquisitionFeesEur = 0);

/// <summary>Anlage SO, Einkünfte aus sonstigen Leistungen (§ 22 Nr. 3): Summen der Zuflüsse, die als Einkünfte zählen.</summary>
public sealed record AnlageSo22(decimal IncomeEur, decimal ExpensesEur, decimal NetEur, decimal FreigrenzeEur, bool BelowFreigrenze, decimal TaxableEur);

public sealed record IncomeRow(DateOnly Date, string Asset, string Account, decimal Quantity, decimal ValueEur, string Kind, string PriceSource, bool CountsAsIncome, string TransactionId);

public sealed record HoldingRow(string Account, string Asset, DateOnly Acquired, decimal Quantity, decimal CostEur, string Regime, DateOnly TaxFreeFrom);

public sealed record AuditRow(DateTimeOffset AtUtc, string Entity, string Reason, string? After);

public sealed record SourceRow(string Source, string FileName, string FileHash, string Status, DateTimeOffset? CommittedAtUtc, DateTimeOffset? From, DateTimeOffset? To);

/// <summary>Bericht für ein einzelnes Konto (Börse, Broker, Wallet) statt für alle.</summary>
public sealed record ReportScope(Guid AccountId, string Name, string Platform, string? Country, string Type);

/// <summary>Beitrag eines Kontos zum Jahresergebnis (gerundet, Summen der Zeilen der Einzelaufstellung).</summary>
public sealed record AccountSummaryRow(
    Guid AccountId, string Account, string Platform, int Disposals, decimal ProceedsEur, decimal CostEur, decimal AcquisitionFeesEur, decimal SaleFeesEur,
    decimal TaxableGainEur, decimal TaxFreeGainEur, decimal IncomeEur, decimal FuturesNetEur, int FuturesRecords);

/// <summary>Futures je Konto und Monat (Europe/Berlin), Beträge in EUR, Gebühren als positive Kosten.</summary>
public sealed record FuturesMonthRow(
    string Account, string Month, int Records, decimal RealizedEur, decimal FundingEur, decimal FeesEur, decimal LiquidationEur, decimal NetEur);

/// <summary>Eine Futures-Buchung für die vollständige Aufstellung (Excel).</summary>
public sealed record FuturesRow(
    DateTimeOffset TimestampUtc, string Account, string Asset, string Kind, decimal Amount, decimal AmountEur, decimal FeeEur, string PriceSource, string TransactionId);

/// <summary>Alle Inhalte des Jahresberichts; die Renderer (PDF, XLSX, CSV) formatieren nur noch.</summary>
public sealed record TaxReportData(
    ReportCover Cover,
    AnlageSo23 So23,
    AnlageSo22 So22,
    FuturesSummary Futures,
    DisposalReport Disposals,
    IReadOnlyList<IncomeRow> Incomes,
    IReadOnlyList<HoldingRow> Holdings,
    IReadOnlyList<AuditRow> Audit,
    IReadOnlyList<SourceRow> Sources,
    IReadOnlyList<string> OpenFindings,
    ReportScope? Scope = null,
    IReadOnlyList<AccountSummaryRow>? Accounts = null,
    IReadOnlyList<FuturesMonthRow>? FuturesMonths = null,
    IReadOnlyList<FuturesRow>? FuturesRecords = null)
{
    public IReadOnlyList<AccountSummaryRow> AccountRows => Accounts ?? [];
    public IReadOnlyList<FuturesMonthRow> FuturesMonthRows => FuturesMonths ?? [];
    public IReadOnlyList<FuturesRow> FuturesRecordRows => FuturesRecords ?? [];
}
