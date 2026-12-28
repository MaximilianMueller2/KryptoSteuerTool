using System.Text.Json;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfFundReportStore(AppDbContext db) : IFundReportStore
{
    public async Task<FundReport?> LoadAsync(string fund, CancellationToken cancellationToken) =>
        await db.FundReports.AsNoTracking().SingleOrDefaultAsync(r => r.Fund == fund, cancellationToken) is { } r ? new(r.Fund, r.Day, JsonSerializer.Deserialize<FundHolding[]>(r.Holdings) ?? []) : null;

    public async Task SaveAsync(FundReport report, CancellationToken cancellationToken)
    {
        var holdings = JsonSerializer.Serialize(report.Holdings);
        if (await db.FundReports.SingleOrDefaultAsync(r => r.Fund == report.Fund, cancellationToken) is { } known) (known.Day, known.Holdings) = (report.Day, holdings);
        else db.FundReports.Add(new StoredFundReport { Fund = report.Fund, Day = report.Day, Holdings = holdings });
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }
}
