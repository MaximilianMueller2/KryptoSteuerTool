using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KryptoSteuer.Infrastructure.Persistence.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Platform).HasMaxLength(100).IsRequired();
        b.Property(x => x.Country).HasMaxLength(2);
        b.Property(x => x.SubAccount).HasMaxLength(100);
        b.Property(x => x.Identifier).HasMaxLength(300);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        // Ein gelöschtes Profil löst nur die Zuordnung; Konten und Buchungen bleiben.
        b.HasOne<TaxProfile>().WithMany().HasForeignKey(x => x.TaxProfileId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Symbol).HasMaxLength(50).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.Isin).HasMaxLength(12);
        b.Property(x => x.ContractAddress).HasMaxLength(200);
        b.Property(x => x.Chain).HasMaxLength(50);
        b.Property(x => x.Class).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Symbol);
    }
}

internal sealed class RawRecordConfiguration : IEntityTypeConfiguration<RawRecord>
{
    public void Configure(EntityTypeBuilder<RawRecord> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Source).HasMaxLength(50).IsRequired();
        b.Property(x => x.ExternalId).HasMaxLength(200);
        b.Property(x => x.Payload).IsRequired();
        b.Property(x => x.FileHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        b.Ignore(x => x.DedupKey);
        b.HasIndex(x => x.ImportRunId);
        // Idempotenz: (Quelle, externe ID) eindeutig, solange es eine externe ID gibt.
        b.HasIndex(x => new { x.Source, x.ExternalId }).IsUnique().HasFilter("\"ExternalId\" IS NOT NULL");
        b.HasIndex(x => new { x.Source, x.ContentHash }).IsUnique().HasFilter("\"ExternalId\" IS NULL");
    }
}

internal sealed class ImportRunConfiguration : IEntityTypeConfiguration<ImportRun>
{
    public void Configure(EntityTypeBuilder<ImportRun> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Source).HasMaxLength(50).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.FileHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Content).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ReportJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.OptionsJson).HasColumnType("jsonb");
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.FileHash);
    }
}

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Source).HasMaxLength(50).IsRequired();
        b.Property(x => x.ExternalId).HasMaxLength(200);
        b.Property(x => x.ContentHash).HasMaxLength(64);
        b.Property(x => x.RawRecordIds).HasColumnType("uuid[]");
        b.Ignore(x => x.DedupKey);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Legs).WithOne().HasForeignKey(l => l.TransactionId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AccountId, x.TimestampUtc });
        b.HasIndex(x => new { x.Source, x.ExternalId }).IsUnique().HasFilter("\"ExternalId\" IS NOT NULL");
        b.HasIndex(x => new { x.Source, x.ContentHash }).IsUnique()
            .HasFilter("\"ExternalId\" IS NULL AND \"ContentHash\" IS NOT NULL");
    }
}

internal sealed class TransactionLegConfiguration : IEntityTypeConfiguration<TransactionLeg>
{
    public void Configure(EntityTypeBuilder<TransactionLeg> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(38, 18);
        b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_transaction_leg_amount_positive", "\"Amount\" > 0"));
    }
}

internal sealed class TransferLinkConfiguration : IEntityTypeConfiguration<TransferLink>
{
    public void Configure(EntityTypeBuilder<TransferLink> b)
    {
        b.HasKey(x => x.Id);
        b.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransferOutTransactionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransferInTransactionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TransferOutTransactionId).IsUnique();
        b.HasIndex(x => x.TransferInTransactionId).IsUnique();
    }
}

internal sealed class PriceConfiguration : IEntityTypeConfiguration<Price>
{
    public void Configure(EntityTypeBuilder<Price> b)
    {
        b.HasKey(x => x.Id);
        // Kurse kleiner Coins (z. B. SHIB) brauchen mehr Nachkommastellen als EUR-Beträge.
        b.Property(x => x.EurPrice).HasPrecision(38, 18);
        b.Property(x => x.Source).HasMaxLength(300).IsRequired();
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AssetId, x.TimestampUtc, x.Source }).IsUnique();
    }
}

internal sealed class LotConfiguration : IEntityTypeConfiguration<Lot>
{
    public void Configure(EntityTypeBuilder<Lot> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(38, 18);
        b.Property(x => x.RemainingAmount).HasPrecision(38, 18);
        b.Property(x => x.CostEur).HasPrecision(28, 8);
        b.Property(x => x.Regime).HasConversion<string>().HasMaxLength(10);
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Transaction>().WithMany().HasForeignKey(x => x.SourceTransactionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AccountId, x.AssetId, x.AcquiredAtUtc });
    }
}

