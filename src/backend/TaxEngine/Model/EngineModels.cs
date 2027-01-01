using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Pricing;
using KryptoSteuer.TaxEngine.Rules;

namespace KryptoSteuer.TaxEngine.Model;

/// <summary>Eingabe der Engine: Buchungen, Assets, Kurse, Regelsätze und Einstellungen. Die Engine kennt keine Datenbank.</summary>
public sealed record TaxEngineInput(
    IReadOnlyList<Transaction> Transactions,
    IReadOnlyDictionary<Guid, Asset> Assets,
    IPriceBook Prices,
    RuleSet Law,
    RuleSet Reform,
    TaxSettings Settings)
{
    /// <summary>Entscheidungen des Nutzers aus der Review-Queue.</summary>
    public EngineDecisions Decisions { get; init; } = EngineDecisions.None;

    /// <summary>Bestände, die vor der ersten Buchung eines Coins schon auf dem Konto lagen (je Konto und Coin höchstens einer).</summary>
    public IReadOnlyList<OpeningBalance> Openings { get; init; } = [];

    /// <summary>
    /// Eingänge kurz nach dem Ende des gerechneten Zeitraums. Sie zählen nur, wenn die Auszahlung dazu noch in den Zeitraum fällt (Transfer über Silvester);
    /// alle anderen gehören ins nächste Jahr und bleiben ohne Wirkung.
    /// </summary>
    public IReadOnlyList<Transaction> Arrivals { get; init; } = [];

    public static TaxEngineInput Create(
        IReadOnlyList<Transaction> transactions, IReadOnlyCollection<Asset> assets, IPriceBook? prices = null, TaxSettings? settings = null) =>
        new(transactions, assets.ToDictionary(a => a.Id), prices ?? new InMemoryPriceBook(),
            RuleSetCatalog.DeEStG23, RuleSetCatalog.DeReform2027, settings ?? new TaxSettings());
}

/// <summary>
/// Entscheidungen des Nutzers: <see cref="OwnAccountTransfers"/> ordnet eine Auszahlung ohne Gegenstück einem eigenen Zielkonto zu
/// (Auszahlungs-ID zu Konto-ID, steuerneutral, Lots wandern mit); <see cref="Acknowledged"/> sind geprüfte Buchungen ohne Wirkung auf die Berechnung.
/// </summary>
public sealed record EngineDecisions(IReadOnlyDictionary<Guid, Guid> OwnAccountTransfers, IReadOnlySet<Guid> Acknowledged)
{
    public static readonly EngineDecisions None = new(new Dictionary<Guid, Guid>(), new HashSet<Guid>());
}

/// <summary>Anfangsbestand: Menge, die laut Quelldatei bei der ersten Buchung (<paramref name="HeldAtUtc"/>) schon auf dem Konto lag, ohne dass der Kauf bekannt ist.
/// Bei <see cref="OpeningOrigin.FuturesLost"/> ist die Menge negativ: So viel ist verschwunden.</summary>
/// <param name="Purchase">Womit gerechnet wird; <c>null</c>: noch offen, die Engine meldet einen Befund, sobald der Coin verkauft wird.</param>
public sealed record OpeningBalance(
    Guid AccountId, Guid AssetId, decimal Quantity, DateTimeOffset HeldAtUtc, OpeningPurchase? Purchase = null,
    OpeningOrigin Origin = OpeningOrigin.BeforeExport, DateTimeOffset? AfterUtc = null);

/// <summary>Anschaffung eines Anfangsbestands. Ohne Datum gilt der erste bekannte Tag (späteste mögliche Anschaffung), ohne Betrag der Kurs des Anschaffungstags.</summary>
public sealed record OpeningPurchase(DateTimeOffset? AcquiredAtUtc, decimal? CostEur)
{
    public static readonly OpeningPurchase Estimate = new(null, null);

    public bool IsEstimate => AcquiredAtUtc is null && CostEur is null;
}

