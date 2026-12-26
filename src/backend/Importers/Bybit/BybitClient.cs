using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KryptoSteuer.Importers.Bybit;

public sealed record BybitCredentials(string ApiKey, string Secret);

/// <summary>bybit.eu und bybit.com sind getrennte Plattformen; ein Key gilt nur auf einer davon.</summary>
/// <param name="Name">Anzeigename und Wert in der Datenbank.</param>
/// <param name="BaseAddress">Adresse der API.</param>
/// <param name="Opened">Start der Plattform, wenn der Abruf bis dahin zurückreichen kann: Davor kann es dort keine Buchungen geben.</param>
public sealed record BybitSite(string Name, Uri BaseAddress, DateTimeOffset? Opened = null)
{
    /// <summary>Bybit wurde 2018 gegründet.</summary>
    public static readonly DateTimeOffset Founded = new(2018, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly BybitSite Eu = new("bybit.eu", new Uri("https://api.bybit.eu"), new DateTimeOffset(2025, 7, 1, 0, 0, 0, TimeSpan.Zero));
    public static readonly BybitSite Global = new("bybit.com", new Uri("https://api.bybit.com"));

    /// <summary>Ab wann ein Abruf ab <paramref name="from"/> lückenlos ist.</summary>
    public DateTimeOffset CoveredFrom(DateTimeOffset from) => from <= Opened ? Founded : from;

    public static BybitSite Of(string? name) => name == Global.Name ? Global : Eu;
}

/// <summary>Fehler der Bybit-API (HTTP-Status oder <c>retCode</c>).</summary>
public sealed class BybitApiException(string code, string message) : Exception($"Bybit {code}: {message}")
{
    public string Code { get; } = code;

    /// <summary>Der Key ist auf dieser Plattform unbekannt; er kann zur anderen gehören.</summary>
    public bool UnknownKey => Code is "10003" or "403";
}

/// <summary>Lesender Zugriff auf die Bybit-API V5 (nur GET). Liefert den Inhalt von <c>result</c>.</summary>
public interface IBybitClient
{
    Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken);
}

public interface IBybitClientFactory
{
    IBybitClient Create(BybitCredentials credentials, BybitSite site);
}

/// <summary>
/// HTTP-Client mit Signatur: HMAC-SHA256 (hex) über Zeitstempel, API-Key, Zeitfenster und Parameter
/// (https://bybit-exchange.github.io/docs/v5/guide). Zu viele Anfragen (<c>retCode</c> 10006) werden nach kurzer Pause wiederholt.
/// </summary>
public sealed class BybitHttpClient(
    HttpClient http, BybitCredentials credentials, TimeProvider clock, Func<TimeSpan, CancellationToken, Task>? delay = null) : IBybitClient
{
    public const string TimePath = "/v5/market/time";
    public const string Window = "10000";
    public const int MaxAttempts = 4;

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;
    private long? _offsetMs;

    public static string Sign(string secret, string timestamp, string apiKey, string window, string query) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(timestamp + apiKey + window + query))).ToLowerInvariant();

    public async Task<JsonElement> GetAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, CancellationToken cancellationToken) =>
        (await SendAsync(path, query, signed: true, cancellationToken)).GetProperty("result").Clone();

    private async Task<JsonElement> SendAsync(string path, IReadOnlyList<KeyValuePair<string, string>> query, bool signed, CancellationToken cancellationToken)
    {
        var text = string.Join("&", query.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, text.Length == 0 ? path : $"{path}?{text}");
            if (signed)
            {
                var timestamp = (await ServerNowAsync(cancellationToken)).ToString(CultureInfo.InvariantCulture);
                request.Headers.TryAddWithoutValidation("X-BAPI-API-KEY", credentials.ApiKey);
                request.Headers.TryAddWithoutValidation("X-BAPI-TIMESTAMP", timestamp);
                request.Headers.TryAddWithoutValidation("X-BAPI-RECV-WINDOW", Window);
                request.Headers.TryAddWithoutValidation("X-BAPI-SIGN", Sign(credentials.Secret, timestamp, credentials.ApiKey, Window, text));
            }

            using var response = await http.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status >= 500 && attempt < MaxAttempts)
            {
                await _delay(TimeSpan.FromSeconds(attempt), cancellationToken);
                continue;
            }

            // 403 heißt laut Doku: Land gesperrt oder zu viele Anfragen von dieser Adresse. Weitere Versuche würden es verschlimmern.
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                throw new BybitApiException(status.ToString(CultureInfo.InvariantCulture), "Der Zugriff wurde abgelehnt (gesperrtes Land oder zu viele Anfragen). Bitte später erneut versuchen.");

            JsonElement json;
            try
            {
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                json = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                throw new BybitApiException(status.ToString(CultureInfo.InvariantCulture), "Unerwartete Antwort.");
            }

            var code = BybitJson.Text(json, "retCode");
            if (code == "10006" && attempt < MaxAttempts)
            {
                await _delay(TimeSpan.FromSeconds(attempt), cancellationToken);
                continue;
            }

            if (code != "0") throw new BybitApiException(code ?? status.ToString(CultureInfo.InvariantCulture), Explain(code, BybitJson.Text(json, "retMsg")));
            return json;
        }
    }

    private static string Explain(string? code, string? message) => code switch
    {
        "10003" => "Der API-Key ist hier unbekannt.",
        "10004" => "Das Secret passt nicht zum API-Key.",
        "10005" => "Dem API-Key fehlt ein Leserecht.",
        "10010" => "Der API-Key ist an eine andere IP-Adresse gebunden.",
        "33004" => "Der API-Key ist abgelaufen. Bitte bei Bybit einen neuen anlegen.",
        _ => string.IsNullOrWhiteSpace(message) ? "Anfrage abgelehnt." : message,
    };

    /// <summary>Uhrzeit des Servers, weil die Uhr im Container nach dem Ruhezustand des PCs nachgehen kann.</summary>
    private async Task<long> ServerNowAsync(CancellationToken cancellationToken)
    {
        _offsetMs ??= (await SendAsync(TimePath, [], signed: false, cancellationToken)).GetProperty("time").GetInt64() - clock.GetUtcNow().ToUnixTimeMilliseconds();
        return clock.GetUtcNow().ToUnixTimeMilliseconds() + _offsetMs.Value;
    }
}

/// <summary>Felder lesen; Bybit liefert Zahlen als Text.</summary>
internal static class BybitJson
{
    public static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)
            ? v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Null => null, _ => v.ToString() }
            : null;

    public static string Coin(JsonElement e, string name) => (Text(e, name) ?? "").Trim().ToUpperInvariant();

    /// <summary>Leer heißt „nicht angegeben“; Unlesbares ist ein Fehler und nie 0.</summary>
    public static decimal? Number(JsonElement e, string name) =>
        Text(e, name) is not { Length: > 0 } text ? null
        : decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v
        : throw new FormatException($"Feld {name}: '{text}' ist keine Zahl.");

    /// <summary>Unix-Zeit in Sekunden oder Millisekunden; Bybit verwendet beides.</summary>
    public static DateTimeOffset Time(JsonElement e, string name) =>
        long.TryParse(Text(e, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var t) && t > 0
            ? t < 100_000_000_000 ? DateTimeOffset.FromUnixTimeSeconds(t) : DateTimeOffset.FromUnixTimeMilliseconds(t)
            : throw new FormatException($"Feld {name}: '{Text(e, name)}' ist kein Zeitpunkt.");
}
