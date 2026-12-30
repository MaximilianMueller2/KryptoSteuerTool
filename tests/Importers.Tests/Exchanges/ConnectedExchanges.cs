using System.Net;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Coinbase;
using KryptoSteuer.Importers.Kraken;

namespace KryptoSteuer.Importers.Tests.Exchanges;

public sealed class BitvavoContract : ExchangeContract
{
    private sealed class Factory(Parts p) : IBitvavoClientFactory
    {
        public IBitvavoClient Create(BitvavoCredentials credentials) => new BitvavoHttpClient(p.Http, credentials, p.Clock, p.Wait);
    }

    protected override IImporter Importer => new BitvavoApiImporter();

    protected override IKeyConnector Create(Parts p)
    {
        p.Http.BaseAddress = new Uri("https://api.bitvavo.test");
        return new BitvavoSyncService(p.Store, p.ImportStore, p.Imports, p.Secrets, new Factory(p), p.Clock);
    }

    protected override string? Answer(HttpRequestMessage request, string body) => request.RequestUri!.AbsolutePath switch
    {
        BitvavoHttpClient.TimePath => $"{{\"time\":{Now.ToUnixTimeMilliseconds()}}}",
        "/v2/balance" => "[{\"symbol\":\"BTC\",\"available\":\"0.5\",\"inOrder\":\"0\"}]",
        "/v2/account/history" => "{\"items\":[{\"transactionId\":\"d1\",\"executedAt\":\"2026-02-01T08:00:00Z\",\"type\":\"deposit\",\"receivedCurrency\":\"BTC\",\"receivedAmount\":\"0.5\"}],\"currentPage\":1,\"totalPages\":1,\"maxItems\":100}",
        _ => null,
    };

    protected override (HttpStatusCode, string) Expired => (HttpStatusCode.Forbidden, $"{{\"errorCode\":305,\"error\":\"No active API key found for {Key}.\"}}");
    protected override bool IsBalance(Uri uri) => uri.AbsolutePath == "/v2/balance";
    protected override bool IsPublic(Uri uri) => uri.AbsolutePath == BitvavoHttpClient.TimePath;
}

public sealed class BybitContract : ExchangeContract
{
    private sealed class Factory(Parts p) : IBybitClientFactory
    {
        public IBybitClient Create(BybitCredentials credentials, BybitSite site) => new BybitHttpClient(p.Http, credentials, p.Clock, p.Wait);
    }

    protected override IImporter Importer => new BybitApiImporter();

    protected override IKeyConnector Create(Parts p)
    {
        p.Http.BaseAddress = new Uri("https://api.bybit.test");
        return new BybitSyncService(p.Store, p.ImportStore, p.Imports, p.Secrets, new Factory(p), p.Clock);
    }

    protected override string? Answer(HttpRequestMessage request, string body)
    {
        var at = (Now - TimeSpan.FromDays(2)).ToUnixTimeMilliseconds();
        var query = request.RequestUri!.Query.TrimStart('?').Split('&').Select(p => p.Split('=')).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
        var inside = query.TryGetValue("startTime", out var from) && long.Parse(from) <= at && long.Parse(query["endTime"]) >= at;
        return $"{{\"retCode\":0,\"time\":{Now.ToUnixTimeMilliseconds()},\"result\":{request.RequestUri.AbsolutePath switch
        {
            "/v5/user/query-api" => "{\"readOnly\":1,\"uta\":1,\"userID\":1234567}",
            "/v5/account/wallet-balance" => "{\"list\":[{\"coin\":[{\"coin\":\"BTC\",\"walletBalance\":\"0.5\"}]}]}",
            "/v5/asset/transfer/query-account-coins-balance" => "{\"balance\":[]}",
            "/v5/asset/deposit/query-record" when inside => $"{{\"rows\":[{{\"id\":\"d1\",\"coin\":\"BTC\",\"chain\":\"BTC\",\"amount\":\"0.5\",\"status\":3,\"successAt\":\"{at}\"}}]}}",
            _ => "{\"list\":[],\"rows\":[]}",
        }}}}";
    }

    protected override (HttpStatusCode, string) Expired => (HttpStatusCode.OK, $"{{\"retCode\":33004,\"retMsg\":\"apiKey {Key} expired\"}}");
    protected override bool IsBalance(Uri uri) => uri.AbsolutePath == "/v5/account/wallet-balance";
    protected override bool IsPublic(Uri uri) => uri.AbsolutePath == BybitHttpClient.TimePath;
}

public sealed class BitgetContract : ExchangeContract
{
    private sealed class Factory(Parts p) : IBitgetClientFactory
    {
        public IBitgetClient Create(BitgetCredentials credentials) => new BitgetHttpClient(p.Http, credentials, p.Clock, p.Wait);
    }

