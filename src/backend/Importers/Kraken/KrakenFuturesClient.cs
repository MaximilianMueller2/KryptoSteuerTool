using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Kraken;

/// <param name="limited">Die erlaubte Menge ist aufgebraucht; später geht es weiter.</param>
public sealed class KrakenFuturesApiException(string message, bool limited = false) : ExchangeApiException(message)
{
    public bool Limited { get; } = limited;
}

/// <summary>Lesender Zugriff auf Kraken Futures. Es ist eine eigene Plattform mit eigener Adresse, eigenem Key und eigener Signatur.</summary>
public interface IKrakenFuturesClient
{
    Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken);
}

/// <summary>Erzeugt einen Client für Zugangsdaten (in der API über <c>IHttpClientFactory</c>).</summary>
public interface IKrakenFuturesClientFactory
{
    IKrakenFuturesClient Create(KeyValues key);
}

/// <summary>
/// HTTP-Client mit Signatur nach docs.kraken.com: HMAC-SHA512 über den SHA-256 von Daten und Pfad. Bei „zu viele Anfragen“ fragt er nicht noch einmal, denn das Kontingent
/// füllt sich erst über zehn Minuten.
/// </summary>
public sealed class KrakenFuturesHttpClient(HttpClient http, KeyValues key, Func<TimeSpan, CancellationToken, Task>? delay = null) : IKrakenFuturesClient
{
    private const string Trading = "/derivatives";
    private static readonly RetryRule Retry = new(Attempts: 3, Doubling: true);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    /// <param name="data">Die Anfrage genau so, wie sie in der Adresse steht.</param>
    public static string Sign(string secret, string path, string data)
    {
        // Für die Handels-Schnittstelle gehört „/derivatives“ nicht zum signierten Pfad.
        var signed = path.StartsWith(Trading + "/", StringComparison.Ordinal) ? path[Trading.Length..] : path;
        return Convert.ToBase64String(HMACSHA512.HashData(Convert.FromBase64String(secret), SHA256.HashData(Encoding.UTF8.GetBytes(data + signed))));
    }

    public async Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken)
    {
        var data = string.Join("&", query.Select(q => $"{q.Key}={Uri.EscapeDataString(q.Value)}"));
        using var response = await HttpRetry.SendAsync(http, () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, data.Length == 0 ? path : $"{path}?{data}");
            request.Headers.TryAddWithoutValidation("APIKey", key.ApiKey);
            request.Headers.TryAddWithoutValidation("Authent", Sign(key.Secret, path, data));
            return Task.FromResult(request);
        }, Retry, _delay, cancellationToken);

        switch (response.StatusCode)
        {
            case HttpStatusCode.TooManyRequests: throw Limited();
            case HttpStatusCode.Unauthorized: throw Rejected();
            case HttpStatusCode.Forbidden: throw NotAllowed();
        }

        var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            // Fehler kommen teils mit HTTP 200.
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("result", out var result) && result.ToString() == "error")
                throw (doc.RootElement.TryGetProperty("error", out var error) ? error.ToString() : "") switch
                {
                    "apiLimitExceeded" => Limited(),
                    "authenticationError" or "nonceBelowThreshold" or "nonceDuplicate" => Rejected(),
                    "accountInactive" => new KrakenFuturesApiException("Dein Konto bei Kraken Futures ist nicht freigeschaltet."),
                    "Unavailable" or "Server Error" or "marketUnavailable" => new KrakenFuturesApiException("Kraken Futures ist gerade nicht erreichbar. Bitte in ein paar Minuten erneut versuchen."),
                    _ => new KrakenFuturesApiException("Kraken Futures hat die Anfrage abgelehnt."),
                };
            if (response.IsSuccessStatusCode && doc.RootElement.ValueKind == JsonValueKind.Object) return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            // Zum Beispiel eine Wartungsseite.
        }

        throw new KrakenFuturesApiException($"Unerwartete Antwort (HTTP {status}).");
    }

    private static KrakenFuturesApiException Limited() => new("Kraken Futures erlaubt gerade keine weiteren Anfragen. Bitte in zehn Minuten erneut versuchen.", limited: true);
    private static KrakenFuturesApiException Rejected() =>
        new("Kraken Futures kennt diesen Key nicht, oder der Private Key passt nicht dazu. Ein Key von Kraken selbst gilt hier nicht: Lege ihn in Kraken Futures an.");
    private static KrakenFuturesApiException NotAllowed() => new("Dem Key fehlt das Leserecht. Nötig ist bei „General API“ die Einstellung „Read Only“.");
}
