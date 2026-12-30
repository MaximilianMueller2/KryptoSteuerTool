using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfReceiptStore(AppDbContext db) : IReceiptStore
{
    // Ohne die Dateien: Die Liste wird bei jedem Öffnen der Steuererklärung gelesen.
    public async Task<IReadOnlyList<StoredReceipt>> ListAsync(Guid returnId, CancellationToken cancellationToken) =>
        await db.TaxReceipts.AsNoTracking().Where(r => r.ReturnId == returnId).OrderBy(r => r.CreatedAtUtc)
            .Select(r => new StoredReceipt(r.Id, r.ContentHash, r.EncryptedData, r.CreatedAtUtc)).ToListAsync(cancellationToken);

    public Task<TaxReceipt?> GetAsync(Guid returnId, Guid id, CancellationToken cancellationToken) =>
        db.TaxReceipts.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id && r.ReturnId == returnId, cancellationToken);

    public async Task AddAsync(TaxReceipt receipt, CancellationToken cancellationToken)
    {
        db.TaxReceipts.Add(receipt);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid returnId, Guid id, CancellationToken cancellationToken) =>
        await db.TaxReceipts.Where(r => r.Id == id && r.ReturnId == returnId).ExecuteDeleteAsync(cancellationToken) > 0;
}
