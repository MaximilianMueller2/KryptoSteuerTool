using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Schon doppelt übernommene Bitget-Buchungen werden einmalig bereinigt. Alle Daten sind erfunden.</summary>
public sealed class BitgetTwinsMigrationTests : IAsyncLifetime
{
    private const string Before = "20261228172548_EquityDocuments";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    [Fact]
    public async Task Die_Buchung_der_API_wird_ignoriert_und_die_Korrektur_festgehalten()
    {
        var account = new Account { Name = "Bitget", Type = AccountType.Exchange, Platform = "Bitget" };
        var usdt = new Asset { Symbol = "USDT", Class = AssetClass.Stablecoin };
        Transaction Funding(string source, string id, decimal amount, string? note = null) => new()
        {
            Type = TransactionType.FundingFee, TimestampUtc = new(2026, 11, 1, 8, 0, 0, TimeSpan.Zero), AccountId = account.Id, Source = source, ExternalId = id, Note = note,
            Legs = [new() { AssetId = usdt.Id, Amount = amount, Direction = LegDirection.In }],
        };
        var twin = Funding("bitget-api", "futures-bills:1", 0.12345678m, "Funding");
        var csv = Funding("bitget-csv", "futures:1", 0.1234567899m);
        var alone = Funding("bitget-api", "futures-bills:2", 1m);
        var spot = Funding("bitget-api", "spot-bills:3", 1m);
        await using (var db = Db())
        {
            await db.GetService<IMigrator>().MigrateAsync(Before);
            db.AddRange(account, usdt, twin, csv, alone, spot, Funding("bitget-csv", "spot:3", 1m), Funding("bitget-csv", "futures:4", 1m), Funding("bitget-api", "deposits:4", 1m));
            await db.SaveChangesAsync();
            await db.GetService<IMigrator>().MigrateAsync("20261228200000_BitgetTwins");
        }

        await using (var db = Db())
        {
            var ignored = await db.Transactions.Where(t => t.Status == TransactionStatus.Ignored).OrderBy(t => t.ExternalId).ToListAsync();
            ignored.Select(t => t.Id).Should().Equal(twin.Id, spot.Id);
            ignored[0].Note.Should().StartWith("Funding Doppelte Buchung");
            var log = await db.AuditLog.ToListAsync();
            log.Select(l => l.EntityId).Should().BeEquivalentTo([twin.Id, spot.Id]);
            log.Should().OnlyContain(l => l.EntityType == nameof(Transaction) && l.BeforeJson!.Contains("Ok"));
            await db.GetService<IMigrator>().MigrateAsync(Before);
        }

        await using (var db = Db())
        {
            (await db.Transactions.CountAsync(t => t.Status == TransactionStatus.Ignored)).Should().Be(0);
            (await db.Transactions.SingleAsync(t => t.Id == twin.Id)).Note.Should().Be("Funding");
            (await db.AuditLog.CountAsync()).Should().Be(0);
        }
    }
}
