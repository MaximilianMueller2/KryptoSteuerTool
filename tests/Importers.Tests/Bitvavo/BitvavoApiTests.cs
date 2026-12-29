using System.Net;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Bitvavo;

/// <summary>Skriptbarer Ersatz für die Bitvavo-API.</summary>
internal sealed class FakeBitvavoClient : IBitvavoClient, IBitvavoClientFactory
{
    public List<(string Path, Dictionary<string, string> Query)> Calls { get; } = [];
    public List<BitvavoCredentials> Created { get; } = [];
    public Func<Dictionary<string, string>, string> History { get; set; } = _ => "{\"items\":[],\"currentPage\":1,\"totalPages\":0,\"maxItems\":100}";
    public string Balance { get; set; } = "[]";
    public BitvavoApiException? Error { get; set; }

    public IBitvavoClient Create(BitvavoCredentials credentials)
    {
        Created.Add(credentials);
        return this;
    }

    public Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken)
    {
        var q = query.ToDictionary(kv => kv.Key, kv => kv.Value);
        Calls.Add((path, q));
        if (Error is not null) throw Error;
        return Task.FromResult(JsonDocument.Parse(path == "/balance" ? Balance : History(q)).RootElement.Clone());
    }
}

public class BitvavoSyncServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    private const string Buy =
        "{\"transactionId\":\"buy-0001\",\"executedAt\":\"2024-03-01T09:05:12.345Z\",\"type\":\"buy\",\"priceCurrency\":\"EUR\",\"priceAmount\":\"58000\"," +
        "\"sentCurrency\":\"EUR\",\"sentAmount\":\"581.45\",\"receivedCurrency\":\"BTC\",\"receivedAmount\":\"0.01\",\"feesCurrency\":\"EUR\",\"feesAmount\":\"1.45\",\"address\":null}";

    private readonly FakeTimeProvider _clock = new(Now);
    private readonly InMemoryImportStore _importStore = new();
    private readonly InMemoryExchangeSyncStore _syncStore;
    private readonly FakeBitvavoClient _client = new();
    private readonly ImportService _imports;
    private readonly BitvavoSyncService _service;

    public BitvavoSyncServiceTests()
    {
        _syncStore = new InMemoryExchangeSyncStore(_importStore);
        _imports = new ImportService([new BitvavoApiImporter(), new BitvavoCsvImporter()], _importStore, _clock);
        _service = new BitvavoSyncService(_syncStore, _importStore, _imports, new FakeSecretProtector(), _client, _clock);
    }

    private static string Page(int page, int pages, params string[] items) =>
        $"{{\"items\":[{string.Join(",", items)}],\"currentPage\":{page},\"totalPages\":{pages},\"maxItems\":100}}";

    private Task SaveKey() => _service.ConnectAsync(_importStore.AccountId, new Dictionary<string, string> { ["apiKey"] = "my-key", ["secret"] = "my-secret" }, CancellationToken.None);

    private async Task<Transaction> Single(string item)
    {
        _client.History = _ => Page(1, 1, item);
        await SaveKey();
        await _service.SyncAsync(_importStore.AccountId, CancellationToken.None);
        return _importStore.Transactions.Single();
    }

    private string Symbol(TransactionLeg l) => _importStore.Assets.Single(a => a.Id == l.AssetId).Symbol;

    [Fact]
    public async Task Speichert_den_Key_nur_verschluesselt_und_abgelehnte_Keys_gar_nicht()
    {
        _client.Error = new BitvavoApiException("305", "No active API key found.");
        await FluentActions.Awaiting(SaveKey).Should().ThrowAsync<ExchangeSyncException>().WithMessage("*abgelehnt*");
        _syncStore.Credentials.Should().BeEmpty();

        _client.Error = null;
        await SaveKey();
        var stored = _syncStore.Credentials[_importStore.AccountId];
        stored.Provider.Should().Be("bitvavo");
        new[] { stored.EncryptedApiKey, stored.EncryptedSecret }.Should().OnlyContain(v => !v.Contains("my-key") && !v.Contains("my-secret"));
        stored.EncryptedPassphrase.Should().BeEmpty();
    }

    [Fact]
    public async Task Erster_Abruf_holt_alle_Seiten_der_gesamten_Historie_danach_nur_noch_Neues()
    {
        var deposit = "{\"transactionId\":\"dep-1\",\"executedAt\":\"2024-02-01T08:00:00Z\",\"type\":\"deposit\",\"receivedCurrency\":\"EUR\",\"receivedAmount\":\"1000\"}";
        _client.History = q => q["page"] == "1" ? Page(1, 2, Buy) : Page(2, 2, deposit);
        _client.Balance = "[{\"symbol\":\"BTC\",\"available\":\"0.004\",\"inOrder\":\"0.006\"},{\"symbol\":\"EUR\",\"available\":\"418.55\",\"inOrder\":\"0\"}]";
        await SaveKey();
        _client.Calls.Clear();

        var first = await _service.SyncAsync(_importStore.AccountId, CancellationToken.None);

        first.Import.New.Should().Be(2);
        first.BalanceMismatches.Should().BeEmpty();
        var pages = _client.Calls.Where(c => c.Path == "/account/history").ToList();
        pages.Select(c => c.Query["page"]).Should().Equal("1", "2");
        pages[0].Query["fromDate"].Should().Be(BitvavoApiImporter.HistoryStart.ToUnixTimeMilliseconds().ToString());

        _client.Calls.Clear();
        var second = await _service.SyncAsync(_importStore.AccountId, CancellationToken.None);
        second.Import.New.Should().Be(0);
        _client.Calls[0].Query["fromDate"].Should().Be((Now - BitvavoSyncService.Overlap).ToUnixTimeMilliseconds().ToString());
    }

    [Theory]
    [InlineData("581.45")] // Betrag enthält die Gebühr
    [InlineData("580")] // Gebühr kommt dazu
    public async Task Kauf_bucht_den_Betrag_ohne_Gebuehr_egal_wie_die_API_ihn_angibt(string sent)
    {
        var tx = await Single(Buy.Replace("581.45", sent));

        tx.Type.Should().Be(TransactionType.Buy);
        tx.Status.Should().Be(TransactionStatus.Ok);
        tx.TimestampUtc.Should().Be(new DateTimeOffset(2024, 3, 1, 9, 5, 12, 345, TimeSpan.Zero));
        tx.Legs.Select(l => (Symbol(l), l.Direction, l.Amount, l.IsFee)).Should().BeEquivalentTo(new[]
        {
            ("BTC", LegDirection.In, 0.01m, false), ("EUR", LegDirection.Out, 580m, false), ("EUR", LegDirection.Out, 1.45m, true),
        });
    }

    [Theory]
    [InlineData("239.40")]
    [InlineData("240")]
    public async Task Verkauf_bucht_den_Erloes_vor_Gebuehr(string received)
    {
        var tx = await Single("{\"transactionId\":\"s1\",\"executedAt\":\"2024-07-15T12:30:00Z\",\"type\":\"sell\",\"priceCurrency\":\"EUR\",\"priceAmount\":\"60000\"," +
            $"\"sentCurrency\":\"BTC\",\"sentAmount\":\"0.004\",\"receivedCurrency\":\"EUR\",\"receivedAmount\":\"{received}\",\"feesCurrency\":\"EUR\",\"feesAmount\":\"0.60\"}}");

        tx.Type.Should().Be(TransactionType.Sell);
        tx.Legs.Single(l => l.Direction == LegDirection.In).Amount.Should().Be(240m);
    }

    [Fact]
    public async Task Unplausibler_Betrag_und_unbekannte_Art_werden_zur_Pruefung_vorgemerkt()
    {
        (await Single(Buy.Replace("581.45", "700"))).Status.Should().Be(TransactionStatus.NeedsReview);
        _client.History = _ => Page(1, 1, "{\"transactionId\":\"x1\",\"executedAt\":\"2024-08-01T00:00:00Z\",\"type\":\"rebate\",\"receivedCurrency\":\"EUR\",\"receivedAmount\":\"0.5\"}");

        var result = await _service.SyncAsync(_importStore.AccountId, CancellationToken.None);

        result.Import.NeedsReview.Should().Be(1);
        result.Import.UnknownTypes.Should().Contain("rebate");
    }

    [Theory]
    [InlineData("staking", "received", TransactionType.Staking)]
    [InlineData("fixed_staking", "received", TransactionType.Staking)]
    [InlineData("deposit", "received", TransactionType.Deposit)]
    [InlineData("withdrawal", "sent", TransactionType.Withdrawal)]
    public async Task Ordnet_die_uebrigen_Buchungsarten_zu(string type, string side, TransactionType expected)
    {
        var tx = await Single($"{{\"transactionId\":\"t\",\"executedAt\":\"2024-08-01T00:00:00Z\",\"type\":\"{type}\",\"{side}Currency\":\"ETH\",\"{side}Amount\":\"0.2\"}}");
        tx.Type.Should().Be(expected);
        tx.Legs.Single().Amount.Should().Be(0.2m);
    }

    [Fact]
    public async Task Buchungen_aus_dem_CSV_Export_werden_an_der_ID_erkannt_und_umgekehrt()
    {
        async Task<ImportRunInfo> Csv()
        {
            var run = await _imports.PreviewAsync(new ImportInput("b.csv", Fixtures.Read("bitvavo/bitvavo-sample.csv")), _importStore.AccountId, null, CancellationToken.None);
            return await _imports.CommitAsync(run.Id, CancellationToken.None);
        }

        // Anderer Zeitpunkt und Betrag: nur die ID verrät, dass es dieselbe Buchung ist.
        _client.History = _ => Page(1, 1, Buy.Replace("09:05:12.345", "09:06:00").Replace("581.45", "581.46"));
        await SaveKey();
        await _service.SyncAsync(_importStore.AccountId, CancellationToken.None);
        (await Csv()).Report.Duplicates.Should().Be(1);
        _importStore.Transactions.Count(t => t.ExternalId == "bitvavo:buy-0001").Should().Be(1);

        _client.History = _ => Page(1, 1, Buy.Replace("buy-0001", "buy-0003"));
        (await _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Import.Duplicates.Should().Be(1);
    }

    [Fact]
    public async Task Fehler_werden_festgehalten_und_unlesbare_Salden_nie_als_0_gewertet()
    {
        await SaveKey();
        _client.Balance = "[{\"symbol\":\"BTC\",\"available\":\"?\",\"inOrder\":\"0\"}]";
        (await _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).BalanceCheckSkipped.Should().Contain("übersprungen");
        await FluentActions.Awaiting(() => _service.GetBalancesAsync(_importStore.AccountId, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>();

        _client.Error = new BitvavoApiException("309", "The signature is invalid.");
        await FluentActions.Awaiting(() => _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>();
        SyncSummary.ErrorOf(_syncStore.Credentials[_importStore.AccountId].LastSyncSummary).Should().Contain("signature");
    }

    [Fact]
    public async Task Abruf_ohne_Key_erklaert_was_fehlt()
    {
        await FluentActions.Awaiting(() => _service.SyncAsync(_importStore.AccountId, CancellationToken.None))
            .Should().ThrowAsync<ExchangeSyncException>().WithMessage("*kein Bitvavo-Key*");
    }
}

public class BitvavoHttpClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == BitvavoHttpClient.TimePath) return Task.FromResult(Json("{\"time\":1700000005000}"));
            Requests.Add(request);
            return Task.FromResult(respond(request, Requests.Count));
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static (BitvavoHttpClient Client, Handler Handler) Create(Func<HttpRequestMessage, int, HttpResponseMessage> respond)
    {
        var handler = new Handler(respond);
        return (new BitvavoHttpClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.test") }, new BitvavoCredentials("key", "test-secret"),
            new FakeTimeProvider(DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000)), (_, _) => Task.CompletedTask), handler);
    }

    [Fact]
    public async Task Signiert_Zeitstempel_Methode_und_Pfad_mit_der_Uhrzeit_des_Servers()
    {
        var (client, handler) = Create((_, _) => Json("[]"));

        await client.GetAsync("/account/history", [new("page", "1"), new("maxItems", "100")], CancellationToken.None);

        var request = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Get);
        request.RequestUri!.PathAndQuery.Should().Be("/v2/account/history?page=1&maxItems=100");
        request.Headers.GetValues("BITVAVO-ACCESS-TIMESTAMP").Single().Should().Be("1700000005000");
        request.Headers.GetValues("BITVAVO-ACCESS-SIGNATURE").Single().Should().Be(ExpectedSignature("1700000005000GET/v2/account/history?page=1&maxItems=100"));
    }

    private static string ExpectedSignature(string payload)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes("test-secret"));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    [Fact]
    public async Task Wiederholt_bei_Serverfehlern_aber_nicht_bei_zu_vielen_Anfragen()
    {
        var (client, handler) = Create((_, n) => n < 3 ? Json("{}", HttpStatusCode.BadGateway) : Json("[]"));
        await client.GetAsync("/balance", [], CancellationToken.None);
        handler.Requests.Should().HaveCount(3);

        var (limited, limitedHandler) = Create((_, _) => Json("{\"errorCode\":105,\"error\":\"rate limit\"}", HttpStatusCode.TooManyRequests));
        await FluentActions.Awaiting(() => limited.GetAsync("/balance", [], CancellationToken.None)).Should().ThrowAsync<BitvavoApiException>();
        limitedHandler.Requests.Should().HaveCount(1);
    }

    [Fact]
    public async Task Fehlercode_und_unlesbare_Antwort_werden_gemeldet()
    {
        var (client, _) = Create((_, n) => n == 1 ? Json("{\"errorCode\":309,\"error\":\"The signature is invalid.\"}", HttpStatusCode.Forbidden) : Json("<html>"));

        (await FluentActions.Awaiting(() => client.GetAsync("/balance", [], CancellationToken.None)).Should().ThrowAsync<BitvavoApiException>())
            .Which.Code.Should().Be("309");
        await FluentActions.Awaiting(() => client.GetAsync("/balance", [], CancellationToken.None)).Should().ThrowAsync<BitvavoApiException>();
    }
}
