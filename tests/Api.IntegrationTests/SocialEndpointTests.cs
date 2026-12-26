using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using KryptoSteuer.Api.Social;
using KryptoSteuer.Application.Social;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Beiträge von X über nachgestellte Antworten der offiziellen Schnittstelle.</summary>
public sealed class SocialEndpointTests : IAsyncLifetime
{
    private const string Token = "AAAAtest%3Dtoken";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeX _x = new();
    private readonly Clock _clock = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeX : HttpMessageHandler
    {
        public Dictionary<string, string> Users { get; } = new() { ["watcherguru"] = "11", ["kryptowolfger"] = "22", ["third"] = "33" };
        public List<(string User, long Id, DateTimeOffset At, string Text)> Posts { get; } = [];
        public (HttpStatusCode, string)? Failure { get; set; }
        public List<Uri> Requests { get; } = [];
        public string? Authorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            Authorization = request.Headers.Authorization?.ToString();
            if (Failure is { } f) return Task.FromResult(Json(f.Item1, f.Item2));
            var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
            if (request.RequestUri.AbsolutePath == "/2/users/by")
            {
                var found = query["usernames"]!.Split(',').Where(h => Users.ContainsKey(h.ToLowerInvariant())).Select(h => new { id = Users[h.ToLowerInvariant()], username = h.ToLowerInvariant() == "watcherguru" ? "WatcherGuru" : h, name = "Name " + h }).ToArray();
                return Task.FromResult(Json(HttpStatusCode.OK, found.Length == 0 ? """{"errors":[{"title":"Not Found Error"}]}""" : JsonSerializer.Serialize(new { data = found })));
            }

            var max = int.Parse(query["max_results"]!);
            max.Should().BeInRange(5, 100, "andere Werte lehnt X ab");
            var user = request.RequestUri.AbsolutePath.Split('/')[3];
            var hits = Posts.Where(p => p.User == user && (query["since_id"] is { } since ? p.Id > long.Parse(since) : p.At >= DateTimeOffset.Parse(query["start_time"]!))).OrderByDescending(p => p.Id).Take(max)
                .Select(p => p.Text.Length > 280
                    ? (object)new { id = p.Id.ToString(), created_at = p.At.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), text = p.Text[..280], note_post = new { text = p.Text } }
                    : new { id = p.Id.ToString(), created_at = p.At.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), text = p.Text }).ToArray();
            return Task.FromResult(Json(HttpStatusCode.OK, hits.Length == 0 ? """{"meta":{"result_count":0}}""" : JsonSerializer.Serialize(new { data = hits })));
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status) { Content = new StringContent(body, null, "application/json") };
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(_clock);
            services.AddHttpClient(XSource.ClientName).ConfigurePrimaryHttpMessageHandler(() => _x);
        }));
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private async Task<HttpResponseMessage> SaveKey() => await _client.PutAsJsonAsync("/api/social/key", new { key = Token });
    private async Task<JsonElement> Refresh() => await (await _client.PostAsync("/api/social/refresh", null)).Content.ReadFromJsonAsync<JsonElement>();
    private static string?[] Texts(JsonElement view) => [.. view.GetProperty("posts").EnumerateArray().Select(p => p.GetProperty("text").GetString())];
    private void Post(string user, long id, double hoursAgo, string text = "x") => _x.Posts.Add((user, id, _clock.Now.AddHours(-hoursAgo), text));

    [Fact]
    public async Task Ohne_Schluessel_fragt_die_App_nichts_ab()
    {
        var view = await Refresh();
        view.GetProperty("hasKey").GetBoolean().Should().BeFalse();
        view.GetProperty("posts").GetArrayLength().Should().Be(0);
        _x.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Einrichten_prueft_den_Schluessel_und_schlaegt_Konten_vor()
    {
        _x.Failure = (HttpStatusCode.Unauthorized, """{"title":"Unauthorized","status":401}""");
        var refused = await SaveKey();
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("Bearer Token").And.NotContain(Token);
        (await _client.GetFromJsonAsync<JsonElement>("/api/social")).GetProperty("accounts").GetArrayLength().Should().Be(0);

        _x.Failure = null;
        _x.Users.Remove("kryptowolfger");
        (await SaveKey()).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _x.Authorization.Should().Be("Bearer " + Token);
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/social");
        view.GetRawText().Should().NotContain(Token);
        view.GetProperty("hasKey").GetBoolean().Should().BeTrue();
        var accounts = view.GetProperty("accounts").EnumerateArray().ToDictionary(a => a.GetProperty("handle").GetString()!, a => a.GetProperty("error").GetString());
        accounts["WatcherGuru"].Should().BeNull();
        accounts["KryptoWolfGER"].Should().Contain("nicht");
        await using var scope = _factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceSecrets.SingleAsync()).EncryptedValue.Should().NotContain(Token);
    }

    [Fact]
    public async Task Abruf_holt_nur_Neues_hoechstens_alle_30_Minuten()
    {
        await SaveKey();
        Post("11", 100, 80, "zu alt für den ersten Abruf");
        Post("11", 101, 2, "Bitcoin &amp; Gold");
        Post("22", 102, 1, new string('y', 400));
        var before = _x.Requests.Count;

        var view = await Refresh();
        Texts(view).Should().Equal(new string('y', 400), "Bitcoin & Gold");
        view.GetProperty("posts")[1].GetProperty("url").GetString().Should().Be("https://x.com/WatcherGuru/status/101");
        view.GetProperty("readToday").GetInt32().Should().Be(2);
        view.GetProperty("costUsd").GetDecimal().Should().Be(0.01m);
        _x.Requests.Count.Should().Be(before + 2, "die Kennungen sind schon bekannt");

        Post("11", 103, 0, "neu");
        Texts(await Refresh()).Should().HaveCount(2);
        _x.Requests.Count.Should().Be(before + 2);

        _clock.Now = _clock.Now.AddMinutes(31);
        view = await Refresh();
        Texts(view).Should().HaveCount(3).And.StartWith("neu");
        view.GetProperty("readToday").GetInt32().Should().Be(3, "schon gelesene Beiträge werden nicht noch einmal bezahlt");
    }

    [Fact]
    public async Task Tagesgrenze_gilt_fuer_alle_Konten_zusammen_und_am_naechsten_Tag_neu()
    {
        await SaveKey();
        (await _client.PutAsJsonAsync("/api/social/settings", new { dailyPosts = 21 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PutAsJsonAsync("/api/social/settings", new { dailyPosts = 20 })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        for (var i = 0; i < 60; i++) Post(i % 2 == 0 ? "11" : "22", 1000 + i, 1);

        var view = await Refresh();
        view.GetProperty("readToday").GetInt32().Should().Be(20);
        for (var i = 0; i < 20; i++) Post("11", 2000 + i, 0);
        _clock.Now = _clock.Now.AddHours(1);
        (await Refresh()).GetProperty("readToday").GetInt32().Should().Be(20);

        _clock.Now = _clock.Now.AddDays(1);
        view = await Refresh();
        var today = view.GetProperty("readToday").GetInt32();
        today.Should().BeInRange(10, 20, "wer zuletzt drankommt, darf nutzen, was die anderen übrig lassen");
        view.GetProperty("readMonth").GetInt32().Should().Be(20 + today);
    }

    [Fact]
    public async Task Leeres_Guthaben_wird_gemeldet_und_alte_Beitraege_bleiben_bis_sie_30_Tage_alt_sind()
    {
        await SaveKey();
        Post("11", 101, 2, "alt");
        await Refresh();
        _clock.Now = _clock.Now.AddHours(1);
        _x.Failure = (HttpStatusCode.PaymentRequired, """{"title":"CreditsDepleted"}""");
        var view = await Refresh();
        view.GetProperty("error").GetString().Should().Contain("Guthaben");
        Texts(view).Should().Equal("alt");

        _clock.Now = _clock.Now.AddDays(31);
        Texts(await Refresh()).Should().BeEmpty();
        await using var scope = _factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().SocialPosts.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Konten_lassen_sich_hinzufuegen_und_samt_Beitraegen_entfernen()
    {
        await SaveKey();
        async Task<string> Refused(string handle)
        {
            var response = await _client.PostAsJsonAsync("/api/social/accounts", new { handle });
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString()!;
        }

        (await Refused("zwei Worte")).Should().Contain("höchstens 15");
        (await Refused("@watcherguru")).Should().Contain("steht schon");
        (await Refused("gibtsnicht")).Should().Contain("gibt es auf X nicht");
        (await _client.PostAsJsonAsync("/api/social/accounts", new { handle = "https://x.com/third" })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        Post("33", 5, 1, "von third");
        Texts(await Refresh()).Should().Equal("von third");
        (await _client.DeleteAsync("/api/social/accounts/third")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.DeleteAsync("/api/social/accounts/third")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        Texts(await _client.GetFromJsonAsync<JsonElement>("/api/social")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("@WatcherGuru", "WatcherGuru")]
    [InlineData(" https://x.com/WatcherGuru/status/1 ", "WatcherGuru")]
    [InlineData("https://twitter.com/@a_1", "a_1")]
    [InlineData("https://evil.example/WatcherGuru", null)]
    [InlineData("a,b", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Name_wird_aus_jeder_ueblichen_Schreibweise_gelesen(string? input, string? expected) => SocialService.Normalize(input).Should().Be(expected);
}
