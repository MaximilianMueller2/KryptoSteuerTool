using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfMarketSeriesStore(AppDbContext db, SeriesCache cache) : IMarketSeriesStore
{
    public async Task<IReadOnlyList<SeriesPoint>> LoadAsync(string series, CancellationToken cancellationToken)
    {
        if (cache.Of(series) is { } known) return known;
        var version = cache.Version(series);
        var points = await db.MarketSeries.AsNoTracking().Where(p => p.Series == series).OrderBy(p => p.Day)
            .Select(p => new SeriesPoint(p.Day, p.Value)).ToArrayAsync(cancellationToken);
        cache.Keep(series, points, version);
        return points;
    }

    public async Task PreloadAsync(IEnumerable<string> series, CancellationToken cancellationToken)
    {
        var missing = series.Distinct().Where(s => cache.Of(s) is null).ToDictionary(s => s, s => (Version: cache.Version(s), Points: new List<SeriesPoint>()));
        if (missing.Count == 0) return;
        string[] ids = [.. missing.Keys];
        var rows = db.MarketSeries.AsNoTracking().Where(p => ids.Contains(p.Series)).OrderBy(p => p.Series).ThenBy(p => p.Day).Select(p => new { p.Series, p.Day, p.Value }).AsAsyncEnumerable();
        await foreach (var r in rows.WithCancellation(cancellationToken)) missing[r.Series].Points.Add(new(r.Day, r.Value));
        foreach (var (id, found) in missing) cache.Keep(id, [.. found.Points], found.Version);
    }

    public async Task<DateOnly?> LastDayAsync(string series, CancellationToken cancellationToken) => cache.Of(series) is { } known ? known.Count == 0 ? null : known[^1].Day
        : await db.MarketSeries.Where(p => p.Series == series).MaxAsync(p => (DateOnly?)p.Day, cancellationToken);

    public async Task<IReadOnlyDictionary<string, DateOnly>> LastDaysAsync(IReadOnlyCollection<string> series, CancellationToken cancellationToken)
    {
        // Je Reihe ein Sprung ans Ende des Index; ein GROUP BY läse alle Werte.
        string[] ids = [.. series.Distinct()];
        return await db.Database.SqlQuery<LastDay>($"""SELECT s.id AS "Series", (SELECT max(m."Day") FROM "MarketSeries" m WHERE m."Series" = s.id) AS "Day" FROM unnest({ids}) AS s(id)""")
            .Where(l => l.Day != null).ToDictionaryAsync(l => l.Series, l => l.Day!.Value, cancellationToken);
    }

    private sealed record LastDay(string Series, DateOnly? Day);

    public async Task SaveAsync(string series, IReadOnlyList<SeriesPoint> points, CancellationToken cancellationToken)
    {
        if (points.Count == 0) return;
        var values = points.GroupBy(p => p.Day).ToDictionary(g => g.Key, g => g.Last().Value);
        var from = values.Keys.Min();
        var existing = await db.MarketSeries.Where(p => p.Series == series && p.Day >= from).ToDictionaryAsync(p => p.Day, cancellationToken);
        foreach (var (day, value) in values)
            if (existing.TryGetValue(day, out var point)) point.Value = value;
            else db.MarketSeries.Add(new MarketSeriesPoint { Series = series, Day = day, Value = value });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            cache.Drop(series);
            db.ChangeTracker.Clear();
        }
    }
}
