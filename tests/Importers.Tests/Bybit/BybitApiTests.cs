using System.Net;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Bybit;

/// <summary>Skriptbarer Ersatz für die Bybit-API: Zeilen je Endpunkt, gefiltert nach dem abgefragten Zeitfenster.</summary>
internal sealed class FakeBybitClient : IBybitClient, IBybitClientFactory
{
    public const string LogPath = "/v5/account/transaction-log", FundingPath = "/v5/asset/fundinghistory", ConvertPath = "/v5/asset/exchange/query-convert-history",
        DepositPath = "/v5/asset/deposit/query-record", WithdrawPath = "/v5/asset/withdraw/query-record", InternalPath = "/v5/asset/deposit/query-internal-record";

    public List<(string Path, Dictionary<string, string> Query)> Calls { get; } = [];
    public List<string> Sites { get; } = [];
    public Dictionary<string, List<string>> Rows { get; } = [];
    public Dictionary<string, BybitApiException> Errors { get; } = [];
    public string KeyInfo { get; set; } = "{\"readOnly\":1,\"uta\":1,\"userID\":1234567,\"expiredAt\":\"1970-01-01T00:00:00Z\"}";
    public string? KnownSite { get; set; } = "bybit.eu";
    public string Trading { get; set; } = "{\"list\":[{\"coin\":[]}]}";
    public string Positions { get; set; } = "{\"list\":[]}";
    public string Fund { get; set; } = "{\"balance\":[]}";
    private string _site = "";

    public IBybitClient Create(BybitCredentials credentials, BybitSite site)
    {
        Sites.Add(_site = site.Name);
        return this;
    }

    public Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken)
    {
        var q = query.ToDictionary(kv => kv.Key, kv => kv.Value);
        Calls.Add((path, q));
        if (_site != KnownSite) throw new BybitApiException("10003", "Der API-Key ist hier unbekannt.");
        if (Errors.TryGetValue(path, out var error)) throw error;
        return Task.FromResult(JsonDocument.Parse(path switch
        {
            "/v5/user/query-api" => KeyInfo,
            "/v5/account/wallet-balance" => Trading,
            "/v5/asset/transfer/query-account-coins-balance" => Fund,
            "/v5/position/list" => Positions,
            "/v5/earn/position" => "{\"list\":[]}",
            _ => Page(path, q),
        }).RootElement.Clone());
    }

    private string Page(string path, Dictionary<string, string> q)
    {
        var field = path switch { LogPath => "transactionTime", FundingPath => "createTime", DepositPath => "successAt", ConvertPath => null, WithdrawPath => "createTime", _ => "createdTime" };
        var rows = (Rows.GetValueOrDefault(path) ?? []).Where(r =>
        {
            if (field is null) return true;
            var t = long.Parse(JsonDocument.Parse(r).RootElement.GetProperty(field).GetString()!);
            // Interne Einzahlungen tragen Sekunden, werden aber in Millisekunden abgefragt.
            if (path == InternalPath) t *= 1000;
            return t >= long.Parse(q.GetValueOrDefault("startTime") ?? q["createTimeFrom"]) && t <= long.Parse(q.GetValueOrDefault("endTime") ?? q["createTimeTo"]);
        }).ToList();
        // Je Seite eine Zeile, damit das Blättern mitgeprüft wird.
        var index = int.Parse(q.GetValueOrDefault("cursor") ?? "0");
        if (field is null) return $"{{\"list\":[{string.Join(",", rows)}]}}";
        return $"{{\"list\":[{(index < rows.Count ? rows[index] : "")}],\"nextPageCursor\":\"{(index + 1 < rows.Count ? (index + 1).ToString() : "")}\"}}";
    }
}

