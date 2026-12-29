using System.Security.Cryptography;
using System.Text.Json;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfBankMoveStore(AppDbContext db, ISecretProtector secrets, TimeProvider clock) : IBankMoveStore
{
    public async Task AddAsync(Guid accountId, IReadOnlyList<BankMoveEntry> entries, CancellationToken cancellationToken)
    {
        if (entries.Count == 0) return;
        var from = entries.Min(e => e.Move.Day);
        var known = (await db.BankMovements.Where(m => m.AccountId == accountId && m.BookedOn >= from).Select(m => m.Key).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var e in entries)
            if (known.Add(e.Key))
                db.BankMovements.Add(new BankMovement
                {
                    AccountId = accountId, Key = e.Key, BookedOn = e.Move.Day, Amount = e.Move.Amount, Currency = e.Move.Currency,
                    EncryptedDetails = secrets.Protect(JsonSerializer.Serialize(e.Details)), CreatedAtUtc = clock.GetUtcNow(),
                });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BankMove>> AmountsAsync(Guid? accountId, DateOnly from, CancellationToken cancellationToken) =>
        await Of(accountId, from).OrderBy(m => m.BookedOn).Select(m => new BankMove(m.AccountId, m.BookedOn, m.Amount, m.Currency)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<BankMoveEntry>> ListAsync(Guid? accountId, DateOnly from, int limit, CancellationToken cancellationToken) =>
        (await Of(accountId, from).OrderByDescending(m => m.BookedOn).ThenBy(m => m.Key).Take(limit).ToListAsync(cancellationToken))
            .Select(m => new BankMoveEntry(m.Key, new(m.AccountId, m.BookedOn, m.Amount, m.Currency), DetailsOf(m))).ToList();

    public Task<DateOnly?> LastDayAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.BankMovements.Where(m => m.AccountId == accountId).MaxAsync(m => (DateOnly?)m.BookedOn, cancellationToken);

    private IQueryable<BankMovement> Of(Guid? accountId, DateOnly from) => db.BankMovements.AsNoTracking().Where(m => m.BookedOn >= from && (accountId == null || m.AccountId == accountId));

    private BankMoveDetails DetailsOf(BankMovement m)
    {
        // Fehlt der Schlüssel (z. B. nach einer Rücksicherung ohne ihn), zählen Betrag und Tag trotzdem.
        try
        {
            return JsonSerializer.Deserialize<BankMoveDetails>(secrets.Unprotect(m.EncryptedDetails))!;
        }
        catch (CryptographicException)
        {
            return new(null, null, null, null, null);
        }
    }
}
