using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Api.Ai;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Fragen an die KI im Finanzplan: Ohne Einwilligung geht nichts hinaus. Alle Daten sind erfunden, die Dienste nachgestellt.</summary>
public sealed class MoneyAiEndpointTests : IAsyncLifetime
{
    private const string Url = "/api/finance/ai", Question = "Reicht mein Geld für eine Reise?";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeGemini _gemini = new();
    private WebApplicationFactory<Program> _app = null!;
    private HttpClient _client = null!;

    /// <summary>Antwortet auf die Modellliste sofort und auf Fragen, sobald <see cref="Gate"/> offen ist.</summary>
    private sealed class FakeGemini : HttpMessageHandler
    {
        public List<string> Sent { get; } = [];
        public TaskCompletionSource? Gate { get; set; }
        public TaskCompletionSource? ModelGate { get; set; }
        public string Answer { get; set; } = """{"answer":"Das reicht für 777 €.","steps":["Lege etwas zurück."],"missing":""}""";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                if (ModelGate is { } wait) await wait.Task;
                return Json("""{"models":[{"name":"models/gemini-flash-latest","displayName":"Flash","supportedGenerationMethods":["generateContent"]}]}""");
            }

            lock (Sent) Sent.Add(request.Content!.ReadAsStringAsync(cancellationToken).Result);
            if (Gate is { } gate) await gate.Task;
            return Json(JsonSerializer.Serialize(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = Answer } } } } },
                usageMetadata = new { promptTokenCount = 10, candidatesTokenCount = 5 }, modelVersion = "gemini-test",
            }));
        }

        private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, null, "application/json") };
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _app = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddHttpClient(GeminiAnalyst.ClientName).ConfigurePrimaryHttpMessageHandler(() => _gemini);
        }));
        _client = _app.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private async Task AddBank()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var giro = new Account { Name = "Geheimkonto", Type = AccountType.Bank, Platform = "Geheimbank", Identifier = "DE89370400440532013000" };
        db.Add(giro);
        await db.SaveChangesAsync();
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-6);
        await scope.ServiceProvider.GetRequiredService<IBankMoveStore>().AddAsync(giro.Id, [.. Enumerable.Range(0, 6).SelectMany(i => new[]
        {
            new BankMoveEntry($"g{i}", new(giro.Id, new DateOnly(start.Year, start.Month, 2).AddMonths(i), 2_345.67m, "EUR"), new("Geheim Arbeitgeber", null, "DE02120300000000202051", null, null)),
            new BankMoveEntry($"m{i}", new(giro.Id, new DateOnly(start.Year, start.Month, 3).AddMonths(i), -912.34m, "EUR"), new("Geheim Vermieter", null, null, "Miete Geheimstraße", null)),
        })], CancellationToken.None);
    }

    private Task<JsonElement> View() => _client.GetFromJsonAsync<JsonElement>(Url);
    private async Task<string> Mark() => (await _client.GetFromJsonAsync<JsonElement>(Url + "/input")).GetProperty("mark").GetString()!;
    private async Task<HttpStatusCode> Agree(object body) => (await _client.PutAsJsonAsync(Url + "/consent", body)).StatusCode;
    private async Task<HttpStatusCode> Ask(string? mark, string question = Question) => (await _client.PostAsJsonAsync(Url + "/questions", new { question, mark })).StatusCode;
    private Task SaveKey(string provider = "gemini", string key = "AIzaTestTestTestTestTest") => _client.PutAsJsonAsync($"/api/ai/{provider}/key", new { key });

    private async Task<JsonElement> Finished()
    {
        for (var i = 0; i < 200; i++)
        {
            var view = await View();
            if (!view.GetProperty("running").GetBoolean()) return view;
            await Task.Delay(50);
        }

        throw new TimeoutException();
    }

    [Fact]
    public async Task Ausgeschaltet_bis_zur_Einwilligung_auch_wenn_ein_Schluessel_da_ist()
    {
        await AddBank();
        await SaveKey();
        (await View()).GetProperty("consent").ValueKind.Should().Be(JsonValueKind.Null);
        // Ansehen geht vorher, gesendet wird dabei nichts.
        var mark = await Mark();
        (await Ask(mark)).Should().Be(HttpStatusCode.Forbidden);
        // Ohne ausdrückliches Ja, zu einem alten Text oder bei einem fremden Anbieter bleibt es aus.
        (await Agree(new { provider = "gemini", terms = MoneyAiService.Terms })).Should().Be(HttpStatusCode.BadRequest);
        (await Agree(new { provider = "gemini", terms = MoneyAiService.Terms, agreed = false })).Should().Be(HttpStatusCode.BadRequest);
        (await Agree(new { provider = "gemini", terms = 0, agreed = true })).Should().Be(HttpStatusCode.Conflict);
        (await Agree(new { provider = "andere", terms = MoneyAiService.Terms, agreed = true })).Should().Be(HttpStatusCode.BadRequest);
        (await Ask(mark)).Should().Be(HttpStatusCode.Forbidden);
        _gemini.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Mit_Einwilligung_geht_genau_der_gezeigte_Text_hinaus_und_nach_dem_Widerruf_nichts_mehr()
    {
        (await _client.GetAsync(Url + "/input")).StatusCode.Should().Be(HttpStatusCode.NoContent, "ohne Bank gibt es nichts zu senden");
        await AddBank();
        (await Agree(new { provider = "gemini", terms = MoneyAiService.Terms, agreed = true })).Should().Be(HttpStatusCode.NoContent);
        (await Ask(await Mark())).Should().Be(HttpStatusCode.BadRequest, "ohne Schlüssel geht es nicht");
        await SaveKey();
        var consent = (await View()).GetProperty("consent");
        consent.GetProperty("provider").GetString().Should().Be("gemini");
        consent.TryGetProperty("wealth", out _).Should().BeFalse("Vermögen geht nie mit");

        // Anderer Text als gezeigt; unzulässige Frage.
        (await Ask("falsch")).Should().Be(HttpStatusCode.Conflict);
        (await Ask(await Mark(), "Was ist mit DE89 3704 0044 0532 0130 00?")).Should().Be(HttpStatusCode.BadRequest);
        _gemini.Sent.Should().BeEmpty();

        _gemini.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var input = await _client.GetFromJsonAsync<JsonElement>(Url + "/input");
        (await Ask(input.GetProperty("mark").GetString())).Should().Be(HttpStatusCode.Accepted);
        (await Ask(await Mark())).Should().Be(HttpStatusCode.Conflict, "es läuft immer nur eine Frage");
        _gemini.Gate.SetResult();
        var answer = (await Finished()).GetProperty("answers").EnumerateArray().Should().ContainSingle().Subject;
        (answer.GetProperty("question").GetString(), answer.GetProperty("answer").GetString(), answer.GetProperty("model").GetString(), answer.GetProperty("sent").GetString()).Should().Be((Question, "Das reicht für 777 €.", "gemini-test", input.GetProperty("data").GetString()));
        answer.GetProperty("unproven")[0].GetString().Should().Be("777 €");

        // Kein Werkzeug, also keine Websuche mit eigenen Zahlen; nichts, was Personen, Firmen oder Konten nennt.
        using (var sent = JsonDocument.Parse(_gemini.Sent.Should().ContainSingle().Subject))
        {
            sent.RootElement.TryGetProperty("tools", out _).Should().BeFalse();
            sent.RootElement.GetProperty("store").GetBoolean().Should().BeFalse();
            var text = sent.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString();
            text.Should().Be($"{input.GetProperty("data").GetString()}\nFrage: {Question}").And.Contain("2.300 €").And.NotContain("Geheim").And.NotContain("DE89").And.NotContain("912").And.NotContain("2.345");
        }

        // Fragen und Antworten liegen nur verschlüsselt in der Datenbank. Das Leerzeichen gehört dazu: Geheimtext enthält nie eins, drei Siebenen aber manchmal zufällig.
        await using (var scope = _app.Services.CreateAsyncScope())
            foreach (var d in await scope.ServiceProvider.GetRequiredService<AppDbContext>().FinanceDocuments.AsNoTracking().ToListAsync()) d.EncryptedData.Should().NotContain("Reise").And.NotContain("777 ").And.NotContain("gemini");

        (await _client.DeleteAsync(Url + "/consent")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var after = await View();
        after.GetProperty("consent").ValueKind.Should().Be(JsonValueKind.Null);
        after.GetProperty("answers").GetArrayLength().Should().Be(1, "der Widerruf löscht nichts, was der Nutzer behalten will");
        (await Ask(await Mark())).Should().Be(HttpStatusCode.Forbidden);
        _gemini.Sent.Should().ContainSingle();
        (await _client.DeleteAsync($"{Url}/answers/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("answers").GetArrayLength().Should().Be(1);
        (await _client.DeleteAsync(Url + "/answers")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("answers").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Widerruf_zwischen_Klick_und_Senden_haelt_die_Frage_auf()
    {
        await AddBank();
        await SaveKey();
        await Agree(new { provider = "gemini", terms = MoneyAiService.Terms, agreed = true });
        var gate = _gemini.ModelGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        (await Ask(await Mark())).Should().Be(HttpStatusCode.Accepted);
        await _client.DeleteAsync(Url + "/consent");
        gate.SetResult();
        var view = await Finished();
        view.GetProperty("error").GetString().Should().Contain("Es wurde nichts gesendet");
        _gemini.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Eine_Einwilligung_fuer_den_frueheren_Anbieter_gilt_nicht_fuer_Gemini()
    {
        await AddBank();
        await SaveKey();
        await using (var scope = _app.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IFinanceStore>().UpdateAsync<MoneyAiSettings>(FinanceDocuments.AiConsent, _ => new(new("claude", MoneyAiService.Terms, DateTimeOffset.UtcNow)), CancellationToken.None);
        (await View()).GetProperty("consent").ValueKind.Should().Be(JsonValueKind.Null);
        (await Ask(await Mark())).Should().Be(HttpStatusCode.Forbidden);
        (await Agree(new { provider = "claude", terms = MoneyAiService.Terms, agreed = true })).Should().Be(HttpStatusCode.BadRequest);
        _gemini.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Unbekannte_Laeden_gehen_nur_mit_Einwilligung_und_nur_einmal_hinaus()
    {
        await AddBank();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var giro = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Accounts.SingleAsync();
            var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-9);
            await scope.ServiceProvider.GetRequiredService<IBankMoveStore>().AddAsync(giro.Id,
            [
                new("z1", new(giro.Id, day, -23.45m, "EUR"), new("Zwirbelix GmbH", null, null, "Rechnung für Erika Muster", null)), new("z2", new(giro.Id, day, -5.67m, "EUR"), new("Quastelwerk AG", null, null, null, null)),
                new("z3", new(giro.Id, day, -40m, "EUR"), new("Erika Muster", null, null, null, null)),
            ], CancellationToken.None);
        }

        var shops = await _client.GetFromJsonAsync<JsonElement>(Url + "/shops");
        shops.GetProperty("data").GetString().Should().Be("1 Quastelwerk AG\n2 Zwirbelix GmbH");
        async Task<HttpStatusCode> Sort(string? mark) => (await _client.PostAsJsonAsync(Url + "/shops", new { mark })).StatusCode;
        var mark = shops.GetProperty("mark").GetString();
        await SaveKey();
        (await Sort(mark)).Should().Be(HttpStatusCode.Forbidden);
        await Agree(new { provider = "gemini", terms = MoneyAiService.Terms, agreed = true });
        shops.GetProperty("provider").ValueKind.Should().Be(JsonValueKind.Null);
        (await _client.GetFromJsonAsync<JsonElement>(Url + "/shops")).GetProperty("provider").GetString().Should().Contain("Gemini");
        (await Sort("falsch")).Should().Be(HttpStatusCode.Conflict);
        _gemini.Sent.Should().BeEmpty();

        _gemini.Answer = """{"items":[{"n":2,"c":"Leisure"}]}""";
        (await Sort(mark)).Should().Be(HttpStatusCode.Accepted);
        for (var i = 0; i < 200 && (shops = await _client.GetFromJsonAsync<JsonElement>(Url + "/shops")).GetProperty("running").GetBoolean(); i++) await Task.Delay(50);
        (shops.GetProperty("count").GetInt32(), shops.GetProperty("error").ValueKind).Should().Be((0, JsonValueKind.Null), "auch der Laden, den die KI nicht kannte, wird nicht noch einmal gefragt");
        (await Sort(shops.GetProperty("mark").GetString())).Should().Be(HttpStatusCode.BadRequest);
        var sent = _gemini.Sent.Should().ContainSingle().Subject;
        sent.Should().Contain("Zwirbelix").And.NotContain("Erika").And.NotContain("23").And.NotContain("Geheim").And.NotContain("\"tools\"");

        async Task<JsonElement> Paid(string name) => (await _client.GetFromJsonAsync<JsonElement>("/api/finance/spending")).GetProperty("payments").EnumerateArray().Single(p => p.GetProperty("merchant").GetString() == name);
        var sorted = await Paid("Zwirbelix GmbH");
        (sorted.GetProperty("category").GetString(), sorted.GetProperty("basis").GetString()).Should().Be(("Leisure", "Ai"));
        // Was die KI nicht kennt, bleibt bei der Einschätzung der App.
        (await Paid("Quastelwerk AG")).GetProperty("basis").GetString().Should().Be("Likely");
        // Die eigene Antwort geht vor, und eine andere eigene Angabe lässt die Antworten der KI stehen.
        async Task Set(string id, string category) => (await _client.PutAsJsonAsync("/api/finance/categories", new { paymentId = id, category, all = true })).IsSuccessStatusCode.Should().BeTrue();
        await Set((await Paid("Quastelwerk AG")).GetProperty("id").GetString()!, "Pets");
        (await Paid("Zwirbelix GmbH")).GetProperty("category").GetString().Should().Be("Leisure");
        await Set(sorted.GetProperty("id").GetString()!, "Shopping");
        (await Paid("Zwirbelix GmbH")).GetProperty("category").GetString().Should().Be("Shopping");
    }
}
