using KryptoSteuer.Application.Ai;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfAiStore(AppDbContext db) : IAiStore
{
    private const string KeyName = "anthropic";

    public async Task<string?> EncryptedKeyAsync(CancellationToken cancellationToken) =>
        await db.ServiceSecrets.AsNoTracking().Where(s => s.Name == KeyName).Select(s => s.EncryptedValue).SingleOrDefaultAsync(cancellationToken);

    public async Task SaveKeyAsync(string? encrypted, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var existing = await db.ServiceSecrets.SingleOrDefaultAsync(s => s.Name == KeyName, cancellationToken);
        if (encrypted is null)
        {
            if (existing is not null) db.ServiceSecrets.Remove(existing);
        }
        else if (existing is null) db.ServiceSecrets.Add(new() { Name = KeyName, EncryptedValue = encrypted, UpdatedAtUtc = at });
        else (existing.EncryptedValue, existing.UpdatedAtUtc) = (encrypted, at);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AiAnalysis>> ListAsync(CancellationToken cancellationToken) =>
        await db.AiAnalyses.AsNoTracking().OrderByDescending(a => a.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task AddAsync(AiAnalysis analysis, CancellationToken cancellationToken)
    {
        db.AiAnalyses.Add(analysis);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) => await db.AiAnalyses.Where(a => a.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
}
