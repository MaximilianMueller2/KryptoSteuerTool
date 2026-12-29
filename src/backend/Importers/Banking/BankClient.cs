using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KryptoSteuer.Importers.Banking;

/// <summary>Zugang zu Enable Banking: Kennung der eigenen Anwendung und ihr privater Schlüssel (PEM).</summary>
public sealed record BankKey(string ApplicationId, string PrivateKey);

/// <summary>Fehler von Enable Banking. <see cref="Code"/> ist der Text-Code der Doku, sonst der HTTP-Status.</summary>
public sealed class BankApiException(string code, string message) : Exception(message)
{
    private static readonly string[] Ended = ["EXPIRED_SESSION", "CLOSED_SESSION", "REVOKED_SESSION", "SESSION_DOES_NOT_EXIST", "WRONG_SESSION_STATUS"];

    public string Code { get; } = code;

    /// <summary>Heute sind keine weiteren Abrufe erlaubt.</summary>
    public bool LimitReached => Code is "ASPSP_RATE_LIMIT_EXCEEDED" or "429";

    /// <summary>Die Freigabe bei der Bank gilt nicht mehr und muss neu bestätigt werden.</summary>
    public bool SessionEnded => Ended.Contains(Code);
}

/// <summary>Zugriff auf Enable Banking (https://enablebanking.com/docs/api/reference). Nutzt nur Freigabe, Kontostand und Umsätze, nie Zahlungen.</summary>
public interface IBankClient
{
    Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken);

    Task<JsonElement> PostAsync(string path, object body, CancellationToken cancellationToken);

    Task DeleteAsync(string path, CancellationToken cancellationToken);
}

public interface IBankClientFactory
{
    IBankClient Create(BankKey key);
}

/// <summary>Meldet sich je Anfrage mit einem kurzlebigen Token an (JWT, RS256), das der private Schlüssel unterschreibt.</summary>
public sealed class BankHttpClient(HttpClient http, BankKey key, TimeProvider clock) : IBankClient
{
    private static readonly TimeSpan TokenLife = TimeSpan.FromMinutes(5);

    public static string Token(BankKey key, DateTimeOffset now)
    {
        static string Part(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var text = Part(JsonSerializer.SerializeToUtf8Bytes(new { typ = "JWT", alg = "RS256", kid = key.ApplicationId })) + "." +
                   Part(JsonSerializer.SerializeToUtf8Bytes(new
                   {
                       iss = "enablebanking.com", aud = "api.enablebanking.com", iat = now.ToUnixTimeSeconds(), exp = (now + TokenLife).ToUnixTimeSeconds(),
                   }));
        using var rsa = RSA.Create();
        rsa.ImportFromPem(key.PrivateKey);
        return text + "." + Part(rsa.SignData(Encoding.ASCII.GetBytes(text), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    public Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken) => SendAsync(new HttpRequestMessage(HttpMethod.Get, path), cancellationToken);

    public Task<JsonElement> PostAsync(string path, object body, CancellationToken cancellationToken) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") }, cancellationToken);

    public Task DeleteAsync(string path, CancellationToken cancellationToken) => SendAsync(new HttpRequestMessage(HttpMethod.Delete, path), cancellationToken);

    private async Task<JsonElement> SendAsync(HttpRequestMessage message, CancellationToken cancellationToken)
    {
        using var request = message;
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(key, clock.GetUtcNow()));
        using var response = await http.SendAsync(request, cancellationToken);
        JsonElement json = default;
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            json = doc.RootElement.Clone();
        }
        catch (JsonException) when (!response.IsSuccessStatusCode)
        {
            // Der Status genügt für die Meldung.
        }

        if (response.IsSuccessStatusCode) return json;
        var code = BankJson.Text(json, "error") ?? ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
        throw new BankApiException(code, Explain(code));
    }

    /// <summary>Eigene Texte statt der Meldung des Dienstes: Sie könnte Angaben zum Konto enthalten.</summary>
    private static string Explain(string code) => code switch
    {
        "EXPIRED_SESSION" or "CLOSED_SESSION" or "REVOKED_SESSION" or "SESSION_DOES_NOT_EXIST" or "WRONG_SESSION_STATUS" =>
            "Die Freigabe ist abgelaufen oder wurde beendet. Bitte die Verbindung erneuern.",
        "ASPSP_RATE_LIMIT_EXCEEDED" or "429" => "Für heute sind keine weiteren Abrufe erlaubt. Die App versucht es später von selbst wieder.",
        "WRONG_AUTHORIZATION_CODE" or "EXPIRED_AUTHORIZATION_CODE" => "Die Adresse ist abgelaufen oder unvollständig. Bitte die Anmeldung noch einmal starten.",
        "ALREADY_AUTHORIZED" => "Diese Adresse wurde schon verwendet. Bitte die Anmeldung noch einmal starten.",
        "REDIRECT_URI_NOT_ALLOWED" => "Die Rücksprung-Adresse deiner Anwendung passt nicht. Prüfe sie bei Enable Banking.",
        "NO_ACCOUNTS_ADDED" => "Deine Anwendung ist noch mit keinem Konto verknüpft. Klicke bei Enable Banking auf „Activate by linking accounts“.",
        "401" or "UNAUTHORIZED_ACCESS" => "Enable Banking kennt diesen Schlüssel nicht. Prüfe, ob Kennung und Schlüsseldatei zusammengehören.",
        "ASPSP_ERROR" or "ASPSP_TIMEOUT" => "Die Bank antwortet gerade nicht. Bitte später erneut versuchen.",
        _ => $"Enable Banking hat die Anfrage abgelehnt ({code}).",
    };
}

internal static class BankJson
{
    public static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)
            ? v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Null => null, _ => v.ToString() }
            : null;

    public static IEnumerable<JsonElement> List(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];

    public static decimal Amount(JsonElement e) =>
        decimal.TryParse(Text(e, "amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : throw new FormatException("Der Kontostand ist keine Zahl.");
}
