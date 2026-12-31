using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using KryptoSteuer.Api.Social;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Social;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Beiträge von X über nachgestellte Antworten der offiziellen Schnittstelle, von Telegram über nachgebaute Seiten der öffentlichen Vorschau, von Notenbanken über nachgebaute Listen.</summary>
public sealed class SocialEndpointTests : IAsyncLifetime
{
    private const string Token = "AAAAtest%3Dtoken";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeX _x = new();
    private readonly FakeTelegram _telegram = new();
    private readonly FakeFeeds _feeds = new();
    private Rising _candles = null!;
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

    /// <summary>Baut die Seiten so auf wie t.me am 26.12.2026: 20 Beiträge je Seite, <c>?before=</c> für ältere, Weiterleitung bei unbekannten Kanälen.</summary>
    private sealed class FakeTelegram : HttpMessageHandler
    {
        public Dictionary<string, List<(long Id, DateTimeOffset At, string Html)>> Channels { get; } = new(StringComparer.OrdinalIgnoreCase) { ["WatcherGuru"] = [], ["bloomberg"] = [] };
        public HttpStatusCode? Failure { get; set; }
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            if (Failure is { } f) return Task.FromResult(new HttpResponseMessage(f));
            var name = request.RequestUri!.AbsolutePath.Split('/')[2];
            if (!Channels.TryGetValue(name, out var posts)) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new("https://t.me/" + name) } });
            var handle = Channels.Keys.Single(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
            var before = HttpUtility.ParseQueryString(request.RequestUri.Query)["before"] is { } b ? long.Parse(b) : long.MaxValue;
            var page = posts.Where(p => p.Id < before).OrderByDescending(p => p.Id).Take(20).Reverse().Select(p => $"""
                <div class="tgme_widget_message_wrap js-widget_message_wrap"><div class="tgme_widget_message js-widget_message" data-post="{handle}/{p.Id}">
                {p.Html}
                <div class="tgme_widget_message_footer"><a class="tgme_widget_message_date" href="https://t.me/{handle}/{p.Id}"><time datetime="{p.At:yyyy-MM-dd'T'HH:mm:sszzz}" class="time">10:00</time></a></div></div></div>
                """);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"""
                <!DOCTYPE html><html><body><div class="tgme_channel_info"><div class="tgme_channel_info_header_title"><span dir="auto">Kanal {handle}</span></div>{(handle == "bloomberg" ? """<div class="tgme_channel_info_header_labels"><i class="verified-icon"> ✔</i></div>""" : "")}
                <div class="tgme_channel_info_header_username"><a href="https://t.me/{handle}">@{handle}</a></div></div>{string.Concat(page)}</body></html>
                """, null, "text/html") });
        }
    }

    /// <summary>Baut die Listen so auf wie Fed und EZB am 30.12.2026.</summary>
    private sealed class FakeFeeds : HttpMessageHandler
    {
        public Dictionary<string, string> Items { get; } = new() { ["/feeds/press_monetary.xml"] = "", ["/rss/press.html"] = "" };
        public List<string> Requests { get; } = [];
        public string? Broken { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(path);
            return Task.FromResult(path == Broken ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : new(HttpStatusCode.OK) { Content = new StringContent($"""<?xml version="1.0" encoding="utf-8" ?><rss version="2.0"><channel><title>Liste</title>{Items[path]}</channel></rss>""", null, "text/xml") });
        }
    }

    private void Release(string list, string link, double hoursAgo, string title) =>
        _feeds.Items[list] += $"<item><title> {title}</title><link><![CDATA[{link}]]></link><pubDate>{_clock.Now.AddHours(-hoursAgo):ddd, dd MMM yyyy HH:mm:ss} +0000</pubDate></item>";

    /// <summary>Kurs steigt je Stunde um 1.</summary>
    private sealed class Rising(TimeProvider clock) : ICandleSource
    {
        public List<string> Asked { get; } = [];
        public Task<IReadOnlyList<Candle>> GetAsync(string symbol, Timeframe timeframe, DateTimeOffset from, CancellationToken cancellationToken)
        {
            lock (Asked) Asked.Add(symbol);
            var hours = (int)(clock.GetUtcNow() - from).TotalHours + 1;
            return Task.FromResult<IReadOnlyList<Candle>>([.. Enumerable.Range(0, hours).Select(i => new Candle(from.AddHours(i), 1000 + i, 1001 + i, 1000 + i, 1001 + i, 1))]);
        }
    }

    private static string Body(string html) => $"""<div class="tgme_widget_message_text js-message_text" dir="auto">{html}</div>""";
    private void Channel(string name, long id, double hoursAgo, string html) => _telegram.Channels[name].Add((id, _clock.Now.AddHours(-hoursAgo), html));

    public async Task InitializeAsync()
    {
        _candles = new(_clock);
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(_clock);
            services.AddHttpClient(XSource.ClientName).ConfigurePrimaryHttpMessageHandler(() => _x);
            services.AddHttpClient(TelegramSource.ClientName).ConfigurePrimaryHttpMessageHandler(() => _telegram);
            services.AddHttpClient(FeedSource.ClientName).ConfigurePrimaryHttpMessageHandler(() => _feeds);
            services.AddSingleton<ICandleSource>(_candles);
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
    private static JsonElement[] Accounts(JsonElement view, string platform) => [.. view.GetProperty("accounts").EnumerateArray().Where(a => a.GetProperty("platform").GetString() == platform)];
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
        Accounts(await _client.GetFromJsonAsync<JsonElement>("/api/social"), "X").Should().BeEmpty();

        _x.Failure = null;
        _x.Users.Remove("kryptowolfger");
        (await SaveKey()).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _x.Authorization.Should().Be("Bearer " + Token);
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/social");
        view.GetRawText().Should().NotContain(Token);
        view.GetProperty("hasKey").GetBoolean().Should().BeTrue();
        var accounts = Accounts(view, "X").ToDictionary(a => a.GetProperty("handle").GetString()!, a => a.GetProperty("error").GetString());
        accounts["WatcherGuru"].Should().BeNull();
        accounts["KryptoWolfGER"].Should().Contain("nicht");
        accounts.Should().ContainKeys("financialjuice", "KobeissiLetter");
        await using var scope = _factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().ServiceSecrets.SingleAsync()).EncryptedValue.Should().NotContain(Token);
    }

    /// <summary>Die beiden Konten, für die es hier Beiträge gibt; die Zahl der Konten bestimmt, wie sich die Tagesgrenze verteilt.</summary>
    private async Task OnlyTwo()
    {
        foreach (var other in new[] { "financialjuice", "KobeissiLetter" }) (await _client.DeleteAsync($"/api/social/accounts/X/{other}")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Abruf_holt_nur_Neues_hoechstens_alle_30_Minuten()
    {
        await SaveKey();
        await OnlyTwo();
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
        await OnlyTwo();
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
            var response = await _client.PostAsJsonAsync("/api/social/accounts", new { platform = "X", handle });
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString()!;
        }

        (await Refused("zwei Worte")).Should().Contain("höchstens 15");
        (await Refused("@watcherguru")).Should().Contain("steht schon");
        (await Refused("gibtsnicht")).Should().Contain("gibt es auf X nicht");
        (await _client.PostAsJsonAsync("/api/social/accounts", new { platform = "X", handle = "https://x.com/third" })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        Post("33", 5, 1, "von third");
        Texts(await Refresh()).Should().Equal("von third");
        (await _client.DeleteAsync("/api/social/accounts/X/third")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.DeleteAsync("/api/social/accounts/X/third")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        Texts(await _client.GetFromJsonAsync<JsonElement>("/api/social")).Should().BeEmpty();
    }

    [Fact]
    public async Task Telegram_liefert_ohne_Schluessel_reinen_Text_und_kostet_nichts()
    {
        Channel("WatcherGuru", 10, 80, Body("zu alt"));
        Channel("WatcherGuru", 11, 3, Body("""<b>JUST IN:</b> <i class="emoji" style="background-image:url('//telegram.org/x.png')"><b>🇷🇺</b></i> Bank &amp; Co.<br/><br/><a href="https://t.me/WatcherGuru">@WatcherGuru</a>"""));
        // Mit Bild liegt der Text doppelt verschachtelt.
        Channel("WatcherGuru", 12, 2, Body(Body("Zweite Meldung")));
        Channel("WatcherGuru", 13, 1.5, """<a class="tgme_widget_message_photo_wrap"></a>""");
        Channel("WatcherGuru", 14, 1.2, """<div class="tgme_widget_message_forwarded_from">Von Werbung</div>""" + Body("Weitergeleitet"));
        Channel("bloomberg", 5, 1, """<div class="tgme_widget_message_text js-message_reply_text">Alter Beitrag</div>""" + Body("Antwort &lt;script&gt;"));

        var view = await Refresh();

        Texts(view).Should().Equal("Antwort <script>", "Zweite Meldung", "JUST IN: 🇷🇺 Bank & Co.");
        var post = view.GetProperty("posts")[0];
        (post.GetProperty("platform").GetString(), post.GetProperty("name").GetString(), post.GetProperty("url").GetString()).Should().Be(("Telegram", "Kanal bloomberg", "https://t.me/bloomberg/5"));
        view.GetProperty("readToday").GetInt32().Should().Be(0);
        view.GetProperty("hasKey").GetBoolean().Should().BeFalse();
        _x.Requests.Should().BeEmpty();

        var before = _telegram.Requests.Count;
        Channel("bloomberg", 6, 0, Body("neu"));
        await Refresh();
        _telegram.Requests.Count.Should().Be(before, "höchstens alle 5 Minuten");
        _clock.Now = _clock.Now.AddMinutes(6);
        Texts(await Refresh()).Should().HaveCount(4).And.StartWith("neu");
        _telegram.Requests.Count.Should().Be(before + 2, "die erste Seite reicht bis zum letzten bekannten Beitrag");
    }

    [Fact]
    public async Task Telegram_blaettert_zurueck_aber_hoechstens_drei_Seiten()
    {
        for (var i = 1; i <= 90; i++) Channel("WatcherGuru", i, 60 - i * 0.5, Body($"Nr. {i}"));
        Texts(await Refresh()).Should().HaveCount(60).And.StartWith("Nr. 90").And.EndWith("Nr. 31");
        _telegram.Requests.Count(r => r.AbsolutePath.EndsWith("WatcherGuru", StringComparison.Ordinal)).Should().Be(3);
    }

    [Fact]
    public async Task Eine_gestoerte_Plattform_haelt_die_andere_nicht_auf()
    {
        await SaveKey();
        Post("11", 101, 2, "von X");
        _telegram.Failure = HttpStatusCode.BadGateway;
        var view = await Refresh();
        view.GetProperty("error").GetString().Should().Contain("Telegram");
        Texts(view).Should().Equal("von X");

        _telegram.Failure = null;
        Channel("WatcherGuru", 7, 1, Body("von Telegram"));
        _telegram.Channels.Remove("bloomberg");
        view = await Refresh();
        view.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
        Texts(view).Should().Equal("von Telegram", "von X");
        Accounts(view, "Telegram").Single(a => a.GetProperty("handle").GetString() == "bloomberg").GetProperty("error").GetString().Should().Contain("nicht öffentlich");
    }

    private async Task<JsonElement> News(string coin = "BTC")
    {
        for (var i = 0; i < 100; i++)
        {
            var view = await _client.GetFromJsonAsync<JsonElement>($"/api/news/{coin}");
            if (!view.GetProperty("refreshing").GetBoolean()) return view;
            await Task.Delay(50);
        }

        throw new TimeoutException("Meldungen werden nicht fertig.");
    }

    [Fact]
    public async Task Meldungen_kommen_eingeordnet_mit_Kursbewegung_und_kosten_nichts()
    {
        await SaveKey();
        var asked = _x.Requests.Count;
        Channel("WatcherGuru", 11, 26, Body("JUST IN: Federal Reserve cuts interest rates.<br/><br/>@WatcherGuru"));
        Channel("WatcherGuru", 12, 2, Body("BREAKING: Missiles hit harbour, Solana falls."));
        Channel("WatcherGuru", 13, 1, Body("Manifesting a bull run."));

        var view = await News();

        var items = view.GetProperty("items").EnumerateArray().ToArray();
        items.Select(i => i.GetProperty("topic").GetString()).Should().Equal("Other", "Conflict", "Rates");
        items.Select(i => i.GetProperty("isNews").GetBoolean()).Should().Equal(false, true, true);
        items[1].GetProperty("tone").GetString().Should().Be("Bad");
        items[1].GetProperty("move").GetProperty("symbol").GetString().Should().Be("SOL");
        items[2].GetProperty("move").GetProperty("percent").GetDouble().Should().BeGreaterThan(0);
        (view.GetProperty("balance").GetProperty("good").GetInt32(), view.GetProperty("balance").GetProperty("bad").GetInt32()).Should().Be((1, 1));
        // Der Tag davor ist abgeschlossen und bleibt als Zahl.
        view.GetProperty("record").GetProperty("days").GetInt32().Should().Be(1);
        _x.Requests.Count.Should().Be(asked, "X kostet Geld und wird hier nicht gefragt");
        _candles.Asked.Should().BeEquivalentTo("BTC", "SOL");

        var before = _telegram.Requests.Count;
        await News();
        _telegram.Requests.Count.Should().Be(before, "höchstens alle 5 Minuten");
        (await _client.GetAsync("/api/news/UNBEKANNT")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Faellt_Telegram_aus_bleiben_die_alten_Meldungen_mit_Hinweis()
    {
        Channel("WatcherGuru", 11, 3, Body("JUST IN: Fed cuts interest rates."));
        await News();
        _telegram.Failure = HttpStatusCode.BadGateway;
        _clock.Now = _clock.Now.AddMinutes(6);
        var view = await News();
        view.GetProperty("items").GetArrayLength().Should().Be(1);
        view.GetProperty("error").GetString().Should().Contain("Telegram");
    }

    [Fact]
    public async Task Notenbanken_melden_direkt_ohne_Reden_und_ohne_fremde_Verweise()
    {
        const string fed = "/feeds/press_monetary.xml", ecb = "/rss/press.html";
        Release(fed, "https://www.federalreserve.gov/newsevents/pressreleases/monetary1a.htm", 2, "Federal Reserve issues FOMC statement");
        Release(fed, "https://www.federalreserve.gov/newsevents/pressreleases/monetary0a.htm", 100, "Zu alt");
        Release(fed, "https://evil.example/a.htm", 1, "Fremder Verweis");
        Release(ecb, "https://www.ecb.europa.eu//press/pr/date/2026/html/ecb.mp1.en.html", 3, "Monetary policy decisions");
        Release(ecb, "https://www.ecb.europa.eu//press/key/date/2026/html/ecb.sp1.en.html", 1, "Someone: A speech");

        var view = await News();
        var items = view.GetProperty("items").EnumerateArray().ToArray();
        items.Select(i => (i.GetProperty("title").GetString(), i.GetProperty("name").GetString(), i.GetProperty("url").GetString(), i.GetProperty("isNews").GetBoolean(), i.GetProperty("topic").GetString())).Should().Equal(
            ("Federal Reserve issues FOMC statement", "US-Notenbank (Fed)", "https://www.federalreserve.gov/newsevents/pressreleases/monetary1a.htm", true, "Rates"),
            ("Monetary policy decisions", "Europäische Zentralbank", "https://www.ecb.europa.eu/press/pr/date/2026/html/ecb.mp1.en.html", true, "Rates"));
        view.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);

        var asked = _feeds.Requests.Count;
        _clock.Now = _clock.Now.AddMinutes(6);
        await News();
        _feeds.Requests.Count.Should().Be(asked, "höchstens alle 10 Minuten");
        _clock.Now = _clock.Now.AddMinutes(6);
        _feeds.Broken = fed;
        view = await News();
        view.GetProperty("error").GetString().Should().Contain("Fed");
        view.GetProperty("items").GetArrayLength().Should().Be(2, "schon Gelesenes bleibt und kommt nicht doppelt");
    }

    [Fact]
    public async Task Amtliche_Quellen_lassen_sich_ab_und_wieder_anschalten()
    {
        async Task<Dictionary<string, bool>> Feeds() => (await _client.GetFromJsonAsync<JsonElement>("/api/social")).GetProperty("feeds").EnumerateArray().ToDictionary(f => f.GetProperty("handle").GetString()!, f => f.GetProperty("on").GetBoolean());
        (await Feeds()).Should().BeEquivalentTo(new Dictionary<string, bool> { ["fed"] = true, ["ecb"] = true });
        (await _client.DeleteAsync("/api/social/accounts/Feed/ecb")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Feeds())["ecb"].Should().BeFalse();
        await Refresh();
        _feeds.Requests.Should().Equal("/feeds/press_monetary.xml");
        (await _client.PostAsJsonAsync("/api/social/accounts", new { platform = "Feed", handle = "ecb" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Feeds())["ecb"].Should().BeTrue();
        (await _client.PostAsJsonAsync("/api/social/accounts", new { platform = "Feed", handle = "https://evil.example/rss" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Bestaetigte_Kanaele_sind_gekennzeichnet_und_Bloomberg_braucht_kein_JUST_IN()
    {
        Channel("bloomberg", 5, 1, Body("Chipmaker unveils new factory plan."));
        Channel("bloomberg", 6, 0.5, Body("LIVE NOW: Reporters answer your questions."));
        var items = (await News()).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("isNews").GetBoolean());
        items.Should().Equal(false, true);
        Accounts(await _client.GetFromJsonAsync<JsonElement>("/api/social"), "Telegram").ToDictionary(a => a.GetProperty("handle").GetString()!, a => a.GetProperty("verified").GetBoolean())
            .Should().BeEquivalentTo(new Dictionary<string, bool> { ["WatcherGuru"] = false, ["bloomberg"] = true });
    }

    [Fact]
    public async Task An_die_KI_gehen_nur_Beitraege_von_X()
    {
        await SaveKey();
        Post("11", 101, 2, "von X");
        Channel("WatcherGuru", 7, 1, Body("von Telegram"));
        await Refresh();
        await using var scope = _factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<SocialService>().ForAiAsync(default)).Select(p => p.Text).Should().Equal("von X");
    }

    [Fact]
    public async Task Kanaele_lassen_sich_hinzufuegen_und_bleiben_entfernt()
    {
        _telegram.Channels["Neuer_Kanal"] = [(1, _clock.Now, Body("hallo"))];
        async Task<HttpResponseMessage> Add(string handle) => await _client.PostAsJsonAsync("/api/social/accounts", new { platform = "Telegram", handle });
        (await (await Add("@gibtesnicht")).Content.ReadAsStringAsync()).Should().Contain("kein öffentlicher Kanal");
        (await (await Add("t.me/watcherguru")).Content.ReadAsStringAsync()).Should().Contain("steht schon");
        (await Add("https://t.me/s/neuer_kanal")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/social");
        Texts(view).Should().Equal("hallo");
        Accounts(view, "Telegram").Select(a => a.GetProperty("handle").GetString()).Should().BeEquivalentTo("WatcherGuru", "bloomberg", "Neuer_Kanal");

        (await _client.DeleteAsync("/api/social/accounts/Telegram/WatcherGuru")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await SaveKey();
        Accounts(await Refresh(), "Telegram").Should().HaveCount(2);
    }

    [Theory]
    [InlineData("t.me/WatcherGuru", "WatcherGuru")]
    [InlineData("https://t.me/s/bloomberg", "bloomberg")]
    [InlineData("https://t.me/bloomberg/8378", "bloomberg")]
    [InlineData("@abc", null)]
    [InlineData("https://t.me/+geheim", null)]
    [InlineData("https://x.com/WatcherGuru", null)]
    public void Kanal_wird_aus_jeder_ueblichen_Schreibweise_gelesen(string input, string? expected) => SocialService.Normalize(SocialPlatform.Telegram, input).Should().Be(expected);

    [Theory]
    [InlineData("@WatcherGuru", "WatcherGuru")]
    [InlineData(" https://x.com/WatcherGuru/status/1 ", "WatcherGuru")]
    [InlineData("https://twitter.com/@a_1", "a_1")]
    [InlineData("https://evil.example/WatcherGuru", null)]
    [InlineData("a,b", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Name_wird_aus_jeder_ueblichen_Schreibweise_gelesen(string? input, string? expected) => SocialService.Normalize(SocialPlatform.X, input).Should().Be(expected);
}
