using System.Globalization;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfWealthStore(AppDbContext db, SeriesCache cache) : IWealthStore
{
    /// <summary>Eigene Kurse liegen als Marktreihe je Wertpapier, nicht in den Kursen der Steuerberechnung.</summary>
    private const string QuotePrefix = "quote:";

    public async Task<IReadOnlyList<Possession>> ListAsync(CancellationToken cancellationToken) =>
        await db.Possessions.AsNoTracking().OrderBy(p => p.Name).ToListAsync(cancellationToken);

    public async Task SaveAsync(Possession possession, CancellationToken cancellationToken)
    {
        if (await db.Possessions.FindAsync([possession.Id], cancellationToken) is { } existing) db.Entry(existing).CurrentValues.SetValues(possession);
        else db.Possessions.Add(possession);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Possessions.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<IReadOnlyList<WealthSnapshot>> SnapshotsAsync(CancellationToken cancellationToken) =>
        await db.WealthSnapshots.AsNoTracking().OrderBy(s => s.Day).ToListAsync(cancellationToken);

    public async Task SaveSnapshotAsync(DateOnly day, IReadOnlyDictionary<WealthClass, decimal> values, CancellationToken cancellationToken)
    {
        // Upsert statt Löschen und Einfügen: Zwei gleichzeitige Aufrufe (zwei Fenster, Hintergrundjob) dürfen sich nicht stören.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var classes = values.Keys.ToList();
        await db.WealthSnapshots.Where(s => s.Day == day && !classes.Contains(s.Class)).ExecuteDeleteAsync(cancellationToken);
        foreach (var (wealthClass, value) in values.OrderBy(v => v.Key))
            await db.Database.ExecuteSqlAsync(
                $"""
                 INSERT INTO "WealthSnapshots" ("Day", "Class", "ValueEur") VALUES ({day}, {wealthClass.ToString()}, {value})
                 ON CONFLICT ("Day", "Class") DO UPDATE SET "ValueEur" = EXCLUDED."ValueEur"
                 """, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Quote>>> QuotesAsync(CancellationToken cancellationToken) =>
        (await db.MarketSeries.AsNoTracking().Where(p => p.Series.StartsWith(QuotePrefix)).ToListAsync(cancellationToken))
            .GroupBy(p => p.Series).ToDictionary(
                g => Guid.ParseExact(g.Key[QuotePrefix.Length..], "N"), g => (IReadOnlyList<Quote>)g.OrderBy(p => p.Day).Select(p => new Quote(p.Value, p.Day)).ToList());

    public Task SaveQuoteAsync(Guid assetId, Quote quote, CancellationToken cancellationToken) =>
        new EfMarketSeriesStore(db, cache).SaveAsync(QuotePrefix + assetId.ToString("N", CultureInfo.InvariantCulture), [new(quote.Day, quote.EurPrice)], cancellationToken);
}
