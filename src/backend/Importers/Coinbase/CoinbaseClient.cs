using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Coinbase;

/// <summary>Fehler der Coinbase-API (HTTP-Status oder <c>errors[].id</c>).</summary>
public sealed class CoinbaseApiException(string code, string message) : ExchangeApiException(message)
{
    public string Code { get; } = code;
}

/// <summary>Lesender Zugriff auf die Coinbase-API (nur GET).</summary>
public interface ICoinbaseClient
{
    /// <param name="target">Pfad samt Parametern, z. B. <c>/v2/accounts?limit=100</c>.</param>
    Task<JsonElement> GetAsync(string target, CancellationToken cancellationToken);
}

/// <summary>Erzeugt einen Client für Zugangsdaten (in der API über <c>IHttpClientFactory</c>).</summary>
public interface ICoinbaseClientFactory
{
    ICoinbaseClient Create(KeyValues key);
}

/// <summary>Der private Schlüssel aus dem CDP-Portal (ECDSA, Kurve P-256).</summary>
public static class CoinbaseKey
{
    /// <summary>In der heruntergeladenen Datei stehen Zeilenumbrüche als <c>\n</c>, oft samt Anführungszeichen.</summary>
    public static string Clean(string pem) => pem.Trim().Trim('"').Replace("\\n", "\n", StringComparison.Ordinal).Trim();

    public static ECDsa Read(string pem)
    {
        if (!pem.Contains("PRIVATE KEY", StringComparison.Ordinal))
            throw new ExchangeSyncException("Dieser Schlüssel passt nicht. Lege in Coinbase einen neuen an und wähle in den erweiterten Einstellungen „ECDSA“ statt „Ed25519“. Kopiere ihn samt der Zeilen „BEGIN“ und „END“.");
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(pem);
            if (key.KeySize == 256) return key;
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            // Die Meldung unten genügt.
        }

        key.Dispose();
        throw new ExchangeSyncException("Der private Schlüssel ist unvollständig oder falsch kopiert.");
    }
}

/// <summary>
/// HTTP-Client mit einem eigenen, zwei Minuten gültigen Token (JWT, ES256) je Aufruf. Der Schlüssel selbst verlässt den Rechner nie.
/// Quelle: docs.cdp.coinbase.com, siehe docs/04-importe.md.
/// </summary>
public sealed class CoinbaseHttpClient(HttpClient http, KeyValues key, TimeProvider clock, Func<TimeSpan, CancellationToken, Task>? delay = null) : ICoinbaseClient
{
    public const string TimePath = "/v2/time";
    private const string Host = "api.coinbase.com";
    private static readonly RetryRule Retry = new(Attempts: 4, WhenLimited: true, Doubling: true);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;
    private TimeSpan? _offset;

    /// <param name="path">Ohne Parameter: Coinbase vergleicht nur den Pfad.</param>
    public static string Token(string name, ECDsa key, string path, DateTimeOffset now)
    {
        static string Part(object value) => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(value));
        var at = now.ToUnixTimeSeconds();
        var head = Part(new { alg = "ES256", typ = "JWT", kid = name, nonce = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)) });
        var body = Part(new { sub = name, iss = "cdp", nbf = at, exp = at + 120, uri = $"GET {Host}{path}" });
        var signature = key.SignData(Encoding.ASCII.GetBytes($"{head}.{body}"), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{head}.{body}.{Base64Url.EncodeToString(signature)}";
    }

    public Task<JsonElement> GetAsync(string target, CancellationToken cancellationToken) => SendAsync(target, signed: true, cancellationToken);

    private async Task<JsonElement> SendAsync(string target, bool signed, CancellationToken cancellationToken)
    {
        // Die nächste Seite nennt Coinbase selbst; das Token geht trotzdem nie an eine andere Adresse.
        if (!target.StartsWith('/') || target.StartsWith("//", StringComparison.Ordinal)) throw new CoinbaseApiException("Antwort", "Coinbase nennt eine unbekannte Adresse für die nächste Seite.");
        using var secret = signed ? CoinbaseKey.Read(key.Secret) : null;
        using var response = await HttpRetry.SendAsync(http, async () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, target);
            if (secret is not null) request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {Token(key.ApiKey, secret, target.Split('?')[0], await ServerNowAsync(cancellationToken))}");
            return request;
        }, Retry, _delay, cancellationToken);

        var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
        JsonElement? json = null;
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            json = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            // Zum Beispiel „Unauthorized“ als reiner Text.
        }

        if (response.IsSuccessStatusCode && json is { ValueKind: JsonValueKind.Object } answer) return answer;
        throw new CoinbaseApiException(status, response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Coinbase kennt diesen Schlüssel nicht oder er ist abgelaufen. Prüfe Name und privaten Schlüssel.",
            HttpStatusCode.Forbidden => "Dem Schlüssel fehlt das Leserecht („View“), oder er gilt nur für eine andere IP-Adresse.",
            HttpStatusCode.TooManyRequests => "Zu viele Anfragen. Bitte in einer Stunde erneut versuchen.",
            _ => Reason(json) is { } reason ? $"Coinbase meldet „{reason}“." : $"Unerwartete Antwort (HTTP {status}).",
        });
    }

    private static string? Reason(JsonElement? json) =>
        json is not { ValueKind: JsonValueKind.Object } e ? null
        : e.TryGetProperty("errors", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0 && list[0].TryGetProperty("message", out var first) ? first.ToString()
        : e.TryGetProperty("message", out var message) ? message.ToString() : null;

    /// <summary>Uhrzeit des Servers: Geht die Uhr im Container nach, wäre das Token ungültig.</summary>
    private async Task<DateTimeOffset> ServerNowAsync(CancellationToken cancellationToken)
    {
        if (_offset is null)
        {
            var time = await SendAsync(TimePath, signed: false, cancellationToken);
            _offset = time.TryGetProperty("data", out var data) && data.TryGetProperty("epoch", out var epoch) && epoch.TryGetInt64(out var seconds)
                ? DateTimeOffset.FromUnixTimeSeconds(seconds) - clock.GetUtcNow() : TimeSpan.Zero;
        }

        return clock.GetUtcNow() + _offset.Value;
    }
}
