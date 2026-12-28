using KryptoSteuer.Application.Risk;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfRiskStore(AppDbContext db) : IRiskStore
{
    public async Task<IReadOnlyList<RiskReview>> ListAsync(CancellationToken cancellationToken) => await db.RiskReviews.AsNoTracking().OrderByDescending(r => r.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task AddAsync(RiskReview review, CancellationToken cancellationToken)
    {
        db.RiskReviews.Add(review);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) => await db.RiskReviews.Where(r => r.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public Task<RiskSettings?> SettingsAsync(CancellationToken cancellationToken) => db.RiskSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken);

    public async Task SaveSettingsAsync(RiskSettings settings, CancellationToken cancellationToken)
    {
        if (await db.RiskSettings.SingleOrDefaultAsync(cancellationToken) is { } known) db.Entry(known).CurrentValues.SetValues(settings);
        else db.RiskSettings.Add(settings);
        await db.SaveChangesAsync(cancellationToken);
    }
}
