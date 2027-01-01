using System.Security.Cryptography;
using System.Text.Json;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfBankMoveStore(AppDbContext db, ISecretProtector secrets, BankMoveBundle bundle, TimeProvider clock) : IBankMoveStore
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

    public async Task<IReadOnlyList<BankMoveEntry>> ListAsync(Guid? accountId, DateOnly from, int limit, CancellationToken cancellationToken)
    {
        var found = Of(accountId, from).OrderByDescending(m => m.BookedOn).ThenBy(m => m.Key).Take(limit);
        var moves = await found.Select(m => new { m.Id, m.Key, Move = new BankMove(m.AccountId, m.BookedOn, m.Amount, m.Currency) }).ToListAsync(cancellationToken);
        if (moves.Count == 0) return [];
        var ids = Convert.ToHexString(SHA256.HashData(moves.SelectMany(m => m.Id.ToByteArray()).ToArray()));
        var details = bundle.Of(ids) is { } kept ? Opened(kept) : null;
        if (details is null)
        {
            var closed = await found.Select(m => new { m.Id, m.EncryptedDetails }).ToDictionaryAsync(m => m.Id, m => m.EncryptedDetails, cancellationToken);
            var read = moves.Select(m => closed.TryGetValue(m.Id, out var text) ? DetailsOf(text) : null).ToArray();
            details = [.. read.Select(d => d ?? Unknown)];
            // Nur die Abfrage aller Umsätze kommt immer wieder, und nur Vollständiges darf liegen bleiben.
            if (limit == int.MaxValue && !read.Contains(null)) bundle.Keep(ids, secrets.Protect(JsonSerializer.Serialize(details)));
        }

        return [.. moves.Select((m, i) => new BankMoveEntry(m.Key, m.Move, details[i]))];
    }

    public Task<DateOnly?> LastDayAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.BankMovements.Where(m => m.AccountId == accountId).MaxAsync(m => (DateOnly?)m.BookedOn, cancellationToken);

    private IQueryable<BankMovement> Of(Guid? accountId, DateOnly from) => db.BankMovements.AsNoTracking().Where(m => m.BookedOn >= from && (accountId == null || m.AccountId == accountId));

    /// <summary>Fehlt der Schlüssel (z. B. nach einer Rücksicherung ohne ihn), zählen Betrag und Tag trotzdem.</summary>
    private static readonly BankMoveDetails Unknown = new(null, null, null, null, null);

    private BankMoveDetails? DetailsOf(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<BankMoveDetails>(secrets.Unprotect(text));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private BankMoveDetails[]? Opened(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<BankMoveDetails[]>(secrets.Unprotect(text));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