/// <summary>Verwendeter Anfangsbestand mit Anschaffungskosten, für den Nachweis im Bericht. <c>PriceSource</c> fehlt, wenn der Betrag angegeben wurde.</summary>
public sealed record OpeningRecord(
    Guid AccountId, Guid AssetId, decimal Quantity, DateTimeOffset HeldAtUtc, DateTimeOffset AcquiredAtUtc, decimal CostEur, OpeningPurchase Purchase, string? PriceSource,
    OpeningOrigin Origin = OpeningOrigin.BeforeExport);

public enum LotKind
{
    Purchase, Swap, Income, Airdrop, Transfer, Opening,
    /// <summary>Coins, die ein Futures-Gewinn aufs Konto brachte.</summary>
    Futures,
}

/// <summary>Anschaffungslos mit Restmenge. Beträge in EUR, ungerundet.</summary>
public sealed record LotRecord(
    Guid Id, int Sequence, Guid AccountId, Guid AssetId, DateTimeOffset AcquiredAtUtc, DateOnly AcquiredBerlinDate,
    decimal Quantity, decimal RemainingQuantity, decimal CostEur, decimal RemainingCostEur,
    TaxRegime Regime, DateOnly TaxFreeFrom, LotKind Kind, Guid SourceTransactionId, string? SourceExternalId);

public enum TaxTreatment
{
    /// <summary>Privates Veräußerungsgeschäft innerhalb der Haltefrist (§ 23 EStG): steuerpflichtig.</summary>
    Section23Taxable,
    /// <summary>Haltefrist abgelaufen: steuerfrei, wird aber aufgelistet.</summary>
    TaxFreeAfterHoldingPeriod,
    /// <summary>Reform-Regelsatz (Neubestand): Einkünfte aus Kapitalvermögen.</summary>
    ReformCapital,
    /// <summary>Netzwerkgebühr bei eigenem Transfer, steuerlich neutral (Regelsatz-Option a).</summary>
    NetworkFeeNeutral,
}

public sealed record DisposalRecord(
    Guid Id, Guid TransactionId, string? TransactionExternalId, DateTimeOffset TimestampUtc, int TaxYear,
    Guid AccountId, Guid AssetId, Guid LotId, decimal Quantity,
    decimal ProceedsEur, decimal CostEur, decimal FeeEur, decimal GainEur,
    DateTimeOffset AcquiredAtUtc, int HoldingDays, DateOnly TaxFreeFrom, bool WithinHoldingPeriod,
    TaxRegime Regime, TaxTreatment Treatment, string PriceSource, string? Note,
    /// <summary>In <see cref="CostEur"/> enthaltene Kaufgebühren (Anschaffungsnebenkosten), für den Nachweis gegenüber dem Finanzamt.</summary>
    decimal AcquisitionFeeEur = 0);

public enum IncomeKind { Staking, Lending, Interest, Bonus, Mining, AirdropWithConsideration, AirdropWithoutConsideration }

/// <summary>Einkünfte nach § 22 Nr. 3 EStG (bzw. Kapitalvermögen unter dem Reform-Regelsatz): Marktwert im Zuflusszeitpunkt.</summary>
public sealed record IncomeRecord(
    Guid TransactionId, string? TransactionExternalId, DateTimeOffset TimestampUtc, int TaxYear,
    Guid AccountId, Guid AssetId, decimal Quantity, decimal ValueEur, IncomeKind Kind, string PriceSource, bool CountsAsIncome,
    TaxRegime Regime);

public enum FuturesKind { RealizedPnl, FundingFee, Liquidation, TradingFee }

