using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Finanzplan über HTTP und PostgreSQL. Alle Daten sind erfunden.</summary>
public sealed class FinanceEndpointTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Ausgaben_mit_Kategorien_und_eigenen_Zuordnungen()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        using var client = app.CreateClient();
        (await client.GetAsync("/api/finance/spending")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/finance/plan")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var giro = new Account { Name = "Giro", Type = AccountType.Bank, Platform = "Musterbank" };
            db.Add(giro);
            await db.SaveChangesAsync();
            BankMoveEntry Move(string key, int day, decimal amount, string name) => new(key, new(giro.Id, new(2026, 3, day), amount, "EUR"), new(name, null, null, null, null));
            await scope.ServiceProvider.GetRequiredService<IBankMoveStore>().AddAsync(giro.Id,
                [Move("1", 2, 2_000m, "Arbeitgeber"), Move("2", 3, -40m, "REWE 12"), Move("3", 4, -15m, "Blumen Fantasie 1"), Move("4", 9, -25m, "Blumen Fantasie 2")], CancellationToken.None);
        }

        async Task<JsonElement> View() => await client.GetFromJsonAsync<JsonElement>("/api/finance/spending");
        static Dictionary<string, decimal> March(JsonElement view) => view.GetProperty("months")[0].GetProperty("spent").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDecimal());
        async Task<HttpStatusCode> Put(object body) => (await client.PutAsJsonAsync("/api/finance/categories", body)).StatusCode;

        var view = await View();
        March(view).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["Groceries"] = 40m, ["Unknown"] = 40m });
        view.GetProperty("months")[0].GetProperty("income").GetDecimal().Should().Be(2_000m);
        view.GetProperty("bankSince").GetString().Should().Be("2026-03-02");
        var flowers = view.GetProperty("payments").EnumerateArray().Where(p => p.GetProperty("category").GetString() == "Unknown").Select(p => p.GetProperty("id").GetString()).ToList();

        (await Put(new { paymentId = flowers[0], category = "Shopping", all = true })).Should().Be(HttpStatusCode.NoContent);
        March(await View()).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["Groceries"] = 40m, ["Shopping"] = 40m });

        // Neueste zuerst: Die Zahlung über 25 € gilt nun allein als Freizeit.
        (await Put(new { paymentId = flowers[0], category = "Leisure", all = false })).Should().Be(HttpStatusCode.NoContent);
        March(await View()).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["Groceries"] = 40m, ["Shopping"] = 15m, ["Leisure"] = 25m });

        (await Put(new { paymentId = flowers[0] })).Should().Be(HttpStatusCode.NoContent);
        March(await View()).Should().ContainKey("Unknown").WhoseValue.Should().Be(40m);

        (await Put(new { paymentId = "gibt es nicht", category = "Leisure" })).Should().Be(HttpStatusCode.NotFound);
        (await Put(new { category = "Leisure" })).Should().Be(HttpStatusCode.BadRequest);
        (await Put(new { paymentId = flowers[0], category = "Unsinn" })).Should().Be(HttpStatusCode.BadRequest);

        // Ausblenden und wieder zeigen; Unbekanntes lehnt der Server ab.
        async Task<HttpStatusCode> Dismiss(string id, bool dismissed) => (await client.PutAsJsonAsync("/api/finance/dismissed", new { id, dismissed })).StatusCode;
        async Task<IEnumerable<string?>> Hidden() => (await View()).GetProperty("dismissed").EnumerateArray().Select(d => d.GetString()).ToList();
        (await Dismiss("regular:BLUMEN", true)).Should().Be(HttpStatusCode.NoContent);
        (await Hidden()).Should().Equal("regular:BLUMEN");
        (await Dismiss("regular:BLUMEN", false)).Should().Be(HttpStatusCode.NoContent);
        (await Hidden()).Should().BeEmpty();
        (await Dismiss("anderes:x", true)).Should().Be(HttpStatusCode.BadRequest);
        view.GetProperty("regular").EnumerateArray().Should().BeEmpty();

        // Freies Geld, Reserve und Ziele.
        async Task<HttpStatusCode> Save(string path, object body) => (await client.PutAsJsonAsync("/api/finance/" + path, body)).StatusCode;
        async Task<JsonElement> Plan() => await client.GetFromJsonAsync<JsonElement>("/api/finance/plan");
        (await Plan()).GetProperty("incomeStated").GetBoolean().Should().BeFalse();
        (await Save("plan", new { income = 2_100m, reserveMonths = 4 })).Should().Be(HttpStatusCode.NoContent);
        (await Plan()).GetProperty("outlook").ValueKind.Should().Be(JsonValueKind.Null);
        (await Save("plan", new { income = -1m, reserveMonths = 4 })).Should().Be(HttpStatusCode.BadRequest);
        (await Save("goals", new { name = "Geheime Reise", target = 900m, by = "2030-05-01", saved = 100m })).Should().Be(HttpStatusCode.NoContent);
        (await Save("goals", new { name = " ", target = 900m })).Should().Be(HttpStatusCode.BadRequest);
        (await Save("goals", new { name = "Auto", target = 900m, accountId = Guid.NewGuid() })).Should().Be(HttpStatusCode.BadRequest);
        (await Save("goals", new { id = Guid.NewGuid(), name = "Auto", target = 900m })).Should().Be(HttpStatusCode.BadRequest);
        var plan = await Plan();
        plan.GetProperty("income").GetDecimal().Should().Be(2_100m);
        var goal = plan.GetProperty("goals").EnumerateArray().Should().ContainSingle().Subject.GetProperty("goal");
        var goalId = goal.GetProperty("id").GetGuid();
        (await Save("goals", new { id = goalId, name = "Geheime Reise", target = 950m, saved = 100m })).Should().Be(HttpStatusCode.NoContent);
        (await Plan()).GetProperty("goals")[0].GetProperty("missing").GetDecimal().Should().Be(850m);
        await using (var scope = app.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>().FinanceDocuments.AsNoTracking().SingleAsync(d => d.Kind == "plan")).EncryptedData.Should().NotContain("Reise").And.NotContain("2100");
        (await client.DeleteAsync($"/api/finance/goals/{goalId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Plan()).GetProperty("goals").GetArrayLength().Should().Be(0);

        await using var check = app.Services.CreateAsyncScope();
        (await check.ServiceProvider.GetRequiredService<AppDbContext>().FinanceDocuments.AsNoTracking().SingleAsync(d => d.Kind == "category-rules")).EncryptedData.Should().NotContainEquivalentOf("blumen");
    }
}
