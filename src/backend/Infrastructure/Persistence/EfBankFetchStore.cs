using KryptoSteuer.Application.Banking;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

/// <summary>Arbeitet mit einem eigenen Kontext, damit ein Abruf auch dann gezählt bleibt, wenn der Rest scheitert.</summary>
public sealed class EfBankFetchStore(DbContextOptions<AppDbContext> options) : IBankFetchStore
{
    /// <summary>Beliebige feste Nummer der Sperre in PostgreSQL.</summary>
    private const long Lock = 4_120_260_124;

    public async Task<bool> TryTakeAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, bool sameFetch, CancellationToken cancellationToken)
    {
        await using var db = new AppDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Lock})", cancellationToken);
        var taken = await TakenAsync(db, keys, now, cancellationToken);
        if (taken.Values.Any(t => !BankFetchLimit.Allows(t, now, sameFetch))) return false;

        var old = now - BankFetchLimit.Window - TimeSpan.FromDays(1);
        await db.BankFetches.Where(f => f.AtUtc < old).ExecuteDeleteAsync(cancellationToken);
        db.BankFetches.AddRange(keys.Distinct().Select(k => new BankFetch { Key = k, AtUtc = now }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task ExhaustAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = new AppDbContext(options);
        db.BankFetches.AddRange(keys.Distinct().SelectMany(k => Enumerable.Range(0, BankFetchLimit.PerDay).Select(_ => new BankFetch { Key = k, AtUtc = now })));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<DateTimeOffset>>> TakenAsync(IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = new AppDbContext(options);
        return await TakenAsync(db, keys, now, cancellationToken);
    }

    private static async Task<IReadOnlyDictionary<string, IReadOnlyList<DateTimeOffset>>> TakenAsync(AppDbContext db, IReadOnlyCollection<string> keys, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now - BankFetchLimit.Window;
        var rows = await db.BankFetches.AsNoTracking().Where(f => keys.Contains(f.Key) && f.AtUtc > since).ToListAsync(cancellationToken);
        return rows.GroupBy(f => f.Key).ToDictionary(g => g.Key, IReadOnlyList<DateTimeOffset> (g) => [.. g.Select(f => f.AtUtc)]);
    }
}
