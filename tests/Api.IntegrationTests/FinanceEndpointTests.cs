using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Privacy;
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
    public async Task Angaben_der_Umsaetze_bleiben_nur_verschluesselt_im_Speicher_und_veralten_nie()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        await using var scope = app.Services.CreateAsyncScope();
        var (db, moves, bundle) = (scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<IBankMoveStore>(), scope.ServiceProvider.GetRequiredService<BankMoveBundle>());
        var giro = new Account { Name = "Giro", Type = AccountType.Bank, Platform = "Musterbank" };
        db.Add(giro);
        await db.SaveChangesAsync();
        Task Add(string key, int day, string name) => moves.AddAsync(giro.Id, [new(key, new(giro.Id, new(2026, 3, day), -10m, "EUR"), new(name, null, null, null, null))], CancellationToken.None);
        async Task<string> Names() => string.Join(" ", (await moves.ListAsync(null, DateOnly.MinValue, int.MaxValue, CancellationToken.None)).Select(m => m.Details.Name));
        async Task<string> Ids() => Convert.ToHexString(SHA256.HashData([.. (await db.BankMovements.OrderByDescending(m => m.BookedOn).ThenBy(m => m.Key).Select(m => m.Id).ToListAsync()).SelectMany(i => i.ToByteArray())]));

        await Add("1", 2, "Blumenladen");
        await Add("2", 3, "Kino");
        (await Names()).Should().Be("Kino Blumenladen");
        var kept = bundle.Of(await Ids());
        kept.Should().NotBeNull().And.NotContain("Blumenladen");
        // Aus dem Paket kommt dasselbe wie aus der Datenbank.
        (await Names()).Should().Be("Kino Blumenladen");

        await Add("3", 9, "Bahnhof");
        (await Names()).Should().Be("Bahnhof Kino Blumenladen");
        await db.BankMovements.Where(m => m.Key == "2").ExecuteDeleteAsync();
        (await Names()).Should().Be("Bahnhof Blumenladen");
        (await moves.ListAsync(giro.Id, DateOnly.MinValue, 1, CancellationToken.None)).Should().ContainSingle().Which.Details.Name.Should().Be("Bahnhof");

        // Ein Paket, das sich nicht öffnen lässt, darf nichts verbergen.
        bundle.Keep(await Ids(), "unlesbar");
        (await Names()).Should().Be("Bahnhof Blumenladen");

        var before = await Ids();
        bundle.Of(before).Should().NotBe("unlesbar").And.NotBeNull();
        await scope.ServiceProvider.GetRequiredService<IPersonalDataStore>().EraseAsync(CancellationToken.None);
        bundle.Of(before).Should().BeNull();
    }

    [Fact]
    public async Task Ausgaben_mit_Kategorien_und_eigenen_Zuordnungen()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        using var client = app.CreateClient();
        (await client.GetAsync("/api/finance/spending")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/finance/plan")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/finance/advice")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var giro = new Account { Name = "Giro", Type = AccountType.Bank, Platform = "Musterbank" };
            db.Add(giro);
            await db.SaveChangesAsync();
            BankMoveEntry Move(string key, int day, decimal amount, string name) => new(key, new(giro.Id, new(2026, 3, day), amount, "EUR"), new(name, null, null, null, null));
            await scope.ServiceProvider.GetRequiredService<IBankMoveStore>().AddAsync(giro.Id,
                [Move("1", 2, 2_000m, "Arbeitgeber"), Move("2", 3, -40m, "REWE 12"), Move("3", 4, -15m, "Laden Fantasie 1"), Move("4", 9, -25m, "Laden Fantasie 2")], CancellationToken.None);
        }

        async Task<JsonElement> View() => await client.GetFromJsonAsync<JsonElement>("/api/finance/spending");
        static Dictionary<string, decimal> March(JsonElement view) => view.GetProperty("months")[0].GetProperty("spent").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDecimal());
        async Task<HttpStatusCode> Put(object body) => (await client.PutAsJsonAsync("/api/finance/categories", body)).StatusCode;

        var view = await View();
        March(view).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["Groceries"] = 40m, ["Other"] = 40m });
        view.GetProperty("months")[0].GetProperty("income").GetDecimal().Should().Be(2_000m);
        view.GetProperty("bankSince").GetString().Should().Be("2026-03-02");
        var flowers = view.GetProperty("payments").EnumerateArray().Where(p => p.GetProperty("basis").GetString() == "Likely").Select(p => p.GetProperty("id").GetString()).ToList();

        (await Put(new { paymentId = flowers[0], category = "Shopping", all = true })).Should().Be(HttpStatusCode.NoContent);
        March(await View()).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["Groceries"] = 40m, ["Shopping"] = 40m });

        // Neueste zuerst: Die Zahlung über 25 € gilt nun allein als Freizeit.
        (await Put(new { paymentId = flowers[0], category = "Leisure", all = false })).Should().Be(HttpStatusCode.NoContent);
        March(await View()).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["Groceries"] = 40m, ["Shopping"] = 15m, ["Leisure"] = 25m });

        // Einmal beantwortet und benannt: gilt für den ganzen Laden; ein leerer Name nimmt ihn zurück.
        async Task<List<string?>> Names() => [.. (await View()).GetProperty("payments").EnumerateArray().Where(p => flowers.Contains(p.GetProperty("id").GetString())).Select(p => p.GetProperty("shop").GetProperty("name").GetString())];
        (await Put(new { paymentId = flowers[0], category = "Leisure", all = true, name = " Blumen fürs Grab " })).Should().Be(HttpStatusCode.NoContent);
        (await Names()).Should().Equal("Blumen fürs Grab", "Blumen fürs Grab");
        (await Put(new { paymentId = flowers[0], category = "Leisure", all = true, name = new string('x', 61) })).Should().Be(HttpStatusCode.BadRequest);
        (await Put(new { paymentId = flowers[0], category = "Leisure", all = true, name = "" })).Should().Be(HttpStatusCode.NoContent);
        (await Names()).Should().NotContain("Blumen fürs Grab");

        (await Put(new { paymentId = flowers[0] })).Should().Be(HttpStatusCode.NoContent);
        March(await View()).Should().ContainKey("Other").WhoseValue.Should().Be(40m);

        // Nur für gleiche Beträge beim selben Empfänger; „Automatisch“ nimmt auch das zurück.
        (await Put(new { paymentId = flowers[0], category = "Gifts", all = false, same = true })).Should().Be(HttpStatusCode.NoContent);
        March(await View()).Should().BeEquivalentTo(new Dictionary<string, decimal> { ["Groceries"] = 40m, ["Other"] = 15m, ["Gifts"] = 25m });
        (await Put(new { paymentId = flowers[0] })).Should().Be(HttpStatusCode.NoContent);
        March(await View())["Other"].Should().Be(40m);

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

        // Fahrplan: Angaben sind freiwillig, gespeichert und wieder zurückgenommen.
        async Task<JsonElement> Advice() => await client.GetFromJsonAsync<JsonElement>("/api/finance/advice");
        async Task<HttpStatusCode> Advise(string part, object body) => (await client.PutAsJsonAsync($"/api/finance/advice/{part}", body)).StatusCode;
        static string? Cover(JsonElement advice, string kind) => advice.GetProperty("protection").GetProperty("covers").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind).Select(c => c.GetProperty("state").GetString()).SingleOrDefault();
        var advice = await Advice();
        advice.GetProperty("checkup").GetProperty("checks").GetArrayLength().Should().Be(6);
        (Cover(advice, "Liability"), Cover(advice, "TermLife")).Should().Be(("Unknown", "Unknown"));
        (await Advise("covers", new { kind = "TermLife", has = false })).Should().Be(HttpStatusCode.NoContent);
        Cover(await Advice(), "TermLife").Should().Be("Missing");
        (await Advise("covers", new { kind = "TermLife" })).Should().Be(HttpStatusCode.NoContent);
        Cover(await Advice(), "TermLife").Should().Be("Unknown");
        (await Advise("covers", new { kind = "Unsinn", has = true })).Should().Be(HttpStatusCode.BadRequest);
        // Zur Geldanlage nimmt der Finanzplan nichts mehr an und sagt nichts.
        foreach (var gone in new[] { "life", "risk", "level", "crypto" }) (await Advise(gone, new { })).Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/finance/growth")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        // Prüftermine: Wer das Jahr erledigt, hat auch Vierteljahr und Monat gesehen; zurück geht es einzeln.
        async Task<bool[]> Due() => [.. (await Advice()).GetProperty("reviews").EnumerateArray().Select(r => r.GetProperty("due").GetBoolean())];
        (await Due()).Should().Equal(true, true, true);
        (await Advise("reviews", new { span = "Year", done = true })).Should().Be(HttpStatusCode.NoContent);
        (await Due()).Should().Equal(false, false, false);
        (await Advise("reviews", new { span = "Quarter", done = false })).Should().Be(HttpStatusCode.NoContent);
        (await Due()).Should().Equal(false, true, false);
        (await Advise("reviews", new { span = "Unsinn", done = true })).Should().Be(HttpStatusCode.BadRequest);

        // Hauptkonto: erkannt, festgelegt und wieder der App überlassen.
        async Task<HttpStatusCode> Save(string path, object body) => (await client.PutAsJsonAsync("/api/finance/" + path, body)).StatusCode;
        var main = view.GetProperty("main");
        main.GetProperty("chosen").GetBoolean().Should().BeFalse();
        (await Save("main-account", new { accountId = main.GetProperty("accountId").GetGuid() })).Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("main").GetProperty("chosen").GetBoolean().Should().BeTrue();
        (await Save("main-account", new { accountId = Guid.NewGuid() })).Should().Be(HttpStatusCode.BadRequest);
        (await Save("main-account", new { })).Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("main").GetProperty("chosen").GetBoolean().Should().BeFalse();

        // Freies Geld, Reserve und Ziele.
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
        // Gleichzeitige Anfragen teilen sich das Laden; nach jedem Speichern sehen trotzdem alle den neuen Stand.
        foreach (var income in new[] { 1_900m, 2_000m, 2_100m })
        {
            var running = Task.WhenAll(View(), Plan(), Advice());
            (await Save("plan", new { income, reserveMonths = 4 })).Should().Be(HttpStatusCode.NoContent);
            foreach (var p in await Task.WhenAll(Plan(), Plan(), Plan(), Plan())) p.GetProperty("income").GetDecimal().Should().Be(income);
            await running;
        }

        var goal = plan.GetProperty("goals").EnumerateArray().Should().ContainSingle().Subject.GetProperty("goal");
        var goalId = goal.GetProperty("id").GetGuid();
        (await Save("goals", new { id = goalId, name = "Geheime Reise", target = 950m, saved = 100m })).Should().Be(HttpStatusCode.NoContent);
        (await Plan()).GetProperty("goals")[0].GetProperty("missing").GetDecimal().Should().Be(850m);
        await using (var scope = app.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>().FinanceDocuments.AsNoTracking().SingleAsync(d => d.Kind == "plan")).EncryptedData.Should().NotContain("Reise").And.NotContain("2100");
        (await client.DeleteAsync($"/api/finance/goals/{goalId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Plan()).GetProperty("goals").GetArrayLength().Should().Be(0);
        var hints = await client.GetFromJsonAsync<JsonElement>("/api/finance/hints");
        hints.GetProperty("bank").GetBoolean().Should().BeTrue();
        (await Dismiss("short:2030-01", true)).Should().Be(HttpStatusCode.NoContent);

        // Sparrate vereinbaren und eigene Gewohnheit; anderes im Plan bleibt dabei stehen.
        async Task<JsonElement> Saving() => (await View()).GetProperty("saving");
        (await Saving()).GetProperty("percent").ValueKind.Should().Be(JsonValueKind.Null);
        (await Save("saving-rate", new { percent = 20m })).Should().Be(HttpStatusCode.NoContent);
        (await Saving()).GetProperty("limit").GetDecimal().Should().Be(1_680m);
        (await Save("saving-rate", new { eur = 300m })).Should().Be(HttpStatusCode.NoContent);
        ((await Saving()).GetProperty("percent").ValueKind, (await Saving()).GetProperty("eur").GetDecimal(), (await Plan()).GetProperty("income").GetDecimal()).Should().Be((JsonValueKind.Null, 300m, 2_100m));
        (await Save("saving-rate", new { percent = 95m })).Should().Be(HttpStatusCode.BadRequest);
        (await Save("saving-rate", new { eur = 0m })).Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/finance/habits", new { name = "Zigaretten", perMonth = 100m })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync("/api/finance/habits", new { name = " ", perMonth = 100m })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        async Task<List<JsonElement>> Own() => [.. (await client.GetFromJsonAsync<JsonElement>("/api/finance/ideas")).GetProperty("open").EnumerateArray().Where(i => i.GetProperty("kind").GetString() == "OwnHabit")];
        var own = (await Own()).Should().ContainSingle().Subject;
        own.GetProperty("amount").GetDecimal().Should().Be(1_200m);
        (await client.DeleteAsync("/api/finance/habits/" + own.GetProperty("id").GetString()!["idea:own:".Length..])).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Own()).Should().BeEmpty();

        await using var check = app.Services.CreateAsyncScope();
        (await check.ServiceProvider.GetRequiredService<AppDbContext>().FinanceDocuments.AsNoTracking().SingleAsync(d => d.Kind == "category-rules")).EncryptedData.Should().NotContainEquivalentOf("blumen");
    }

    [Fact]
    public async Task Vorschlaege_auch_ohne_Bank_annehmen_und_ausblenden()
    {
        await using var app = new ApiFactory(_postgres.GetConnectionString(), migrate: true);
        using var client = app.CreateClient();
        async Task<JsonElement> View() => await client.GetFromJsonAsync<JsonElement>("/api/finance/ideas");
        static List<string?> Ids(JsonElement view, string list) => [.. view.GetProperty(list).EnumerateArray().Select(i => i.GetProperty("id").GetString())];
        Ids(await View(), "open").Should().BeEmpty();
        var none = await client.GetFromJsonAsync<JsonElement>("/api/finance/hints");
        (none.GetProperty("bank").GetBoolean(), none.GetProperty("free").ValueKind, none.GetProperty("hints").GetArrayLength()).Should().Be((false, JsonValueKind.Null, 0));
        var (now, exchange) = (DateTimeOffset.UtcNow, new Account { Name = "Börse", Type = AccountType.Exchange, Platform = "Testbörse" });
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var eur = await db.Assets.FirstOrDefaultAsync(a => a.Symbol == "EUR") ?? db.Add(new Asset { Symbol = "EUR", Name = "Euro", Class = AssetClass.Fiat }).Entity;
            db.Add(exchange);
            db.AddRange(Enumerable.Range(1, 6).Select(i => new Transaction
            {
                Type = TransactionType.Fee, TimestampUtc = now.AddDays(-20 * i), AccountId = exchange.Id, Source = "test", ExternalId = $"f{i}", Legs = [new TransactionLeg { AssetId = eur.Id, Amount = 15m, Direction = LegDirection.Out, IsFee = true }],
            }));
            await db.SaveChangesAsync();
        }

        var id = $"idea:fees:{exchange.Id:N}";
        var idea = (await View()).GetProperty("open").EnumerateArray().Should().ContainSingle().Subject;
        (idea.GetProperty("id").GetString(), idea.GetProperty("kind").GetString(), idea.GetProperty("name").GetString(), idea.GetProperty("amount").GetDecimal(), idea.GetProperty("gain").ValueKind).Should().Be((id, "TradingFees", "Börse", 90m, JsonValueKind.Null));

        async Task<HttpStatusCode> Accept(string idea, bool accepted) => (await client.PutAsJsonAsync("/api/finance/accepted", new { id = idea, accepted })).StatusCode;
        (await client.PutAsJsonAsync("/api/finance/dismissed", new { id, dismissed = true })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Ids(await View(), "hidden").Should().Equal(id);
        (await Accept(id, true)).Should().Be(HttpStatusCode.NoContent);
        var view = await View();
        (Ids(view, "open").Count, Ids(view, "hidden").Count).Should().Be((0, 0));
        var accepted = view.GetProperty("accepted").EnumerateArray().Should().ContainSingle().Subject;
        (accepted.GetProperty("perYear").GetDecimal(), accepted.GetProperty("outcome").GetString()).Should().Be((90m, "TooEarly"));
        // Ausblenden eines anderen Hinweises lässt die Zusage stehen.
        (await client.PutAsJsonAsync("/api/finance/dismissed", new { id = "regular:X", dismissed = true })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Ids(await View(), "accepted").Should().Equal(id);
        (await Accept(id, false)).Should().Be(HttpStatusCode.NoContent);
        Ids(await View(), "open").Should().Equal(id);
        (await Accept("idea:fees:unbekannt", true)).Should().Be(HttpStatusCode.BadRequest);
        (await Accept("", true)).Should().Be(HttpStatusCode.BadRequest);
        await using var check = app.Services.CreateAsyncScope();
        (await check.ServiceProvider.GetRequiredService<AppDbContext>().FinanceDocuments.AsNoTracking().SingleAsync(d => d.Kind == "decisions")).EncryptedData.Should().NotContain("idea");
    }
}