internal sealed class DisposalConfiguration : IEntityTypeConfiguration<Disposal>
{
    public void Configure(EntityTypeBuilder<Disposal> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(38, 18);
        b.Property(x => x.ProceedsEur).HasPrecision(28, 8);
        b.Property(x => x.CostEur).HasPrecision(28, 8);
        b.Property(x => x.FeeShareEur).HasPrecision(28, 8);
        b.Property(x => x.GainEur).HasPrecision(28, 8);
        b.Property(x => x.RuleSetVersion).HasMaxLength(50).IsRequired();
        b.HasOne<TaxRun>().WithMany().HasForeignKey(x => x.TaxRunId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Lot>().WithMany().HasForeignKey(x => x.LotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TaxRunConfiguration : IEntityTypeConfiguration<TaxRun>
{
    public void Configure(EntityTypeBuilder<TaxRun> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.RuleSetVersion).HasMaxLength(50).IsRequired();
        b.Property(x => x.ParametersJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.InputHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ResultSnapshotJson).HasColumnType("jsonb");
        b.HasIndex(x => new { x.TaxYear, x.InputHash });
    }
}

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> b)
    {
        b.ToTable("AuditLog");
        b.HasKey(x => x.Id);
        b.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        b.Property(x => x.BeforeJson).HasColumnType("jsonb");
        b.Property(x => x.AfterJson).HasColumnType("jsonb");
        b.Property(x => x.Reason).IsRequired();
        b.HasIndex(x => new { x.EntityType, x.EntityId });
    }
}

internal sealed class ExchangeCredentialConfiguration : IEntityTypeConfiguration<ExchangeCredential>
{
    public void Configure(EntityTypeBuilder<ExchangeCredential> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Provider).HasMaxLength(50).IsRequired();
        b.Property(x => x.EncryptedApiKey).IsRequired();
        b.Property(x => x.EncryptedSecret).IsRequired();
        b.Property(x => x.EncryptedPassphrase).IsRequired();
        b.Property(x => x.AccountType).HasMaxLength(20);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AccountId, x.Provider }).IsUnique();
    }
}

internal sealed class SyncStateConfiguration : IEntityTypeConfiguration<SyncState>
{
    public void Configure(EntityTypeBuilder<SyncState> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Endpoint).HasMaxLength(50).IsRequired();
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AccountId, x.Endpoint }).IsUnique();
    }
}

internal sealed class AccountStandingConfiguration : IEntityTypeConfiguration<AccountStanding>
{
    public void Configure(EntityTypeBuilder<AccountStanding> b)
    {
        b.HasKey(x => x.AccountId);
        b.Property(x => x.Provider).HasMaxLength(50).IsRequired();
        b.HasOne<Account>().WithOne().HasForeignKey<AccountStanding>(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SyncRunConfiguration : IEntityTypeConfiguration<SyncRun>
{
    public void Configure(EntityTypeBuilder<SyncRun> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Provider).HasMaxLength(50).IsRequired();
        b.Property(x => x.Problem).HasMaxLength(500);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AccountId, x.StartedAtUtc });
    }
}

internal sealed class BankMovementConfiguration : IEntityTypeConfiguration<BankMovement>
{
    public void Configure(EntityTypeBuilder<BankMovement> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Key).HasMaxLength(64).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
        b.Property(x => x.EncryptedDetails).IsRequired();
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AccountId, x.Key }).IsUnique();
        b.HasIndex(x => new { x.AccountId, x.BookedOn });
    }
}

internal sealed class BankFetchConfiguration : IEntityTypeConfiguration<BankFetch>
{
    public void Configure(EntityTypeBuilder<BankFetch> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Key).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.Key, x.AtUtc });
    }
}

internal sealed class FinanceDocumentConfiguration : IEntityTypeConfiguration<FinanceDocument>
{
    public void Configure(EntityTypeBuilder<FinanceDocument> b)
    {
        b.HasKey(x => x.Kind);
        b.Property(x => x.Kind).HasMaxLength(50);
        b.Property(x => x.EncryptedData).IsRequired();
    }
}

internal sealed class ReviewItemConfiguration : IEntityTypeConfiguration<ReviewItem>
{
    public void Configure(EntityTypeBuilder<ReviewItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Reason).IsRequired();
        b.Property(x => x.DetailsJson).HasColumnType("jsonb");
        b.HasIndex(x => new { x.Status, x.Kind });
        b.HasIndex(x => new { x.AccountId, x.AssetId });
    }
}