/// <summary>Einzelne Futures-Position der Buchungen, umgerechnet in EUR (Termingeschäfte, Anlage KAP). Was dabei an Coins zu- oder abgeht, führen die Lots getrennt davon.</summary>
public sealed record FuturesRecord(
    Guid TransactionId, string? TransactionExternalId, DateTimeOffset TimestampUtc, int TaxYear, Guid AccountId, Guid AssetId,
    FuturesKind Kind, decimal AmountInAsset, decimal AmountEur, decimal FeeEur, string PriceSource, string? Note);

public sealed record TransferRecord(
    Guid OutTransactionId, Guid InTransactionId, Guid AssetId, Guid FromAccountId, Guid ToAccountId,
    decimal OutQuantity, decimal InQuantity, decimal NetworkFeeQuantity, decimal Confidence);

/// <summary>Netzwerkgebühr eines eigenen Transfers; je nach Regelsatz-Option neutral (a) oder Veräußerung (b).</summary>
public sealed record NetworkFeeRecord(
    Guid TransactionId, DateTimeOffset TimestampUtc, int TaxYear, Guid AssetId, decimal Quantity, decimal? ValueEur, TaxTreatment Treatment);

public enum FindingKind
{
    MissingPrice, NegativeHolding, UnmatchedTransferOut, UnmatchedTransferIn, TransactionNeedsReview,
    UnsupportedAsset, DonationNeedsData, MiningHint, AssetBlocked, Other,
    /// <summary>Anfangsbestand ohne bekannten Kauf: Datum und Preis angeben oder den Kurs des ersten bekannten Tags nehmen.</summary>
    UnknownAcquisition,
    /// <summary>Coins kamen später ohne Kauf in den Daten dazu; Antwort wie bei <see cref="UnknownAcquisition"/>.</summary>
    UnknownInflow,
    /// <summary>Hinweis: Futures-Verluste nahmen mehr Coins, als laut Daten da waren. Hält nichts an.</summary>
    FuturesUncovered,
    /// <summary>Hinweis: Im Futures-Bereich verschwanden Coins, zu denen die Buchungen fehlen. Hält nichts an.</summary>
    MissingFutures,
}

/// <summary>Etwas, das die Engine nicht sicher berechnen kann (Review-Queue). Es wird nie stillschweigend 0 EUR angenommen.</summary>
public sealed record ReviewFinding(
    FindingKind Kind, string Message, Guid? TransactionId = null, Guid? AssetId = null, Guid? AccountId = null, int? TaxYear = null,
    /// <summary>Zeitpunkt, für den etwas fehlt (Kurs, Kauf); kann vor der Buchung liegen.</summary>
    DateTimeOffset? AtUtc = null, decimal? Quantity = null,
    /// <summary>Alle Stellen, die dieser eine Hinweis zusammenfasst, älteste zuerst.</summary>
    IReadOnlyList<MissingSpan>? Spans = null);

/// <summary>Menge, die zwischen zwei bekannten Buchungen verschwand. Ohne <paramref name="FromUtc"/> beginnt die Lücke vor der ersten bekannten Buchung.</summary>
public sealed record MissingSpan(DateTimeOffset? FromUtc, DateTimeOffset UntilUtc, decimal Quantity);

public sealed record TaxEngineResult(
    IReadOnlyList<LotRecord> Lots,
    IReadOnlyList<DisposalRecord> Disposals,
    IReadOnlyList<IncomeRecord> Incomes,
    IReadOnlyList<FuturesRecord> Futures,
    IReadOnlyList<TransferRecord> Transfers,
    IReadOnlyList<NetworkFeeRecord> NetworkFees,
    IReadOnlyList<ReviewFinding> Findings,
    IReadOnlyDictionary<(Guid AccountId, Guid AssetId), decimal> Holdings)
{
    public IReadOnlyList<OpeningRecord> Openings { get; init; } = [];

    /// <summary>Coins, deren Berechnung an einer offenen Stelle stehen blieb: Bestand und Kosten sind nur bis dahin richtig.</summary>
    public IReadOnlySet<Guid> BlockedAssets { get; init; } = new HashSet<Guid>();
}
