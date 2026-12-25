using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfTaxReturnStore(AppDbContext db) : ITaxReturnStore
{
    public async Task<IReadOnlyList<TaxProfile>> ListProfilesAsync(CancellationToken cancellationToken) =>
        await db.TaxProfiles.AsNoTracking().OrderBy(p => p.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TaxReturn>> ListReturnsAsync(CancellationToken cancellationToken) =>
        await db.TaxReturns.AsNoTracking().ToListAsync(cancellationToken);

    public Task<TaxProfile?> GetProfileAsync(Guid id, CancellationToken cancellationToken) =>
        db.TaxProfiles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<TaxReturn?> GetReturnAsync(Guid id, CancellationToken cancellationToken) =>
        db.TaxReturns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task SaveProfileAsync(TaxProfile profile, IReadOnlyCollection<Guid>? accountIds, CancellationToken cancellationToken)
    {
        if (db.Entry(profile).State == EntityState.Detached) db.TaxProfiles.Add(profile);
        if (accountIds is not null)
        {
            var affected = await db.Accounts.Where(a => a.TaxProfileId == profile.Id || accountIds.Contains(a.Id)).ToListAsync(cancellationToken);
            foreach (var account in affected) account.TaxProfileId = accountIds.Contains(account.Id) ? profile.Id : null;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveReturnAsync(TaxReturn taxReturn, CancellationToken cancellationToken)
    {
        if (db.Entry(taxReturn).State == EntityState.Detached) db.TaxReturns.Add(taxReturn);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteProfileAsync(Guid id, CancellationToken cancellationToken) =>
        await db.TaxProfiles.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<bool> DeleteReturnAsync(Guid id, CancellationToken cancellationToken) =>
        await db.TaxReturns.Where(r => r.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
}
