using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Cockpit über HTTP und PostgreSQL: Buchungen, eigene Einträge, Kurse von Wertpapieren und Verlauf. Alle Daten sind erfunden.</summary>
public sealed class WealthEndpointTests : IAsyncLifetime
{
    private sealed class SwitchablePrices : ILivePriceSource
    {
        public bool Down { get; set; }

        public Task<LivePriceList> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Down ? LivePriceList.Empty : new LivePriceList(DateTimeOffset.UtcNow, new Dictionary<string, decimal> { ["BTC"] = 80_000m }));
    }

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly SwitchablePrices _prices = new();

    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private static async Task<JsonElement> Wealth(HttpClient client) => await client.GetFromJsonAsync<JsonElement>("/api/wealth");

    private static JsonElement Group(JsonElement view, string name) =>
        view.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("class").GetString() == name);

    private static async Task<(Guid Account, Guid Etf)> SeedAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = new Account { Name = "Broker", Type = AccountType.Broker, Platform = "TradeRepublic" };
        var (btc, etf, eur) = (new Asset { Symbol = "BTC", Class = AssetClass.Crypto }, new Asset { Symbol = "WELT", Name = "Welt-ETF", Class = AssetClass.Etf }, new Asset { Symbol = "EUR", Class = AssetClass.Fiat });
        db.AddRange(account, btc, etf, eur);
        Transaction Buy(Asset asset, decimal quantity, decimal cost) => new()
        {
            Type = TransactionType.Buy, TimestampUtc = new DateTimeOffset(2025, 3, 3, 12, 0, 0, TimeSpan.Zero), AccountId = account.Id, Source = "test", ExternalId = asset.Symbol,
            Legs = [new() { AssetId = asset.Id, Amount = quantity, Direction = LegDirection.In }, new() { AssetId = eur.Id, Amount = cost, Direction = LegDirection.Out }],
        };
        db.AddRange(Buy(btc, 0.1m, 5_000m), Buy(etf, 10m, 1_000m));
        await db.SaveChangesAsync();
        return (account.Id, etf.Id);
    }

    [Fact]
    public async Task Alle_Besitztuemer_in_einer_Summe_mit_Verlauf()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true)
            .WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<ILivePriceSource>(_prices)));
        using var client = app.CreateClient();
        var empty = await Wealth(client);
        empty.GetProperty("groups").GetArrayLength().Should().Be(0);
        empty.GetProperty("history").GetArrayLength().Should().Be(0);

        var (account, etf) = await SeedAsync(app.Services);
        var view = await Wealth(client);
        view.GetProperty("totalEur").GetDecimal().Should().Be(9_000m);
        Group(view, "Crypto").GetProperty("positions")[0].GetProperty("costEur").GetDecimal().Should().Be(5_000m);
        Group(view, "Securities").GetProperty("positions")[0].GetProperty("valuedOn").GetString().Should().Be("2025-03-03");
        view.GetProperty("cashHints")[0].GetProperty("account").GetString().Should().Be("Broker");

        // Kurs des ETF, Guthaben beim Broker und ein Kredit von Hand; die Steuerdaten bleiben davon unberührt.
        (await client.PutAsJsonAsync($"/api/wealth/quotes/{etf}", new { eurPrice = 120 })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/api/wealth/quotes/{Guid.NewGuid()}", new { eurPrice = 120 })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/wealth/possessions", new { name = "Guthaben", @class = "Cash", valueEur = 300, accountId = account })).EnsureSuccessStatusCode();
        var created = await client.PostAsJsonAsync("/api/wealth/possessions", new { name = "Kredit", @class = "Debt", valueEur = 2000 });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await client.PutAsJsonAsync($"/api/wealth/possessions/{id}", new { name = "Kredit", @class = "Debt", valueEur = 1500, valuedOn = "2026-01-01" })).EnsureSuccessStatusCode();
        view = await Wealth(client);
        view.GetProperty("totalEur").GetDecimal().Should().Be(8_000m + 1_200m + 300m - 1_500m);
        view.GetProperty("cashHints").GetArrayLength().Should().Be(0);
        var day = view.GetProperty("history").EnumerateArray().Should().ContainSingle("ein Stand je Tag").Subject;
        day.GetProperty("totalEur").GetDecimal().Should().Be(8_000m);
        day.GetProperty("byClass").GetProperty("Debt").GetDecimal().Should().Be(-1_500m);
        (await client.GetFromJsonAsync<JsonElement>("/api/overview")).GetProperty("prices").GetInt32().Should().Be(0);

        // Ohne Kurse kein falscher Einbruch im Verlauf.
        _prices.Down = true;
        view = await Wealth(client);
        view.GetProperty("problems").GetArrayLength().Should().Be(1);
        Group(view, "Crypto").GetProperty("withoutValue")[0].GetString().Should().Be("BTC");
        view.GetProperty("history")[0].GetProperty("totalEur").GetDecimal().Should().Be(8_000m);

        _prices.Down = false;
        (await client.DeleteAsync($"/api/wealth/possessions/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.DeleteAsync($"/api/wealth/possessions/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Wealth(client)).GetProperty("history")[0].GetProperty("byClass").TryGetProperty("Debt", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Ungueltige_Eintraege_werden_verstaendlich_abgelehnt()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        using var client = app.CreateClient();
        foreach (var body in new object[]
                 {
                     new { name = " ", @class = "Cash", valueEur = 1 }, new { name = "x", @class = "Cash", valueEur = -1 },
                     new { name = "x", @class = "Cash", valueEur = 1, valuedOn = "2999-01-01" }, new { name = "x", @class = "Cash", valueEur = 1, accountId = Guid.NewGuid() },
                 })
            (await client.PostAsJsonAsync("/api/wealth/possessions", body)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
