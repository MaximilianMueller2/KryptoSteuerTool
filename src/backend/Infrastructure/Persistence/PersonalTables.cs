using KryptoSteuer.Application.Privacy;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Infrastructure.Persistence;

/// <summary>Was in welcher Tabelle steht. Eine neue Tabelle muss hier eingetragen werden, sonst fehlte sie in Auskunft und Löschung (Test).</summary>
public static class PersonalTables
{
    /// <summary>Eigene Angaben: gehen in den Export und werden gelöscht.</summary>
    public static readonly IReadOnlyDictionary<Type, DataGroup> Own = new Dictionary<Type, DataGroup>
    {
        [typeof(Account)] = DataGroup.Accounts, [typeof(AccountStanding)] = DataGroup.Accounts, [typeof(SyncRun)] = DataGroup.Log, [typeof(SyncState)] = DataGroup.Log,
        [typeof(ImportRun)] = DataGroup.Files, [typeof(RawRecord)] = DataGroup.Files,
        [typeof(Transaction)] = DataGroup.Bookings, [typeof(TransactionLeg)] = DataGroup.Bookings, [typeof(TransferLink)] = DataGroup.Bookings, [typeof(Asset)] = DataGroup.Bookings,
        [typeof(Price)] = DataGroup.Bookings, [typeof(ReviewItem)] = DataGroup.Bookings, [typeof(ReviewDecision)] = DataGroup.Bookings, [typeof(OpeningBalanceDecision)] = DataGroup.Bookings, [typeof(SecurityDecision)] = DataGroup.Bookings,
        [typeof(BankMovement)] = DataGroup.Bank,
        [typeof(TaxProfile)] = DataGroup.Tax, [typeof(TaxReturn)] = DataGroup.Tax, [typeof(WageDocument)] = DataGroup.Tax, [typeof(TaxReceipt)] = DataGroup.Tax,
        [typeof(TaxRun)] = DataGroup.Tax, [typeof(Lot)] = DataGroup.Tax, [typeof(Disposal)] = DataGroup.Tax,
        [typeof(FinanceDocument)] = DataGroup.Finance,
        [typeof(Possession)] = DataGroup.Wealth, [typeof(WealthSnapshot)] = DataGroup.Wealth,
        [typeof(ExchangeCredential)] = DataGroup.Access, [typeof(ServiceSecret)] = DataGroup.Access,
        [typeof(AiAnalysis)] = DataGroup.Ai, [typeof(AiSettings)] = DataGroup.Ai, [typeof(RiskReview)] = DataGroup.Ai, [typeof(RiskSettings)] = DataGroup.Ai,
        [typeof(SocialAccount)] = DataGroup.Posts, [typeof(SocialPost)] = DataGroup.Posts, [typeof(SocialDay)] = DataGroup.Posts, [typeof(SocialSettings)] = DataGroup.Posts,
        [typeof(EquityDocument)] = DataGroup.Posts,
        [typeof(AuditLogEntry)] = DataGroup.Log,
    };

    /// <summary>Womit eine Gruppe gezählt wird. Teilzeilen und Einstellungen sagen niemandem etwas.</summary>
    public static readonly IReadOnlyDictionary<DataGroup, (Type[] Counted, bool Encrypted)> Shown = new Dictionary<DataGroup, (Type[], bool)>
    {
        [DataGroup.Accounts] = ([typeof(Account)], false), [DataGroup.Files] = ([typeof(ImportRun)], false), [DataGroup.Bookings] = ([typeof(Transaction)], false),
        [DataGroup.Bank] = ([typeof(BankMovement)], true), [DataGroup.Tax] = ([typeof(TaxProfile), typeof(TaxReturn), typeof(WageDocument), typeof(TaxReceipt)], true),
        [DataGroup.Finance] = ([typeof(FinanceDocument)], true), [DataGroup.Wealth] = ([typeof(Possession)], false),
        [DataGroup.Access] = ([typeof(ExchangeCredential), typeof(ServiceSecret)], true), [DataGroup.Ai] = ([typeof(AiAnalysis), typeof(RiskReview)], false),
    };

    /// <summary>Bleibt beim Löschen: öffentliche Marktdaten für alle gleich, und die Zählung der Bankabrufe ohne Namen und IBAN.</summary>
    public static readonly IReadOnlySet<Type> Kept = new HashSet<Type> { typeof(MarketSeriesPoint), typeof(StoredFundReport), typeof(SourceCheckpoint), typeof(StoredCalculation), typeof(BankFetch) };

    /// <summary>Kursreihen, deren Name verrät, was jemand besitzt.</summary>
    public static readonly IReadOnlyList<string> OwnSeries = ["quote:", "eur-day:", "usd-day:"];
}
