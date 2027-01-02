using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Markt-Bereich von der Quelle bis zur Schnittstelle, mit nachgestellten Antworten statt Internet.</summary>
public sealed class MarketEndpointTests : IAsyncLifetime
{
    /// <summary>Jedes Mal neu: Läuft die Testreihe über Mitternacht, gilt sonst noch gestern.</summary>
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FakeWeb _web = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class FakeWeb : HttpMessageHandler
    {
        public HashSet<string> Down { get; } = [];
        /// <summary>Antwortet erst, wenn der Test es erlaubt.</summary>
        public (string Host, Task Until)? Held { get; set; }
        public List<Uri> Requests { get; } = [];

        private static string D(int daysAgo) => Today.AddDays(-daysAgo).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static string Us(int daysAgo) => Today.AddDays(-daysAgo).ToString("MMM dd, yyyy", CultureInfo.InvariantCulture);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!;
            lock (Requests) Requests.Add(url);
            if (Held is { } held && held.Host == url.Host) await held.Until.WaitAsync(cancellationToken);
            return Answer(request, url);
        }

        private HttpResponseMessage Answer(HttpRequestMessage request, Uri url)
        {
            var query = System.Web.HttpUtility.ParseQueryString(url.Query);
            if (Down.Contains(url.Host)) return new(HttpStatusCode.ServiceUnavailable);
            HttpContent? body = url.Host switch
            {
                "fred.stlouisfed.org" when query["fq"] == "Monthly" => Text($"observation_date,NASDAQ100\n{Today.AddMonths(-2):yyyy-MM}-01,100\n{Today.AddMonths(-1):yyyy-MM}-01,110\n{Today:yyyy-MM}-01,99\n"),
                "fred.stlouisfed.org" when query["id"]!.Contains("NASDAQ100", StringComparison.Ordinal) => Zip(query["id"]!.Split(',')),
                "fred.stlouisfed.org" => Text(Csv(query["id"]!.Split(','))),
                "community-api.coinmetrics.io" => Text("{\"data\":[" + string.Join(',', query["assets"]!.Split(',').SelectMany(a => Enumerable.Range(1, 5).Reverse().Select(i => CoinRow(a, i)))) + "]}"),
                "bitview.space" => Text(Addresses(query["series"]!.Split(','), int.Parse(query["start"]!, CultureInfo.InvariantCulture), int.Parse(query["end"] ?? "9999", CultureInfo.InvariantCulture))),
                "wikimedia.org" => Text("{\"items\":[" + string.Join(',', Enumerable.Range(2, 3).Reverse().Select(i => $"{{\"timestamp\":\"{Today.AddDays(-i):yyyyMMdd}00\",\"views\":{1000 + i}}}")) + "]}"),
                "www.ishares.com" when url.AbsolutePath.EndsWith("get-product-data", StringComparison.Ordinal) => Text(IsharesIndexTests.Page(query["component"]!, Today.AddDays(-1))),
                "www.ishares.com" => Text(Fund()),
                "www.matteoiacoviello.com" => new ByteArrayContent(RiskSourceTests.Stata((800, 0, 120))),
                "www.federalreserve.gov" => Text("date,gz_spread,ebp,est_prob\n2026-09-01,1,0.25,0.1\n"),
                "data-api.ecb.europa.eu" => Text($"KEY,TIME_PERIOD,OBS_VALUE\nCISS.{url.AbsolutePath.Split('/')[^1]},{D(1)},0.02\n"),
                "api.fiscaldata.treasury.gov" => Text($$"""{"data":[{"auction_date":"{{D(20)}}","bid_to_cover_ratio":"2.5"}]}"""),
                "www.worldbank.org" => Text(FactorSourceTests.Page),
                "thedocs.worldbank.org" => new ByteArrayContent(FactorSourceTests.Prices([.. Enumerable.Range(1, 24).Reverse().Select(i => Today.AddMonths(-i).ToString("yyyy'M'MM", CultureInfo.InvariantCulture))])),
                "publicreporting.cftc.gov" => Text(FactorSourceTests.Report(("088691", D(12), 200, 100, 40), ("088691", D(5), 200, 90, 40))),
                "www.ecb.europa.eu" => Text(Rates()),
                "sdmx.oecd.org" => Text(Oecd(url.AbsolutePath.Contains("DF_KEI", StringComparison.Ordinal))),
                "www.eia.gov" when url.AbsolutePath.Contains("n5020us2m", StringComparison.Ordinal) => Text("<tr><td class='B4'>&nbsp;&nbsp;2026</td><td class='B3'>7,000</td></tr>"),
                "www.eia.gov" => Text(StorySourceTests.Stocks([.. Enumerable.Range(0, 320).Reverse().Select(i => Today.AddDays(-4 - 7 * i)).Select(d => (d.ToString("yyyy-MMM", CultureInfo.InvariantCulture), d.ToString("MM'/'dd", CultureInfo.InvariantCulture), d > Today.AddDays(-10) ? "360,000" : "400,000"))])),
                "apps.fas.usda.gov" => new ByteArrayContent(Crop(url.AbsolutePath)),
                "www.okx.com" when request.RequestUri!.AbsolutePath.EndsWith("tickers", StringComparison.Ordinal) =>
                    Text($$"""{"code":"0","data":[{"instId":"US500-USDT-SWAP","last":"7000","open24h":"6930","ts":"{{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}}"}]}"""),
                "www.okx.com" => Text(Candles(query["after"] is { } after ? long.Parse(after, CultureInfo.InvariantCulture) : null)),
                "api.coingecko.com" => Text("""{"total_holdings":500.5,"companies":[{"name":"Klein","country":"US","total_holdings":10},{"name":"Groß","country":"DE","total_holdings":400}]}"""),
                "api.gdeltproject.org" => Text($$"""
                    {"articles":[{"url":"https://a.example/1","title":"Fed  hebt Zinsen","seendate":"20261224T101500Z","domain":"a.example"},
                    {"url":"https://b.example/1","title":"FED HEBT ZINSEN","seendate":"20261224T101500Z","domain":"b.example"},
                    {"url":"javascript:alert(1)","title":"Falle","seendate":"20261224T101500Z","domain":"c.example"}]}
                    """),
                _ => null,
            };
            return body is null ? new(HttpStatusCode.ServiceUnavailable) : new(HttpStatusCode.OK) { Content = body };
        }

