using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

/// <summary>
/// EF-Core-Kontext des Ledgers. Mengen sind decimal(38,18), EUR-Beträge decimal(28,8);
/// gerundet wird erst im Report.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<RawRecord> RawRecords => Set<RawRecord>();
    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();
    public DbSet<ExchangeCredential> ExchangeCredentials => Set<ExchangeCredential>();
    public DbSet<SyncState> SyncStates => Set<SyncState>();
    public DbSet<AccountStanding> AccountStandings => Set<AccountStanding>();
    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();
    public DbSet<BankMovement> BankMovements => Set<BankMovement>();
    public DbSet<BankFetch> BankFetches => Set<BankFetch>();
    public DbSet<ReviewItem> ReviewItems => Set<ReviewItem>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionLeg> TransactionLegs => Set<TransactionLeg>();
    public DbSet<TransferLink> TransferLinks => Set<TransferLink>();
    public DbSet<Price> Prices => Set<Price>();
    public DbSet<Lot> Lots => Set<Lot>();
    public DbSet<Disposal> Disposals => Set<Disposal>();
    public DbSet<TaxRun> TaxRuns => Set<TaxRun>();
    public DbSet<ReviewDecision> ReviewDecisions => Set<ReviewDecision>();
    public DbSet<SecurityDecision> SecurityDecisions => Set<SecurityDecision>();
    public DbSet<OpeningBalanceDecision> OpeningBalanceDecisions => Set<OpeningBalanceDecision>();
    public DbSet<TaxProfile> TaxProfiles => Set<TaxProfile>();
    public DbSet<TaxReturn> TaxReturns => Set<TaxReturn>();
    public DbSet<WageDocument> WageDocuments => Set<WageDocument>();
    public DbSet<TaxReceipt> TaxReceipts => Set<TaxReceipt>();
    public DbSet<MarketSeriesPoint> MarketSeries => Set<MarketSeriesPoint>();
    public DbSet<EquityDocument> EquityDocuments => Set<EquityDocument>();
    public DbSet<StoredFundReport> FundReports => Set<StoredFundReport>();
    public DbSet<SourceCheckpoint> SourceCheckpoints => Set<SourceCheckpoint>();
    public DbSet<StoredCalculation> Calculations => Set<StoredCalculation>();
    public DbSet<Possession> Possessions => Set<Possession>();
    public DbSet<WealthSnapshot> WealthSnapshots => Set<WealthSnapshot>();
    public DbSet<FinanceDocument> FinanceDocuments => Set<FinanceDocument>();
    public DbSet<ServiceSecret> ServiceSecrets => Set<ServiceSecret>();
    public DbSet<AiAnalysis> AiAnalyses => Set<AiAnalysis>();
    public DbSet<AiSettings> AiSettings => Set<AiSettings>();
    public DbSet<RiskReview> RiskReviews => Set<RiskReview>();
    public DbSet<RiskSettings> RiskSettings => Set<RiskSettings>();
    public DbSet<SocialAccount> SocialAccounts => Set<SocialAccount>();
    public DbSet<SocialPost> SocialPosts => Set<SocialPost>();
    public DbSet<SocialDay> SocialDays => Set<SocialDay>();
    public DbSet<SocialSettings> SocialSettings => Set<SocialSettings>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RawRecordGuard.EnsureUntouched(ChangeTracker);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RawRecordGuard.EnsureUntouched(ChangeTracker);
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
