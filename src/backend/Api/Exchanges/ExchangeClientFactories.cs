using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;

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