        private static string Rates()
        {
            string[] currencies = ["USD", .. Application.Assets.Countries.EcbCurrencies];
            return $"Date,{string.Join(',', currencies)}\n{D(1)},{string.Join(',', currencies.Select(c => c == "USD" ? "1.25" : "2"))}\n{D(400)},{string.Join(',', currencies.Select(c => c == "USD" ? "1.25" : "1"))}\n";
        }

        private static string Oecd(bool indicators)
        {
            string Month(int ago) => Today.AddMonths(-ago).ToString("yyyy-MM", CultureInfo.InvariantCulture);
            return indicators
                ? string.Join('\n', [StorySourceTests.IndicatorHeader, .. KryptoSteuer.Api.Market.OecdCountries.WithLeading.SelectMany(c => Enumerable.Range(1, 12).SelectMany(i => new[] { StorySourceTests.Indicator(c, "LI", "_Z", Month(i), $"{120 - i}"), StorySourceTests.Indicator(c, "IRLT", "_Z", Month(i), $"{i}.5") }))])
                : string.Join('\n', StorySourceTests.PriceHeader, StorySourceTests.Price("DEU", "N", Month(1), "2.5"));
        }

        private static byte[] Crop(string path)
        {
            var (name, use) = path.Contains("grains", StringComparison.Ordinal) ? ("Wheat", "Domestic Consumption") : path.Contains("oilseeds", StringComparison.Ordinal) ? ("Oilseed, Soybean", "Domestic Consumption") : path.Contains("sugar", StringComparison.Ordinal) ? ("Sugar, Centrifugal", "Human Dom. Consumption") : ("Coffee, Green", "Domestic Consumption");
            return StorySourceTests.Crops(name, use, [.. Enumerable.Range(Today.Year - 11, 12).Select(y => (y, "Brazil", y == Today.Year ? 20 : 25, 100))]);
        }

        /// <summary>Ein Tag je Zeile ab dem 01.01.2009; Anzahl 10, Bestand 100,5 BTC. Der vorletzte Tag hat eine Lücke.</summary>
        private static string Addresses(string[] series, int start, int end)
        {
            var zero = new DateOnly(2009, 1, 1);
            var rows = Enumerable.Range(start, end - start).Select(i => zero.AddDays(i)).Where(d => d <= Today)
                .Select(d => string.Join(',', series.Select(s => s == "date" ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : s.EndsWith("_supply", StringComparison.Ordinal) ? d == Today.AddDays(-1) ? "" : "100.5" : "10")));
            return string.Join(',', series) + "\n" + string.Join('\n', rows) + "\n";
        }

