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

/// <summary>KI in der Prognose: Claude über das echte SDK und Gemini über HTTP, mit nachgestellten Antworten der Dienste.</summary>
public sealed class AiEndpointTests : IAsyncLifetime
{
    private const string Key = "sk-ant-test-0123456789";
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeService _claude = new();
    private readonly FakeService _gemini = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class FakeService : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Status, string Body)> Replies { get; } = new();
        public List<(string Path, string? Key, string? Beta, string Body)> Requests { get; } = [];
        public TaskCompletionSource? Gate { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? Header(string name) => request.Headers.TryGetValues(name, out var v) ? string.Join(",", v) : null;
            Requests.Add((request.RequestUri!.AbsolutePath, request.Headers.Authorization?.ToString() ?? Header("x-goog-api-key"), Header("anthropic-beta"), request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
            if (Gate is { } gate) await gate.Task;
            var (status, body) = Replies.Dequeue();
            return new(status) { Content = new StringContent(body, null, body.StartsWith("event:", StringComparison.Ordinal) ? "text/event-stream" : "application/json") };
        }
    }

    /// <summary>Antwort als Ereignisstrom; jeder Block kommt am Stück.</summary>
    private static (HttpStatusCode, string) Stream(string stopReason, params object[] blocks)
    {
        var events = new List<object>
        {
            new { type = "message_start", message = new { id = "msg_1", type = "message", role = "assistant", model = ClaudeAnalyst.Model, content = Array.Empty<object>(), stop_reason = (string?)null, stop_sequence = (string?)null, usage = new { input_tokens = 10_000, output_tokens = 1 } } },
        };
        for (var i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] is string text)
            {
                events.Add(new { type = "content_block_start", index = i, content_block = new { type = "text", text = "" } });
                events.Add(new { type = "content_block_delta", index = i, delta = new { type = "text_delta", text } });
            }
            else events.Add(new { type = "content_block_start", index = i, content_block = blocks[i] });
            events.Add(new { type = "content_block_stop", index = i });
        }

        events.Add(new { type = "message_delta", delta = new { stop_reason = stopReason, stop_sequence = (string?)null }, usage = new { output_tokens = 2_000, server_tool_use = new { web_search_requests = 1, web_fetch_requests = 0 } } });
        events.Add(new { type = "message_stop" });
        return (HttpStatusCode.OK, string.Concat(events.Select(e => { var json = JsonSerializer.Serialize(e); return $"event: {JsonDocument.Parse(json).RootElement.GetProperty("type").GetString()}\ndata: {json}\n\n"; })));
    }

    private static readonly object[] Search =
    [
        new { type = "server_tool_use", id = "srvtoolu_1", name = "web_search", input = new { query = "Fed" } },
        new { type = "web_search_tool_result", tool_use_id = "srvtoolu_1", content = new[] { new { type = "web_search_result", url = "https://a.example/1", title = "Fed", encrypted_content = "geheim123", page_age = (string?)null } } },
    ];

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

    private static (HttpStatusCode, string) Error(HttpStatusCode status, string type, string message) =>
        (status, JsonSerializer.Serialize(new { type = "error", error = new { type, message } }));

    private static readonly (HttpStatusCode, string) ModelInfo = (HttpStatusCode.OK, $$"""{"type":"model","id":"{{ClaudeAnalyst.Model}}","display_name":"x","created_at":"2026-12-01T00:00:00Z"}""");

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddHttpClient(ClaudeAnalyst.ClientName).ConfigurePrimaryHttpMessageHandler(() => _claude);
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
        _claude.Replies.Enqueue(ModelInfo);
        (await _client.PutAsJsonAsync("/api/ai/claude/key", new { key = Key })).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private Task<HttpResponseMessage> Start(string provider = "claude", string? model = null, bool posts = false) => _client.PostAsJsonAsync("/api/ai/analyses", new { provider, model, posts });

    private static bool HasKey(JsonElement view, string provider) => view.GetProperty("providers").EnumerateArray().Single(p => p.GetProperty("id").GetString() == provider).GetProperty("hasKey").GetBoolean();

    private async Task<JsonElement> Analyze(string provider = "claude", string? model = null, bool posts = false)
    {
        // Ohne Angabe fragt die App erst nach dem empfohlenen Modell.
        if (provider == "claude" && model is null) model = ClaudeAnalyst.Model;
        (await Start(provider, model, posts)).StatusCode.Should().Be(HttpStatusCode.Accepted);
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
        (await _client.PutAsJsonAsync("/api/ai/claude/key", new { key = "falsch" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _claude.Requests.Should().BeEmpty();

        _claude.Replies.Enqueue(Error(HttpStatusCode.Unauthorized, "authentication_error", "invalid x-api-key"));
        var refused = await _client.PutAsJsonAsync("/api/ai/claude/key", new { key = Key });
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("nimmt den Schl").And.NotContain(Key);
        HasKey(await View(), "claude").Should().BeFalse();

        await SaveKey();
        _claude.Requests[^1].Path.Should().Be("/v1/models/" + ClaudeAnalyst.Model);
        _claude.Requests[^1].Key.Should().Be("Bearer " + Key);
        var view = await View();
        HasKey(view, "claude").Should().BeTrue();
        view.GetRawText().Should().NotContain(Key);
        await using (var scope = _factory.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceSecrets.SingleAsync()).EncryptedValue.Should().NotContain(Key);

        // Die Kopfzeile fragt auf jeder Seite nur nach den Anbietern, ohne alle Analysen zu laden.
        var providers = await _client.GetStringAsync("/api/ai/providers");
        providers.Should().Be("""[{"id":"claude","name":"Claude","hasKey":true},{"id":"gemini","name":"Gemini","hasKey":false}]""");

        (await _client.DeleteAsync("/api/ai/claude/key")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        HasKey(await View(), "claude").Should().BeFalse();
    }

    [Fact]
    public async Task Analyse_setzt_eine_unterbrochene_Suche_fort_und_speichert_das_Ergebnis()
    {
        await SaveKey();
        _claude.Replies.Enqueue(Stream("pause_turn", ["Ich suche.", .. Search]));
        // Beim zweiten Schritt kommen 8.000 Token aus dem Zwischenspeicher.
        var (ok, body2) = Stream("end_turn", "Noch ein Satz.", await Report());
        _claude.Replies.Enqueue((ok, body2.Replace("\"input_tokens\":10000", "\"input_tokens\":10000,\"cache_read_input_tokens\":8000", StringComparison.Ordinal)));

        var view = await Analyze();

        view.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null, view.GetRawText());
        var a = view.GetProperty("analyses")[0];
        a.GetProperty("report").GetProperty("summary").GetString().Should().Be("Ruhige Lage.");
        a.GetProperty("report").GetProperty("news").EnumerateArray().Select(n => n.GetProperty("url").GetString()).Should().Equal("https://a.example/1", null);
        a.GetProperty("model").GetString().Should().Be(ClaudeAnalyst.Model);
        // Zwei Anfragen zu je 10.000 und 2.000 Token und einer Suche, dazu 8.000 Token zum kleinen Preis.
        a.GetProperty("costUsd").GetDecimal().Should().Be(0.1816m);
        (a.GetProperty("usage").GetProperty("input").GetInt64(), a.GetProperty("usage").GetProperty("cached").GetInt64()).Should().Be((28_000, 8_000));
        a.GetProperty("provider").GetString().Should().Be("claude");
        a.GetProperty("report").GetProperty("ranges").EnumerateArray().Select(x => x.GetProperty("days").GetInt32()).Should().Equal([7, 30], "die Spanne für 90 Tage war unplausibel");
        a.GetProperty("appRanges").GetArrayLength().Should().Be(AiPrompt.RangeDays.Length);
        a.GetProperty("sources")[0].GetProperty("title").GetString().Should().Be("Fed");
        a.GetProperty("queries")[0].GetString().Should().Be("Fed");
        a.GetProperty("checks").GetArrayLength().Should().Be(0);
        a.GetProperty("outcome").ValueKind.Should().Be(JsonValueKind.Null);
        var b = a.GetProperty("base");
        (b.GetProperty("up").GetDouble() + b.GetProperty("sideways").GetDouble() + b.GetProperty("down").GetDouble()).Should().BeApproximately(1, 1e-9);

        var (path, _, beta, body) = _claude.Requests[1];
        path.Should().Be("/v1/messages");
        beta.Should().Contain("server-side-fallback");
        var first = JsonDocument.Parse(body).RootElement;
        first.GetProperty("model").GetString().Should().Be("claude-opus-5-6");
        first.GetProperty("fallbacks").GetString().Should().Be("default");
        first.GetProperty("stream").GetBoolean().Should().BeTrue();
        first.GetProperty("tools")[0].GetProperty("max_uses").GetInt32().Should().Be(12);
        first.GetProperty("output_config").GetProperty("format").GetProperty("type").GetString().Should().Be("json_schema");
        // Gesendet wird genau, was die App vorher zeigt.
        var shown = await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=claude&posts=false");
        first.GetProperty("system").GetString().Should().Be(shown.GetProperty("instructions").GetString());
        var sent = first.GetProperty("messages")[0].GetProperty("content");
        sent.GetArrayLength().Should().Be(1);
        sent[0].GetProperty("text").GetString().Should().Be(shown.GetProperty("input").GetString());
        // Ohne diese Marke zahlt jeder Suchschritt alles Bisherige noch einmal voll.
        sent[0].GetProperty("cache_control").GetProperty("type").GetString().Should().Be("ephemeral");

        var resumed = JsonDocument.Parse(_claude.Requests[2].Body).RootElement.GetProperty("messages");
        resumed.GetArrayLength().Should().Be(2);
        resumed[0].GetRawText().Should().Be(first.GetProperty("messages")[0].GetRawText(), "nur ein gleicher Anfang kommt aus dem Zwischenspeicher");
        resumed[1].GetProperty("role").GetString().Should().Be("assistant");
        resumed[1].GetProperty("content")[2].GetProperty("content")[0].GetProperty("encrypted_content").GetString().Should().Be("geheim123");

        (await _client.DeleteAsync($"/api/ai/analyses/{a.GetProperty("id").GetString()}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("analyses").GetArrayLength().Should().Be(0);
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
        _claude.Replies.Enqueue(Stream("end_turn", (await Report()).Replace("\"chart\":\"c\"", $"\"chart\":\"c\",\"validUntil\":\"{Today.AddDays(3):yyyy-MM-dd}\",\"validReason\":\"Fed-Sitzung\"", StringComparison.Ordinal)));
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
        Task<HttpResponseMessage> Set(string renewal, string provider = "claude") => _client.PutAsJsonAsync("/api/ai/renewal", new { renewal, provider, model = ClaudeAnalyst.Model, posts = false });

        await SaveKey();
        (await View()).GetProperty("renewal").GetString().Should().Be("Off");
        (await Renew()).Should().BeFalse("ohne Auftrag kostet nichts Geld");
        (await Set("Stale", "chatgpt")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Set("Stale")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("renewal").GetString().Should().Be("Stale");

        _claude.Replies.Enqueue(Stream("end_turn", await Report()));
        (await Renew()).Should().BeTrue();
        (await Finished()).GetProperty("analyses").GetArrayLength().Should().Be(1);
        (await Renew()).Should().BeFalse("die Analyse ist frisch");

        await Edit(async db => (await db.AiSettings.SingleAsync()).Renewal = AiRenewal.Daily);
        await Edit(db => db.AiAnalyses.ExecuteDeleteAsync());
        (await Renew()).Should().BeFalse("der letzte Versuch ist gerade erst gewesen");
        await Edit(async db => (await db.AiSettings.SingleAsync()).TriedAtUtc = DateTimeOffset.UtcNow.AddHours(-7));
        await _client.DeleteAsync("/api/ai/claude/key");
        (await Renew()).Should().BeFalse("ohne Schlüssel geht nichts");
    }

    [Fact]
    public async Task Fehler_werden_verstaendlich_gemeldet_und_nichts_gespeichert()
    {
        await SaveKey();

        _claude.Replies.Enqueue(Error(HttpStatusCode.BadRequest, "invalid_request_error", "Your credit balance is too low to access the Anthropic API."));
        (await Analyze()).GetProperty("error").GetString().Should().Contain("Guthaben");

        _claude.Replies.Enqueue(Stream("refusal"));
        (await Analyze()).GetProperty("error").GetString().Should().Contain("abgelehnt").And.Contain("Verbraucht wurden etwa 0,09 $");

        _claude.Replies.Enqueue(Stream("end_turn", "{}"));
        var view = await Analyze();
        view.GetProperty("error").GetString().Should().Contain("unvollständig");
        view.GetProperty("analyses").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Es_laeuft_immer_nur_eine_Analyse()
    {
        await SaveKey();
        var report = await Report();
        _claude.Gate = new();
        _claude.Replies.Enqueue(Stream("end_turn", report));
        (await Start(model: ClaudeAnalyst.Model)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await Start()).StatusCode.Should().Be(HttpStatusCode.Conflict);
        _claude.Gate.SetResult();
        (await Finished()).GetProperty("analyses").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Nach_90_Tagen_steht_daneben_was_wirklich_geschah()
    {
        await SaveKey();
        _claude.Replies.Enqueue(Stream("end_turn", await Report()));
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
        record.GetProperty("provider").GetString().Should().Be("claude");
        record.GetProperty("checks").GetInt32().Should().Be(2);
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=claude&posts=false")).GetProperty("input").GetString().Should().Contain("Deine bisherige Bilanz: Von 2 abgelaufenen Spannen");
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=gemini&posts=false")).GetProperty("input").GetString().Should().NotContain("Deine bisherige Bilanz");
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
        _claude.Replies.Enqueue(Stream("end_turn", [.. Search, JsonSerializer.Serialize(new
        {
            summary = "Notenbanken kaufen.", ranges, corrections = Array.Empty<object>(), signals = Array.Empty<object>(), chart = "c", risks = new[] { "r" }, events = Array.Empty<object>(), news = Array.Empty<object>(), validUntil = "", validReason = "",
            factors = new[] { new { topic = "centralbanks", effect = "good", term = "long", text = "x", url = "https://a.example/1" } },
        })]));
        _claude.Gate = new();
        (await _client.PostAsJsonAsync("/api/ai/analyses", new { provider = "claude", model = ClaudeAnalyst.Model, posts = true, kind = "commodities", id = "gold" })).StatusCode.Should().Be(HttpStatusCode.Accepted);
        var bitcoin = await View();
        (bitcoin.GetProperty("running").GetBoolean(), bitcoin.GetProperty("busy").GetString()).Should().Be((false, "Gold"), "bei Bitcoin läuft nichts, starten kann man trotzdem nicht");
        (await Start()).StatusCode.Should().Be(HttpStatusCode.Conflict);
        _claude.Gate.SetResult();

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
        var input = await _client.GetFromJsonAsync<JsonElement>("/api/ai/input?provider=claude&posts=true&kind=commodities&id=gold");
        var text = input.GetProperty("input").GetString()!;
        var sent = JsonDocument.Parse(_claude.Requests[^1].Body).RootElement.GetRawText();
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
    public async Task Belegtes_zu_gemeinsamen_Themen_geht_bei_Claude_an_den_naechsten_Wert_und_nie_an_Gemini()
    {
        await SaveGoods();
        async Task Save(string provider, string text) => await Edit(db =>
        {
            db.Add(new AiAnalysis
            {
                CreatedAtUtc = DateTimeOffset.UtcNow.AddHours(-3), Model = "m", Day = Today, Price = 1, CostUsd = null,
                Report = JsonSerializer.Serialize(new
                {
                    provider,
                    report = new
                    {
                        summary = "s", scenarios = Array.Empty<object>(), drivers = Array.Empty<object>(), chart = "", risks = Array.Empty<string>(), events = Array.Empty<object>(), news = Array.Empty<object>(),
                        factors = new[] { new { topic = "policy", effect = "bad", term = "long", text, url = "https://a.example/fed" }, new { topic = "etf", effect = "good", term = "short", text = "Zuflüsse", url = "https://a.example/etf" } },
                    },
                }),
            });
            return Task.CompletedTask;
        });
        await Save("claude", "Zins unverändert.");
        await Save("gemini", "Aus der Google-Suche.");

        async Task<string> Input(string provider) => (await _client.GetFromJsonAsync<JsonElement>($"/api/ai/input?provider={provider}&posts=false&kind=commodities&id=gold")).GetProperty("input").GetString()!;
        var sent = await Input("claude");
        sent.Should().Contain("## Schon nachgesehen").And.Contain("B1 Bitcoin").And.Contain("Zins unverändert.").And.NotContain("Zuflüsse").And.NotContain("Google-Suche").And.NotContain("a.example");
        (await Input("gemini")).Should().NotContain("Schon nachgesehen", "Google erlaubt das Weiterverwenden nicht");
    }

    [Fact]
    public async Task Jeder_Wert_hat_seine_eigene_Erneuerung_und_ohne_Einstellung_keine()
    {
        await SaveKey();
        (await _client.PutAsJsonAsync("/api/ai/renewal", new { renewal = "Daily", provider = "claude", posts = false, kind = "stocks", id = "world" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        async Task<string?> Renewal(string query) => (await _client.GetFromJsonAsync<JsonElement>("/api/ai" + query)).GetProperty("renewal").GetString();
        (await Renewal("?kind=stocks&id=world"), await Renewal("?kind=commodities&id=gold"), await Renewal("")).Should().Be(("Daily", "Off", "Off"));
        var renewed = await _client.PostAsync("/api/ai/renew?kind=stocks&id=world", null);
        (await renewed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("started").GetBoolean().Should().BeFalse("ohne Kurse gibt es nichts zu prüfen");

        foreach (var unknown in new[] { "?kind=stocks&id=gold", "?kind=crypto&id=ETH", "?id=gold" }) (await _client.GetAsync("/api/ai" + unknown)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.PostAsJsonAsync("/api/ai/analyses", new { provider = "claude", posts = false, kind = "stocks", id = "nix" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private const string GoogleKey = "test-test-test-test-test";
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

    private async Task SaveGoogleKey()
    {
        _gemini.Replies.Enqueue(GoogleModels);
        (await _client.PutAsJsonAsync("/api/ai/gemini/key", new { key = GoogleKey })).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Gemini_nennt_nur_passende_Modelle_und_antwortet_mit_Quellen_ohne_erfundene_Kosten()
    {
        await SaveGoogleKey();
        _gemini.Requests[0].Path.Should().Be("/v1beta/models");
        _gemini.Requests[0].Key.Should().Be(GoogleKey);
        var view = await View();
        HasKey(view, "gemini").Should().BeTrue();
        HasKey(view, "claude").Should().BeFalse("jeder Anbieter hat seinen eigenen Schlüssel");
        view.GetRawText().Should().NotContain(GoogleKey);

        _gemini.Replies.Enqueue(GoogleModels);
        (await _client.GetFromJsonAsync<JsonElement>("/api/ai/gemini/models")).EnumerateArray().Select(m => m.GetProperty("id").GetString()).Should().Equal("gemini-flash-latest", "gemini-3.8-flash");

        _gemini.Replies.Enqueue(GoogleModels);
        _gemini.Replies.Enqueue(Google(await Report()));
        view = await Analyze("gemini");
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

        var (path, _, _, sent) = _gemini.Requests[^1];
        path.Should().Be("/v1beta/models/gemini-flash-latest:generateContent");
        var body = JsonDocument.Parse(sent).RootElement;
        body.GetProperty("tools")[0].GetProperty("googleSearch").ValueKind.Should().Be(JsonValueKind.Object);
        body.GetProperty("generationConfig").GetProperty("responseJsonSchema").GetProperty("type").GetString().Should().Be("object");
        body.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString().Should().Be(AiPrompt.Instructions);
    }

    [Fact]
    public async Task Beitraege_von_X_gehen_nur_auf_Wunsch_mit()
    {
        await SaveGoogleKey();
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
            var a = (await Analyze("gemini", "gemini-3.8-flash", posts)).GetProperty("analyses")[0];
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
            return (await Analyze("gemini", "gemini-3.8-flash")).GetProperty("error").GetString();
        }

        _gemini.Replies.Enqueue((HttpStatusCode.BadRequest, """{"error":{"code":400,"message":"API key not valid.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}"""));
        var refused = await _client.PutAsJsonAsync("/api/ai/gemini/key", new { key = GoogleKey });
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("nimmt den Schl").And.NotContain(GoogleKey);

        await SaveGoogleKey();
        (await Failure((HttpStatusCode.TooManyRequests, "{}"))).Should().Contain("Kontingent");
        (await Failure((HttpStatusCode.BadRequest, """{"error":{"message":"Tool use with a response mime type: 'application/json' is unsupported"}}"""))).Should().Contain("neueres");
        (await Failure(Google("{}", "MAX_TOKENS"))).Should().Contain("zu lang");
        (await Failure((HttpStatusCode.OK, """{"promptFeedback":{"blockReason":"SAFETY"}}"""))).Should().Contain("abgelehnt");
        (await _client.PutAsJsonAsync("/api/ai/chatgpt/key", new { key = GoogleKey })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
