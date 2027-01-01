using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using KryptoSteuer.Api.Licensing;
using KryptoSteuer.Application.Social;

namespace KryptoSteuer.Api.Social;

/// <summary>Offizielle Schnittstelle von X (Version 2) mit einem Bearer Token. Felder nach dem amtlichen Paket <c>@xdevplatform/xdk</c> 0.15.0.</summary>
public sealed class XSource(IHttpClientFactory http) : ISocialSource
{
    public const string ClientName = "x";

    public async Task<IReadOnlyList<SocialUser>> UsersAsync(string token, IReadOnlyList<string> handles, CancellationToken cancellationToken)
    {
        using var doc = await GetAsync(token, $"/2/users/by?usernames={string.Join(',', handles)}", cancellationToken);
        return [.. Data(doc).Select(u => new SocialUser(u.GetProperty("id").GetString()!, u.GetProperty("username").GetString()!, u.GetProperty("name").GetString()!))];
    }

    public async Task<IReadOnlyList<SocialItem>> PostsAsync(string token, string userId, string? sinceId, DateTimeOffset from, int max, CancellationToken cancellationToken)
    {
        var start = sinceId is null ? $"start_time={from.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}" : $"since_id={Uri.EscapeDataString(sinceId)}";
        using var doc = await GetAsync(token, $"/2/users/{Uri.EscapeDataString(userId)}/tweets?max_results={max}&{start}&exclude=replies,retweets&post.fields=created_at,note_post", cancellationToken);
        return [.. Data(doc).Select(p => new SocialItem(p.GetProperty("id").GetString()!, p.GetProperty("created_at").GetDateTimeOffset().ToUniversalTime(), WebUtility.HtmlDecode(Text(p)))).OrderByDescending(p => p.AtUtc)];
    }

    /// <summary>Lange Beiträge stehen gekürzt in <c>text</c> und vollständig in einem eigenen Feld.</summary>
    private static string Text(JsonElement post) =>
        (post.TryGetProperty("note_post", out var note) || post.TryGetProperty("note_tweet", out note)) && note.TryGetProperty("text", out var full) ? full.GetString()! : post.GetProperty("text").GetString()!;

    private static IEnumerable<JsonElement> Data(JsonDocument doc) => doc.RootElement.TryGetProperty("data", out var data) ? data.EnumerateArray() : [];

    private async Task<JsonDocument> GetAsync(string token, string path, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.CreateClient(ClientName).SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode ? JsonDocument.Parse(text) : throw new SocialException(Explain(response.StatusCode, text));
        }
        catch (JsonException ex)
        {
            throw new SocialException("Die Antwort von X war nicht lesbar. Versuche es später noch einmal.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new SocialException("X ist nicht erreichbar. Besteht eine Internetverbindung?", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SocialException("X hat nicht rechtzeitig geantwortet. Versuche es später noch einmal.", ex);
        }
    }

    private static string Explain(HttpStatusCode status, string body) => status switch
    {
        HttpStatusCode.PaymentRequired => "Das Guthaben bei X reicht nicht. Aufladen geht in der Entwicklerkonsole von X.",
        _ when body.Contains("credits", StringComparison.OrdinalIgnoreCase) => "Das Guthaben bei X reicht nicht. Aufladen geht in der Entwicklerkonsole von X.",
        HttpStatusCode.Unauthorized => "X nimmt den Schlüssel nicht an. Gebraucht wird der „Bearer Token“ deiner App bei X.",
        HttpStatusCode.Forbidden => "Dein Zugang bei X darf keine Beiträge lesen.",
        HttpStatusCode.TooManyRequests => "X nimmt gerade keine weiteren Abfragen an. Versuche es in einer Viertelstunde noch einmal.",
        >= HttpStatusCode.InternalServerError => "X ist gerade gestört. Versuche es später noch einmal.",
        _ => "X hat die Abfrage abgelehnt.",
    };
}

public static class SocialExtensions
{
    /// <summary>Die Adressen lassen sich über <c>Social:XUrl</c> und <c>Social:TelegramUrl</c> ändern.</summary>
    public static IServiceCollection AddSocial(this IServiceCollection services)
    {
        services.AddHttpClient(XSource.ClientName, (sp, c) =>
        {
            var url = sp.GetRequiredService<IConfiguration>()["Social:XUrl"];
            c.BaseAddress = new Uri(string.IsNullOrWhiteSpace(url) ? "https://api.x.com" : url);
            c.Timeout = TimeSpan.FromSeconds(20);
        }).AddLicenceGate("https://api.x.com");
        services.AddSingleton<ISocialSource, XSource>();
        services.AddHttpClient(TelegramSource.ClientName, (sp, c) =>
        {
            var url = sp.GetRequiredService<IConfiguration>()["Social:TelegramUrl"];
            c.BaseAddress = new Uri(string.IsNullOrWhiteSpace(url) ? "https://t.me" : url);
            c.Timeout = TimeSpan.FromSeconds(20);
            c.MaxResponseContentBufferSize = 5_000_000;
        }).AddLicenceGate("https://t.me").ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = System.Net.DecompressionMethods.All });
        services.AddSingleton<IChannelSource, TelegramSource>();
        services.AddHttpClient(FeedSource.ClientName, c =>
        {
            c.Timeout = TimeSpan.FromSeconds(20);
            c.MaxResponseContentBufferSize = 5_000_000;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All });
        services.AddSingleton<IFeedSource, FeedSource>();
        return services;
    }
}
