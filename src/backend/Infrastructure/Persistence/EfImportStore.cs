using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfImportStore(AppDbContext db) : IImportStore, IAccountRepository
{
    public Task<bool> AccountExistsAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.Accounts.AnyAsync(a => a.Id == accountId, cancellationToken);

    public async Task<IReadOnlyList<Asset>> GetAssetsAsync(CancellationToken cancellationToken) =>
        await db.Assets.AsNoTracking().ToListAsync(cancellationToken);

    public Task<ImportRun?> GetRunAsync(Guid id, CancellationToken cancellationToken) =>
        db.ImportRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task AddRunAsync(ImportRun run, CancellationToken cancellationToken)
    {
        db.ImportRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> CommittedSinceAsync(Guid accountId, string source, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.ImportRuns.AnyAsync(r => r.AccountId == accountId && r.Source == source && r.Status == ImportRunStatus.Committed && r.CommittedAtUtc >= since, cancellationToken);

    public async Task DeleteRunAsync(ImportRun run, CancellationToken cancellationToken)
    {
        db.ImportRuns.Remove(run);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlySet<string>> FindExistingDedupKeysAsync(
        string source, IReadOnlyCollection<RawRecord> candidates, CancellationToken cancellationToken)
    {
        var externalIds = candidates.Where(c => c.ExternalId != null).Select(c => c.ExternalId!).Distinct().ToList();
        var hashes = candidates.Where(c => c.ExternalId == null).Select(c => c.ContentHash).Distinct().ToList();

        var existing = await db.RawRecords.AsNoTracking()
            .Where(r => r.Source == source
                && ((r.ExternalId != null && externalIds.Contains(r.ExternalId))
                    || (r.ExternalId == null && hashes.Contains(r.ContentHash))))
            .Select(r => new { r.ExternalId, r.ContentHash })
            .ToListAsync(cancellationToken);

        return existing
            .Select(r => IdempotencyKey.FromHash(source, r.ExternalId, r.ContentHash))
            .ToHashSet();
    }

    public async Task<IReadOnlySet<string>> FindExistingIdsAsync(string source, IReadOnlyCollection<string> externalIds, CancellationToken cancellationToken) =>
        await db.RawRecords.AsNoTracking().Where(r => r.Source == source && r.ExternalId != null && externalIds.Contains(r.ExternalId))
            .Select(r => r.ExternalId!).ToHashSetAsync(cancellationToken);

    public async Task<IReadOnlyList<(DateTimeOffset TimestampUtc, string Fingerprint)>> FindOtherSourceFingerprintsAsync(
        Guid accountId, string excludeSource, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var existing = await db.Transactions.AsNoTracking().Include(t => t.Legs)
            .Where(t => t.AccountId == accountId && t.Source != excludeSource && t.TimestampUtc >= from && t.TimestampUtc <= to)
            .ToListAsync(cancellationToken);
        return existing.Select(t => (t.TimestampUtc, t.Fingerprint())).ToList();
    }

    public async Task CommitAsync(
        ImportRun run,
        IReadOnlyCollection<Asset> newAssets,
        IReadOnlyCollection<RawRecord> rawRecords,
        IReadOnlyCollection<Transaction> transactions,
        CancellationToken cancellationToken)
    {
        // Eine Transaktion: entweder wird alles festgeschrieben oder nichts.
        db.Assets.AddRange(newAssets);
        db.RawRecords.AddRange(rawRecords);
        db.Transactions.AddRange(transactions);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddAsync(Account account, CancellationToken cancellationToken)
    {
        db.Accounts.Add(account);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Account account, CancellationToken cancellationToken)
    {
        db.Accounts.Update(account);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().OrderBy(a => a.Name).ToListAsync(cancellationToken);

    public async Task<AccountDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (account is null) return AccountDeleteResult.NotFound;
        if (await db.Transactions.AnyAsync(t => t.AccountId == id, cancellationToken)) return AccountDeleteResult.HasTransactions;
        if (await db.ImportRuns.AnyAsync(r => r.AccountId == id, cancellationToken)) return AccountDeleteResult.HasImports;
        if (await db.ReviewDecisions.AnyAsync(d => d.TargetAccountId == id, cancellationToken)) return AccountDeleteResult.UsedAsTransferTarget;

        // Zugangsdaten und Sync-Zustand hängen per Cascade am Konto.
        db.Accounts.Remove(account);
        await db.SaveChangesAsync(cancellationToken);
        return AccountDeleteResult.Deleted;
    }
}
