using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Importers.Bitget;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Fehlende Kurse und Anfangsbestände ermittelt die App selbst; Börse und EZB sind ein Ersatz im Speicher, alle Daten sind erfunden.</summary>
public sealed class AutomaticPriceAndOpeningTests : IAsyncLifetime
{
    private sealed class Market : IMarketPriceSource
    {
        public bool Down { get; set; }
        public ConcurrentBag<string> Asked { get; } = [];
        public Dictionary<string, decimal?> Prices { get; } = new() { ["XRP"] = 2m, ["AAA"] = 0.5m };
        public string Platform => "Bitget";

        public Task<MarketPrice?> FindAsync(string symbol, DateTimeOffset at, bool nearest, CancellationToken cancellationToken)
        {
            if (Down) throw new HttpRequestException("offline");
            Asked.Add($"{symbol}:{nearest}");
            var price = symbol == "AAA" && !nearest ? null : Prices.GetValueOrDefault(symbol);
            return Task.FromResult(price is { } p ? new MarketPrice(p, "USDT", at, $"Bitget {symbol}/USDT", nearest ? "nächster Kurs" : "Minutenkurs") : null);
        }
    }

    /// <summary>Zweite Börse, die nur ganze Reihen von Tageskursen nennt.</summary>
    private sealed class Daily : IMarketPriceSource
    {
        public int Calls;
        public string Platform => "Reihe";
        public string DailyQuote => "USDT";
        public Task<MarketPrice?> FindAsync(string symbol, DateTimeOffset at, bool nearest, CancellationToken cancellationToken) => Task.FromResult<MarketPrice?>(null);