public class BybitSyncServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset T = new(2026, 11, 3, 9, 30, 0, TimeSpan.Zero);

    private readonly InMemoryImportStore _importStore = new();
    private readonly InMemoryExchangeSyncStore _syncStore;
    private readonly FakeBybitClient _client = new();
    private readonly BybitSyncService _service;

    public BybitSyncServiceTests()
    {
        var clock = new FakeTimeProvider(Now);
        _syncStore = new InMemoryExchangeSyncStore(_importStore);
        _service = new BybitSyncService(_syncStore, _importStore, new ImportService([new BybitApiImporter()], _importStore, clock), new FakeSecretProtector(), _client, clock);
    }

    private Task<KeyCheck> SaveKey() => _service.ConnectAsync(_importStore.AccountId, new Dictionary<string, string> { ["apiKey"] = "my-key", ["secret"] = "my-secret" }, CancellationToken.None);

    private async Task<ExchangeSyncResult> Sync()
    {
        if (_syncStore.Credentials.Count == 0) await SaveKey();
        return await _service.SyncAsync(_importStore.AccountId, CancellationToken.None);
    }

    private void Has(string path, params string[] rows) => _client.Rows[path] = [.. rows];
    private string Symbol(TransactionLeg l) => _importStore.Assets.Single(a => a.Id == l.AssetId).Symbol;
    private IEnumerable<(string, LegDirection, decimal, bool)> Legs(Transaction t) => t.Legs.Select(l => (Symbol(l), l.Direction, l.Amount, l.IsFee));
    private IEnumerable<Transaction> Booked => _importStore.Transactions.Where(t => t.Status != TransactionStatus.Ignored);

    private static string Log(string type, string coin, string change, string fee = "0", string funding = "", string category = "", string symbol = "", string tradeId = "",
        string price = "", DateTimeOffset? at = null) =>
        $"{{\"id\":\"592324_{symbol}_1\",\"symbol\":\"{symbol}\",\"category\":\"{category}\",\"side\":\"Buy\",\"transactionTime\":\"{(at ?? T).ToUnixTimeMilliseconds()}\",\"type\":\"{type}\"," +
        $"\"currency\":\"{coin}\",\"tradePrice\":\"{price}\",\"funding\":\"{funding}\",\"fee\":\"{fee}\",\"cashFlow\":\"\",\"change\":\"{change}\",\"tradeId\":\"{tradeId}\"}}";

    private static string Fund(string coin, string direction, string amount, string business, string description, DateTimeOffset? at = null, string? id = null) =>
        $"{{\"currency\":\"{coin}\",\"ioDirection\":\"{direction}\",\"txnAmt\":\"{amount}\",\"createTime\":\"{(at ?? T).ToUnixTimeSeconds()}\",\"showBusiTypeEn\":\"{business}\"," +
        $"\"descriptionEn\":\"{description}\",\"currcCursor\":\"{id ?? $"{coin}{direction}{amount}{description}"}\"}}";

    private static string Deposit(string coin, string amount, int status = 3) =>
        $"{{\"coin\":\"{coin}\",\"chain\":\"TRX\",\"amount\":\"{amount}\",\"status\":{status},\"successAt\":\"{T.ToUnixTimeMilliseconds()}\",\"id\":\"d-{amount}\"}}";

    // ---- Zugang ------------------------------------------------------------------------------------------

    [Fact]
    public async Task Findet_die_Plattform_des_Keys_selbst_und_speichert_ihn_verschluesselt()
    {
        (await SaveKey()).AccountType.Should().Be("bybit.eu");
        _client.Sites.Should().Equal("bybit.eu");
        _syncStore.Identifiers[_importStore.AccountId].Should().Be("UID 1234567");

        _client.KnownSite = "bybit.com";
        (await SaveKey()).AccountType.Should().Be("bybit.com");
        var stored = _syncStore.Credentials[_importStore.AccountId];
        stored.AccountType.Should().Be("bybit.com");
        new[] { stored.EncryptedApiKey, stored.EncryptedSecret }.Should().OnlyContain(v => !v.Contains("my-key") && !v.Contains("my-secret"));

        _client.Sites.Clear();
        await Sync();
        _client.Sites.Should().OnlyContain(s => s == "bybit.com");
    }

    [Fact]
    public async Task Unbekannte_Keys_und_alte_Konten_werden_nicht_gespeichert_sondern_erklaert()
    {
        _client.KnownSite = null;
        await FluentActions.Awaiting(SaveKey).Should().ThrowAsync<ExchangeSyncException>().WithMessage("Weder bybit.eu noch bybit.com*");
        _client.KnownSite = "bybit.eu";
        _client.Errors["/v5/user/query-api"] = new BybitApiException("403", "Der Zugriff wurde abgelehnt.");
        await FluentActions.Awaiting(SaveKey).Should().ThrowAsync<ExchangeSyncException>().WithMessage("*nicht prüfen*abgelehnt*", "eine Sperre sagt nichts über den Key");
        _client.Errors.Clear();
        _client.KeyInfo = "{\"readOnly\":1,\"uta\":0}";
        await FluentActions.Awaiting(SaveKey).Should().ThrowAsync<ExchangeSyncException>().WithMessage("*Unified Trading Account*");
        _syncStore.Credentials.Should().BeEmpty();
        await FluentActions.Awaiting(() => _service.SyncAsync(_importStore.AccountId, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>().WithMessage("*kein Bybit-Key*");
    }

    [Fact]
    public async Task Warnt_vor_Schreibrechten_und_nennt_das_Ablaufdatum()
    {
        _client.KeyInfo = "{\"readOnly\":0,\"uta\":1,\"userID\":1,\"expiredAt\":\"2027-03-26T10:00:00Z\"}";
        (await SaveKey()).Warnings.Should().SatisfyRespectively(w => w.Should().Contain("mehr als lesen"), w => w.Should().Contain("26.03.2027"));
    }

    // ---- Abruf -------------------------------------------------------------------------------------------

    [Fact]
    public async Task Erster_Abruf_holt_zwei_Jahre_in_erlaubten_Fenstern_danach_nur_noch_Neues()
    {
        Has(FakeBybitClient.LogPath, Log("AIRDROP", "ABC", "5"), Log("AIRDROP", "ABC", "7", at: Now.AddDays(-700)), Log("AIRDROP", "XYZ", "9"));

        (await Sync()).Import.New.Should().Be(3);

        var windows = _client.Calls.Where(c => c.Path == FakeBybitClient.LogPath).Select(c => (From: long.Parse(c.Query["startTime"]), To: long.Parse(c.Query["endTime"]))).ToList();
        windows.Should().OnlyContain(w => w.To - w.From <= 7 * 86_400_000L);
        windows.Min(w => w.From).Should().Be((Now - BybitFetcher.MaxHistory).ToUnixTimeMilliseconds());
        _client.Calls.Where(c => c.Path == FakeBybitClient.DepositPath).Should().OnlyContain(c => long.Parse(c.Query["endTime"]) - long.Parse(c.Query["startTime"]) < 30 * 86_400_000L);
        _client.Calls.Where(c => c.Path == FakeBybitClient.FundingPath).Should().OnlyContain(c => c.Query["createTimeTo"].Length == 10);

        _client.Calls.Clear();
        (await Sync()).Import.New.Should().Be(0);
        _client.Calls.Where(c => c.Path == FakeBybitClient.LogPath).Should().HaveCount(1);
    }

    [Fact]
    public async Task Ein_ausgefallener_Bereich_wird_genannt_und_spaeter_vollstaendig_nachgeholt()
    {
        _client.Errors[FakeBybitClient.FundingPath] = new BybitApiException("10005", "Dem API-Key fehlt ein Leserecht.");
        Has(FakeBybitClient.FundingPath, Fund("USDT", "I", "0.5", "Earn", "Easy Earn | Flexible Interest Distribution"));
        Has(FakeBybitClient.LogPath, Log("TRANSFER_IN", "USDT", "100"));

        var first = await Sync();
        first.FailedSections.Should().Equal(BybitFetcher.FundingSection);
        Booked.Should().BeEmpty("ohne Funding-Konto ist nicht erkennbar, dass dem Übertrag etwas fehlt");
        _client.Calls.Count(c => c.Path == FakeBybitClient.FundingPath).Should().Be(1, "ein fehlendes Recht zeigt sich beim ersten Aufruf");

        _client.Errors.Clear();
        var second = await Sync();
        second.FailedSections.Should().BeEmpty();
        Booked.Single().Type.Should().Be(TransactionType.Interest);
    }

    [Fact]
    public async Task Abgelaufener_Key_steht_im_Status()
    {
        await SaveKey();
        _client.Errors["/v5/user/query-api"] = new BybitApiException("33004", "Der API-Key ist abgelaufen.");
        await FluentActions.Awaiting(Sync).Should().ThrowAsync<ExchangeSyncException>();
        SyncSummary.ErrorOf(_syncStore.Credentials[_importStore.AccountId].LastSyncSummary).Should().Contain("abgelaufen");
    }

    [Fact]
    public void Bei_bybit_eu_fehlt_vor_dem_Start_der_Plattform_nichts_bei_bybit_com_schon()
    {
        ImportPeriod Period(BybitSite site, DateTimeOffset from, bool complete = true) => new BybitApiImporter().DeclaredPeriod(new ImportInput("b.json",
            Encoding.UTF8.GetBytes(BybitBundle.Build(from, Now, new BybitFetchResult([], [], [], [], [], complete ? [] : null), site))))!;

        var full = Now - BybitFetcher.MaxHistory;
        Period(BybitSite.Eu, full).FromUtc.Should().Be(BybitSite.Founded);
        Period(BybitSite.Global, full).FromUtc.Should().Be(full);
        Period(BybitSite.Eu, Now.AddDays(-7)).FromUtc.Should().Be(Now.AddDays(-7));
        Period(BybitSite.Eu, full, complete: false).Should().BeNull();
    }

    // ---- Zuordnung ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Kauf_am_Spotmarkt_wird_aus_beiden_Zeilen_eine_Buchung_mit_Gebuehr()
    {
        Has(FakeBybitClient.LogPath,
            Log("TRADE", "BTC", "0.00999", fee: "0.00001", category: "spot", symbol: "BTCUSDT", tradeId: "t1", price: "60000"),
            Log("TRADE", "USDT", "-600", category: "spot", symbol: "BTCUSDT", tradeId: "t1", price: "60000"));
        await Sync();

        var tx = Booked.Single();
        (tx.Type, tx.Status, tx.TimestampUtc).Should().Be((TransactionType.Trade, TransactionStatus.Ok, T));
        Legs(tx).Should().BeEquivalentTo(new[] { ("BTC", LegDirection.In, 0.01m, false), ("USDT", LegDirection.Out, 600m, false), ("BTC", LegDirection.Out, 0.00001m, true) });
    }

    [Fact]
    public async Task Verkauf_gegen_Euro_bucht_den_Erloes_vor_Gebuehr()
    {
        Has(FakeBybitClient.LogPath,
            Log("TRADE", "ETH", "-0.5", category: "spot", symbol: "ETHEUR", tradeId: "t2", price: "2000"),
            Log("TRADE", "EUR", "999", fee: "1", category: "spot", symbol: "ETHEUR", tradeId: "t2", price: "2000"));
        await Sync();

        var tx = Booked.Single();
        (tx.Type, tx.Status).Should().Be((TransactionType.Sell, TransactionStatus.Ok));
        Legs(tx).Should().BeEquivalentTo(new[] { ("EUR", LegDirection.In, 1000m, false), ("ETH", LegDirection.Out, 0.5m, false), ("EUR", LegDirection.Out, 1m, true) });
    }

    [Fact]
    public async Task Unplausible_oder_halbe_Ausfuehrungen_kommen_zur_Pruefung()
    {
        Has(FakeBybitClient.LogPath,
            Log("TRADE", "BTC", "0.01", category: "spot", symbol: "BTCUSDT", tradeId: "t1", price: "60000"),
            Log("TRADE", "USDT", "-900", category: "spot", symbol: "BTCUSDT", tradeId: "t1", price: "60000"),
            Log("TRADE", "SOL", "2", category: "spot", symbol: "SOLUSDT", tradeId: "t3", price: "150"));
        await Sync();
        Booked.Should().HaveCount(2).And.OnlyContain(t => t.Status == TransactionStatus.NeedsReview);
    }

    [Fact]
    public async Task Futures_trennen_Ergebnis_Gebuehr_und_Funding_und_ergeben_zusammen_die_Aenderung()
    {
        Has(FakeBybitClient.LogPath,
            Log("TRADE", "USDT", "-0.0190872", fee: "0.0190872", category: "linear", symbol: "XRPUSDT", tradeId: "open"),
            Log("TRADE", "USDT", "11.9", fee: "0.6", category: "linear", symbol: "XRPUSDT", tradeId: "close"),
            Log("SETTLEMENT", "USDT", "-0.003676", funding: "-0.003676", category: "linear", symbol: "XRPUSDT", tradeId: "fund"),
            Log("SETTLEMENT", "USDC", "3", funding: "-1", category: "linear", symbol: "BTCPERP", tradeId: "session"),
            Log("LIQUIDATION", "USDT", "-50", category: "linear", symbol: "XRPUSDT", tradeId: "liq"));
        await Sync();

        Booked.Select(t => t.Type).Should().BeEquivalentTo([TransactionType.Fee, TransactionType.FuturesPnL, TransactionType.FundingFee,
            TransactionType.FuturesPnL, TransactionType.FundingFee, TransactionType.Liquidation]);
        Booked.SelectMany(t => t.Legs).Where(l => Symbol(l) == "USDT").Sum(l => l.Direction == LegDirection.In ? l.Amount : -l.Amount).Should().Be(-0.0190872m + 11.9m - 0.003676m - 50m);
        Booked.Should().OnlyContain(t => t.Status == TransactionStatus.Ok).And.OnlyHaveUniqueItems(t => t.ExternalId);
    }

    [Fact]
    public async Task Eine_Einzahlung_die_in_drei_Verlaeufen_steht_wird_einmal_gebucht()
    {
        Has(FakeBybitClient.DepositPath, Deposit("USDT", "999.05"), Deposit("USDT", "1", status: 4));
        Has(FakeBybitClient.FundingPath, Fund("USDT", "I", "999.05", "Deposit", "Deposit", T.AddMinutes(1)), Fund("USDT", "O", "999.05", "Transfer", "Transfer to Unified", T.AddHours(1)));
        Has(FakeBybitClient.LogPath, Log("TRANSFER_IN", "USDT", "999.05", at: T.AddHours(1)));
        _client.Trading = "{\"list\":[{\"coin\":[{\"coin\":\"USDT\",\"walletBalance\":\"999.05\",\"spotBorrow\":\"0\"}]}]}";

        var result = await Sync();

        Booked.Single().Type.Should().Be(TransactionType.Deposit);
        result.BalanceMismatches.Should().BeEmpty();
        _importStore.Transactions.Count(t => t.Status == TransactionStatus.Ignored).Should().Be(3, "nichts verschwindet stillschweigend");
    }

    [Fact]
    public async Task Auszahlung_mit_Gebuehr_und_interne_Einzahlung()
    {
        Has(FakeBybitClient.WithdrawPath, $"{{\"coin\":\"USDC\",\"chain\":\"ETH\",\"amount\":\"41.43\",\"status\":\"success\",\"withdrawFee\":\"5\",\"createTime\":\"{T.ToUnixTimeMilliseconds()}\",\"withdrawId\":\"w1\",\"withdrawType\":0}}",
            $"{{\"coin\":\"USDC\",\"amount\":\"1\",\"status\":\"CancelByUser\",\"withdrawFee\":\"0\",\"createTime\":\"{T.ToUnixTimeMilliseconds()}\",\"withdrawId\":\"w2\"}}");
        Has(FakeBybitClient.FundingPath, Fund("USDC", "O", "46.43", "Withdraw", "Withdraw"));
        Has(FakeBybitClient.InternalPath, $"{{\"id\":\"1103\",\"amount\":\"0.1\",\"coin\":\"ETH\",\"status\":2,\"createdTime\":\"{T.ToUnixTimeSeconds()}\"}}");
        await Sync();

        Legs(Booked.Single(t => t.Type == TransactionType.Withdrawal)).Should().BeEquivalentTo(new[] { ("USDC", LegDirection.Out, 41.43m, false), ("USDC", LegDirection.Out, 5m, true) });
        Booked.Single(t => t.Type == TransactionType.Deposit).TimestampUtc.Should().Be(T);
        Booked.Should().HaveCount(2);
    }

    [Fact]
    public async Task Umtausch_steht_im_Verlauf_oder_wird_aus_zwei_Zeilen_erkannt()
    {
        Has(FakeBybitClient.ConvertPath, $"{{\"accountType\":\"funding\",\"exchangeTxId\":\"c1\",\"fromCoin\":\"ETH\",\"fromAmount\":\"0.1\",\"toCoin\":\"BTC\",\"toAmount\":\"0.005\",\"exchangeStatus\":\"success\",\"createdAt\":\"{T.ToUnixTimeMilliseconds()}\"}}",
            $"{{\"accountType\":\"funding\",\"exchangeTxId\":\"c2\",\"exchangeStatus\":\"failure\",\"createdAt\":\"{T.ToUnixTimeMilliseconds()}\"}}");
        Has(FakeBybitClient.FundingPath, Fund("ETH", "O", "0.1", "Convert", "Convert"), Fund("BTC", "I", "0.005", "Convert", "Convert"));
        Has(FakeBybitClient.LogPath, Log("CURRENCY_SELL", "SOL", "-2"), Log("CURRENCY_BUY", "EUR", "300"));
        await Sync();

        Booked.Select(t => t.Type).Should().BeEquivalentTo([TransactionType.Trade, TransactionType.Sell]);
        Booked.Should().OnlyContain(t => t.Status == TransactionStatus.Ok);
    }

    [Theory]
    [InlineData("I", "Earn", "Easy Earn | Flexible Interest Distribution", TransactionType.Interest, TransactionStatus.Ok)]
    [InlineData("I", "Earn", "On-Chain Earn | Yield", TransactionType.Staking, TransactionStatus.Ok)]
    [InlineData("O", "Earn", "Easy Earn | Subscription", TransactionType.Unknown, TransactionStatus.Ignored)]
    [InlineData("I", "Earn", "Easy Earn | Redeem", TransactionType.Unknown, TransactionStatus.Ignored)]
    [InlineData("I", "Rewards", "Voucher", TransactionType.Bonus, TransactionStatus.Ok)]
    [InlineData("O", "Bybit Card", "Card Payment", TransactionType.Unknown, TransactionStatus.NeedsReview)]
    public async Task Funding_Konto_nach_Beschreibung(string direction, string business, string description, TransactionType type, TransactionStatus status)
    {
        Has(FakeBybitClient.FundingPath, Fund("BTC", direction, "0.001", business, description));
        await Sync();
        var tx = _importStore.Transactions.Single();
        (tx.Type, tx.Status).Should().Be((type, status));
    }

    [Theory]
    [InlineData("AIRDROP", "3", TransactionType.Airdrop, TransactionStatus.Ok)]
    [InlineData("BONUS", "3", TransactionType.Bonus, TransactionStatus.Ok)]
    [InlineData("INTEREST", "-3", TransactionType.Fee, TransactionStatus.Ok)]
    [InlineData("FLEXIBLE_STAKING_SUBSCRIPTION", "-3", TransactionType.Unknown, TransactionStatus.Ignored)]
    [InlineData("ONCHAINEARN_REDEMPTION", "3", TransactionType.Unknown, TransactionStatus.Ignored)]
    [InlineData("BORROW", "3", TransactionType.Unknown, TransactionStatus.NeedsReview)]
    [InlineData("TRANSFER_OUT", "-3", TransactionType.Unknown, TransactionStatus.NeedsReview)]
    public async Task Handelskonto_nach_Art(string logType, string change, TransactionType type, TransactionStatus status)
    {
        Has(FakeBybitClient.LogPath, Log(logType, "USDT", change));
        await Sync();
        var tx = _importStore.Transactions.Single();
        (tx.Type, tx.Status).Should().Be((type, status));
    }

    [Fact]
    public async Task Frischer_Uebertrag_ohne_Gegenstueck_wartet_auf_den_naechsten_Abruf()
    {
        Has(FakeBybitClient.LogPath, Log("TRANSFER_IN", "USDT", "10", at: Now.AddMinutes(-2)));
        await Sync();
        _importStore.Transactions.Should().BeEmpty();
    }

    [Fact]
    public async Task Der_Gewinn_offener_Futures_steht_getrennt_vom_Guthaben()
    {
        await SaveKey();
        _client.Trading = "{\"list\":[{\"coin\":[{\"coin\":\"USDT\",\"walletBalance\":\"150\",\"unrealisedPnl\":\"-12.5\"},{\"coin\":\"BTC\",\"walletBalance\":\"0.1\",\"unrealisedPnl\":\"0\"},{\"coin\":\"SOL\",\"walletBalance\":\"2\",\"unrealisedPnl\":\"\"}]}]}";
        _client.Positions = "{\"list\":[{\"symbol\":\"BTCUSDT\",\"side\":\"Sell\",\"size\":\"0.01\",\"avgPrice\":\"60000\",\"leverage\":\"10\",\"markPrice\":\"61250\",\"positionIM\":\"40\",\"unrealisedPnl\":\"-12.5\"},{\"symbol\":\"ETHUSDT\",\"side\":\"\",\"size\":\"0\"}]}";

        var standing = await _service.GetStandingAsync(_importStore.AccountId, CancellationToken.None);

        standing.Balances.Should().Equal(new Dictionary<string, decimal> { ["USDT"] = 150m, ["BTC"] = 0.1m, ["SOL"] = 2m });
        standing.OpenResults.Should().Equal(new Dictionary<string, decimal> { ["USDT"] = -12.5m });
        standing.Positions.Should().Equal(new FuturesPosition("BTCUSDT", false, "USDT", 0.01m, 40m, 10m, 60_000m, 61_250m, -12.5m));
        _client.Calls.Should().ContainSingle(c => c.Path == "/v5/position/list").Which.Query.Should().BeEquivalentTo(new Dictionary<string, string> { ["category"] = "linear", ["settleCoin"] = "USDT" });
    }

    [Fact]
    public async Task Kontostand_zaehlt_Handels_und_Funding_Konto_ohne_Geliehenes_und_nie_Unlesbares_als_0()
    {
        await SaveKey();
        _client.Trading = "{\"list\":[{\"coin\":[{\"coin\":\"USDT\",\"walletBalance\":\"150\",\"spotBorrow\":\"50\"}]}]}";
        _client.Fund = "{\"balance\":[{\"coin\":\"USDT\",\"walletBalance\":\"25\"},{\"coin\":\"BTC\",\"walletBalance\":\"0\"}]}";
        (await _service.GetBalancesAsync(_importStore.AccountId, CancellationToken.None)).Should().Equal(new Dictionary<string, decimal> { ["USDT"] = 125m });

        _client.Fund = "{\"balance\":[{\"coin\":\"USDT\",\"walletBalance\":\"?\"}]}";
        await FluentActions.Awaiting(() => _service.GetBalancesAsync(_importStore.AccountId, CancellationToken.None)).Should().ThrowAsync<ExchangeSyncException>();
        (await Sync()).BalanceCheckSkipped.Should().Contain("übersprungen");
    }
}

public class BybitHttpClientTests
{
    private sealed class Handler(Func<int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == BybitHttpClient.TimePath) return Task.FromResult(Json("{\"retCode\":0,\"result\":{},\"time\":1700000005000}"));
            Requests.Add(request);
            return Task.FromResult(respond(Requests.Count));
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static (BybitHttpClient, Handler) Create(Func<int, HttpResponseMessage> respond)
    {
        var handler = new Handler(respond);
        return (new BybitHttpClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.test") }, new BybitCredentials("key", "test-secret"),
            new FakeTimeProvider(DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000)), (_, _) => Task.CompletedTask), handler);
    }

    [Fact]
    public async Task Signiert_Zeitstempel_Key_Fenster_und_Parameter_mit_der_Uhrzeit_des_Servers()
    {
        var (client, handler) = Create(_ => Json("{\"retCode\":0,\"retMsg\":\"OK\",\"result\":{\"list\":[]}}"));

        await client.GetAsync("/v5/account/transaction-log", [new("limit", "50"), new("cursor", "21963%3A1=")], CancellationToken.None);

        var request = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Get);
        const string query = "limit=50&cursor=21963%253A1%3D";
        request.RequestUri!.PathAndQuery.Should().Be("/v5/account/transaction-log?" + query);
        request.Headers.GetValues("X-BAPI-TIMESTAMP").Single().Should().Be("1700000005000");
        using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes("test-secret"));
        request.Headers.GetValues("X-BAPI-SIGN").Single().Should().Be(
            Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes("1700000005000key10000" + query))).ToLowerInvariant());
    }

    [Fact]
    public async Task Wartet_bei_zu_vielen_Anfragen_aber_nicht_bei_gesperrtem_Zugriff()
    {
        var (client, handler) = Create(n => n switch { 1 => Json("{\"retCode\":10006,\"retMsg\":\"Too many visits!\"}"), 2 => Json("", HttpStatusCode.BadGateway), _ => Json("{\"retCode\":0,\"result\":{}}") });
        await client.GetAsync("/v5/user/query-api", [], CancellationToken.None);
        handler.Requests.Should().HaveCount(3);

        var (blocked, blockedHandler) = Create(_ => Json("{ error: country }", HttpStatusCode.Forbidden));
        (await FluentActions.Awaiting(() => blocked.GetAsync("/v5/user/query-api", [], CancellationToken.None)).Should().ThrowAsync<BybitApiException>()).Which.Code.Should().Be("403");
        blockedHandler.Requests.Should().HaveCount(1);
    }

    [Fact]
    public async Task Fehler_werden_verstaendlich_gemeldet()
    {
        var (client, _) = Create(n => n == 1 ? Json("{\"retCode\":33004,\"retMsg\":\"apiKey expired\"}") : Json("<html>"));
        await FluentActions.Awaiting(() => client.GetAsync("/x", [], CancellationToken.None)).Should().ThrowAsync<BybitApiException>().WithMessage("*abgelaufen*");
        await FluentActions.Awaiting(() => client.GetAsync("/x", [], CancellationToken.None)).Should().ThrowAsync<BybitApiException>().WithMessage("*Unerwartete*");
    }
}
