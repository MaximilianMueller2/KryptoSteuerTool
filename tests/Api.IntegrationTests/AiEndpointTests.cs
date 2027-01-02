using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Ai;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>KI in der Prognose: Gemini über HTTP, mit nachgestellten Antworten.</summary>
public sealed class AiEndpointTests : IAsyncLifetime
{
    private const string Key = "test-test-test-test-test", Model = "gemini-3.8-flash";
    /// <summary>Jedes Mal neu: Läuft die Testreihe über Mitternacht, gilt sonst noch gestern.</summary>
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeService _gemini = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class FakeService : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Status, string Body)> Replies { get; } = new();
        public List<(string Path, string? Key, string Body)> Requests { get; } = [];
        public TaskCompletionSource? Gate { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? Header(string name) => request.Headers.TryGetValues(name, out var v) ? string.Join(",", v) : null;
            Requests.Add((request.RequestUri!.AbsolutePath, Header("x-goog-api-key"), request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
            if (Gate is { } gate) await gate.Task;
            var (status, body) = Replies.Dequeue();
            return new(status) { Content = new StringContent(body, null, "application/json") };
        }
    }

    /// <summary>Antwort, deren Spannen von der Rechnung der App ausgehen: 7 Tage übernommen, 30 Tage leicht verschoben, 90 Tage unplausibel.</summary>
    private async Task<string> Report()
    {
        var bands = (await _client.GetFromJsonAsync<JsonElement>("/api/forecast/BTC")).GetProperty("outlook").GetProperty("models")[0].GetProperty("bands");
        double At(string band, int day) => bands.GetProperty(band)[day].GetDouble();
        object Range(int day, double factor) => new { days = day, low = At("p10", day) * factor, middle = At("p50", day) * factor, high = At("p90", day) * factor, reason = "r" };
        return Template.Replace("RANGES", JsonSerializer.Serialize(new[] { Range(7, 1), Range(30, 1.001), Range(90, 10) }), StringComparison.Ordinal);
    }

    private const string Template = """
        {"summary":"Ruhige Lage.","ranges":RANGES,"corrections":[{"topic":"Zinsen","app":"a","ai":"b","reason":"r"}],"signals":[],"scenarios":[{"direction":"up","probability":40,"reason":"r","trigger":"t"},{"direction":"sideways","probability":35,"reason":"r","trigger":"t"},{"direction":"down","probability":25,"reason":"r","trigger":"t"}],
        "drivers":[{"topic":"Zinsen","effect":"good","text":"x"}],"chart":"c","risks":["r"],"events":[{"when":"28.01.2027","what":"Fed"}],"news":[{"text":"belegt","url":"https://a.example/1"},{"text":"unbelegt","url":"https://b.example/2"}]}
        """;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddHttpClient(GeminiAnalyst.ClientName).ConfigurePrimaryHttpMessageHandler(() => _gemini);
            // Liquidationsbereiche: Quelle fällt aus, die Analyse läuft trotzdem.
            foreach (var name in KryptoSteuer.Api.Bitcoin.BitcoinSourceExtensions.ClientNames.Append(KryptoSteuer.Api.Market.AssetLivePrices.ClientName))
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new Offline());
        }));
        _client = _factory.CreateClient();
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>().SaveAsync(MarketSeries.History,
            [.. Enumerable.Range(0, 2000).Select(i => new SeriesPoint(Today.AddDays(i - 1999), 50_000 + 5_000 * (decimal)Math.Sin(i / 9d)))], default);
    }

    private sealed class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new HttpRequestException("offline");
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private Task<JsonElement> View() => _client.GetFromJsonAsync<JsonElement>("/api/ai");

    private async Task SaveKey()
    {
        _gemini.Replies.Enqueue(GoogleModels);
        (await _client.PutAsJsonAsync("/api/ai/gemini/key", new { key = Key })).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private Task<HttpResponseMessage> Start(string? model = Model, bool posts = false) => _client.PostAsJsonAsync("/api/ai/analyses", new { provider = "gemini", model, posts });

    private static bool HasKey(JsonElement view, string provider) => view.GetProperty("providers").EnumerateArray().Single(p => p.GetProperty("id").GetString() == provider).GetProperty("hasKey").GetBoolean();

    private async Task<JsonElement> Analyze(string? model = Model, bool posts = false)
    {
        (await Start(model, posts)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        return await Finished();
    }

    private async Task<JsonElement> Finished()
    {
        // Die erste Analyse rechnet vorher die ganze Prognose; auf einem ausgelasteten Rechner dauert das länger als zehn Sekunden.
        for (var i = 0; i < 600; i++)
        {
            var view = await View();
            if (!view.GetProperty("running").GetBoolean()) return view;
            await Task.Delay(100);
        }

        throw new TimeoutException();
    }

    [Fact]
    public async Task Schluessel_wird_geprueft_verschluesselt_gespeichert_und_nie_ausgeliefert()
    {
        (await Start()).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PutAsJsonAsync("/api/ai/gemini/key", new { key = "falsch" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _gemini.Requests.Should().BeEmpty();

        await SaveKey();
        (_gemini.Requests[^1].Path, _gemini.Requests[^1].Key).Should().Be(("/v1beta/models", Key));
        var view = await View();
        HasKey(view, "gemini").Should().BeTrue();
        view.GetRawText().Should().NotContain(Key);
        await using (var scope = _factory.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceSecrets.SingleAsync()).EncryptedValue.Should().NotContain(Key);

        // Die Kopfzeile fragt auf jeder Seite nur nach dem Zugang, ohne alle Analysen zu laden.
        (await _client.GetStringAsync("/api/ai/providers")).Should().Be("""[{"id":"gemini","name":"Gemini","hasKey":true,"retired":false}]""");

        (await _client.DeleteAsync("/api/ai/gemini/key")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        HasKey(await View(), "gemini").Should().BeFalse();
    }

    [Fact]
    public async Task Ein_Schluessel_von_Claude_wird_nicht_mehr_benutzt_und_laesst_sich_nur_noch_entfernen()
    {
        await Edit(db =>
        {
            db.ServiceSecrets.Add(new() { Name = "anthropic", EncryptedValue = "x", UpdatedAtUtc = DateTimeOffset.UtcNow });
            return Task.CompletedTask;
        });
        async Task<string> Providers() => await _client.GetStringAsync("/api/ai/providers");
        (await Providers()).Should().Be("""[{"id":"gemini","name":"Gemini","hasKey":false,"retired":false},{"id":"claude","name":"Claude","hasKey":true,"retired":true}]""");
        (await _client.PostAsJsonAsync("/api/ai/analyses", new { provider = "claude", posts = false })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PutAsJsonAsync("/api/ai/claude/key", new { key = Key })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        // Eine Erneuerung, die noch mit Claude eingerichtet wurde, darf ohne Schlüssel für Gemini nichts starten.
        await Edit(db =>
        {
            db.AiSettings.Add(new() { Kind = "crypto", Asset = "BTC", Renewal = AiRenewal.Daily, Provider = "claude", Model = "alt", Posts = false });
            return Task.CompletedTask;
        });
        async Task<bool> Renew() => (await (await _client.PostAsync("/api/ai/renew", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("started").GetBoolean();
        (await Renew()).Should().BeFalse();

        (await _client.DeleteAsync("/api/ai/claude/key")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Providers()).Should().NotContain("claude");
        (await _client.DeleteAsync("/api/ai/chatgpt/key")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Mit Gemini läuft sie weiter, aber nie mit dem Modell des alten Anbieters.
        await SaveKey();
        _gemini.Replies.Enqueue(GoogleModels);
        _gemini.Replies.Enqueue(Google(await Report()));
        (await Renew()).Should().BeTrue();
        (await Finished()).GetProperty("analyses")[0].GetProperty("provider").GetString().Should().Be("gemini");
        _gemini.Requests[^1].Path.Should().Contain("gemini-flash-latest");
    }

    private async Task<JsonElement> Forecast() => await _client.GetFromJsonAsync<JsonElement>("/api/forecast/BTC");

    private async Task Edit(Func<AppDbContext, Task> change)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await change(db);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Eine_frische_Analyse_geht_in_die_Prognose_ein_eine_ueberholte_nicht_mehr()
    {
        (await Forecast()).GetProperty("ai").ValueKind.Should().Be(JsonValueKind.Null);
        await SaveKey();
        _gemini.Replies.Enqueue(Google((await Report()).Replace("\"chart\":\"c\"", $"\"chart\":\"c\",\"validUntil\":\"{Today.AddDays(3):yyyy-MM-dd}\",\"validReason\":\"Fed-Sitzung\"", StringComparison.Ordinal)));
        await Analyze();

        var view = await Forecast();
        var ai = view.GetProperty("ai");
        ai.GetProperty("state").GetString().Should().Be("Active");
        ai.GetProperty("weight").GetDouble().Should().BeApproximately(0.5, 0.001);
        ai.GetProperty("event").GetString().Should().Be("Fed-Sitzung");
        ai.GetProperty("endsAtUtc").GetDateTimeOffset().UtcDateTime.Date.Should().Be(Today.AddDays(4).ToDateTime(TimeOnly.MinValue));
        ai.GetProperty("model").GetProperty("id").GetString().Should().Be("ai");
        view.GetProperty("outlook").GetProperty("models").EnumerateArray().Select(m => m.GetProperty("id").GetString()).Should().NotContain("ai", "die Rechnung der App bleibt daneben stehen");

        await Edit(async db =>
        {
            var now = await db.AiAnalyses.SingleAsync();
            db.AiAnalyses.Remove(now);
            db.AiAnalyses.Add(new AiAnalysis { CreatedAtUtc = now.CreatedAtUtc.AddDays(-8), Model = now.Model, Day = now.Day.AddDays(-8), Price = now.Price, Report = now.Report, CostUsd = 0.1m });
        });
        ai = (await Forecast()).GetProperty("ai");
        ai.GetProperty("state").GetString().Should().Be("Old");
        ai.GetProperty("model").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Die_App_erneuert_nur_auf_Wunsch_und_nur_wenn_die_letzte_Analyse_ueberholt_ist()
    {
        async Task<bool> Renew() => (await (await _client.PostAsync("/api/ai/renew", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("started").GetBoolean();
        Task<HttpResponseMessage> Set(string renewal, string provider = "gemini") => _client.PutAsJsonAsync("/api/ai/renewal", new { renewal, provider, model = Model, posts = false });

        await SaveKey();
        (await View()).GetProperty("renewal").GetString().Should().Be("Off");
        (await Renew()).Should().BeFalse("ohne Auftrag kostet nichts Geld");
        (await Set("Stale", "chatgpt")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Set("Stale")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("renewal").GetString().Should().Be("Stale");

        _gemini.Replies.Enqueue(Google(await Report()));
        (await Renew()).Should().BeTrue();
        (await Finished()).GetProperty("analyses").GetArrayLength().Should().Be(1);
        (await Renew()).Should().BeFalse("die Analyse ist frisch");

        await Edit(async db => (await db.AiSettings.SingleAsync()).Renewal = AiRenewal.Daily);
        await Edit(db => db.AiAnalyses.ExecuteDeleteAsync());
        (await Renew()).Should().BeFalse("der letzte Versuch ist gerade erst gewesen");
        await Edit(async db => (await db.AiSettings.SingleAsync()).TriedAtUtc = DateTimeOffset.UtcNow.AddHours(-7));
        await _client.DeleteAsync("/api/ai/gemini/key");
        (await Renew()).Should().BeFalse("ohne Schlüssel geht nichts");
    }

    [Fact]
    public async Task Es_laeuft_immer_nur_eine_Analyse()
    {
        await SaveKey();
        var report = await Report();
        _gemini.Gate = new();
        _gemini.Replies.Enqueue(Google(report));
        (await Start(model: Model)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await Start()).StatusCode.Should().Be(HttpStatusCode.Conflict);
        _gemini.Gate.SetResult();
        (await Finished()).GetProperty("analyses").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Nach_90_Tagen_steht_daneben_was_wirklich_geschah()
    {
        await SaveKey();
        _gemini.Replies.Enqueue(Google(await Report()));
        await Analyze();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = await db.AiAnalyses.AsNoTracking().SingleAsync();
            // Kurs damals: ein Viertel unter dem heutigen.
            db.AiAnalyses.Add(new AiAnalysis { CreatedAtUtc = now.CreatedAtUtc.AddDays(-90), Model = now.Model, Day = now.Day.AddDays(-90), Price = now.Price * 0.75, Report = now.Report, CostUsd = 0.1m });
            await db.SaveChangesAsync();
        }

        var view = await View();
        var analyses = view.GetProperty("analyses");
        analyses[0].GetProperty("outcome").ValueKind.Should().Be(JsonValueKind.Null, "neueste zuerst, noch offen");
        analyses[1].GetProperty("outcome").GetProperty("direction").GetString().Should().Be("up");
        analyses[1].GetProperty("outcome").GetProperty("change").GetDouble().Should().BeApproximately(33.3, 0.1);

        // Von drei Spannen der KI war eine unplausibel; die Bilanz vergleicht beide Rechnungen über dieselben Tage.
        analyses[1].GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("days").GetInt32()).Should().Equal(7, 30);
        var record = view.GetProperty("records")[0];
        record.GetProperty("provider").GetString().Should().Be("gemini");
        record.GetProperty("checks").GetInt32().Should().Be(2);
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=gemini&posts=false")).GetProperty("input").GetString().Should().Contain("Deine bisherige Bilanz: Von 2 abgelaufenen Spannen");
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=claude&posts=false")).GetProperty("input").GetString().Should().NotContain("Deine bisherige Bilanz");
    }

    [Fact]
    public async Task Analysen_aus_aelteren_Versionen_bleiben_lesbar()
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AiAnalyses.Add(new AiAnalysis
            {
                CreatedAtUtc = DateTimeOffset.UtcNow, Model = "claude-opus-5-6", Day = Today, Price = 50_000, CostUsd = 0.1m,
                Report = """{"report":{"summary":"alt","scenarios":[],"drivers":[],"chart":"c","risks":[],"events":[],"news":[]},"base":{"up":0.3,"sideways":0.4,"down":0.3}}""",
            });
            await db.SaveChangesAsync();
        }

        var a = (await View()).GetProperty("analyses")[0];
        a.GetProperty("provider").GetString().Should().Be("claude");
        a.GetProperty("report").GetProperty("ranges").ValueKind.Should().Be(JsonValueKind.Null);
        a.GetProperty("checks").GetArrayLength().Should().Be(0);
    }

    /// <summary>Erfundene Kurse mit festen Tagen und festem Zufall, damit immer dieselben Zeiträume verlässlich sind.</summary>
    private async Task SaveGoods()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>();
        foreach (var (id, seed) in new[] { ("gold", 1), ("silver", 2), ("oil", 3), ("gas", 4) })
        {
            var (random, log, points) = (new Random(seed), 0.0, new List<SeriesPoint>());
            for (var day = new DateOnly(2004, 1, 5); day <= new DateOnly(2026, 11, 30); day = day.AddDays(1))
            {
                if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                log += 0.012 * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
                points.Add(new(day, (decimal)(98.7654 * Math.Exp(log))));
            }

            await store.SaveAsync(Application.Assets.AssetCatalog.Find(id)!.Series, points, default);
        }
    }

    [Fact]
    public async Task Ein_Rohstoff_wird_getrennt_geprueft_und_die_Korrektur_nur_in_gezeigte_Zeitraeume_eingerechnet()
    {
        await SaveGoods();
        await SaveKey();
        var plain = await _client.GetFromJsonAsync<JsonElement>("/api/market/outlook/commodities/gold");
        plain.GetProperty("ai").ValueKind.Should().Be(JsonValueKind.Null);
        var shown = plain.GetProperty("outlook").GetProperty("horizons").EnumerateArray().Where(h => h.GetProperty("range").ValueKind != JsonValueKind.Null && h.GetProperty("months").GetInt32() <= 12).ToArray();
        shown.Should().NotBeEmpty("sonst prüft dieser Test nichts");

        // Die KI nennt für alle vier Zeiträume etwas, auch für gesperrte: die Mitte 1 Punkt höher, sonst wie die App.
        double Percent(JsonElement h, string name) => h.GetProperty("range").GetProperty(name).GetDouble() * 100;
        var ranges = new[] { 1, 3, 6, 12 }.Select(m => shown.FirstOrDefault(h => h.GetProperty("months").GetInt32() == m) is { ValueKind: JsonValueKind.Object } h
            ? new { months = m, low = Percent(h, "low"), middle = Percent(h, "mid") + 1, high = Percent(h, "high"), reason = "r" } : new { months = m, low = -10d, middle = 1d, high = 12d, reason = "geraten" });
        _gemini.Replies.Enqueue(Google(JsonSerializer.Serialize(new
        {
            summary = "Notenbanken kaufen.", ranges, corrections = Array.Empty<object>(), signals = Array.Empty<object>(), chart = "c", risks = new[] { "r" }, events = Array.Empty<object>(), news = Array.Empty<object>(), validUntil = "", validReason = "",
            factors = new[] { new { topic = "centralbanks", effect = "good", term = "long", text = "x", url = "https://a.example/1" } },
        })));
        _gemini.Gate = new();
        (await _client.PostAsJsonAsync("/api/ai/analyses", new { provider = "gemini", model = Model, posts = true, kind = "commodities", id = "gold" })).StatusCode.Should().Be(HttpStatusCode.Accepted);
        var bitcoin = await View();
        (bitcoin.GetProperty("running").GetBoolean(), bitcoin.GetProperty("busy").GetString()).Should().Be((false, "Gold"), "bei Bitcoin läuft nichts, starten kann man trotzdem nicht");
        (await Start()).StatusCode.Should().Be(HttpStatusCode.Conflict);
        _gemini.Gate.SetResult();

        JsonElement view;
        do
        {
            await Task.Delay(100);
            view = await _client.GetFromJsonAsync<JsonElement>("/api/ai?kind=commodities&id=gold");
        }
        while (view.GetProperty("running").GetBoolean());
        view.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null, view.GetRawText());
        view.GetProperty("posts").ValueKind.Should().Be(JsonValueKind.Null, "Beiträge gehen hier nie mit");
        var a = view.GetProperty("analyses")[0];
        a.GetProperty("price").GetDouble().Should().Be(100);
        a.GetProperty("base").ValueKind.Should().Be(JsonValueKind.Null);
        a.GetProperty("report").GetProperty("ranges").GetArrayLength().Should().Be(shown.Length);
        (await View()).GetProperty("analyses").GetArrayLength().Should().Be(0);
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai?kind=commodities&id=silver")).GetProperty("analyses").GetArrayLength().Should().Be(0);

        // Gesendet wurde genau der gezeigte Text, ohne einen einzigen Kurs.
        var input = await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=gemini&posts=true&kind=commodities&id=gold");
        var text = input.GetProperty("input").GetString()!;
        var sent = JsonDocument.Parse(_gemini.Requests[^1].Body).RootElement.GetRawText();
        sent.Should().Contain(JsonSerializer.Serialize(text)[1..60]);
        text.Should().Contain("Rechnung der App").And.NotContain("€").And.NotContain("$");
        foreach (var close in plain.GetProperty("closes").EnumerateArray().TakeLast(30).SkipLast(1)) text.Should().NotContain(close.GetDouble().ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("de-DE")));

        var blended = await _client.GetFromJsonAsync<JsonElement>("/api/market/outlook/commodities/gold");
        blended.GetProperty("outlook").GetRawText().Should().Be(plain.GetProperty("outlook").GetRawText(), "die Rechnung der App bleibt daneben stehen");
        var ai = blended.GetProperty("ai");
        (ai.GetProperty("state").GetString(), ai.GetProperty("weight").GetDouble()).Should().Be(("Active", 0.5));
        ai.GetProperty("horizons").EnumerateArray().Select(h => h.GetProperty("months").GetInt32()).Should().Equal(shown.Select(h => h.GetProperty("months").GetInt32()));
        ai.GetProperty("horizons")[0].GetProperty("range").GetProperty("mid").GetDouble().Should().BeApproximately(shown[0].GetProperty("range").GetProperty("mid").GetDouble() + 0.005, 0.001);
    }

    [Fact]
    public async Task Jeder_Wert_hat_seine_eigene_Erneuerung_und_ohne_Einstellung_keine()
    {
        await SaveKey();
        (await _client.PutAsJsonAsync("/api/ai/renewal", new { renewal = "Daily", provider = "gemini", posts = false, kind = "stocks", id = "world" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        async Task<string?> Renewal(string query) => (await _client.GetFromJsonAsync<JsonElement>("/api/ai" + query)).GetProperty("renewal").GetString();
        (await Renewal("?kind=stocks&id=world"), await Renewal("?kind=commodities&id=gold"), await Renewal("")).Should().Be(("Daily", "Off", "Off"));
        var renewed = await _client.PostAsync("/api/ai/renew?kind=stocks&id=world", null);
        (await renewed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("started").GetBoolean().Should().BeFalse("ohne Kurse gibt es nichts zu prüfen");

        foreach (var unknown in new[] { "?kind=stocks&id=gold", "?kind=crypto&id=ETH", "?id=gold" }) (await _client.GetAsync("/api/ai" + unknown)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.PostAsJsonAsync("/api/ai/analyses", new { provider = "gemini", posts = false, kind = "stocks", id = "nix" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static readonly (HttpStatusCode, string) GoogleModels = (HttpStatusCode.OK, """
        {"models":[{"name":"models/gemini-3.8-flash","displayName":"Gemini 3.8 Flash","supportedGenerationMethods":["generateContent"]},{"name":"models/gemini-flash-latest","displayName":"Gemini Flash Latest","supportedGenerationMethods":["generateContent"]},
        {"name":"models/gemini-3-flash-image","displayName":"Bild","supportedGenerationMethods":["generateContent"]},{"name":"models/gemini-embedding-001","displayName":"E","supportedGenerationMethods":["embedContent"]},{"name":"models/gemma-4","displayName":"Gemma","supportedGenerationMethods":["generateContent"]}]}
        """);

    private static (HttpStatusCode, string) Google(string text, string reason = "STOP") => (HttpStatusCode.OK, JsonSerializer.Serialize(new
    {
        candidates = new[]
        {
            new
            {
                content = new { role = "model", parts = new object[] { new { text = "Gedanke", thought = true }, new { text = text[..(text.Length / 2)] }, new { text = text[(text.Length / 2)..] } } },
                finishReason = reason,
                groundingMetadata = new { webSearchQueries = new[] { "Fed Termin" }, groundingChunks = new[] { new { web = new { uri = "https://a.example/1", title = "a.example" } } } },
            },
        },
        usageMetadata = new { promptTokenCount = 5_000, candidatesTokenCount = 1_000, thoughtsTokenCount = 2_000, toolUsePromptTokenCount = 500, cachedContentTokenCount = 4_096 },
        modelVersion = "gemini-3.8-flash",
    }));

    [Fact]
    public async Task Gemini_nennt_nur_passende_Modelle_und_antwortet_mit_Quellen_ohne_erfundene_Kosten()
    {
        await SaveKey();
        _gemini.Requests[0].Path.Should().Be("/v1beta/models");
        _gemini.Requests[0].Key.Should().Be(Key);
        var view = await View();
        HasKey(view, "gemini").Should().BeTrue();
        view.GetRawText().Should().NotContain(Key);

        _gemini.Replies.Enqueue(GoogleModels);
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai/gemini/models")).EnumerateArray().Select(m => m.GetProperty("id").GetString()).Should().Equal("gemini-flash-latest", "gemini-3.8-flash");

        _gemini.Replies.Enqueue(GoogleModels);
        _gemini.Replies.Enqueue(Google(await Report()));
        view = await Analyze(null);
        view.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null, view.GetRawText());
        var a = view.GetProperty("analyses")[0];
        a.GetProperty("provider").GetString().Should().Be("gemini");
        a.GetProperty("model").GetString().Should().Be("gemini-3.8-flash");
        a.GetProperty("costUsd").ValueKind.Should().Be(JsonValueKind.Null);
        a.GetProperty("usage").GetProperty("input").GetInt64().Should().Be(5_500);
        a.GetProperty("usage").GetProperty("output").GetInt64().Should().Be(3_000);
        a.GetProperty("usage").GetProperty("cached").GetInt64().Should().Be(4_096);
        a.GetProperty("queries")[0].GetString().Should().Be("Fed Termin");
        a.GetProperty("report").GetProperty("news")[0].GetProperty("url").GetString().Should().Be("https://a.example/1");

        var (path, _, sent) = _gemini.Requests[^1];
        path.Should().Be("/v1beta/models/gemini-flash-latest:generateContent");
        var body = JsonDocument.Parse(sent).RootElement;
        body.GetProperty("tools")[0].GetProperty("googleSearch").ValueKind.Should().Be(JsonValueKind.Object);
        body.GetProperty("generationConfig").GetProperty("responseJsonSchema").GetProperty("type").GetString().Should().Be("object");
        // Gesendet wird genau, was die App vorher zeigt.
        var shown = await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=gemini&posts=false");
        body.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString().Should().Be(AiPrompt.Instructions).And.Be(shown.GetProperty("instructions").GetString());
        body.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString().Should().Be(shown.GetProperty("input").GetString());

        a.GetProperty("report").GetProperty("ranges").EnumerateArray().Select(x => x.GetProperty("days").GetInt32()).Should().Equal([7, 30], "die Spanne für 90 Tage war unplausibel");
        a.GetProperty("report").GetProperty("news")[1].GetProperty("url").ValueKind.Should().Be(JsonValueKind.Null, "diese Adresse kam in der Suche nicht vor");
        a.GetProperty("appRanges").GetArrayLength().Should().Be(AiPrompt.RangeDays.Length);
        a.GetProperty("checks").GetArrayLength().Should().Be(0);
        a.GetProperty("outcome").ValueKind.Should().Be(JsonValueKind.Null);
        var b = a.GetProperty("base");
        (b.GetProperty("up").GetDouble() + b.GetProperty("sideways").GetDouble() + b.GetProperty("down").GetDouble()).Should().BeApproximately(1, 1e-9);

        (await _client.DeleteAsync($"/api/ai/analyses/{a.GetProperty("id").GetString()}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("analyses").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Beitraege_von_X_gehen_nur_auf_Wunsch_mit()
    {
        await SaveKey();
        (await View()).GetProperty("posts").ValueKind.Should().Be(JsonValueKind.Null, "X ist nicht verbunden");
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var account = new SocialAccount { Handle = "WatcherGuru", AddedAtUtc = DateTimeOffset.UtcNow };
            db.SocialAccounts.Add(account);
            db.SocialPosts.AddRange(new SocialPost { Id = "1", AccountId = account.Id, AtUtc = DateTimeOffset.UtcNow.AddHours(-1), Text = "Frische Meldung" }, new SocialPost { Id = "2", AccountId = account.Id, AtUtc = DateTimeOffset.UtcNow.AddDays(-4), Text = "Alte Meldung" });
            await db.SaveChangesAsync();
        }

        foreach (var posts in new[] { false, true })
        {
            _gemini.Replies.Enqueue(Google(await Report()));
            var a = (await Analyze(posts: posts)).GetProperty("analyses")[0];
            a.GetProperty("posts").GetInt32().Should().Be(posts ? 1 : 0);
            _gemini.Requests[^1].Body.Contains("Frische Meldung", StringComparison.Ordinal).Should().Be(posts);
            _gemini.Requests[^1].Body.Should().NotContain("Alte Meldung");
        }
    }

    [Fact]
    public async Task Gemini_Fehler_sind_verstaendlich()
    {
        async Task<string?> Failure((HttpStatusCode, string) reply)
        {
            _gemini.Replies.Enqueue(reply);
            return (await Analyze()).GetProperty("error").GetString();
        }

        _gemini.Replies.Enqueue((HttpStatusCode.BadRequest, """{"error":{"code":400,"message":"API key not valid.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}"""));
        var refused = await _client.PutAsJsonAsync("/api/ai/gemini/key", new { key = Key });
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("nimmt den Schl").And.NotContain(Key);

        await SaveKey();
        (await Failure((HttpStatusCode.TooManyRequests, "{}"))).Should().Contain("Kontingent");
        (await Failure((HttpStatusCode.BadRequest, """{"error":{"message":"Tool use with a response mime type: 'application/json' is unsupported"}}"""))).Should().Contain("neueres");
        (await Failure(Google("{}", "MAX_TOKENS"))).Should().Contain("zu lang");
        (await Failure((HttpStatusCode.OK, """{"promptFeedback":{"blockReason":"SAFETY"}}"""))).Should().Contain("abgelehnt");
        (await Failure(Google("{}"))).Should().Contain("unvollständig");
        (await View()).GetProperty("analyses").GetArrayLength().Should().Be(0);
        (await _client.PutAsJsonAsync("/api/ai/chatgpt/key", new { key = Key })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
