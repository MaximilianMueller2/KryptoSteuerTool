using KryptoSteuer.Application.Banking;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Das Update darf die Abrufe des Tages nicht vergessen, sonst fragte die App danach noch viermal.</summary>
public sealed class BankFetchesMigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Abrufe_vor_dem_Update_zaehlen_mit()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options;
        await using var db = new AppDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20261229143818_FinanceDocuments");
        var now = DateTimeOffset.UtcNow;
        Account bank = new() { Name = "Giro", Type = AccountType.Bank, Platform = "Bank" }, exchange = new() { Name = "Börse", Type = AccountType.Exchange, Platform = "Bitget" };
        SyncRun Run(Account account, string provider, int hours, int count) =>
            new() { AccountId = account.Id, Provider = provider, StartedAtUtc = now.AddHours(-hours), LastAtUtc = now.AddHours(-hours), Count = count };
        db.AddRange(bank, exchange, Run(bank, "bank", 30, 2), Run(bank, "bank", 5, 2), Run(bank, "bank", 1, 1), Run(exchange, "bitget", 1, 9));
        await db.SaveChangesAsync();

        await db.Database.MigrateAsync();

        var key = BankFetchLimit.OfConnection(bank.Id);
        var taken = await new EfBankFetchStore(options).TakenAsync([key, BankFetchLimit.OfConnection(exchange.Id)], now, default);
        taken.Keys.Should().Equal(key);
        BankFetchLimit.Left(taken[key], now).Should().Be(1, "drei der letzten 25 Stunden zählen");
    }
}
