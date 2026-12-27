using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfWageDocumentStore(AppDbContext db) : IWageDocumentStore
{
    // Ohne die Dateien: Die Liste wird bei jedem Öffnen der Steuererklärung gelesen.
    public async Task<IReadOnlyList<StoredWageDocument>> ListAsync(Guid profileId, CancellationToken cancellationToken) =>
        await db.WageDocuments.AsNoTracking().Where(d => d.ProfileId == profileId).OrderBy(d => d.CreatedAtUtc)
            .Select(d => new StoredWageDocument(d.Id, d.ContentHash, d.EncryptedData, d.CreatedAtUtc)).ToListAsync(cancellationToken);

    public Task<WageDocument?> GetAsync(Guid profileId, Guid id, CancellationToken cancellationToken) =>
        db.WageDocuments.FirstOrDefaultAsync(d => d.Id == id && d.ProfileId == profileId, cancellationToken);

    public async Task SaveAsync(WageDocument document, CancellationToken cancellationToken)
    {
        if (db.Entry(document).State == EntityState.Detached) db.WageDocuments.Add(document);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid profileId, Guid id, CancellationToken cancellationToken) =>
        await db.WageDocuments.Where(d => d.Id == id && d.ProfileId == profileId).ExecuteDeleteAsync(cancellationToken) > 0;
}
