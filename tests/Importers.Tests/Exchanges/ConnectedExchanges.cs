using System.Net;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;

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
