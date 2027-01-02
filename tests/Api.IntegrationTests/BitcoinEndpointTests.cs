using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Bitcoin;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Bitcoin-Bereich von der Quelle bis zur Schnittstelle, mit nachgestellten Antworten statt Internet.</summary>
public sealed class BitcoinEndpointTests : IAsyncLifetime
{
    private static readonly DateOnly First = new(2010, 7, 18);
    /// <summary>Jedes Mal neu: Läuft die Testreihe über Mitternacht, gilt sonst noch gestern.</summary>
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeWeb _web = new();
    private readonly LogLines _logs = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    /// <summary>Alles, was die App protokolliert.</summary>
    private sealed class LogLines : ILoggerProvider, ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Lines { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Lines.Enqueue(formatter(state, exception) + exception);
        public void Dispose() { }
    }

    /// <summary>Beantwortet alle Adressen der Quellen; <see cref="Down"/> lässt einzelne ausfallen.</summary>
    private sealed class FakeWeb : HttpMessageHandler
    {
        public HashSet<string> Down { get; } = [];
        public List<Uri> Requests { get; } = [];
        /// <summary>Diese Quellen antworten erst nach einem Zeichen.</summary>
        public System.Collections.Concurrent.ConcurrentDictionary<string, TaskCompletionSource> Slow { get; } = [];
        /// <summary>Schlüssel, die FRED kennt.</summary>
        public HashSet<string> FredKeys { get; } = [];

