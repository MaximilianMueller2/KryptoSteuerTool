using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;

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

/// <summary>Baut Clients für Enable Banking über <see cref="IHttpClientFactory"/>.</summary>
public sealed class BankClientFactory(IHttpClientFactory httpClients, TimeProvider clock) : IBankClientFactory
{
    public const string HttpClientName = "enablebanking";

    public IBankClient Create(BankKey key) => new BankHttpClient(httpClients.CreateClient(HttpClientName), key, clock);
}
