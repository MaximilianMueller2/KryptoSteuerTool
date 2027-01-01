using KryptoSteuer.Application.Market;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfSourceCheckStore(AppDbContext db) : ISourceCheckStore
{
    public async Task<IReadOnlyDictionary<string, SourceCheck>> LoadAsync(IReadOnlyDictionary<string, string> series, CancellationToken cancellationToken) =>
        (await db.SourceCheckpoints.AsNoTracking().ToListAsync(cancellationToken)).Where(c => series.TryGetValue(c.Source, out var key) && key == c.Series)
            .ToDictionary(c => c.Source, c => new SourceCheck(c.CheckedAtUtc, c.WorkedAtUtc, c.Error, c.Failures));

    public async Task SaveAsync(string source, string series, SourceCheck check, CancellationToken cancellationToken)
    {
        try
        {
            if (await db.SourceCheckpoints.SingleOrDefaultAsync(c => c.Source == source, cancellationToken) is not { } known)
                db.SourceCheckpoints.Add(new() { Source = source, Series = series, CheckedAtUtc = check.AtUtc, WorkedAtUtc = check.WorkedAtUtc, Error = check.Error, Failures = check.Failures });
            else (known.Series, known.CheckedAtUtc, known.WorkedAtUtc, known.Error, known.Failures) = (series, check.AtUtc, check.WorkedAtUtc, check.Error, check.Failures);
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}
