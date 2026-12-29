using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Kraken;

/// <summary>Fehler der Kraken-API; <paramref name="code"/> ist die Meldung aus dem Feld <c>error</c>, z. B. <c>EAPI:Invalid key</c>.</summary>
public sealed class KrakenApiException(string code, string message) : ExchangeApiException(message)
{
    public string Code { get; } = code;
}

/// <summary>Lesender Zugriff auf die private Kraken-API. Kraken verlangt dafür POST, auch beim Lesen.</summary>
public interface IKrakenClient
{
    /// <param name="method">Name des Aufrufs, z. B. <c>Ledgers</c>.</param>
    /// <returns>Inhalt von <c>result</c>.</returns>
    Task<JsonElement> QueryAsync(string method, IReadOnlyList<KeyValuePair<string, string>> values, CancellationToken cancellationToken);
}

/// <summary>Erzeugt einen Client für Zugangsdaten (in der API über <c>IHttpClientFactory</c>).</summary>
public interface IKrakenClientFactory
{
    IKrakenClient Create(KeyValues key);
}

/// <summary>
/// Was für einen Key über alle Aufrufe hinweg gilt: Die laufende Nummer (<c>nonce</c>) muss immer steigen, also geht je Key nur ein Aufruf zugleich hinaus, und der
/// Zähler von Kraken (höchstens 15, baut 0,33 je Sekunde ab) darf nicht überlaufen.
/// </summary>
public sealed class KrakenPace
{
    private static readonly ConcurrentDictionary<string, KrakenPace> All = new(StringComparer.Ordinal);

    /// <summary>Unter der Grenze der kleinsten Stufe, damit andere Programme mit demselben Konto Luft haben.</summary>
    private const double Limit = 12;
    private const double PerSecond = 0.33;

    private double _level;
    private DateTimeOffset _at;
    private long _nonce;

    internal SemaphoreSlim Turn { get; } = new(1, 1);

    public static KrakenPace Of(string apiKey) => All.GetOrAdd(apiKey, _ => new KrakenPace());

    internal long NextNonce(DateTimeOffset now) => _nonce = Math.Max(_nonce + 1, now.ToUnixTimeMilliseconds());

    /// <summary>So lange muss der nächste Aufruf warten.</summary>
    internal TimeSpan Reserve(int cost, DateTimeOffset now)
    {
        if (now > _at) _level = Math.Max(0, _level - (now - _at).TotalSeconds * PerSecond);
        var wait = TimeSpan.FromSeconds(Math.Max(0, (_level + cost - Limit) / PerSecond));
        _at = now > _at ? now : _at;
        _level += cost;
        return wait;
    }

    /// <summary>Kraken meldet, dass der Zähler voll ist.</summary>
    internal void Exhausted(DateTimeOffset now) => (_level, _at) = (15, now);
}

/// <summary>
/// HTTP-Client mit Signatur nach docs.kraken.com: HMAC-SHA512 über Pfad und SHA-256 von Nummer und Daten. Einen abgelehnten Key fragt er nie noch einmal,
/// denn mehrere Fehlversuche sperren die Adresse.
/// </summary>
public sealed class KrakenHttpClient(HttpClient http, KeyValues key, TimeProvider clock, KrakenPace pace, Func<TimeSpan, CancellationToken, Task>? delay = null) : IKrakenClient
{
    private const string RateLimit = "EAPI:Rate limit exceeded";
    private static readonly string[] Busy = [RateLimit, "EService:Busy", "EService:Unavailable", "EService:Throttled", "EService: Throttled"];
    private static readonly RetryRule Retry = new(Attempts: 4, WhenLimited: true, Doubling: true);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    public static string Sign(string secret, string path, long nonce, string data)
    {
        var inner = SHA256.HashData(Encoding.UTF8.GetBytes(nonce.ToString(CultureInfo.InvariantCulture) + data));
        return Convert.ToBase64String(HMACSHA512.HashData(Convert.FromBase64String(secret), (byte[])[.. Encoding.UTF8.GetBytes(path), .. inner]));
    }

    public async Task<JsonElement> QueryAsync(string method, IReadOnlyList<KeyValuePair<string, string>> values, CancellationToken cancellationToken)
    {
        var path = $"/0/private/{method}";
        await pace.Turn.WaitAsync(cancellationToken);
        try
        {
            using var response = await HttpRetry.SendAsync(http, async () =>
            {
                var wait = pace.Reserve(method == "Ledgers" ? 2 : 1, clock.GetUtcNow());
                if (wait > TimeSpan.Zero) await _delay(wait, cancellationToken);
                var nonce = pace.NextNonce(clock.GetUtcNow());
                var data = string.Join("&", new[] { KeyValuePair.Create("nonce", nonce.ToString(CultureInfo.InvariantCulture)) }.Concat(values).Select(v => $"{v.Key}={Uri.EscapeDataString(v.Value)}"));
                var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(data, Encoding.UTF8, "application/x-www-form-urlencoded") };
                request.Headers.TryAddWithoutValidation("API-Key", key.ApiKey);
                request.Headers.TryAddWithoutValidation("API-Sign", Sign(key.Secret, path, nonce, data));
                return request;
            }, Retry, _delay, cancellationToken, IsBusy);

            var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (ErrorOf(text) is { } error) throw new KrakenApiException(error, Explain(error));
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (response.IsSuccessStatusCode && doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("result", out var result)) return result.Clone();
            }
            catch (JsonException)
            {
                // Zum Beispiel eine Wartungsseite.
            }

            throw new KrakenApiException(status, $"Unerwartete Antwort (HTTP {status}).");
        }
        finally
        {
            pace.Turn.Release();
        }
    }

    private bool IsBusy(string text)
    {
        if (ErrorOf(text) is not { } error || !Busy.Any(b => error.StartsWith(b, StringComparison.Ordinal))) return false;
        if (error.StartsWith(RateLimit, StringComparison.Ordinal)) pace.Exhausted(clock.GetUtcNow());
        return true;
    }

    /// <summary>Kraken antwortet auch bei Fehlern mit HTTP 200. Meldungen mit „W“ sind nur Warnungen.</summary>
    private static string? ErrorOf(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out var errors) && errors.ValueKind == JsonValueKind.Array
                ? errors.EnumerateArray().Select(e => e.ToString()).FirstOrDefault(e => e.StartsWith('E')) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Explain(string error) => error switch
    {
        _ when error.StartsWith("EAPI:Invalid key", StringComparison.Ordinal) => "Kraken kennt diesen Key nicht. Prüfe, ob du ihn vollständig kopiert hast und ob er noch gültig ist.",
        _ when error.StartsWith("EAPI:Invalid signature", StringComparison.Ordinal) => "Der Private Key passt nicht zum API-Key.",
        _ when error.StartsWith("EAPI:Invalid nonce", StringComparison.Ordinal) => "Ein anderes Programm benutzt denselben Key. Lege für diese App einen eigenen an.",
        _ when error.StartsWith("EGeneral:Permission denied", StringComparison.Ordinal) => "Dem Key fehlt ein Leserecht. Nötig sind „Query Funds“ und „Query ledger entries“.",
        _ when error.StartsWith("EGeneral:Temporary lockout", StringComparison.Ordinal) => "Kraken hat den Zugriff nach mehreren Fehlversuchen kurz gesperrt. Bitte in einer Viertelstunde erneut versuchen.",
        _ when Busy.Any(b => error.StartsWith(b, StringComparison.Ordinal)) => "Kraken ist gerade überlastet. Bitte in ein paar Minuten erneut versuchen.",
        _ => $"Kraken meldet „{error}“.",
    };
}