internal sealed class ReviewDecisionConfiguration : IEntityTypeConfiguration<ReviewDecision>
{
    public void Configure(EntityTypeBuilder<ReviewDecision> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        b.HasOne<Transaction>().WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.TargetAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TransactionId).IsUnique();
    }
}

internal sealed class OpeningBalanceDecisionConfiguration : IEntityTypeConfiguration<OpeningBalanceDecision>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceDecision> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasPrecision(38, 18);
        b.Property(x => x.CostEur).HasPrecision(28, 8);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AccountId, x.AssetId, x.HeldAtUtc }).IsUnique();
    }
}

internal sealed class SecurityDecisionConfiguration : IEntityTypeConfiguration<SecurityDecision>
{
    public void Configure(EntityTypeBuilder<SecurityDecision> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Subject).HasMaxLength(120);
        b.HasIndex(x => x.Subject).IsUnique();
    }
}

internal sealed class TaxProfileConfiguration : IEntityTypeConfiguration<TaxProfile>
{
    public void Configure(EntityTypeBuilder<TaxProfile> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        b.Property(x => x.EncryptedData).IsRequired();
    }
}

internal sealed class TaxReturnConfiguration : IEntityTypeConfiguration<TaxReturn>
{
    public void Configure(EntityTypeBuilder<TaxReturn> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.EncryptedInputs).IsRequired();
        b.HasOne<TaxProfile>().WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.ProfileId, x.TaxYear }).IsUnique();
    }
}

internal sealed class WageDocumentConfiguration : IEntityTypeConfiguration<WageDocument>
{
    public void Configure(EntityTypeBuilder<WageDocument> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.EncryptedFile).IsRequired();
        b.Property(x => x.EncryptedData).IsRequired();
        b.HasOne<TaxProfile>().WithMany().HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.ProfileId, x.ContentHash }).IsUnique();
    }
}

internal sealed class TaxReceiptConfiguration : IEntityTypeConfiguration<TaxReceipt>
{
    public void Configure(EntityTypeBuilder<TaxReceipt> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.EncryptedFile).IsRequired();
        b.Property(x => x.EncryptedData).IsRequired();
        b.HasOne<TaxReturn>().WithMany().HasForeignKey(x => x.ReturnId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.ReturnId);
    }
}

internal sealed class MarketSeriesPointConfiguration : IEntityTypeConfiguration<MarketSeriesPoint>
{
    public void Configure(EntityTypeBuilder<MarketSeriesPoint> b)
    {
        b.ToTable("MarketSeries");
        b.HasKey(x => new { x.Series, x.Day });
        b.Property(x => x.Series).HasMaxLength(40);
        // Zwölf Stellen, weil manche Coins Bruchteile eines Tausendstelcents kosten.
        b.Property(x => x.Value).HasPrecision(28, 12);
    }
}

internal sealed class StoredFundReportConfiguration : IEntityTypeConfiguration<StoredFundReport>
{
    public void Configure(EntityTypeBuilder<StoredFundReport> b)
    {
        b.ToTable("FundReports");
        b.HasKey(x => x.Fund);
        b.Property(x => x.Fund).HasMaxLength(40);
        b.Property(x => x.Holdings).IsRequired();
    }
}

internal sealed class SourceCheckpointConfiguration : IEntityTypeConfiguration<SourceCheckpoint>
{
    public void Configure(EntityTypeBuilder<SourceCheckpoint> b)
    {
        b.ToTable("SourceCheckpoints");
        b.HasKey(x => x.Source);
        b.Property(x => x.Source).HasMaxLength(60);
        b.Property(x => x.Series).HasMaxLength(16);
        b.Property(x => x.Error).HasMaxLength(100);
    }
}

internal sealed class StoredCalculationConfiguration : IEntityTypeConfiguration<StoredCalculation>
{
    public void Configure(EntityTypeBuilder<StoredCalculation> b)
    {
        b.ToTable("Calculations");
        b.HasKey(x => x.Key);
        b.Property(x => x.Key).HasMaxLength(40);
        b.Property(x => x.Inputs).HasMaxLength(64);
    }
}

internal sealed class EquityDocumentConfiguration : IEntityTypeConfiguration<EquityDocument>
{
    public void Configure(EntityTypeBuilder<EquityDocument> b)
    {
        b.ToTable("EquityDocuments");
        b.HasKey(x => x.Key);
        b.Property(x => x.Key).HasMaxLength(60);
        b.Property(x => x.Json).HasColumnType("jsonb").IsRequired();
    }
}