        private static string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static long Ms(DateOnly d) => new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeMilliseconds();
        private static int N(Uri u, string name) => int.Parse(System.Web.HttpUtility.ParseQueryString(u.Query)[name]!, CultureInfo.InvariantCulture);
        public static double Price(DateOnly d) => 1000 + d.DayNumber - First.DayNumber;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Slow.TryGetValue(request.RequestUri!.Host, out var sign)) await sign.Task.WaitAsync(cancellationToken);
            return await AnswerAsync(request);
        }

        private Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request)
        {
            var url = request.RequestUri!;
            lock (Requests) Requests.Add(url);
            if (Down.Contains(url.Host)) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var query = System.Web.HttpUtility.ParseQueryString(url.Query);
            if (url.Host == "api.stlouisfed.org" && !FredKeys.Contains(query["api_key"]!))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("{\"error_code\":400,\"error_message\":\"Bad Request.  The value for variable api_key is not registered.\"}") });
            string Days(DateOnly from, DateOnly to, Func<DateOnly, string> row) =>
                string.Join(",", Enumerable.Range(0, Math.Max(0, to.DayNumber - from.DayNumber + 1)).Select(i => row(from.AddDays(i))));
            var body = (url.Host, url.AbsolutePath) switch
            {
                // Die Historie endet zwei Tage vor heute, wie beim echten Anbieter.
                ("community-api.coinmetrics.io", _) => "{\"data\":[" + Days(query["start_time"] is { } s ? DateOnly.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture) : First, Today.AddDays(-2),
                    d => $"{{\"asset\":\"btc\",\"time\":\"{D(d)}T00:00:00.000000000Z\",\"PriceUSD\":\"{Price(d).ToString(CultureInfo.InvariantCulture)}\"}}") + "]}",
                ("data-api.binance.vision", "/api/v3/klines") when query["interval"] == "1h" =>
                    "[" + string.Join(",", Enumerable.Range(0, 5).Select(i => $"[{Hour(i).ToUnixTimeMilliseconds()},\"100\",\"100\",\"100\",\"100\",\"1\"]")) + "]",
                ("data-api.binance.vision", "/api/v3/klines") => Klines(url, query),
                ("data-api.binance.vision", _) => "[{\"symbol\":\"BTCUSDT\",\"lastPrice\":\"8000.5\",\"priceChangePercent\":\"-1.25\"},{\"symbol\":\"BTCEUR\",\"lastPrice\":\"7000.25\",\"priceChangePercent\":\"-1.2\"}]",
                ("api.alternative.me", _) => "{\"data\":[" + string.Join(",", Enumerable.Range(0, 3).Select(i => $"{{\"value\":\"{20 + i}\",\"timestamp\":\"{Ms(Today.AddDays(-i)) / 1000}\"}}")) + "]}",
                ("fred.stlouisfed.org", _) when query["id"] == "WALCL" => $"observation_date,WALCL\n2003-01-01,700000\n{D(Today.AddDays(-7))},6500000\n{D(Today)},6600000\n",
                ("bitview.space", _) when query["index"] == "week1" => $"{query["series"]}\n2009-01-05,,,,\n" + string.Join("\n", Enumerable.Range(0, 900).Select(i => new DateOnly(2010, 7, 12).AddDays(i * 7)).Where(d => d <= Today).Select(d => $"{D(d)},100,99999,50,110")) + "\n",
                ("bitview.space", _) => $"{query["series"]}\n{D(Today.AddDays(-2))},\n{D(Today.AddDays(-1))},{(query["series"]!.Contains("terminal", StringComparison.Ordinal) ? "9000" : "500.123")}\n",
                ("fred.stlouisfed.org", _) => $"observation_date,DFEDTARU\n2008-12-16,0.25\n2008-12-17,.\n2015-12-17,0.50\n{D(Today)},3.75\n",
                ("api.stlouisfed.org", "/fred/series/observations") => $"{{\"observations\":[{{\"date\":\"2015-12-17\",\"value\":\"0.50\"}},{{\"date\":\"2015-12-18\",\"value\":\".\"}},{{\"date\":\"{D(Today)}\",\"value\":\"3.75\"}}]}}",
                ("www.okx.com", _) => OpenInterest(query["end"] is { } e ? long.Parse(e, CultureInfo.InvariantCulture) : long.MaxValue),
                _ => throw new InvalidOperationException($"Unerwartete Adresse {url}"),
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });

            string Klines(Uri u, System.Collections.Specialized.NameValueCollection q)
            {
                var from = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(q["startTime"]!, CultureInfo.InvariantCulture)).UtcDateTime);
                var to = from.AddDays(N(u, "limit") - 1);
                return "[" + Days(from, to < Today ? to : Today, d => $"[{Ms(d)},\"1\",\"1\",\"1\",\"{(Price(d) + 0.5).ToString(CultureInfo.InvariantCulture)}\",\"1\"]") + "]";
            }
        }

        private static DateTimeOffset Hour(int i) => new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero).AddHours(i - 10);

        /// <summary>Je Seite zwei Stunden, neueste zuerst; Stunde 2 fehlt.</summary>
        private static string OpenInterest(long end) =>
            "{\"code\":\"0\",\"data\":[" + string.Join(",", new[] { 4, 3, 1, 0 }.Where(i => Hour(i).ToUnixTimeMilliseconds() < end).Take(2)
                .Select(i => $"[\"{Hour(i).ToUnixTimeMilliseconds()}\",\"9\",\"{1000 + 100 * i}\",\"9\"]")) + "]}";
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILoggerProvider>(_logs);
            foreach (var name in KryptoSteuer.Api.Bitcoin.BitcoinSourceExtensions.ClientNames)
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => _web);
        }));
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private async Task<JsonElement> Refresh()
    {
        for (var i = 0; i < 300; i++)
        {
            var view = await (await _client.PostAsync("/api/bitcoin/refresh", null)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
            if (!view.GetProperty("refreshing").GetBoolean()) return view;
            await Task.Delay(100);
        }

        throw new TimeoutException("Der Abruf ist nicht fertig geworden.");
    }

    [Fact]
    public async Task Eine_langsame_Quelle_haelt_die_Seite_nicht_auf()
    {
        await Refresh();
        _factory.Services.GetRequiredService<BitcoinRefreshState>().Forget();
        _web.Slow["fred.stlouisfed.org"] = new();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var view = await (await _client.PostAsync("/api/bitcoin/refresh", null)).Content.ReadFromJsonAsync<JsonElement>();
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
        view.GetProperty("refreshing").GetBoolean().Should().BeTrue();
        view.GetProperty("closes").GetArrayLength().Should().BeGreaterThan(1000, "der gespeicherte Stand steht schon da");
        (await _client.GetAsync("/api/bitcoin/liquidations")).EnsureSuccessStatusCode();

        _web.Slow["fred.stlouisfed.org"].SetResult();
        (await Refresh()).GetProperty("refreshing").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Die_Prognose_zeigt_sofort_den_letzten_Stand_und_rechnet_dahinter_neu()
    {
        await Refresh();
        var first = await _client.GetFromJsonAsync<JsonElement>("/api/forecast/BTC");
        first.GetProperty("refreshing").GetBoolean().Should().BeFalse();

        _factory.Services.GetRequiredService<ForecastCache>().Expire("BTC");
        _factory.Services.GetRequiredService<BitcoinRefreshState>().Forget();
        _web.Slow["data-api.binance.vision"] = new();
        var second = await _client.GetFromJsonAsync<JsonElement>("/api/forecast/BTC");
        second.GetProperty("refreshing").GetBoolean().Should().BeTrue();
        second.GetProperty("outlook").GetProperty("price").GetDouble().Should().Be(first.GetProperty("outlook").GetProperty("price").GetDouble());
        _web.Slow["data-api.binance.vision"].SetResult();
    }

    [Fact]
    public async Task Aktualisieren_fuehrt_Historie_und_laufenden_Tag_zusammen_und_speichert_beides()
    {
        (await _client.GetFromJsonAsync<JsonElement>("/api/bitcoin")).GetProperty("closes").GetArrayLength().Should().Be(0);

        var view = await Refresh();

        view.GetProperty("start").GetString().Should().Be("2010-07-18");
        var closes = view.GetProperty("closes");
        closes.GetArrayLength().Should().Be(Today.DayNumber - First.DayNumber + 1);
        closes[0].GetDouble().Should().Be(1000);
        // Bis zum Ende der Historie zählt sie, danach die Börse.
        closes[closes.GetArrayLength() - 3].GetDouble().Should().Be(FakeWeb.Price(Today.AddDays(-2)));
        closes[closes.GetArrayLength() - 1].GetDouble().Should().Be(FakeWeb.Price(Today) + 0.5);
        (await _client.GetFromJsonAsync<JsonElement>("/api/bitcoin/price")).GetProperty("usd").GetDecimal().Should().Be(8000.5m);
        view.GetProperty("price").GetProperty("eur").GetDecimal().Should().Be(7000.25m);
        view.GetProperty("price").GetProperty("change24h").GetDouble().Should().Be(-1.25);

        var lines = view.GetProperty("lines");
        foreach (var name in new[] { "day50", "day200", "week200", "week20", "week21", "year2", "year2x5", "pi111", "pi350x2", "strength", "balanced", "terminal" })
            lines.GetProperty(name).GetArrayLength().Should().Be(closes.GetArrayLength(), name);
        // Heute fehlt noch, der leere Tag davor bleibt leer.
        lines.GetProperty("balanced").EnumerateArray().TakeLast(3).Select(v => v.ValueKind == JsonValueKind.Null ? (double?)null : v.GetDouble()).Should().Equal(null, 500.12, null);
        lines.GetProperty("terminal").EnumerateArray().SkipLast(1).Last().GetDouble().Should().Be(9000);
        view.GetProperty("fedBalance").EnumerateArray().Select(p => p.GetProperty("value").GetDouble()).Should().Equal([6_500_000, 6_600_000], "ältere Bilanzen liegen vor dem ersten Kurs");
        view.GetProperty("rainbow").GetProperty("edges").GetArrayLength().Should().Be(10);
        view.GetProperty("fearGreed").EnumerateArray().Select(p => p.GetProperty("value").GetDouble()).Should().Equal(22, 21, 20);
        // Nur Änderungen und der letzte Stand.
        view.GetProperty("fedRate").EnumerateArray().Select(p => p.GetProperty("value").GetDouble()).Should().Equal(0.25, 0.5, 3.75);
        view.GetProperty("sources").EnumerateArray().Should().OnlyContain(s => s.GetProperty("error").ValueKind == JsonValueKind.Null);

        // Gespeichert: Ein neuer Aufruf braucht das Internet nicht.
        var before = _web.Requests.Count;
        (await _client.GetFromJsonAsync<JsonElement>("/api/bitcoin")).GetProperty("closes").GetArrayLength().Should().Be(closes.GetArrayLength());
        _web.Requests.Count.Should().Be(before);
    }

    [Fact]
    public async Task Chartanalyse_kommt_mit_Kerzen_und_Studie_und_meldet_Ausfaelle()
    {
        var chart = await _client.GetFromJsonAsync<JsonElement>("/api/charts/BTC/1d");
        chart.GetProperty("candles").GetProperty("close").GetArrayLength().Should().BeInRange(1000, 1001);
        chart.GetProperty("trend").GetProperty("state").ValueKind.Should().Be(JsonValueKind.String);
        chart.GetProperty("bottom").ValueKind.Should().Be(JsonValueKind.Array);

        (await _client.GetAsync("/api/charts/XYZ/1d")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.GetFromJsonAsync<JsonElement>("/api/charts/coins"))[0].GetProperty("symbol").GetString().Should().Be("BTC");
        var study = await _client.GetFromJsonAsync<JsonElement>("/api/charts/study");
        study.GetProperty("rows")[0].GetProperty("verdict").GetString().Should().NotBeNullOrEmpty();

        _web.Down.Add("data-api.binance.vision");
        (await _client.GetAsync("/api/charts/ETH")).StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task Faellt_eine_Quelle_aus_bleiben_die_anderen_und_die_Stoerung_wird_genannt()
    {
        _web.Down.Add("community-api.coinmetrics.io");
        _web.Down.Add("api.alternative.me");

        var view = await Refresh();

        // Ohne lange Historie reicht die Börse bis 2017 zurück.
        view.GetProperty("start").GetString().Should().Be("2017-08-17");
        view.GetProperty("fearGreed").GetArrayLength().Should().Be(0);
        view.GetProperty("fedRate").GetArrayLength().Should().Be(3);
        view.GetProperty("sources").EnumerateArray().Where(s => s.GetProperty("error").ValueKind == JsonValueKind.String)
            .Select(s => s.GetProperty("id").GetString()).Should().BeEquivalentTo("btc-usd-history", "fear-greed");
    }

    [Fact]
    public async Task Ohne_Schluessel_fragt_die_App_FRED_nach_einer_Sperre_nicht_weiter()
    {
        _web.Down.Add("fred.stlouisfed.org");
        var view = await Refresh();
        view.GetProperty("sources").EnumerateArray().Where(s => s.GetProperty("error").ValueKind == JsonValueKind.String).Select(s => s.GetProperty("id").GetString()).Should().BeEquivalentTo(MarketSeries.FedRate, MarketSeries.FedBalance);

        _factory.Services.GetRequiredService<BitcoinRefreshState>().Forget();
        await Refresh();
        _web.Requests.Count(u => u.Host == "fred.stlouisfed.org").Should().Be(1, "nach der ersten Störung ist Pause");
        var status = await _client.GetFromJsonAsync<JsonElement>("/api/fred");
        status.GetProperty("hasKey").GetBoolean().Should().BeFalse();
        status.GetProperty("retryAtUtc").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow.AddHours(1), TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task Mit_Schluessel_kommen_die_Reihen_von_der_offiziellen_Schnittstelle()
    {
        const string key = "abcdefghijklmnopqrstuvwxyz123456";
        _web.Down.Add("fred.stlouisfed.org");
        await Refresh();

        (await _client.PutAsJsonAsync("/api/fred/key", new { key = "zu kurz" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var unknown = await _client.PutAsJsonAsync("/api/fred/key", new { key });
        unknown.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await unknown.Content.ReadAsStringAsync()).Should().Contain("kennt diesen Schlüssel nicht").And.NotContain(key);

        _web.FredKeys.Add(key);
        (await _client.PutAsJsonAsync("/api/fred/key", new { key = $" {key} " })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetStringAsync("/api/fred")).Should().Contain("\"hasKey\":true").And.NotContain(key);

        var view = await Refresh();
        view.GetProperty("sources").EnumerateArray().Should().OnlyContain(s => s.GetProperty("error").ValueKind == JsonValueKind.Null);
        view.GetProperty("fedRate").EnumerateArray().Select(p => p.GetProperty("value").GetDouble()).Should().Equal(0.5, 3.75);

        var fred = _factory.Services.GetRequiredService<FredClient>();
        await fred.GetAsync(["NASDAQ100"], new(1986, 1, 1), true, CancellationToken.None);
        _web.Requests[^1].Query.Should().Contain("observation_start=1986-01-01").And.Contain("frequency=m").And.Contain("aggregation_method=eop");

        // Bei FRED gelöscht: Die App merkt sich das und fragt nicht weiter.
        _web.FredKeys.Clear();
        await fred.Invoking(f => f.GetAsync(["WALCL"], null, false, CancellationToken.None)).Should().ThrowAsync<HttpRequestException>();
        var before = _web.Requests.Count;
        await fred.Invoking(f => f.GetAsync(["WALCL"], null, false, CancellationToken.None)).Should().ThrowAsync<HttpRequestException>();
        _web.Requests.Count.Should().Be(before);
        (await _client.GetFromJsonAsync<JsonElement>("/api/fred")).GetProperty("rejected").GetBoolean().Should().BeTrue();

        (await _client.DeleteAsync("/api/fred/key")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetFromJsonAsync<JsonElement>("/api/fred")).GetProperty("hasKey").GetBoolean().Should().BeFalse();
        _logs.Lines.Should().NotBeEmpty().And.NotContain(l => l.Contains(key));
    }

    [Fact]
    public async Task Liquidationsbereiche_kommen_als_Schaetzung_und_ohne_Quelle_als_Fehler()
    {
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/bitcoin/liquidations");
        view.GetProperty("price").GetDouble().Should().Be(100);
        // Von 1.000 auf 1.400 BTC zu 100 $.
        view.GetProperty("levels").EnumerateArray().Sum(l => l.GetProperty("longUsd").GetDouble()).Should().BeApproximately(40_000, 0.01);

        _web.Down.Add("www.okx.com");
        _factory.Services.GetRequiredService<BitcoinRefreshState>().Forget();
        (await _client.GetAsync("/api/bitcoin/liquidations")).StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task Prognose_rechnet_aus_den_gespeicherten_Kursen()
    {
        // Ohne gespeicherte Kurse holt sie die App zuerst selbst.
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/forecast/BTC");

        var closes = view.GetProperty("closes");
        view.GetProperty("outlook").GetProperty("price").GetDouble().Should().Be(closes[closes.GetArrayLength() - 1].GetDouble());
        var walk = view.GetProperty("outlook").GetProperty("models").EnumerateArray().Should().ContainSingle("ein gleichmäßiger Anstieg kennt keine Zyklen").Subject;
        walk.GetProperty("bands").GetProperty("p10").GetArrayLength().Should().Be(PriceOutlook.Length + 1);
        walk.GetProperty("horizons").GetArrayLength().Should().Be(PriceOutlook.HorizonDays.Count);
        view.GetProperty("outlook").GetProperty("dips").GetArrayLength().Should().Be(6);
        view.GetProperty("coin").GetProperty("symbol").GetString().Should().Be("BTC");
        view.GetProperty("since").GetString().Should().Be("2010-07-18");
        view.GetProperty("boxes").ValueKind.Should().Be(JsonValueKind.Array);
        view.GetProperty("outlook").GetProperty("scenarios").GetArrayLength().Should().Be(0, "ein gleichmäßiger Anstieg hat keine Wellen");
        var signals = view.GetProperty("signals").GetProperty("signals").EnumerateArray().ToDictionary(s => s.GetProperty("id").GetString()!);
        signals.Should().HaveCount(9);
        signals["200-week"].GetProperty("active").GetBoolean().Should().BeFalse();
        (signals["rhodl"].GetProperty("kind").GetString(), signals["rhodl"].GetProperty("active").ValueKind).Should().Be(("Top", JsonValueKind.Null), "ohne Marktdaten ist der Stand unbekannt");
    }

    [Fact]
    public async Task Wochenkerzen_beginnen_mit_der_ersten_vollen_Woche_und_kommen_sonst_von_Binance()
    {
        await Refresh();
        _web.Down.Add("bitview.space");
        (await _client.GetFromJsonAsync<JsonElement>("/api/forecast/BTC/candles")).GetProperty("provider").GetString().Should().Be("Binance");

        _web.Down.Clear();
        _factory.Services.GetRequiredService<WeekCandleCache>().Forget();
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/forecast/BTC/candles");
        view.GetProperty("provider").GetString().Should().StartWith("Bitview");
        view.GetProperty("start").GetString().Should().Be("2010-07-19");
        view.GetProperty("days").GetArrayLength().Should().Be(Today.DayNumber - new DateOnly(2010, 7, 19).DayNumber + 1);
        view.GetProperty("open")[0].GetDouble().Should().Be(100);
        view.GetProperty("high")[0].GetDouble().Should().Be(99999);
        var last = view.GetProperty("close").GetArrayLength() - 1;
        last.Should().Be((Today.DayNumber - new DateOnly(2010, 7, 19).DayNumber) / 7);
        view.GetProperty("close")[last].GetDouble().Should().Be(view.GetProperty("days")[view.GetProperty("days").GetArrayLength() - 1].GetDouble(), "die laufende Kerze folgt dem Kurs");
        _web.Requests.Clear();
        await _client.GetAsync("/api/forecast/BTC/candles");
        _web.Requests.Should().BeEmpty("der Stand ist frisch");
    }

    [Fact]
    public async Task Prognose_laedt_andere_Coins_selbst_und_uebersteht_Ausfaelle()
    {
        (await _client.GetFromJsonAsync<JsonElement>("/api/forecast/coins")).EnumerateArray().Select(c => c.GetProperty("symbol").GetString()).Should().Contain(["BTC", "ETH", "SOL"]).And.NotContain("PEPE", "der Coin ist zu jung");
        (await _client.GetAsync("/api/forecast/PEPE")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        _web.Down.UnionWith(["community-api.coinmetrics.io", "data-api.binance.vision"]);
        (await _client.GetAsync("/api/forecast/ETH")).StatusCode.Should().Be(HttpStatusCode.BadGateway);

        _web.Down.Clear();
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/forecast/eth");
        view.GetProperty("coin").GetProperty("name").GetString().Should().Be("Ethereum");
        view.GetProperty("outlook").GetProperty("day").GetString().Should().Be(Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "die Tage nach der Historie kommen von Binance");
        view.GetProperty("outlook").GetProperty("models").EnumerateArray().Should().ContainSingle().Which.GetProperty("id").GetString().Should().Be("walk");
        view.GetProperty("halvings").GetArrayLength().Should().Be(0);
        view.GetProperty("grind").ValueKind.Should().Be(JsonValueKind.Null, "ein gleichmäßiger Anstieg von Bitcoin kennt keine Zyklen, denen der Coin folgen könnte");
        _web.Requests.Should().Contain(u => u.Query.Contains("assets=eth")).And.Contain(u => u.Query.Contains("symbol=ETHUSDT"));

        _web.Requests.Clear();
        (await _client.GetAsync("/api/forecast/ETH")).EnsureSuccessStatusCode();
        _web.Requests.Should().BeEmpty("der Stand ist frisch");

        var weeks = await _client.GetFromJsonAsync<JsonElement>("/api/forecast/ETH/candles");
        weeks.GetProperty("provider").GetString().Should().Be("Binance");
        weeks.GetProperty("days")[weeks.GetProperty("days").GetArrayLength() - 1].GetDouble().Should().Be(view.GetProperty("outlook").GetProperty("price").GetDouble());
        _web.Requests.Should().NotBeEmpty().And.OnlyContain(u => u.Query.Contains("symbol=ETHUSDT&interval=1w"));
        (await _client.GetAsync("/api/forecast/PEPE/candles")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ein_zweiter_Abruf_kurz_danach_fragt_nur_den_Kurs_nach()
    {
        await Refresh();
        _factory.Services.GetRequiredService<BitcoinRefreshState>().Remove(MarketSeries.Recent);
        _web.Requests.Clear();
        await Refresh();
        _web.Requests.Select(u => u.Host).Distinct().Should().Equal("data-api.binance.vision");
        // Nur die letzten Tage, nicht noch einmal alle Jahre.
        _web.Requests.Count(u => u.AbsolutePath == "/api/v3/klines").Should().Be(1);
    }
}
