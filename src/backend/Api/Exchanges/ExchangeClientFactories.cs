using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Coinbase;
using KryptoSteuer.Importers.Kraken;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>Baut Bitget-Clients über <see cref="IHttpClientFactory"/> (Basisadresse und Timeout zentral konfiguriert).</summary>
public sealed class BitgetClientFactory(IHttpClientFactory httpClients, TimeProvider clock) : IBitgetClientFactory
{
    public const string HttpClientName = "bitget";

    public IBitgetClient Create(BitgetCredentials credentials) =>
        new BitgetHttpClient(httpClients.CreateClient(HttpClientName), credentials, clock);
}

/// <summary>Baut Bitvavo-Clients über <see cref="IHttpClientFactory"/>.</summary>
public sealed class BitvavoClientFactory(IHttpClientFactory httpClients, TimeProvider clock) : IBitvavoClientFactory
{
    public const string HttpClientName = "bitvavo";

    public IBitvavoClient Create(BitvavoCredentials credentials) =>
        new BitvavoHttpClient(httpClients.CreateClient(HttpClientName), credentials, clock);
}

/// <summary>Baut Bybit-Clients über <see cref="IHttpClientFactory"/>; die Adresse hängt von der Plattform ab (bybit.eu oder bybit.com).</summary>
public sealed class BybitClientFactory(IHttpClientFactory httpClients, TimeProvider clock) : IBybitClientFactory
{
    public const string HttpClientName = "bybit";

    public IBybitClient Create(BybitCredentials credentials, BybitSite site)
    {
        var http = httpClients.CreateClient(HttpClientName);
        http.BaseAddress = site.BaseAddress;
        return new BybitHttpClient(http, credentials, clock);
    }
}

/// <summary>Baut Kraken-Clients über <see cref="IHttpClientFactory"/>; Nummerierung und Tempo gelten je Key über alle Clients hinweg.</summary>
public sealed class KrakenClientFactory(IHttpClientFactory httpClients, TimeProvider clock) : IKrakenClientFactory
{
    public const string HttpClientName = "kraken";

    public IKrakenClient Create(KeyValues key) => new KrakenHttpClient(httpClients.CreateClient(HttpClientName), key, clock, KrakenPace.Of(key.ApiKey));
}

/// <summary>Baut Clients für Kraken Futures über <see cref="IHttpClientFactory"/>.</summary>
public sealed class KrakenFuturesClientFactory(IHttpClientFactory httpClients) : IKrakenFuturesClientFactory
{
    public const string HttpClientName = "kraken-futures";

    public IKrakenFuturesClient Create(KeyValues key) => new KrakenFuturesHttpClient(httpClients.CreateClient(HttpClientName), key);
}

/// <summary>Baut Coinbase-Clients über <see cref="IHttpClientFactory"/>.</summary>
public sealed class CoinbaseClientFactory(IHttpClientFactory httpClients, TimeProvider clock) : ICoinbaseClientFactory
{
    public const string HttpClientName = "coinbase";

    public ICoinbaseClient Create(KeyValues key) => new CoinbaseHttpClient(httpClients.CreateClient(HttpClientName), key, clock);
}

/// <summary>Baut Clients für Enable Banking über <see cref="IHttpClientFactory"/>.</summary>
public sealed class BankClientFactory(IHttpClientFactory httpClients, TimeProvider clock) : IBankClientFactory
{
    public const string HttpClientName = "enablebanking";

    public IBankClient Create(BankKey key) => new BankHttpClient(httpClients.CreateClient(HttpClientName), key, clock);
}