internal sealed class PossessionConfiguration : IEntityTypeConfiguration<Possession>
{
    public void Configure(EntityTypeBuilder<Possession> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Class).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ValueEur).HasPrecision(28, 8);
        b.Property(x => x.Metal).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Unit).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Weight).HasPrecision(18, 6);
        b.Property(x => x.Fineness).HasPrecision(6, 2);
        b.Property(x => x.LoanRate).HasPrecision(6, 4);
        b.Property(x => x.LoanPayment).HasPrecision(18, 2);
        // Ein gelöschtes Konto löst nur die Zuordnung; der Eintrag bleibt.
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class WealthSnapshotConfiguration : IEntityTypeConfiguration<WealthSnapshot>
{
    public void Configure(EntityTypeBuilder<WealthSnapshot> b)
    {
        b.HasKey(x => new { x.Day, x.Class });
        b.Property(x => x.Class).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ValueEur).HasPrecision(28, 8);
    }
}

internal sealed class ServiceSecretConfiguration : IEntityTypeConfiguration<ServiceSecret>
{
    public void Configure(EntityTypeBuilder<ServiceSecret> b)
    {
        b.HasKey(x => x.Name);
        b.Property(x => x.Name).HasMaxLength(50);
        b.Property(x => x.EncryptedValue).IsRequired();
    }
}

internal sealed class AiAnalysisConfiguration : IEntityTypeConfiguration<AiAnalysis>
{
    public void Configure(EntityTypeBuilder<AiAnalysis> b)
    {
        b.Property(x => x.Kind).HasMaxLength(20);
        b.Property(x => x.Asset).HasMaxLength(30);
        b.Property(x => x.Model).HasMaxLength(100);
        b.Property(x => x.CostUsd).HasPrecision(12, 6);
        b.HasIndex(x => x.CreatedAtUtc);
    }
}

internal sealed class AiSettingsConfiguration : IEntityTypeConfiguration<AiSettings>
{
    public void Configure(EntityTypeBuilder<AiSettings> b)
    {
        b.HasKey(x => new { x.Kind, x.Asset });
        b.Property(x => x.Kind).HasMaxLength(20);
        b.Property(x => x.Asset).HasMaxLength(30);
        b.Property(x => x.Renewal).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Provider).HasMaxLength(20);
        b.Property(x => x.Model).HasMaxLength(100);
    }
}

internal sealed class RiskReviewConfiguration : IEntityTypeConfiguration<RiskReview>
{
    public void Configure(EntityTypeBuilder<RiskReview> b)
    {
        b.Property(x => x.Provider).HasMaxLength(20);
        b.Property(x => x.Model).HasMaxLength(100);
        b.Property(x => x.CostUsd).HasPrecision(12, 6);
        b.HasIndex(x => x.CreatedAtUtc);
    }
}

internal sealed class RiskSettingsConfiguration : IEntityTypeConfiguration<RiskSettings>
{
    public void Configure(EntityTypeBuilder<RiskSettings> b)
    {
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Provider).HasMaxLength(20);
        b.Property(x => x.Model).HasMaxLength(100);
    }
}

internal sealed class SocialAccountConfiguration : IEntityTypeConfiguration<SocialAccount>
{
    public void Configure(EntityTypeBuilder<SocialAccount> b)
    {
        b.Property(x => x.Platform).HasConversion<string>().HasMaxLength(20).HasDefaultValue(SocialPlatform.X);
        b.Property(x => x.Handle).HasMaxLength(32);
        b.Property(x => x.UserId).HasMaxLength(32);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.LastPostId).HasMaxLength(64);
        b.Property(x => x.Error).HasMaxLength(200);
        b.HasIndex(x => new { x.Platform, x.Handle }).IsUnique();
    }
}

internal sealed class SocialPostConfiguration : IEntityTypeConfiguration<SocialPost>
{
    public void Configure(EntityTypeBuilder<SocialPost> b)
    {
        b.Property(x => x.Id).HasMaxLength(64);
        b.Property(x => x.Url).HasMaxLength(500);
        b.HasIndex(x => x.AtUtc);
        b.HasOne<SocialAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SocialDayConfiguration : IEntityTypeConfiguration<SocialDay>
{
    public void Configure(EntityTypeBuilder<SocialDay> b) => b.HasKey(x => x.Day);
}

internal sealed class SocialSettingsConfiguration : IEntityTypeConfiguration<SocialSettings>
{
    public void Configure(EntityTypeBuilder<SocialSettings> b) => b.Property(x => x.Id).ValueGeneratedNever();
}
