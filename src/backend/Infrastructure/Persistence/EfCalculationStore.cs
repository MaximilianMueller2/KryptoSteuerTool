using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfCalculationStore(AppDbContext db) : ICalculationStore
{
    public Task<string?> ReadAsync(string key, string inputs, CancellationToken cancellationToken) =>
        db.Calculations.Where(c => c.Key == key && c.Inputs == inputs).Select(c => c.Result).SingleOrDefaultAsync(cancellationToken);

    public Task SaveAsync(string key, string inputs, string result, CancellationToken cancellationToken) => db.Database.ExecuteSqlAsync(
        $"""INSERT INTO "Calculations" ("Key", "Inputs", "Result") VALUES ({key}, {inputs}, {result}) ON CONFLICT ("Key") DO UPDATE SET "Inputs" = excluded."Inputs", "Result" = excluded."Result" """, cancellationToken);
}
