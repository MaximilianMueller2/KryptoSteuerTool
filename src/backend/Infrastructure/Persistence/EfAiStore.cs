using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfAiStore(AppDbContext db) : IAiStore
{
    public async Task<IReadOnlyList<AiAnalysis>> ListAsync(string kind, CancellationToken cancellationToken) =>
        await db.AiAnalyses.AsNoTracking().Where(a => a.Kind == kind).OrderByDescending(a => a.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task AddAsync(AiAnalysis analysis, CancellationToken cancellationToken)
    {
        db.AiAnalyses.Add(analysis);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) => await db.AiAnalyses.Where(a => a.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public Task<AiSettings?> SettingsAsync(AiTarget target, CancellationToken cancellationToken) =>
        db.AiSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Kind == target.Kind && s.Asset == target.Id, cancellationToken);

    public async Task SaveSettingsAsync(AiSettings settings, CancellationToken cancellationToken)
    {
        if (await db.AiSettings.SingleOrDefaultAsync(s => s.Kind == settings.Kind && s.Asset == settings.Asset, cancellationToken) is { } known) db.Entry(known).CurrentValues.SetValues(settings);
        else db.AiSettings.Add(settings);
        await db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class EfServiceKeyStore(AppDbContext db) : IServiceKeyStore
{
    public async Task<IReadOnlySet<string>> NamesAsync(CancellationToken cancellationToken) => await db.ServiceSecrets.AsNoTracking().Select(s => s.Name).ToHashSetAsync(cancellationToken);

    public async Task<string?> EncryptedAsync(string name, CancellationToken cancellationToken) =>
        await db.ServiceSecrets.AsNoTracking().Where(s => s.Name == name).Select(s => s.EncryptedValue).SingleOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(string name, string? encrypted, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var existing = await db.ServiceSecrets.SingleOrDefaultAsync(s => s.Name == name, cancellationToken);
        if (encrypted is null)
        {
            if (existing is not null) db.ServiceSecrets.Remove(existing);
        }
        else if (existing is null) db.ServiceSecrets.Add(new() { Name = name, EncryptedValue = encrypted, UpdatedAtUtc = at });
        else (existing.EncryptedValue, existing.UpdatedAtUtc) = (encrypted, at);
        await db.SaveChangesAsync(cancellationToken);
    }
}
