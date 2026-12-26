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

/// <summary>KI-Analyse über das echte SDK, mit nachgestellten Antworten des Dienstes.</summary>
public sealed class AiEndpointTests : IAsyncLifetime
{
    private const string Key = "sk-ant-test-0123456789";
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeClaude _claude = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class FakeClaude : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Status, string Body)> Replies { get; } = new();
        public List<(string Path, string? Key, string? Beta, string Body)> Requests { get; } = [];
        public TaskCompletionSource? Gate { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? Header(string name) => request.Headers.TryGetValues(name, out var v) ? string.Join(",", v) : null;
            Requests.Add((request.RequestUri!.AbsolutePath, request.Headers.Authorization?.ToString(), Header("anthropic-beta"), request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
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

    private const string Report = """
        {"summary":"Ruhige Lage.","scenarios":[{"direction":"up","probability":40,"reason":"r","trigger":"t"},{"direction":"sideways","probability":35,"reason":"r","trigger":"t"},{"direction":"down","probability":25,"reason":"r","trigger":"t"}],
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
            // Liquidationsbereiche: Quelle fällt aus, die Analyse läuft trotzdem.
            foreach (var name in KryptoSteuer.Api.Bitcoin.BitcoinSourceExtensions.ClientNames)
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
        (await _client.PutAsJsonAsync("/api/ai/key", new { key = Key })).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task<JsonElement> Analyze()
    {
        (await _client.PostAsync("/api/ai/analyses", null)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        return await Finished();
    }

    private async Task<JsonElement> Finished()
    {
        for (var i = 0; i < 100; i++)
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
        (await _client.PostAsync("/api/ai/analyses", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PutAsJsonAsync("/api/ai/key", new { key = "falsch" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _claude.Requests.Should().BeEmpty();

        _claude.Replies.Enqueue(Error(HttpStatusCode.Unauthorized, "authentication_error", "invalid x-api-key"));
        var refused = await _client.PutAsJsonAsync("/api/ai/key", new { key = Key });
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("nimmt den Schl").And.NotContain(Key);
        (await View()).GetProperty("hasKey").GetBoolean().Should().BeFalse();

        await SaveKey();
        _claude.Requests[^1].Path.Should().Be("/v1/models/" + ClaudeAnalyst.Model);
        _claude.Requests[^1].Key.Should().Be("Bearer " + Key);
        var view = await View();
        view.GetProperty("hasKey").GetBoolean().Should().BeTrue();
        view.GetRawText().Should().NotContain(Key);
        await using (var scope = _factory.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceSecrets.SingleAsync()).EncryptedValue.Should().NotContain(Key);

        (await _client.DeleteAsync("/api/ai/key")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("hasKey").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Analyse_setzt_eine_unterbrochene_Suche_fort_und_speichert_das_Ergebnis()
    {
        await SaveKey();
        _claude.Replies.Enqueue(Stream("pause_turn", ["Ich suche.", .. Search]));
        _claude.Replies.Enqueue(Stream("end_turn", "Noch ein Satz.", Report));

        var view = await Analyze();

        view.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null, view.GetRawText());
        var a = view.GetProperty("analyses")[0];
        a.GetProperty("report").GetProperty("summary").GetString().Should().Be("Ruhige Lage.");
        a.GetProperty("report").GetProperty("news").EnumerateArray().Select(n => n.GetProperty("url").GetString()).Should().Equal("https://a.example/1", null);
        a.GetProperty("model").GetString().Should().Be(ClaudeAnalyst.Model);
        // Zwei Anfragen zu je 10.000 und 2.000 Token und einer Suche.
        a.GetProperty("costUsd").GetDecimal().Should().Be(0.18m);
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
        first.GetProperty("tools")[0].GetProperty("max_uses").GetInt32().Should().Be(8);
        first.GetProperty("output_config").GetProperty("format").GetProperty("type").GetString().Should().Be("json_schema");
        // Gesendet wird genau, was die App vorher zeigt.
        var shown = await _client.GetFromJsonAsync<JsonElement>("/api/ai/input");
        first.GetProperty("system").GetString().Should().Be(shown.GetProperty("instructions").GetString());
        first.GetProperty("messages")[0].GetProperty("content").GetString().Should().Be(shown.GetProperty("input").GetString());

        var resumed = JsonDocument.Parse(_claude.Requests[2].Body).RootElement.GetProperty("messages");
        resumed.GetArrayLength().Should().Be(2);
        resumed[1].GetProperty("role").GetString().Should().Be("assistant");
        resumed[1].GetProperty("content")[2].GetProperty("content")[0].GetProperty("encrypted_content").GetString().Should().Be("geheim123");

        (await _client.DeleteAsync($"/api/ai/analyses/{a.GetProperty("id").GetString()}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await View()).GetProperty("analyses").GetArrayLength().Should().Be(0);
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
        _claude.Gate = new();
        _claude.Replies.Enqueue(Stream("end_turn", Report));
        (await _client.PostAsync("/api/ai/analyses", null)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await _client.PostAsync("/api/ai/analyses", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        _claude.Gate.SetResult();
        (await Finished()).GetProperty("analyses").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Nach_90_Tagen_steht_daneben_was_wirklich_geschah()
    {
        await SaveKey();
        _claude.Replies.Enqueue(Stream("end_turn", Report));
        await Analyze();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = await db.AiAnalyses.AsNoTracking().SingleAsync();
            // Kurs damals: ein Viertel unter dem heutigen.
            db.AiAnalyses.Add(new AiAnalysis { CreatedAtUtc = now.CreatedAtUtc.AddDays(-90), Model = now.Model, Day = now.Day.AddDays(-90), Price = now.Price * 0.75, Report = now.Report, CostUsd = 0.1m });
            await db.SaveChangesAsync();
        }

        var analyses = (await View()).GetProperty("analyses");
        analyses[0].GetProperty("outcome").ValueKind.Should().Be(JsonValueKind.Null, "neueste zuerst, noch offen");
        analyses[1].GetProperty("outcome").GetProperty("direction").GetString().Should().Be("up");
        analyses[1].GetProperty("outcome").GetProperty("change").GetDouble().Should().BeApproximately(33.3, 0.1);
    }
}
