using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfEquityStore(AppDbContext db) : IEquityStore
{
    private const string DayPrefix = "day:";

    private sealed record Close(string Key, string Value);

    public async Task<(DateTimeOffset AtUtc, string Json)?> LoadAsync(string key, CancellationToken cancellationToken) =>
        await db.EquityDocuments.AsNoTracking().SingleOrDefaultAsync(d => d.Key == key, cancellationToken) is { } d ? (d.AtUtc, d.Json) : null;

    public async Task SaveAsync(string key, string json, DateTimeOffset atUtc, CancellationToken cancellationToken)
    {
        if (await db.EquityDocuments.SingleOrDefaultAsync(d => d.Key == key, cancellationToken) is { } known) (known.AtUtc, known.Json) = (atUtc, json);
        else db.EquityDocuments.Add(new EquityDocument { Key = key, AtUtc = atUtc, Json = json });
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    public Task SaveDayAsync(DateOnly day, IReadOnlyDictionary<string, decimal> closes, DateTimeOffset atUtc, CancellationToken cancellationToken) =>
        SaveAsync(DayPrefix + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), JsonSerializer.Serialize(closes), atUtc, cancellationToken);

    public async Task<IReadOnlyList<SeriesPoint>> ClosesAsync(string id, CancellationToken cancellationToken)
    {
        // Nur den einen Kurs je Tag aus der Datenbank holen, nicht die Kurse aller Aktien.
        var rows = await db.Database.SqlQuery<Close>($"""SELECT "Key", "Json"->>{id} AS "Value" FROM "EquityDocuments" WHERE "Key" LIKE 'day:%' AND jsonb_exists("Json", {id}) ORDER BY "Key" """).ToListAsync(cancellationToken);
        return [.. rows.Select(r => new SeriesPoint(DateOnly.ParseExact(r.Key[DayPrefix.Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture), decimal.Parse(r.Value, NumberStyles.Float, CultureInfo.InvariantCulture)))];
    }
}