        public Task<IReadOnlyList<DailyClose>> DailyAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<DailyClose>>(symbol != "BTC" ? [] : [.. Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(d => new DailyClose(from.AddDays(d), 100_000m + 1_000m * from.AddDays(d).Day))]);
        }
    }

    private sealed class Ecb : IEcbRateSource
    {
        public Task<string> FetchCsvAsync(CancellationToken cancellationToken) =>
            Task.FromResult("Date,USD\n" + string.Join('\n', Enumerable.Range(0, 60).Select(d => new DateOnly(2025, 1, 1).AddDays(d).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ",1.25")));
    }

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly Market _market = new();
    private readonly Daily _daily = new();
    private WebApplicationFactory<Program> _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _app = new ApiFactory(_postgres.GetConnectionString(), migrate: true).WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(d => d.ServiceType == typeof(IMarketPriceSource)).ToList()) s.Remove(d);
            s.AddSingleton<IMarketPriceSource>(_market);
            s.AddSingleton<IMarketPriceSource>(_daily);
            s.AddSingleton<IEcbRateSource>(new Ecb());
        }));
        _client = _app.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private static string Row(string utc, int seq, string coin, string type, string amount, string fee, string available)
    {
        var time = DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var id = ((time - BitgetOrderId.Epoch).Ticks / TimeSpan.TicksPerMillisecond << 22) + seq;
        return $"\t{id},{time.AddHours(1):yyyy-MM-dd HH:mm:ss},{coin},{type},{amount},{fee},{available}";
    }

    /// <summary>200 USDT, 100 XRP und 40 AAA lagen schon auf dem Konto; AAA wird in BBB umgestellt, XRP und BBB werden verkauft.</summary>
    private async Task<Guid> Import()
    {
        var account = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Bitget", type = "Exchange", platform = "Bitget", country = "SC" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var csv = "order,Date,Coin,Type,Amount,Fee,Available\r\n" + string.Join("\r\n", new[]
        {
            Row("2025-01-10T10:00:00", 1, "USDT", "Sell", "-200", "0", "0"),
            Row("2025-01-10T10:00:00", 2, "SOL", "Buy", "1", "0", "1"),
            Row("2025-01-15T10:00:00", 1, "AAA", "Reduce exchange rate", "-40", "0", "0"),
            Row("2025-01-15T10:00:00", 2, "BBB", "Increase exchange rate", "40", "0", "40"),
            Row("2025-01-20T10:00:00", 1, "XRP", "Sell", "-60", "0", "40"),
            Row("2025-01-20T10:00:00", 2, "USDT", "Buy", "150", "0", "150"),
        }.Reverse()) + "\r\n";
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "Export spot transactions.csv");
        form.Add(new StringContent(account.ToString()), "accountId");
        var id = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.PostAsync($"/api/imports/{id}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        return account;
    }

    [Fact]
    public async Task Futures_in_Bitcoin_oder_Dollar_bekommen_ihren_Tageskurs_mit_einem_Abruf()
    {
        var account = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Futures", type = "Exchange", platform = "Kraken Futures", country = "IE" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var csv = """
            id,timestamp,type,asset,amount,counter_asset,counter_amount,fee_asset,fee
            b1,2025-01-05T10:00:00Z,Buy,BTC,0.02,EUR,2000,,
            f1,2025-01-10T10:00:00Z,FundingFee,BTC,-0.01,,,,
            f2,2025-01-10T11:00:00Z,FundingFee,BTC,-0.01,,,,
            f3,2025-01-20T10:00:00Z,FuturesPnL,BTC,0.1,,,,
            f4,2025-01-20T12:00:00Z,FuturesPnL,USD,100,,,USD,5
            """;
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "futures.csv");
        form.Add(new StringContent(account.ToString()), "accountId");
        var run = await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>();
        (await _client.PostAsync($"/api/imports/{run.GetProperty("id").GetGuid()}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Fill()).GetProperty("problem").ValueKind.Should().Be(JsonValueKind.Null);

        Open(await Review()).Should().BeEmpty();
        _daily.Calls.Should().Be(1);
        // 0,8 € je Dollar: −0,02 BTC zu 110.000 $, +0,1 BTC zu 120.000 $, +100 $ und −5 $ Gebühr
        var preview = await (await _client.PostAsJsonAsync("/api/tax/preview", new { year = 2025 })).Content.ReadFromJsonAsync<JsonElement>();
        preview.GetProperty("summary").GetProperty("futures").GetProperty("netEur").GetDecimal().Should().Be(-1_760m + 9_600m + 80m - 4m);
    }

    private Task<JsonElement> Review() => _client.GetFromJsonAsync<JsonElement>("/api/review?year=2025");

    private async Task<JsonElement> Fill() { var r = await _client.PostAsync("/api/prices/fill", null); var t = await r.Content.ReadAsStringAsync(); r.IsSuccessStatusCode.Should().BeTrue(t); return JsonDocument.Parse(t).RootElement; }

    private static IEnumerable<string> Open(JsonElement review) => review.GetProperty("open").EnumerateArray()
        .Where(o => o.GetProperty("kind").GetString() != "AssetBlocked").Select(o => $"{o.GetProperty("kind").GetString()} {o.GetProperty("symbol").GetString()}");

    [Fact]
    public async Task Kurse_werden_ermittelt_Stablecoins_angesetzt_und_nach_dem_Kauf_anderer_Coins_gefragt()
    {
        var account = await Import();
        (await Fill()).GetProperty("problem").ValueKind.Should().Be(JsonValueKind.Null);

        // Der Kurs von BBB fehlt überall; für den Tausch genügt der von AAA, notfalls der nächstliegende.
        _market.Asked.Should().Contain("BBB:False").And.Contain("AAA:True");
        var review = await Review();
        Open(review).Should().BeEquivalentTo("UnknownAcquisition AAA", "UnknownAcquisition XRP");
        var usdt = review.GetProperty("openings").EnumerateArray().Single();
        usdt.GetProperty("basis").GetString().Should().Be("Automatic");
        usdt.GetProperty("costEur").GetDecimal().Should().Be(160);

        var xrp = review.GetProperty("open").EnumerateArray().Single(o => o.GetProperty("symbol").GetString() == "XRP" && o.GetProperty("kind").GetString() == "UnknownAcquisition");
        xrp.GetProperty("quantity").GetDecimal().Should().Be(100);
        xrp.GetProperty("estimateEur").GetDecimal().Should().Be(160);
        var url = $"/api/review/openings/{account}/{xrp.GetProperty("assetId").GetString()}";

        // Ein Datum nach dem ersten Nachweis kann nicht stimmen.
        (await _client.PutAsJsonAsync(url, new { acquiredOn = "2025-02-01" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _client.PutAsJsonAsync(url, new { costEur = 0 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await _client.PutAsJsonAsync(url, new { acquiredOn = "2023-05-01", costEur = 50 })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var aaa = review.GetProperty("open").EnumerateArray().First(o => o.GetProperty("symbol").GetString() == "AAA").GetProperty("assetId").GetString();
        (await _client.PutAsJsonAsync($"/api/review/openings/{account}/{aaa}", new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        review = await Review();
        Open(review).Should().BeEmpty();
        review.GetProperty("openings").EnumerateArray().ToDictionary(o => o.GetProperty("symbol").GetString()!, o => o.GetProperty("basis").GetString())
            .Should().BeEquivalentTo(new Dictionary<string, string> { ["USDT"] = "Automatic", ["XRP"] = "Stated", ["AAA"] = "Estimated" });

        // XRP: 60 von 100 Stück zu 50 EUR vor mehr als einem Jahr gekauft, also steuerfrei.
        var rows = (await _client.GetFromJsonAsync<JsonElement>("/api/tax/years/2025/disposals")).GetProperty("rows").EnumerateArray().ToList();
        var sale = rows.Single(r => r.GetProperty("asset").GetString() == "XRP");
        sale.GetProperty("costEur").GetDecimal().Should().Be(30);
        sale.GetProperty("taxable").GetBoolean().Should().BeFalse();
        sale.GetProperty("acquisitionId").GetString().Should().Be("Anfangsbestand (eigene Angabe)");

        // Der Bericht legt die Ansätze offen.
        var xlsx = await _client.GetByteArrayAsync("/api/reports/2025/xlsx");
        using var zip = new ZipArchive(new MemoryStream(xlsx));
        var text = string.Concat(zip.Entries.Where(e => e.FullName.EndsWith(".xml", StringComparison.Ordinal)).Select(e => new StreamReader(e.Open()).ReadToEnd()));
        text.Should().Contain("Anfangsbestände").And.Contain("Kaufdatum und Kaufpreis laut Angabe des Steuerpflichtigen").And.Contain("Schätzung: Wert am ersten Nachweis");

        (await _client.DeleteAsync(url)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Open(await Review()).Should().Contain("UnknownAcquisition XRP");
    }

    /// <summary>XRP: 100 gekauft, 40 tauchen ohne Zeile auf, 25 kamen mit einer Buchung, die nur bestätigt wurde, 200 gehen ab; für 35 gibt es keinen Hinweis.</summary>
    [Fact]
    public async Task Spaeter_aufgetauchte_Coins_werden_erklaert_und_einzeln_geklaert()
    {
        var account = (await (await _client.PostAsJsonAsync("/api/accounts", new { name = "Bitget", type = "Exchange", platform = "Bitget", country = "SC" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await Upload(account,
            Row("2025-01-10T10:00:00", 1, "EUR", "Fiat", "-100", "0", "0"),
            Row("2025-01-10T10:00:00", 2, "XRP", "Fiat", "100", "0", "100"),
            Row("2025-01-12T10:00:00", 1, "XRP", "Mystery", "25", "0", "165"),
            Row("2025-01-20T10:00:00", 1, "XRP", "Sell", "-200", "0", ""),
            Row("2025-01-20T10:00:00", 2, "USDT", "Buy", "500", "0", "500"));

        var tx = (await Review()).GetProperty("open").EnumerateArray().Single(o => o.GetProperty("kind").GetString() == "TransactionNeedsReview" && o.GetProperty("symbol").GetString() == "XRP");
        (await _client.PutAsJsonAsync($"/api/review/transactions/{tx.GetProperty("transactionId").GetString()}/acknowledge", new { })).StatusCode.Should().Be(HttpStatusCode.OK);
        await Fill();

        // 40 fehlende und 25 bestätigte XRP tauchen in derselben Zeile auf: eine Frage.
        var open = (await Review()).GetProperty("open").EnumerateArray().Single(o => o.GetProperty("kind").GetString() == "UnknownInflow");
        open.GetProperty("quantity").GetDecimal().Should().Be(65);
        open.GetProperty("estimateEur").GetDecimal().Should().Be(104);
        open.GetProperty("message").GetString().Should().Contain("Zwischen dem 10.01.2025 und dem 12.01.2025");
        var url = $"/api/review/openings/{account}/{open.GetProperty("assetId").GetString()}?heldAt=";
        var inflow = url + Uri.EscapeDataString(open.GetProperty("atUtc").GetString()!);
        (await _client.PutAsJsonAsync(inflow, new { })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var rest = (await Review()).GetProperty("open").EnumerateArray().Single(o => o.GetProperty("kind").GetString() == "NegativeHolding");
        rest.GetProperty("quantity").GetDecimal().Should().Be(35);
        rest.GetProperty("actions").EnumerateArray().Select(a => a.GetString()).Should().Equal("missing-coins");
        var trail = await _client.GetFromJsonAsync<JsonElement>($"/api/review/trail/{rest.GetProperty("transactionId").GetString()}/{rest.GetProperty("assetId").GetString()}");
        trail.GetProperty("missing").GetDecimal().Should().Be(35);
        trail.GetProperty("sourceBefore").GetDecimal().Should().Be(165, "laut Datei lagen vor dem Verkauf 165 XRP auf dem Konto");
        trail.GetProperty("clues").GetArrayLength().Should().Be(0, "alle belegten Zugänge sind schon geklärt");
        trail.GetProperty("entries").EnumerateArray().Select(e => e.GetProperty("state").GetString()).Should().Equal("Counted", "Counted", "Reviewed", "Open");
        var unexplained = url + Uri.EscapeDataString(rest.GetProperty("atUtc").GetString()!);
        (await _client.PutAsJsonAsync(unexplained, new { })).StatusCode.Should().Be(HttpStatusCode.BadRequest, "ohne Angabe wird nichts angenommen");
        (await _client.PutAsJsonAsync(unexplained, new { costEur = 0 })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var review = await Review();
        Open(review).Should().BeEmpty();
        review.GetProperty("openings").EnumerateArray().Where(o => o.GetProperty("symbol").GetString() == "XRP").Select(o => o.GetProperty("origin").GetString())
            .Should().Equal("MissingRows", "Unexplained");
        var sold = (await _client.GetFromJsonAsync<JsonElement>("/api/tax/years/2025/disposals")).GetProperty("rows").EnumerateArray()
            .Where(r => r.GetProperty("asset").GetString() == "XRP").ToList();
        sold.Sum(r => r.GetProperty("costEur").GetDecimal()).Should().Be(204);
        (await _client.GetByteArrayAsync("/api/reports/2025/pdf")).Should().NotBeEmpty();

        (await _client.DeleteAsync(unexplained)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Open(await Review()).Should().Equal("NegativeHolding XRP");
    }

    private async Task Upload(Guid account, params string[] rows)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("order,Date,Coin,Type,Amount,Fee,Available\r\n" + string.Join("\r\n", rows.Reverse()) + "\r\n")), "file", "Export spot transactions.csv");
        form.Add(new StringContent(account.ToString()), "accountId");
        var id = (await (await _client.PostAsync("/api/imports", form)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.PostAsync($"/api/imports/{id}/commit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Eingestellter_Coin_bekommt_seinen_Kurs_aus_dem_Tausch()
    {
        await Import();
        _market.Prices["AAA"] = null;
        _market.Prices["BBB"] = 0.25m;
        await Fill();

        var aaa = (await Review()).GetProperty("open").EnumerateArray().First(o => o.GetProperty("symbol").GetString() == "AAA");
        aaa.GetProperty("estimateEur").GetDecimal().Should().Be(8, "40 AAA wurden 40 BBB zu 0,25 USDT bei 1,25 USD je EUR");
        var prices = await _client.GetStringAsync("/api/prices?symbol=AAA");
        prices.Should().Contain("abgeleitet aus dem Tausch in BBB am 15.01.2025 (Bitget BBB/USDT");
    }

    [Fact]
    public async Task Nicht_erreichbare_Boerse_wird_gemeldet_und_spaeter_erneut_gefragt()
    {
        await Import();
        _market.Down = true;
        var first = await Fill();
        first.GetProperty("problem").GetString().Should().Contain("Bitget");
        Open(await Review()).Should().Contain("MissingPrice BBB");

        _market.Down = false;
        (await Fill()).GetProperty("added").GetInt32().Should().BePositive();
        Open(await Review()).Should().NotContain(o => o.StartsWith("MissingPrice", StringComparison.Ordinal));

        var asked = _market.Asked.Count;
        await Fill();
        _market.Asked.Should().HaveCount(asked, "für bekannte Kurse fragt die App keine Börse");
    }
}
