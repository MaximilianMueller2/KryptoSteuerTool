using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfMarketSeriesStore(AppDbContext db) : IMarketSeriesStore
{
    public async Task<IReadOnlyList<SeriesPoint>> LoadAsync(string series, CancellationToken cancellationToken) =>
        await db.MarketSeries.AsNoTracking().Where(p => p.Series == series).OrderBy(p => p.Day)
            .Select(p => new SeriesPoint(p.Day, p.Value)).ToListAsync(cancellationToken);

    public async Task<DateOnly?> LastDayAsync(string series, CancellationToken cancellationToken) =>
        await db.MarketSeries.Where(p => p.Series == series).MaxAsync(p => (DateOnly?)p.Day, cancellationToken);

    public async Task SaveAsync(string series, IReadOnlyList<SeriesPoint> points, CancellationToken cancellationToken)
    {
        if (points.Count == 0) return;
        var values = points.GroupBy(p => p.Day).ToDictionary(g => g.Key, g => g.Last().Value);
        var from = values.Keys.Min();
        var existing = await db.MarketSeries.Where(p => p.Series == series && p.Day >= from).ToDictionaryAsync(p => p.Day, cancellationToken);
        foreach (var (day, value) in values)
            if (existing.TryGetValue(day, out var point)) point.Value = value;
            else db.MarketSeries.Add(new MarketSeriesPoint { Series = series, Day = day, Value = value });
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }
}
