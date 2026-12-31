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
public sealed record ReportScope(Guid AccountId, string Name, string Platform, string? Country, string Type, string? Identifier = null);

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

/// <summary>Kontenverzeichnis: welche Konten gehören zur Meldung, woher stammen die Daten und für welchen Zeitraum.</summary>
public sealed record AccountDirectoryRow(
    Guid AccountId, string Account, string Platform, string? Country, string Type, string? Identifier, DateOnly? DataFrom, DateOnly? DataTo,
    int TransactionsInYear, string Sources);

/// <summary>
/// Bestandsentwicklung (Mengenfortschreibung) je Konto und Coin aus den Buchungen: Anfang + Zugänge − Abgänge = Ende.
/// Abgänge sind als positive Mengen angegeben; <see cref="Futures"/> ist vorzeichenbehaftet. <see cref="CalculatedQuantity"/> ist der
/// Bestand laut Steuerberechnung (Lots) zum Vergleich.
/// </summary>
public sealed record MovementRow(
    string Account, string Asset, decimal Opening, decimal Bought, decimal Inflows, decimal Deposits,
    decimal Sold, decimal Withdrawals, decimal Fees, decimal Futures, decimal Closing, decimal CalculatedQuantity, string? Note);

/// <summary>Steuerneutraler Transfer zwischen eigenen Konten.</summary>
public sealed record TransferRow(
    DateTimeOffset AtUtc, string Asset, string From, string To, decimal Sent, decimal Received, decimal NetworkFee, string Matching, string OutId, string InId);

/// <summary>Anfangsbestand ohne Kaufbeleg in den Daten: Menge, Zeitpunkt des ersten Nachweises und womit Kaufdatum und Kosten angesetzt sind.</summary>
public sealed record OpeningRow(string Account, string Asset, decimal Quantity, DateOnly HeldOn, DateOnly Acquired, decimal CostEur, string Basis);

/// <summary>Kursnachweis: ein verwendeter EUR-Kurs mit Quelle und wie oft er verwendet wurde.</summary>
public sealed record PriceRow(string Asset, DateTimeOffset? QuotedAtUtc, decimal EurPrice, string Source, int Uses, DateTimeOffset FirstUseUtc, DateTimeOffset LastUseUtc);

/// <summary>Ein Abschnitt der Verfahrensdokumentation (wie gerechnet wurde).</summary>
public sealed record ProcedureSection(string Title, IReadOnlyList<string> Paragraphs);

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
    IReadOnlyList<FuturesRow>? FuturesRecords = null,
    IReadOnlyList<AccountDirectoryRow>? Directory = null,
    IReadOnlyList<MovementRow>? Movements = null,
    IReadOnlyList<TransferRow>? Transfers = null,
    IReadOnlyList<PriceRow>? Prices = null,
    IReadOnlyList<ProcedureSection>? Procedure = null,
    IReadOnlyList<KryptoSteuer.Application.Tax.NonCryptoRow>? NonCrypto = null,
    IReadOnlyList<OpeningRow>? Openings = null,
    IReadOnlyList<ReportedRow>? Reported = null,
    IReadOnlyList<SpecialRow>? Special = null,
    IReadOnlyList<string>? Hints = null)
{
    /// <summary>Hinweise zur Datenlage, die das Ergebnis nicht zum Entwurf machen.</summary>
    public IReadOnlyList<string> HintLines => Hints ?? [];

    /// <summary>Buchungen ohne Krypto-Bezug (Wertpapiere, Dividenden, Zinsen, Euro-Bewegungen), getrennt aufgeführt und nicht Teil der Berechnung.</summary>
    public IReadOnlyList<KryptoSteuer.Application.Tax.NonCryptoRow> NonCryptoRows => NonCrypto ?? [];
    public IReadOnlyList<OpeningRow> OpeningRows => Openings ?? [];
    /// <summary>Summen zum Vergleich mit den Meldungen der Anbieter (KStTG), erst ab dem Meldezeitraum 2026.</summary>
    public IReadOnlyList<ReportedRow> ReportedRows => Reported ?? [];
    /// <summary>Airdrops, Hard Forks, DeFi, Umstellungen und Wrapping mit ihrer Behandlung.</summary>
    public IReadOnlyList<SpecialRow> SpecialRows => Special ?? [];
    public IReadOnlyList<AccountDirectoryRow> DirectoryRows => Directory ?? [];
    public IReadOnlyList<MovementRow> MovementRows => Movements ?? [];
    public IReadOnlyList<TransferRow> TransferRows => Transfers ?? [];
    public IReadOnlyList<PriceRow> PriceRows => Prices ?? [];
    public IReadOnlyList<ProcedureSection> ProcedureSections => Procedure ?? [];
    public IReadOnlyList<AccountSummaryRow> AccountRows => Accounts ?? [];
    public IReadOnlyList<FuturesMonthRow> FuturesMonthRows => FuturesMonths ?? [];
    public IReadOnlyList<FuturesRow> FuturesRecordRows => FuturesRecords ?? [];
}
