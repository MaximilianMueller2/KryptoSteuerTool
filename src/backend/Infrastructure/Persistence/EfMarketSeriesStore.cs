using System.Collections.Concurrent;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfMarketSeriesStore(AppDbContext db, SeriesCache cache) : IMarketSeriesStore
{
    /// <summary>Gelesene Reihen mit dem Stand vor dem ersten Lesen.</summary>
    private readonly ConcurrentDictionary<string, int> _read = new();

    public Func<bool> Unchanged(IEnumerable<string>? series = null)
    {
        KeyValuePair<string, int>[] read = [.. series is null ? _read : series.Distinct().Select(s => KeyValuePair.Create(s, _read.TryGetValue(s, out var v) ? v : cache.Version(s)))];
        // Nur der Speicher wird festgehalten, nicht die Verbindung zur Datenbank.
        var versions = cache;
        return () => versions.Same(read);
    }

    public async Task<IReadOnlyList<SeriesPoint>> LoadAsync(string series, CancellationToken cancellationToken)
    {
        // Erst der Stand, dann die Werte: Ändert sich dazwischen etwas, wird höchstens einmal zu viel gerechnet.
        var version = cache.Version(series);
        _read.TryAdd(series, version);
        if (cache.Of(series) is { } known) return known;
        var points = await db.MarketSeries.AsNoTracking().Where(p => p.Series == series).OrderBy(p => p.Day)
            .Select(p => new SeriesPoint(p.Day, p.Value)).ToArrayAsync(cancellationToken);
        cache.Keep(series, points, version);
        return points;
    }

    public async Task PreloadAsync(IEnumerable<string> series, CancellationToken cancellationToken)
    {
        var missing = series.Distinct().Where(s => cache.Of(s) is null).ToDictionary(s => s, s => cache.Version(s));
        if (missing.Count == 0) return;
        string[] ids = [.. missing.Keys];
        // Je Reihe eine Zeile mit zwei Feldern: Einzeln wären es über eine Million Zeilen, jede mit dem Namen ihrer Reihe.
        var rows = db.Database.SqlQuery<Columns>(
            $"""
             SELECT s.id AS "Series", COALESCE(a.days, ARRAY[]::date[]) AS "Days", COALESCE(a.points, ARRAY[]::numeric[]) AS "Points"
             FROM unnest({ids}) AS s(id),
                  LATERAL (SELECT array_agg(o."Day") AS days, array_agg(o."Value") AS points FROM (SELECT m."Day", m."Value" FROM "MarketSeries" m WHERE m."Series" = s.id ORDER BY m."Day") o) a
             """).AsAsyncEnumerable();
        await foreach (var r in rows.WithCancellation(cancellationToken))
        {
            var points = new SeriesPoint[r.Days.Length];
            for (var i = 0; i < points.Length; i++) points[i] = new(r.Days[i], r.Points[i]);
            cache.Keep(r.Series, points, missing[r.Series]);
        }
    }

    private sealed record Columns(string Series, DateOnly[] Days, decimal[] Points);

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

    public async Task<bool> SaveAsync(string series, IReadOnlyList<SeriesPoint> points, CancellationToken cancellationToken)
    {
        if (points.Count == 0) return false;
        var values = points.GroupBy(p => p.Day).ToDictionary(g => g.Key, g => g.Last().Value);
        var from = values.Keys.Min();
        var existing = await db.MarketSeries.Where(p => p.Series == series && p.Day >= from).ToDictionaryAsync(p => p.Day, cancellationToken);
        var changed = false;
        foreach (var (day, value) in values)
        {
            if (existing.TryGetValue(day, out var point))
            {
                if (point.Value == value) continue;
                point.Value = value;
            }
            else db.MarketSeries.Add(new MarketSeriesPoint { Series = series, Day = day, Value = value });
            changed = true;
        }

        // Meist kommt derselbe Stand noch einmal; dann bleibt die Reihe im Speicher.
        if (!changed)
        {
            db.ChangeTracker.Clear();
            return false;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        finally
        {
            cache.Drop(series);
            db.ChangeTracker.Clear();
        }
    }
}
