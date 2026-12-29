using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfConnectionStore(AppDbContext db) : IConnectionStore
{
    /// <summary>So viele Zeilen je Konto bleiben im Protokoll.</summary>
    private const int KeptRuns = 100;

    public async Task<StoredStanding?> StandingAsync(Guid accountId, string provider, CancellationToken cancellationToken)
    {
        if (await db.AccountStandings.AsNoTracking().FirstOrDefaultAsync(s => s.AccountId == accountId && s.Provider == provider, cancellationToken) is not { } s) return null;
        // Ein Stand aus einer anderen Version der App, der sich nicht mehr lesen lässt, ist kein Fehler: Der nächste Abruf ersetzt ihn.
        try
        {
            return JsonSerializer.Deserialize<ExchangeStanding>(s.Json) is { } standing ? new(s.AtUtc, standing) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task SaveStandingAsync(Guid accountId, string provider, StoredStanding standing, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(standing.Standing);
        if (await db.AccountStandings.FindAsync([accountId], cancellationToken) is { } s) (s.Provider, s.AtUtc, s.Json) = (provider, standing.AtUtc, json);
        else db.AccountStandings.Add(new AccountStanding { AccountId = accountId, Provider = provider, AtUtc = standing.AtUtc, Json = json });
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task DeleteStandingAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.AccountStandings.Where(s => s.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);

    public async Task AddRunAsync(SyncRun run, CancellationToken cancellationToken)
    {
        if (await db.SyncRuns.Where(r => r.AccountId == run.AccountId).OrderByDescending(r => r.StartedAtUtc).FirstOrDefaultAsync(cancellationToken) is { } last && last.SameOutcome(run))
        {
            (last.LastAtUtc, last.Count) = (run.LastAtUtc, last.Count + 1);
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        db.SyncRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        var old = await db.SyncRuns.Where(r => r.AccountId == run.AccountId).OrderByDescending(r => r.StartedAtUtc).Skip(KeptRuns).Select(r => r.Id).ToListAsync(cancellationToken);
        if (old.Count > 0) await db.SyncRuns.Where(r => old.Contains(r.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SyncRun>> RunsAsync(Guid accountId, int count, CancellationToken cancellationToken) =>
        await db.SyncRuns.AsNoTracking().Where(r => r.AccountId == accountId).OrderByDescending(r => r.StartedAtUtc).Take(count).ToListAsync(cancellationToken);
}
