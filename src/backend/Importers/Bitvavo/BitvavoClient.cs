using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KryptoSteuer.Importers.Bitvavo;

public sealed record BitvavoCredentials(string ApiKey, string Secret);

/// <summary>Fehler der Bitvavo-API (HTTP-Status oder <c>errorCode</c>).</summary>
public sealed class BitvavoApiException(string code, string message) : Exception($"Bitvavo {code}: {message}")
{
    public string Code { get; } = code;
}

/// <summary>Lesender Zugriff auf die Bitvavo-API (nur GET).</summary>
public interface IBitvavoClient
{
    Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken);
}

/// <summary>Erzeugt einen Client für Zugangsdaten (in der API über <c>IHttpClientFactory</c>).</summary>
public interface IBitvavoClientFactory
{
    IBitvavoClient Create(BitvavoCredentials credentials);
}

/// <summary>
/// HTTP-Client mit Signatur: HMAC-SHA256 (hex) über Zeitstempel, Methode und Pfad samt <c>/v2</c> und Parametern. Quelle: npm-Pakete
/// <c>bitvavo</c> 1.5.0 und <c>ccxt</c> 4.5.99, siehe docs/04-importe.md. Bei HTTP 429 wird bewusst nicht wiederholt: weitere Aufrufe
/// würden zur Sperre führen.
/// </summary>
public sealed class BitvavoHttpClient(
    HttpClient http, BitvavoCredentials credentials, TimeProvider clock, Func<TimeSpan, CancellationToken, Task>? delay = null) : IBitvavoClient
{
    public const string TimePath = "/v2/time";
    public const int MaxAttempts = 3;

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;
    private long? _offsetMs;

    public static string Sign(string secret, long timestampMs, string method, string pathAndQuery) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes(timestampMs.ToString(CultureInfo.InvariantCulture) + method + pathAndQuery))).ToLowerInvariant();

    public Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken) =>
        SendAsync("/v2" + path, query, signed: true, cancellationToken);

    private async Task<JsonElement> SendAsync(
        string path, IReadOnlyList<KeyValuePair<string, string>> query, bool signed, CancellationToken cancellationToken)
    {
        var target = query.Count == 0 ? path : path + "?" + string.Join("&", query.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            if (signed)
            {
                var timestamp = await ServerNowAsync(cancellationToken);
                request.Headers.TryAddWithoutValidation("BITVAVO-ACCESS-KEY", credentials.ApiKey);
                request.Headers.TryAddWithoutValidation("BITVAVO-ACCESS-SIGNATURE", Sign(credentials.Secret, timestamp, "GET", target));
                request.Headers.TryAddWithoutValidation("BITVAVO-ACCESS-TIMESTAMP", timestamp.ToString(CultureInfo.InvariantCulture));
                request.Headers.TryAddWithoutValidation("BITVAVO-ACCESS-WINDOW", "10000");
            }

            using var response = await http.SendAsync(request, cancellationToken);
            if ((int)response.StatusCode >= 500 && attempt < MaxAttempts)
            {
                await _delay(TimeSpan.FromSeconds(attempt), cancellationToken);
                continue;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new BitvavoApiException("429", "Zu viele Anfragen. Bitte in ein paar Minuten erneut versuchen.");

            JsonElement json;
            try
            {
                using var doc = JsonDocument.Parse(body);
                json = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                throw new BitvavoApiException(((int)response.StatusCode).ToString(CultureInfo.InvariantCulture), "Unerwartete Antwort.");
            }

            var failed = json.ValueKind == JsonValueKind.Object && json.TryGetProperty("errorCode", out _);
            if (failed || !response.IsSuccessStatusCode)
                throw new BitvavoApiException(
                    failed ? json.GetProperty("errorCode").ToString() : ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
                    json.ValueKind == JsonValueKind.Object && json.TryGetProperty("error", out var error) ? error.ToString() : "Anfrage abgelehnt.");
            return json;
        }
    }

    /// <summary>Uhrzeit des Servers: die Uhr im Container kann nach dem Ruhezustand des PCs nachgehen, dann wäre die Signatur ungültig.</summary>
    private async Task<long> ServerNowAsync(CancellationToken cancellationToken)
    {
        if (_offsetMs is null)
        {
            var time = await SendAsync(TimePath, [], signed: false, cancellationToken);
            _offsetMs = time.GetProperty("time").GetInt64() - clock.GetUtcNow().ToUnixTimeMilliseconds();
        }

        return clock.GetUtcNow().ToUnixTimeMilliseconds() + _offsetMs.Value;
    }
}
