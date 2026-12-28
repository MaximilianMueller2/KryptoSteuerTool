using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Analysen und Einstellungen aus der Zeit, als die KI nur Bitcoin prüfte, bleiben erhalten und gehören danach zu Bitcoin.</summary>
public sealed class AiTargetsMigrationTests : IAsyncLifetime
{
    private const string Before = "20261228200000_BitgetTwins";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    [Fact]
    public async Task Alte_Eintraege_gehoeren_zu_Bitcoin_auch_nach_dem_Weg_zurueck()
    {
        await using var db = Db();
        await db.GetService<IMigrator>().MigrateAsync(Before);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AiAnalyses" ("Id", "CreatedAtUtc", "Model", "Day", "Price", "Report") VALUES (gen_random_uuid(), now(), 'alt', '2026-12-27', 100000, '{{}}');
            INSERT INTO "AiSettings" ("Id", "Renewal", "Provider", "Posts") VALUES (1, 'Daily', 'claude', true);
            """);

        await db.GetService<IMigrator>().MigrateAsync();

        var old = await db.AiAnalyses.AsNoTracking().SingleAsync();
        (old.Kind, old.Asset, old.Model).Should().Be(("crypto", "BTC", "alt"));
        var settings = await db.AiSettings.AsNoTracking().SingleAsync();
        (settings.Kind, settings.Asset, settings.Renewal, settings.Posts).Should().Be(("crypto", "BTC", AiRenewal.Daily, true));

        db.AiSettings.Add(new() { Kind = "commodities", Asset = "gold", Renewal = AiRenewal.Stale, Provider = "gemini", Posts = false });
        db.AiAnalyses.Add(new() { Kind = "commodities", Asset = "gold", CreatedAtUtc = DateTimeOffset.UtcNow, Model = "neu", Day = new(2026, 12, 28), Price = 100, CostUsd = null, Report = "{}" });
        await db.SaveChangesAsync();
        await db.GetService<IMigrator>().MigrateAsync(Before);

        (await db.Database.SqlQueryRaw<string>("""SELECT "Model" AS "Value" FROM "AiAnalyses" """).ToListAsync()).Should().Equal(["alt"], "die frühere Version hielte Gold für Bitcoin");
        (await db.Database.SqlQueryRaw<int>("""SELECT "Id" AS "Value" FROM "AiSettings" """).ToListAsync()).Should().Equal(1);
    }
}
