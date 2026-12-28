using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Black-Swan-Barometer: Rechnung aus gespeicherten Reihen und Prüfung durch Gemini mit nachgestellter Antwort.</summary>
public sealed class RiskEndpointTests : IAsyncLifetime
{
    private static readonly DateOnly Month = new(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1), First = new(1957, 1, 1);
    private static readonly int Count = (Month.Year - 1957) * 12 + Month.Month;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeGemini _gemini = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class FakeGemini : HttpMessageHandler
    {
        public string Report { get; set; } = "";
        public List<string> Asked { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
                return Json("""{"models":[{"name":"models/gemini-flash-latest","displayName":"Flash","supportedGenerationMethods":["generateContent"]}]}""");
            Asked.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return Json(JsonSerializer.Serialize(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = Report } } }, groundingMetadata = new { groundingChunks = new[] { new { web = new { uri = "https://a.example/1", title = "Quelle" } } } } } },
                usageMetadata = new { promptTokenCount = 10, candidatesTokenCount = 5 }, modelVersion = "gemini-test",
            }));
        }

        private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, null, "application/json") };
    }

    private sealed class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new HttpRequestException("offline");
    }

    private static string Review(int probability) => JsonSerializer.Serialize(new
    {
        summary = "Angespannt.", probability, reason = "Drohungen.", against = "Gewinne wachsen.",
        scenarios = RiskPrompt.Topics.Select(t => new { topic = t.Id, probability = 20, crash = 10, trend = "rising", text = "Stand", threat = "Frist", sign = "Zeichen", url = "https://a.example/1" }),
        dates = Array.Empty<object>(),
    });

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddHttpClient(GeminiAnalyst.ClientName).ConfigurePrimaryHttpMessageHandler(() => _gemini);
            foreach (var name in KryptoSteuer.Api.Bitcoin.BitcoinSourceExtensions.ClientNames.Concat(KryptoSteuer.Api.Market.MarketSourceExtensions.ClientNames))
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new Offline());
        }));
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Alle zehn Jahre ein Absturz, vorher kehrt sich die Zinskurve um.</summary>
    private async Task Fill()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>();
        Task Save(string id, Func<int, double> value) => store.SaveAsync(id, [.. Enumerable.Range(0, Count).Select(i => new SeriesPoint(First.AddMonths(i), (decimal)Math.Round(value(i), 4)))], default);
        await Save(RiskIds.Shares, i => 100 * Math.Exp(i * 0.004) * (i % 120 is >= 60 and < 72 ? 0.6 : 1));
        await Save(RiskIds.Yield10, i => i % 120 is >= 48 and < 60 ? 3.5 : 5);
        await Save(RiskIds.Bill, _ => 4);
        await Save(RiskIds.Permits, _ => 1500);
        await Save(RiskIds.Oil, _ => 60);
        await store.SaveAsync(MarketIds.LargeCapEtf, [new(Month, 600)], default);
    }

    private Task<JsonElement> View() => _client.GetFromJsonAsync<JsonElement>("/api/risk");

    /// <summary>Stand, nachdem der Abruf im Hintergrund durch ist; danach ändert sich nichts mehr von selbst.</summary>
    private async Task<JsonElement> Settled()
    {
        for (var i = 0; i < 600; i++)
        {
            var view = await View();
            if (!view.GetProperty("refreshing").GetBoolean() && !view.GetProperty("ai").GetProperty("running").GetBoolean()) return view;
            await Task.Delay(100);
        }

        throw new TimeoutException();
    }

    private async Task Edit(Func<AppDbContext, Task> change)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await change(db);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Ohne_Daten_steht_keine_Zahl_mit_Daten_der_ganze_Rechenweg()
    {
        var empty = await Settled();
        empty.GetProperty("chance").ValueKind.Should().Be(JsonValueKind.Null);
        empty.GetProperty("app").ValueKind.Should().Be(JsonValueKind.Null);
        (await _client.GetAsync("/api/risk/input")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await Fill();
        // Von Hand gespeicherte Werte bemerkt die App erst mit dem nächsten Stand.
        _factory.Services.GetRequiredService<MarketState>().Remove("fehlt");
        var view = await Settled();

        var app = view.GetProperty("app");
        view.GetProperty("chance").GetDouble().Should().Be(app.GetProperty("chance").GetDouble()).And.BeInRange(0.001, 0.5);
        view.GetProperty("level").GetString().Should().BeOneOf("Calm", "Usual", "Raised", "High");
        app.GetProperty("signs").GetArrayLength().Should().Be(4);
        app.GetProperty("steps").GetArrayLength().Should().Be(5);
        app.GetProperty("crashes").GetArrayLength().Should().BeGreaterThan(4);
        app.GetProperty("warning").ValueKind.Should().Be(JsonValueKind.Null, "nur wenige Bereiche haben hier Daten");
        app.GetProperty("stress").GetArrayLength().Should().Be(app.GetProperty("crashes").GetArrayLength() + 1);
        app.GetProperty("missing").EnumerateArray().Select(m => m.GetString()).Should().Contain("Sahm Rule");
    }

    [Fact]
    public async Task Die_KI_verschiebt_den_Tacho_zu_einem_Drittel_und_veraltet()
    {
        await Fill();
        (await _client.PostAsJsonAsync("/api/risk/reviews", new { provider = "gemini" })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "ohne Schlüssel geht nichts");
        (await _client.PutAsJsonAsync("/api/ai/gemini/key", new { key = "test-test-test-test-test" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await Settled();
        _gemini.Report = Review(40);

        (await _client.PostAsJsonAsync("/api/risk/reviews", new { provider = "gemini" })).StatusCode.Should().Be(HttpStatusCode.Accepted);
        var view = await Settled();

        var ai = view.GetProperty("ai");
        ai.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null, ai.GetRawText());
        ai.GetProperty("state").GetString().Should().Be("Active");
        var review = ai.GetProperty("reviews")[0];
        review.GetProperty("chance").GetDouble().Should().Be(0.4);
        review.GetProperty("crashed").ValueKind.Should().Be(JsonValueKind.Null);
        review.GetProperty("report").GetProperty("scenarios").GetArrayLength().Should().Be(15);
        review.GetProperty("report").GetProperty("scenarios")[0].GetProperty("url").GetString().Should().Be("https://a.example/1");
        view.GetProperty("chance").GetDouble().Should().BeGreaterThan(view.GetProperty("app").GetProperty("chance").GetDouble()).And.BeLessThan(0.4);
        // Gesendet wird genau, was die App vorher zeigt.
        var shown = await _client.GetFromJsonAsync<JsonElement>("/api/risk/input");
        JsonDocument.Parse(_gemini.Asked.Single()).RootElement.GetRawText().Should().Contain(JsonEncodedText.Encode("Chance eines Absturzes in zwölf Monaten").ToString());
        shown.GetProperty("input").GetString().Should().Contain("Chance eines Absturzes in zwölf Monaten");

        await Edit(db => db.RiskReviews.ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedAtUtc, DateTimeOffset.UtcNow.AddDays(-30))));
        view = await View();
        view.GetProperty("ai").GetProperty("state").GetString().Should().Be("Old");
        view.GetProperty("chance").GetDouble().Should().Be(view.GetProperty("app").GetProperty("chance").GetDouble());

        (await _client.DeleteAsync($"/api/risk/reviews/{review.GetProperty("id").GetString()}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("ai").GetProperty("reviews").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Von_selbst_prueft_die_App_nur_auf_Wunsch_und_hoechstens_einmal_die_Woche()
    {
        async Task<bool> Renew() => (await (await _client.PostAsync("/api/risk/renew", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("started").GetBoolean();

        await Fill();
        (await _client.PutAsJsonAsync("/api/ai/gemini/key", new { key = "test-test-test-test-test" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await Settled();
        _gemini.Report = Review(10);
        (await Renew()).Should().BeFalse("ohne Auftrag kostet nichts Geld");
        (await _client.PutAsJsonAsync("/api/risk/settings", new { weekly = true, provider = "chatgpt" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PutAsJsonAsync("/api/risk/settings", new { weekly = true, provider = "gemini" })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await Renew()).Should().BeTrue();
        (await Settled()).GetProperty("ai").GetProperty("reviews").GetArrayLength().Should().Be(1);
        (await Renew()).Should().BeFalse("die Prüfung ist frisch");
        await Edit(async db => await db.RiskReviews.ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedAtUtc, DateTimeOffset.UtcNow.AddDays(-8))));
        (await Renew()).Should().BeFalse("der letzte Versuch war heute");
        await Edit(async db => await db.RiskSettings.ExecuteUpdateAsync(s => s.SetProperty(r => r.TriedAtUtc, DateTimeOffset.UtcNow.AddDays(-2))));
        (await Renew()).Should().BeTrue();
        await Settled();
        _gemini.Report = "{}";
        (await _client.PostAsJsonAsync("/api/risk/reviews", new { provider = "gemini" })).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await Settled()).GetProperty("ai").GetProperty("error").GetString().Should().Contain("unvollständig");
    }
}