    protected override IImporter Importer => new BitgetApiImporter();

    protected override IKeyConnector Create(Parts p)
    {
        p.Http.BaseAddress = new Uri("https://api.bitget.test");
        return new BitgetSyncService(p.Store, p.ImportStore, p.Imports, p.Secrets, new Factory(p), p.Clock);
    }

    protected override string? Answer(HttpRequestMessage request, string body) => request.RequestUri!.AbsolutePath switch
    {
        "/api/v3/account/info" => "{\"code\":\"40084\",\"msg\":\"classic account\"}",
        BitgetHttpClient.ServerTimePath => Data($"{{\"serverTime\":\"{Now.ToUnixTimeMilliseconds()}\"}}"),
        "/api/v2/spot/account/info" => Data("{\"authorities\":[\"readonly\"]}"),
        "/api/v2/spot/public/symbols" => Data("[{\"symbol\":\"BTCUSDT\",\"baseCoin\":\"BTC\",\"quoteCoin\":\"USDT\"}]"),
        "/api/v2/spot/wallet/deposit-records" => Data($"[{{\"orderId\":\"d1\",\"coin\":\"BTC\",\"size\":\"0.5\",\"status\":\"success\",\"cTime\":\"{(Now - TimeSpan.FromDays(2)).ToUnixTimeMilliseconds()}\"}}]"),
        "/api/v2/spot/account/assets" => Data("[{\"coin\":\"BTC\",\"available\":\"0.5\",\"frozen\":\"0\",\"locked\":\"0\"}]"),
        "/api/v2/convert/convert-record" => Data("{\"dataList\":[],\"endId\":\"\"}"),
        "/api/v2/mix/account/bill" => Data("{\"bills\":[],\"endId\":\"\"}"),
        "/api/v2/earn/savings/records" => Data("{\"resultList\":[],\"endId\":\"\"}"),
        _ => Data("[]"),
    };

    private static string Data(string json) => $"{{\"code\":\"00000\",\"msg\":\"success\",\"data\":{json}}}";

    protected override (HttpStatusCode, string) Expired => (HttpStatusCode.BadRequest, $"{{\"code\":\"40037\",\"msg\":\"Apikey {Key} does not exist\"}}");
    protected override bool IsBalance(Uri uri) => uri.AbsolutePath == "/api/v2/spot/account/assets";
    protected override bool IsPublic(Uri uri) => uri.AbsolutePath is BitgetHttpClient.ServerTimePath or "/api/v2/spot/public/symbols";
}

public sealed class KrakenContract : ExchangeContract
{
    private sealed class Factory(Parts p) : IKrakenClientFactory
    {
        private readonly KrakenPace _pace = new();
        public IKrakenClient Create(KeyValues key) => new KrakenHttpClient(p.Http, key, p.Clock, _pace, p.Wait);
    }

    protected override IImporter Importer => new KrakenApiImporter();

    protected override IKeyConnector Create(Parts p)
    {
        p.Http.BaseAddress = new Uri("https://api.kraken.test");
        return new KrakenSyncService(p.Store, p.ImportStore, p.Imports, p.Secrets, new Factory(p), p.Clock);
    }

    protected override string? Answer(HttpRequestMessage request, string body) => request.RequestUri!.AbsolutePath switch
    {
        "/0/private/GetApiKeyInfo" => "{\"error\":[],\"result\":{\"permissions\":[\"query-funds\",\"query-ledger\"],\"iban\":\"AA00 TEST TEST TEST\",\"valid_until\":\"0\",\"query_from\":\"0\"}}",
        "/0/private/BalanceEx" => "{\"error\":[],\"result\":{\"XXBT\":{\"balance\":\"0.5\",\"hold_trade\":\"0\"}}}",
        "/0/private/Ledgers" => $"{{\"error\":[],\"result\":{{\"ledger\":{{\"L1\":{{\"refid\":\"D1\",\"time\":{(Now - TimeSpan.FromDays(2)).ToUnixTimeSeconds()}.25,\"type\":\"deposit\",\"subtype\":\"\",\"aclass\":\"currency\",\"asset\":\"XXBT\",\"amount\":\"0.5\",\"fee\":\"0\",\"balance\":\"0.5\"}}}},\"count\":null}}}}",
        _ => null,
    };

    protected override (HttpStatusCode, string) Expired => (HttpStatusCode.OK, $"{{\"error\":[\"EAPI:Invalid key:{Key}\"]}}");
    protected override bool IsBalance(Uri uri) => uri.AbsolutePath == "/0/private/BalanceEx";
    protected override bool ReadsByPost(Uri uri) => uri.AbsolutePath is "/0/private/GetApiKeyInfo" or "/0/private/BalanceEx" or "/0/private/Ledgers";
}