        /// <summary>150 Tage mit dem Schluss 1000, neueste zuerst; der heutige läuft noch.</summary>
        private static string Candles(long? after)
        {
            var rows = Enumerable.Range(0, 150).Select(i => (At: new DateTimeOffset(Today.AddDays(-i).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeMilliseconds(), Done: i > 0))
                .Where(r => after is null || r.At < after).Take(100).Select(r => $"[\"{r.At}\",\"1\",\"1\",\"1\",\"1000\",\"5\",\"5\",\"5\",\"{(r.Done ? 1 : 0)}\"]");
            return $"{{\"code\":\"0\",\"data\":[{string.Join(',', rows)}]}}";
        }

        private static StringContent Text(string s) => new(s);

        private static string Csv(string[] codes) => $"observation_date,{string.Join(',', codes)}\n{D(60)},{string.Join(',', codes.Select((_, i) => $"{i + 1}.5"))}\n{D(30)},{string.Join(',', codes.Select((_, i) => i == 0 ? "." : ""))}\n";

        /// <summary>Bei gemischten Rhythmen kommt ein ZIP mit mehreren Dateien.</summary>
        private static ByteArrayContent Zip(string[] codes)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                foreach (var (name, part) in new[] { ("README.txt", (string[])["x"]), ("daily.csv", codes[..4]), ("weekly.csv", codes[4..]) })
                    using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), Encoding.UTF8)) writer.Write(Csv(part));
            return new(stream.ToArray());
        }

        private static string CoinRow(string asset, int daysAgo) =>
            $"{{\"asset\":\"{asset}\",\"time\":\"{D(daysAgo)}T00:00:00.000000000Z\",\"PriceUSD\":\"100\",\"CapMrktEstUSD\":\"{(asset == "btc" ? 1000 : 1)}\",\"SplyExNtv\":\"2000000\",\"CapMVRVCur\":\"1.1\"}}";

        /// <summary>Wie die echte Datei mit nacktem &amp;-Zeichen in einer Adresse.</summary>
        private static string Fund()
        {
            static string Row(params string[] cells) => "<ss:Row>" + string.Concat(cells.Select(c => $"<ss:Cell><ss:Data ss:Type=\"String\">{c}</ss:Data></ss:Cell>")) + "</ss:Row>";
            return "\uFEFF<?xml version=\"1.0\"?>\n<ss:Workbook xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\"><ss:Worksheet ss:Name=\"Holdings\"><ss:Table>"
                + "<ss:Row><ss:Cell ss:HRef=\"https://x.example/?a=1&style=All\"><ss:Data ss:Type=\"String\">S&P &amp; Co</ss:Data></ss:Cell></ss:Row>"
                + Row("Fund Holdings as of", Us(1)) + Row("Ticker", "Name", "Quantity", "Sector", "Asset Class", "Location", "Weight (%)", "Price") + Row("BTC", "BITCOIN", "50.12345", "-", "Alternative", "-", "0", "1")
                + Row("USD", "USD CASH", "9") + Row("SAP", "SAP", "1", "Information Technology", "Equity", "Germany", "60", "200") + Row("SIE", "SIEMENS N AG", "1", "Industrials", "Equity", "Germany", "40", "150")
                + "</ss:Table></ss:Worksheet><ss:Worksheet ss:Name=\"Historical\"><ss:Table>" + Row("As Of", "NAV per Share", "Ex-Dividends", "Shares Outstanding")
                + Row(Us(1), "20.5", "--", "1,000") + Row(Us(2), "20", "--", "900") + Row(Us(3), "--", "--", "--") + "</ss:Table></ss:Worksheet></ss:Workbook>";
        }
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = Start();
        _client = _factory.CreateClient();
    }

    private WebApplicationFactory<Program> Start() => new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            foreach (var name in KryptoSteuer.Api.Bitcoin.BitcoinSourceExtensions.ClientNames.Concat(KryptoSteuer.Api.Market.MarketSourceExtensions.ClientNames).Append(KryptoSteuer.Api.Prices.EcbRatesClient.HttpClientName))
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => _web);
        }));

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private async Task<JsonElement> Loaded()
    {
        await _factory.Services.GetRequiredService<MarketRefresher>().Start();
        return await _client.GetFromJsonAsync<JsonElement>("/api/market");
    }

    [Fact]
    public async Task Indikatoren_gibt_es_fuer_jede_Klasse_aus_den_gespeicherten_Kursen()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>();
            SeriesPoint[] Days(Func<int, decimal> value) => [.. Enumerable.Range(0, 400).Select(i => new SeriesPoint(Today.AddDays(i - 400), value(i)))];
            await store.SaveAsync("usd-day:ETH", Days(i => 1000 + i), CancellationToken.None);
            await store.SaveAsync(MarketSeries.History, Days(_ => 50000), CancellationToken.None);
        }

        var board = await _client.GetFromJsonAsync<JsonElement>("/api/market/indicators/crypto");
        board.GetProperty("assets").EnumerateArray().Select(a => a.GetProperty("id").GetString()).Should().Equal("btc", "eth");
        board.GetProperty("missing").EnumerateArray().Select(a => a.GetString()).Should().Contain("Solana", "fehlende Kurse werden genannt");
        board.GetProperty("records").EnumerateArray().Should().OnlyContain(r => r.GetProperty("verdict").GetString() == "Thin", "zwei Coins sind kein Beleg");
        board.GetProperty("monthRecords").GetArrayLength().Should().Be(0);

        var eth = await _client.GetFromJsonAsync<JsonElement>("/api/market/indicators/crypto/ETH");
        eth.GetProperty("currency").GetString().Should().Be("USD");
        eth.GetProperty("compared").GetString().Should().Be("Bitcoin");
        var lines = eth.GetProperty("lines");
        lines.GetProperty("ma200")[198].ValueKind.Should().Be(JsonValueKind.Null);
        lines.GetProperty("ma200")[199].GetDouble().Should().Be(1099.5);
        lines.GetProperty("rsi")[399].GetDouble().Should().Be(100);
        eth.GetProperty("active").EnumerateArray().Select(a => a.GetString()).Should().Contain(["above-200", "golden-cross", "rsi-high"]).And.NotContain("deep-drawdown");
        eth.GetProperty("months").GetArrayLength().Should().BeGreaterThan(11);

        (await _client.GetAsync("/api/market/indicators/crypto/NIX")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.GetAsync("/api/market/indicators/stocks/world")).StatusCode.Should().Be(HttpStatusCode.NotFound, "noch keine Kurse");
        (await _client.GetAsync("/api/market/indicators/anderes")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Nach_einem_Neustart_gilt_die_gespeicherte_Rueckrechnung_bis_sich_ein_Kurs_aendert()
    {
        using var scope = _factory.Services.CreateScope();
        var (store, results) = (scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>(), scope.ServiceProvider.GetRequiredService<ICalculationStore>());
        SeriesPoint[] Days(Func<int, double> value) => [.. Enumerable.Range(0, 1700).Select(i => new SeriesPoint(Today.AddDays(i - 1699), (decimal)value(i)))];
        await store.SaveAsync(MarketSeries.History, Days(i => 50000 + 9000 * Math.Sin(i / 50d)), CancellationToken.None);
        var coin = ForecastService.CoinOf("BTC")!;
        // Ein leerer Zwischenspeicher ist, was ein Neustart hinterlässt.
        Task<ForecastView?> Restarted() => ActivatorUtilities.CreateInstance<ForecastService>(scope.ServiceProvider, new ForecastCache()).GetAsync(coin, CancellationToken.None);
        async Task<(string Inputs, string Result)> Stored() => await scope.ServiceProvider.GetRequiredService<AppDbContext>().Calculations.Where(c => c.Key == "outlook:BTC").Select(c => new ValueTuple<string, string>(c.Inputs, c.Result)).SingleAsync();

        var first = await Restarted();
        var (inputs, result) = await Stored();
        JsonSerializer.Serialize(await Restarted()).Should().Be(JsonSerializer.Serialize(first));

        // Eine erkennbar andere Rückrechnung erscheint, also wurde sie gelesen und nicht neu gerechnet.
        var checks = first!.Outlook.Walk.Horizons[0].Checks;
        checks.Should().BeGreaterThan(0);
        await results.SaveAsync("outlook:BTC", inputs, result.Replace($"\"Count\":{checks},", "\"Count\":4711,"), CancellationToken.None);
        (await Restarted())!.Outlook.Walk.Horizons[0].Checks.Should().Be(4711);

        await store.SaveAsync(MarketSeries.History, [new(Today.AddDays(-500), 12345m)], CancellationToken.None);
        (await Restarted())!.Outlook.Walk.Horizons[0].Checks.Should().Be(checks);
        (await Stored()).Inputs.Should().NotBe(inputs);
    }

    [Fact]
    public async Task Aktualisieren_wartet_nicht_und_der_Abruf_speichert_alle_Reihen()
    {
        var first = await (await _client.PostAsync("/api/market/refresh", null)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        first.GetProperty("start").GetString().Should().Be("2000-01-01");

        var view = await Loaded();

        view.GetProperty("refreshing").GetBoolean().Should().BeFalse();
        view.GetProperty("sources").EnumerateArray().Where(s => s.GetProperty("error").ValueKind != JsonValueKind.Null).Select(s => s.GetProperty("id").GetString()).Should().BeEmpty();
        view.GetProperty("sources").EnumerateArray().Select(s => s.GetProperty("id").GetString()).Should().Contain(["btc-signals", "altcoin-rotation"]);
        double[] Values(string id) => [.. view.GetProperty("series").GetProperty(id).GetProperty("values").EnumerateArray().Select(v => v.GetDouble())];
        Values("fred-GFDEGDQ188S").Should().Equal([2.5], "leere Felder und Punkte sind keine Werte");
        Values("fred-NASDAQ100").Should().HaveCount(1, "aus der zweiten Datei im ZIP");
        Values("urth-nav").Should().Equal(20, 20.5);
        Values("ibit-holdings")[^1].Should().Be(50.12);
        Values("ibit-flow-usd").Should().Equal(2050);
        Values("btc-exchange-supply").Should().HaveCount(5);
        Values("btc-addr-10000")[^1].Should().Be(10);
        Values("btc-held-whales").Should().HaveCount(Today.DayNumber - new DateOnly(2010, 7, 18).DayNumber, "alle Seiten geladen, der Tag mit Lücke fehlt");
        Values("btc-held-whales")[^1].Should().Be(302, "drei Klassen ab 1.000 BTC");
        var holders = view.GetProperty("holders").EnumerateArray().ToArray();
        holders.Should().HaveCount(8);
        holders[0].GetProperty("addresses").GetInt32().Should().Be(10);
        holders[0].GetProperty("to").ValueKind.Should().Be(JsonValueKind.Null);
        view.GetProperty("halvings").GetArrayLength().Should().BeGreaterThan(3);
        Values("wiki-bitcoin").Should().Equal(1004, 1003, 1002);
        Values("dominance-btc").Should().OnlyContain(v => v > 80);
        Values("treasuries-btc").Should().Equal(500.5);
        Values("og-index").Should().HaveCount(5).And.OnlyContain(v => v == 100, "vier Tage ohne Veränderung und der Beginn");
        var worlds = await _client.GetFromJsonAsync<JsonElement>("/api/market/worlds");
        worlds.GetProperty("worlds").EnumerateArray().Select(w => w.GetProperty("id").GetString()).Should().Equal("bitcoin", "og", "alts", "stocks", "commodities");
        worlds.GetProperty("worlds")[3].GetProperty("score").ValueKind.Should().Be(JsonValueKind.Null, "zwei Tage reichen für keinen Trend");
        view.GetProperty("treasuries").GetProperty("holders")[0].GetProperty("name").GetString().Should().Be("Groß");
        view.GetProperty("news").EnumerateArray().Select(n => n.GetProperty("title").GetString()).Should().Equal("Fed hebt Zinsen");
        view.GetProperty("signals").EnumerateArray().Select(s => s.GetProperty("id").GetString()).Should().Contain(["mvrv", "curve", "vix"]);

        // Alles frisch: Ein weiterer Abruf fragt nicht noch einmal.
        _web.Requests.Clear();
        await _client.PostAsync("/api/market/refresh", null);
        await _factory.Services.GetRequiredService<MarketRefresher>().Start();
        _web.Requests.Should().NotContain(u => u.Host == "www.ishares.com" || u.Host == "api.gdeltproject.org" || u.Host == "api.coingecko.com");
    }

    [Fact]
    public async Task Monatsrenditen_kommen_je_Wert_und_laden_fehlende_Reihen_nach()
    {
        (await _client.GetFromJsonAsync<JsonElement>("/api/market/returns")).GetProperty("refreshing").GetBoolean().Should().BeTrue();
        await _factory.Services.GetRequiredService<MarketRefresher>().Start();

        var view = await _client.GetFromJsonAsync<JsonElement>("/api/market/returns");
        view.GetProperty("refreshing").GetBoolean().Should().BeFalse();
        var nasdaq = view.GetProperty("tables").EnumerateArray().Single(t => t.GetProperty("name").GetString() == "Nasdaq 100").GetProperty("months").EnumerateArray().ToArray();
        nasdaq.Select(m => m.GetProperty("change").GetDouble()).Should().Equal(0.1, -0.1);
        nasdaq.Select(m => m.GetProperty("running").GetBoolean()).Should().Equal(false, true);
    }

    [Fact]
    public async Task Faellt_eine_Quelle_aus_bleiben_die_anderen_und_die_Stoerung_wird_genannt()
    {
        _web.Down.Add("www.ishares.com");
        _web.Down.Add("api.gdeltproject.org");

        var view = await Loaded();

        view.GetProperty("sources").EnumerateArray().Where(s => s.GetProperty("error").ValueKind == JsonValueKind.String).Select(s => s.GetProperty("id").GetString())
            .Should().BeEquivalentTo("ibit", "urth", "iyw", "acwi", "iqq", "ezu", "ivv", "iev", "ewg", "eem", "iau", "slv", "gsg", "news",
                "iwm", "ewc", "ewq", "ewu", "ewl", "ewn", "ewi", "ewp", "ewd", "ewj", "mchi", "inda", "ewt", "ewy", "ewh", "ewa", "ewz", "eww", "eza",
                "ijh", "eden", "ewk", "efnl", "eis", "ews", "ksa", "dow", "stoxx600", "eurostoxx50", "dax", "mdax", "tecdax", "ftse100", "ftse250", "atx", "nikkei");
        view.GetProperty("series").GetProperty("fred-VIXCLS").GetProperty("values").GetArrayLength().Should().Be(1);
        view.GetProperty("series").GetProperty("ibit-holdings").GetProperty("values").GetArrayLength().Should().Be(0);
    }

    private const string Crops = "apps.fas.usda.gov";

    private static JsonElement Source(JsonElement view, string id) => view.GetProperty("sources").EnumerateArray().Single(s => s.GetProperty("id").GetString() == id);

    [Fact]
    public async Task Erneut_versuchen_fragt_die_gestoerte_Quelle_sofort_und_nennt_den_Grund()
    {
        _web.Down.Add(Crops);
        var broken = Source(await Loaded(), "usda-reserves");
        broken.GetProperty("error").GetString().Should().Be("Nicht erreichbar (Fehler 503)");
        broken.GetProperty("outdated").GetBoolean().Should().BeTrue("es gab noch nie eine Antwort");
        broken.GetProperty("nextAtUtc").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow.AddMinutes(5), TimeSpan.FromMinutes(1));

        _web.Down.Clear();
        await _client.PostAsync("/api/market/refresh", null);
        Source(await Loaded(), "usda-reserves").GetProperty("error").ValueKind.Should().Be(JsonValueKind.String, "von selbst fragt die App erst nach einer Pause wieder");

        _web.Requests.Clear();
        var asked = await (await _client.PostAsync("/api/market/refresh?again=true", null)).Content.ReadFromJsonAsync<JsonElement>();
        asked.GetProperty("refreshing").GetBoolean().Should().BeFalse("der Rest der Seite ist aktuell und soll nicht wie ladend aussehen");
        var view = await Loaded();
        Source(view, "usda-reserves").GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
        Source(view, "usda-reserves").GetProperty("checking").GetBoolean().Should().BeFalse();
        _web.Requests.Should().Contain(u => u.Host == Crops).And.NotContain(u => u.Host == "www.ishares.com", "nur das Gestörte wird neu gefragt");
    }

    [Fact]
    public async Task Eine_gestoerte_Quelle_haelt_die_Seite_nicht_auf()
    {
        _web.Down.Add(Crops);
        await Loaded();
        var answer = new TaskCompletionSource();
        _web.Held = (Crops, answer.Task);

        await _client.PostAsync("/api/market/refresh?again=true", null);
        var state = _factory.Services.GetRequiredService<MarketState>();
        for (var i = 0; i < 100 && !state.Checking("usda-reserves"); i++) await Task.Delay(20);
        var view = await _client.GetFromJsonAsync<JsonElement>("/api/market");

        view.GetProperty("refreshing").GetBoolean().Should().BeFalse();
        Source(view, "usda-reserves").GetProperty("checking").GetBoolean().Should().BeTrue();
        answer.SetResult();
        Source(await Loaded(), "usda-reserves").GetProperty("checking").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Nach_einem_Neustart_gilt_der_gespeicherte_Stand_weiter()
    {
        _web.Down.Add(Crops);
        await Loaded();
        _web.Requests.Clear();

        await using var second = Start();
        using var client = second.CreateClient();
        await second.Services.GetRequiredService<MarketRefresher>().Start();
        var view = await client.GetFromJsonAsync<JsonElement>("/api/market");

        _web.Requests.Should().NotContain(u => u.Host == "www.ishares.com" || u.Host == "sdmx.oecd.org" || u.Host == Crops);
        Source(view, "ibit").GetProperty("checkedAtUtc").ValueKind.Should().Be(JsonValueKind.String);
        Source(view, "usda-reserves").GetProperty("error").GetString().Should().StartWith("Nicht erreichbar");
        view.GetProperty("treasuries").GetProperty("holders").GetArrayLength().Should().Be(2, "was nur im Arbeitsspeicher liegt, wird neu geholt");
    }

    [Fact]
    public async Task Verlauf_eines_Werts_kommt_in_Euro_mit_dem_ganzen_Markt_zum_Vergleich()
    {
        await Loaded();

        var platinum = await _client.GetFromJsonAsync<JsonElement>("/api/market/assets/platinum/history");
        platinum.GetProperty("currency").GetString().Should().Be("EUR");
        var values = platinum.GetProperty("asset").GetProperty("values").GetProperty("values");
        values.GetArrayLength().Should().Be(149, "zwei Seiten, ohne den laufenden Tag");
        values[0].GetDouble().Should().Be(800);
        platinum.GetProperty("compare").GetProperty("id").GetString().Should().Be("goods");

        var world = await _client.GetFromJsonAsync<JsonElement>("/api/market/assets/world/history");
        world.GetProperty("compare").ValueKind.Should().Be(JsonValueKind.Null, "der Weltmarkt vergleicht sich nicht mit sich selbst");
        world.GetProperty("asset").GetProperty("values").GetProperty("values").EnumerateArray().Select(v => v.GetDouble()).Should().Equal(16, 16.4);
        (await _client.GetAsync("/api/market/assets/bitcoin/history")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Geschichte_eines_Werts_nennt_Aufteilung_Unternehmen_und_Wirtschaft()
    {
        await Loaded();
        using (var scope = _factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>();
            foreach (var (id, first) in new[] { ("ewj-total", 100), ("ewj-nav", 100) }) await store.SaveAsync(id, [new(Today.AddYears(-1).AddDays(-2), first)], CancellationToken.None);
        }

        var japan = await _client.GetFromJsonAsync<JsonElement>("/api/market/assets/JAPAN/story");
        japan.GetProperty("currency").GetString().Should().Be("JPY");
        japan.GetProperty("splits").EnumerateArray().Should().BeEmpty("der Wechselkurs von vor einem Jahr fehlt");
        japan.GetProperty("composition").GetProperty("largest").EnumerateArray().Select(l => l.GetProperty("name").GetString()).Should().Equal("SAP", "Siemens");
        japan.GetProperty("composition").GetProperty("top").GetDouble().Should().Be(100);
        japan.GetProperty("figures").EnumerateArray().Select(f => f.GetProperty("id").GetString()).Should().Equal("li", "irlt");
        japan.GetProperty("figures")[1].GetProperty("value").GetDouble().Should().Be(1.5);
        japan.GetProperty("figures")[1].GetProperty("change").GetDouble().Should().Be(-6);
        japan.GetProperty("stock").ValueKind.Should().Be(JsonValueKind.Null);
        japan.GetProperty("profile").GetProperty("helps").GetArrayLength().Should().BePositive();

        var dax = await _client.GetFromJsonAsync<JsonElement>("/api/market/assets/dax/story");
        dax.GetProperty("composition").GetProperty("largest").EnumerateArray().Select(l => l.GetProperty("name").GetString()).Should().Equal("SAP", "Airbus");
        dax.GetProperty("reinvested").GetBoolean().Should().BeTrue();
        dax.GetProperty("figuresOf").GetString().Should().Be("Deutschland");

        var oil = await _client.GetFromJsonAsync<JsonElement>("/api/market/assets/oil/story");
        oil.GetProperty("stock").GetProperty("percent").GetDouble().Should().Be(-10);
        oil.GetProperty("payouts").GetBoolean().Should().BeFalse();
        (await _client.GetFromJsonAsync<JsonElement>("/api/market/assets/wheat/story")).GetProperty("stock").GetProperty("percent").GetDouble().Should().Be(-20);
        (await _client.GetAsync("/api/market/assets/bitcoin/story")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var table = await _client.GetFromJsonAsync<JsonElement>("/api/market/table");
        var germany = table.EnumerateArray().Single(r => r.GetProperty("id").GetString() == "germany");
        germany.GetProperty("rate").GetDouble().Should().Be(1.5);
        germany.GetProperty("tie").ValueKind.Should().Be(JsonValueKind.Null, "zwei Tage sagen nichts über Gleichlauf");

        var worlds = await _client.GetFromJsonAsync<JsonElement>("/api/market/worlds");
        var supply = worlds.GetProperty("worlds")[4].GetProperty("drivers").EnumerateArray().Single(d => d.GetProperty("id").GetString() == "supply");
        supply.GetProperty("signals").EnumerateArray().Select(s => s.GetString()).Should().Equal(["stock-oil", "stock-gas"], "Mais fehlt, also gibt es keine Aussage zu Getreide");
        supply.GetProperty("missing").EnumerateArray().Select(s => s.GetString()).Should().Equal("Getreidevorräte");
    }

    [Fact]
    public async Task Kalender_nennt_die_naechsten_Termine_mit_Uhrzeit_und_Quelle()
    {
        var calendar = await _client.GetFromJsonAsync<JsonElement>("/api/market/calendar");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var kind in calendar.GetProperty("kinds").EnumerateArray())
        {
            DateOnly.Parse(kind.GetProperty("next")[0].GetProperty("day").GetString()!, System.Globalization.CultureInfo.InvariantCulture).Should().BeOnOrAfter(today);
            kind.GetProperty("url").GetString().Should().StartWith("https://");
        }

        (calendar.GetProperty("kinds").GetArrayLength() + calendar.GetProperty("ended").GetArrayLength()).Should().Be(8);
    }

    [Fact]
    public async Task Laufende_Kurse_fragen_die_Boerse_hoechstens_alle_15_Sekunden()
    {
        var live = await _client.GetFromJsonAsync<JsonElement>("/api/market/live");
        await _client.GetFromJsonAsync<JsonElement>("/api/market/live");

        var us = live.GetProperty("assets").EnumerateArray().Single();
        us.GetProperty("id").GetString().Should().Be("us");
        us.GetProperty("price").GetDouble().Should().Be(7000);
        us.GetProperty("change24h").GetDouble().Should().Be(1.01);
        _web.Requests.Count(u => u.AbsolutePath.EndsWith("tickers", StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public async Task Ohne_laufende_Kurse_bleibt_die_Liste_leer_statt_alt()
    {
        _web.Down.Add("www.okx.com");
        var live = await _client.GetFromJsonAsync<JsonElement>("/api/market/live");
        live.GetProperty("atUtc").ValueKind.Should().Be(JsonValueKind.Null);
        live.GetProperty("assets").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task FactorsShowWhatIsKnownAndNameTheGaps()
    {
        await Loaded();
        var gold = await _client.GetFromJsonAsync<JsonElement>("/api/market/factors/commodities/GOLD");
        var lines = gold.GetProperty("lines").EnumerateArray().ToDictionary(l => l.GetProperty("id").GetString()!);
        lines["cot"].GetProperty("values").EnumerateArray().Select(v => v.GetDouble()).Should().Equal(30, 25);
        lines["cot"].GetProperty("rank").ValueKind.Should().Be(JsonValueKind.Null, "zwei Wochen sind keine Geschichte");
        lines["goldSilver"].GetProperty("values").EnumerateArray().Should().HaveCount(24);
        gold.GetProperty("missing").EnumerateArray().Select(m => m.GetString()).Should().Contain("realPrice", "dafür braucht es zehn Jahre");
        gold.GetProperty("records").EnumerateArray().Should().NotBeEmpty().And.OnlyContain(r => r.GetProperty("verdict").GetString() == "Thin");

        (await _client.GetAsync("/api/market/factors/stocks/world")).StatusCode.Should().Be(HttpStatusCode.OK);
        foreach (var unknown in new[] { "crypto/btc", "stocks/gold", "stocks/nix", "anderes/gold" })
            (await _client.GetAsync($"/api/market/factors/{unknown}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Prognose_gibt_es_fuer_Aktien_und_Rohstoffe_aus_den_gespeicherten_Kursen()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>();
            var series = Application.Assets.AssetCatalog.All.First(a => a.Id == "world").Series;
            await store.SaveAsync(series, [.. Enumerable.Range(0, 400).Select(i => new SeriesPoint(Today.AddDays(i - 400), 100 + i % 7))], CancellationToken.None);
        }

        var board = await _client.GetFromJsonAsync<JsonElement>("/api/market/outlook/stocks");
        board.GetProperty("assets").EnumerateArray().Select(a => a.GetProperty("id").GetString()).Should().Equal("world");
        board.GetProperty("assets")[0].GetProperty("year").ValueKind.Should().Be(JsonValueKind.Null, "400 Tage tragen keine Prognose");
        board.GetProperty("missing").EnumerateArray().Select(a => a.GetString()).Should().Contain("Deutschland", "fehlende Kurse werden genannt");

        var world = await _client.GetFromJsonAsync<JsonElement>("/api/market/outlook/stocks/WORLD");
        world.GetProperty("price").GetDouble().Should().Be(100, "ein Fondsanteil steht als Index da");
        world.GetProperty("buy").ValueKind.Should().Be(JsonValueKind.Null);
        world.GetProperty("outlook").GetProperty("horizons").EnumerateArray().Should().OnlyContain(h => h.GetProperty("state").GetString() == "Thin");

        foreach (var unknown in new[] { "stocks/nix", "commodities/gold", "crypto", "crypto/btc", "anderes" })
            (await _client.GetAsync($"/api/market/outlook/{unknown}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ein_neuer_Kurs_erscheint_sofort_in_Indikatoren_und_Prognose()
    {
        var series = Application.Assets.AssetCatalog.All.First(a => a.Id == "world").Series;
        async Task<string?[]> Days(int last)
        {
            using (var scope = _factory.Services.CreateScope())
                await scope.ServiceProvider.GetRequiredService<IMarketSeriesStore>().SaveAsync(series, [.. Enumerable.Range(0, 400).Select(i => new SeriesPoint(Today.AddDays(i - 400), 100 + i % 7)).Take(last)], CancellationToken.None);
            return [.. await Task.WhenAll(new[] { "indicators", "outlook" }.Select(async page =>
                (await _client.GetFromJsonAsync<JsonElement>($"/api/market/{page}/stocks")).GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("id").GetString() == "world").GetProperty("day").GetString()))];
        }

        (await Days(399)).Should().AllBe($"{Today.AddDays(-2):yyyy-MM-dd}");
        (await Days(400)).Should().AllBe($"{Today.AddDays(-1):yyyy-MM-dd}");
    }
}
