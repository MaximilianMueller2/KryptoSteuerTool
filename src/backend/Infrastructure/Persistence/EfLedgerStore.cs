using KryptoSteuer.Application.Ledger;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfLedgerStore(AppDbContext db) : ILedgerStore
{
    public async Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LedgerRun>> GetCommittedRunsAsync(CancellationToken cancellationToken) =>
        await db.ImportRuns.AsNoTracking()
            .Where(r => r.Status == ImportRunStatus.Committed && r.CommittedAtUtc != null)
            .Select(r => new LedgerRun(r.Id, r.AccountId, r.Source, r.FileName, r.CommittedAtUtc!.Value, r.ReportJson))
            .ToListAsync(cancellationToken);

    public Task<byte[]?> GetRunContentAsync(Guid runId, CancellationToken cancellationToken) =>
        db.ImportRuns.AsNoTracking().Where(r => r.Id == runId).Select(r => r.Content).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<LedgerSourceStats>> GetSourceStatsAsync(CancellationToken cancellationToken) =>
        await db.Transactions.AsNoTracking()
            .GroupBy(t => new { t.AccountId, t.Source })
            .Select(g => new LedgerSourceStats(g.Key.AccountId, g.Key.Source, g.Count(), g.Min(t => t.TimestampUtc), g.Max(t => t.TimestampUtc)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Transaction>> GetTransactionsAsync(Guid accountId, CancellationToken cancellationToken) =>
        await db.Transactions.AsNoTracking().Include(t => t.Legs).Where(t => t.AccountId == accountId)
            .OrderBy(t => t.TimestampUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Guid>> GetRawRecordRunsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var runIds = db.ImportRuns.Where(r => r.AccountId == accountId).Select(r => r.Id);
        return await db.RawRecords.AsNoTracking().Where(r => runIds.Contains(r.ImportRunId))
            .ToDictionaryAsync(r => r.Id, r => r.ImportRunId, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> GetSyncedUntilAsync(CancellationToken cancellationToken) =>
        await db.SyncStates.AsNoTracking().GroupBy(s => s.AccountId).Select(g => new { g.Key, Until = g.Min(s => s.LastSuccessfulUntilUtc) })
            .ToDictionaryAsync(g => g.Key, g => g.Until, cancellationToken);

    public async Task<IReadOnlyList<Asset>> GetAssetsAsync(CancellationToken cancellationToken) =>
        await db.Assets.AsNoTracking().ToListAsync(cancellationToken);
}