public sealed class KrakenFuturesContract : ExchangeContract
{
    private sealed class Factory(Parts p) : IKrakenFuturesClientFactory
    {
        public IKrakenFuturesClient Create(KeyValues key) => new KrakenFuturesHttpClient(p.Http, key, p.Wait);
    }

    protected override IImporter Importer => new KrakenFuturesImporter();

    protected override IKeyConnector Create(Parts p)
    {
        p.Http.BaseAddress = new Uri("https://futures.kraken.test");
        return new KrakenFuturesSyncService(p.Store, p.ImportStore, p.Imports, p.Secrets, new Factory(p), p.Clock);
    }

    protected override string? Answer(HttpRequestMessage request, string body) => request.RequestUri!.AbsolutePath switch
    {
        "/api/auth/v1/api-keys/v3/check" => "{\"apiKey\":\"x\",\"accountUid\":\"00000000-0000-0000-0000-000000000001\",\"iiban\":null,\"permissions\":{\"general\":\"READ_ONLY\",\"transfer\":\"NO_ACCESS\"}}",
        "/derivatives/api/v3/accounts" => "{\"result\":\"success\",\"accounts\":{\"cash\":{\"type\":\"cashAccount\",\"balances\":{}},\"flex\":{\"type\":\"multiCollateralMarginAccount\",\"currencies\":{\"XBT\":{\"quantity\":0.5}},\"totalUnrealized\":0}}}",
        "/api/history/v3/account-log" => request.RequestUri.Query.Contains("from=") ? "{\"logs\":[]}"
            : $"{{\"accountUid\":\"a\",\"logs\":[{{\"id\":7,\"booking_uid\":\"b7\",\"date\":\"{Now.AddDays(-2):yyyy-MM-ddTHH:mm:ss.fffZ}\",\"asset\":\"xbt\",\"info\":\"cross-exchange transfer\",\"contract\":null,\"old_balance\":0,\"new_balance\":0.5,\"fee\":null}}]}}",
        _ => null,
    };

    protected override (HttpStatusCode, string) Expired => (HttpStatusCode.Unauthorized, $"{{\"error\":\"Unauthorized\",\"message\":\"{Key}\"}}");
    protected override bool IsBalance(Uri uri) => uri.AbsolutePath == "/derivatives/api/v3/accounts";
}

public sealed class CoinbaseContract : ExchangeContract
{
    private static readonly string Pem = CoinbaseKeys.New();

    private sealed class Factory(Parts p) : ICoinbaseClientFactory
    {
        public ICoinbaseClient Create(KeyValues key) => new CoinbaseHttpClient(p.Http, key, p.Clock, p.Wait);
    }

    protected override IReadOnlyDictionary<string, string> Values => new Dictionary<string, string> { ["apiKey"] = Key, ["secret"] = Pem };

    protected override IImporter Importer => new CoinbaseApiImporter();

    protected override IKeyConnector Create(Parts p)
    {
        p.Http.BaseAddress = new Uri("https://api.coinbase.test");
        return new CoinbaseSyncService(p.Store, p.ImportStore, p.Imports, p.Secrets, new Factory(p), p.Clock);
    }

    protected override string? Answer(HttpRequestMessage request, string body) => request.RequestUri!.AbsolutePath switch
    {
        CoinbaseHttpClient.TimePath => $"{{\"data\":{{\"epoch\":{Now.ToUnixTimeSeconds()}}}}}",
        "/api/v3/brokerage/key_permissions" => "{\"can_view\":true,\"can_trade\":false,\"can_transfer\":false}",
        "/v2/accounts" => "{\"pagination\":{\"next_uri\":null},\"data\":[{\"id\":\"a1\",\"balance\":{\"amount\":\"0.5\",\"currency\":\"BTC\"}}]}",
        "/v2/accounts/a1/transactions" => $"{{\"pagination\":{{\"next_uri\":null}},\"data\":[{{\"id\":\"t1\",\"type\":\"receive\",\"status\":\"completed\",\"amount\":{{\"amount\":\"0.5\",\"currency\":\"BTC\"}},\"created_at\":\"{Now.AddDays(-2):O}\"}}]}}",
        _ => null,
    };

    protected override (HttpStatusCode, string) Expired => (HttpStatusCode.BadRequest, $"{{\"errors\":[{{\"id\":\"expired\",\"message\":\"key {Key} expired\"}}]}}");
    // Kontostand und Kontenliste sind bei Coinbase derselbe Aufruf; gestört ist erst der zweite.
    protected override bool IsBalance(Uri uri) => uri.AbsolutePath == "/v2/accounts" && _lists++ > 0;
    private int _lists;
    protected override bool IsPublic(Uri uri) => uri.AbsolutePath == CoinbaseHttpClient.TimePath;
}
