using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfFinanceStore(AppDbContext db, ProtectedJson json, TimeProvider clock) : IFinanceStore
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Lassen sich die Angaben nicht entschlüsseln, zeigt die Seite die Zahlungen trotzdem, nur ohne eigene Zuordnungen.</summary>
    public async Task<T?> ReadAsync<T>(string kind, CancellationToken cancellationToken) where T : class =>
        await db.FinanceDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Kind == kind, cancellationToken) is { } found ? json.TryRead<T>(found.EncryptedData) : null;

    public async Task<T> UpdateAsync<T>(string kind, Func<T?, T> change, CancellationToken cancellationToken) where T : class
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var found = await db.FinanceDocuments.FirstOrDefaultAsync(d => d.Kind == kind, cancellationToken);
            // Hier gilt „nicht lesbar“ als Fehler; sonst überschriebe die erste Änderung alles Frühere.
            var next = change(found is null ? null : json.Read<T>(found.EncryptedData));
            if (found is null) db.FinanceDocuments.Add(new FinanceDocument { Kind = kind, EncryptedData = json.Write(next), UpdatedAtUtc = clock.GetUtcNow() });
            else (found.EncryptedData, found.UpdatedAtUtc) = (json.Write(next), clock.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            return next;
        }
        finally
        {
            Gate.Release();
        }
    }
}
