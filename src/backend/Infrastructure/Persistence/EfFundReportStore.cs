using System.Text.Json;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfFundReportStore(AppDbContext db, FundReportCache cache) : IFundReportStore
{
    public async Task<FundReport?> LoadAsync(string fund, CancellationToken cancellationToken) => (await LoadAsync([fund], cancellationToken)).SingleOrDefault();

    public async Task<IReadOnlyList<FundReport>> LoadAsync(IReadOnlyCollection<string> all, CancellationToken cancellationToken)
    {
        var missing = all.Distinct().Where(f => cache.Of(f) is null).ToDictionary(f => f, cache.Version);
        string[] ids = [.. missing.Keys];
        var loaded = ids.Length == 0 ? [] : (await db.FundReports.AsNoTracking().Where(r => ids.Contains(r.Fund)).ToListAsync(cancellationToken))
            .ToDictionary(r => r.Fund, r => new FundReport(r.Fund, r.Day, JsonSerializer.Deserialize<FundHolding[]>(r.Holdings) ?? []));
        foreach (var (id, version) in missing) cache.Keep(id, loaded.TryGetValue(id, out var report) ? [report] : [], version);
        // Wurde währenddessen gespeichert, steht der gerade geladene Stand nicht im Speicher.
        return [.. all.Distinct().SelectMany(f => cache.Of(f) ?? (loaded.TryGetValue(f, out var report) ? [report] : []))];
    }

    public async Task SaveAsync(FundReport report, CancellationToken cancellationToken)
    {
        var holdings = JsonSerializer.Serialize(report.Holdings);
        if (await db.FundReports.SingleOrDefaultAsync(r => r.Fund == report.Fund, cancellationToken) is { } known) (known.Day, known.Holdings) = (report.Day, holdings);
        else db.FundReports.Add(new StoredFundReport { Fund = report.Fund, Day = report.Day, Holdings = holdings });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            cache.Drop(report.Fund);
            db.ChangeTracker.Clear();
        }

    }
}
