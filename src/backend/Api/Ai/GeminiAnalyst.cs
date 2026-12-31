using System.Net;
using System.Text.Json;
using KryptoSteuer.Application.Ai;

namespace KryptoSteuer.Api.Ai;

/// <summary>Gemini von Google über die Gemini-API, mit Google-Suche und fester Antwortform. Kosten nennt die App nicht: Es gibt keine maschinenlesbare Preisliste, und manche Schlüssel sind kostenlos.</summary>
public sealed class GeminiAnalyst(IHttpClientFactory http) : IAiAnalyst
{
    public const string ClientName = "gemini";

    /// <summary>Denken und Antwort zusammen; begrenzt die Kosten.</summary>
    private const int MaxTokens = 32_000;

    /// <summary>Ohne Suche sind Auftrag und Antwort kurz.</summary>
    private const int MaxTokensShort = 12_000;

    /// <summary>Verweist immer auf das neueste schnelle Modell.</summary>
    private const string Recommended = "gemini-flash-latest";

    /// <summary>Modelle für andere Zwecke, die ebenfalls „generateContent“ können.</summary>
    private static readonly string[] Special = ["image", "tts", "audio", "live", "embedding", "robotics", "computer-use", "omni", "veo", "lite"];

    public string Id => "gemini";
    public string Name => "Gemini";

    // Google verwendet mehrere Formen von Schlüsseln; ob er gilt, sagt erst der Dienst.
    public string? Reject(string apiKey) => apiKey.Length >= 20 ? null : "Das ist kein vollständiger Schlüssel von Google.";

    public async Task<IReadOnlyList<AiModel>> ModelsAsync(string apiKey, CancellationToken cancellationToken)
    {
        using var doc = await SendAsync(HttpMethod.Get, "/v1beta/models?pageSize=1000", apiKey, null, cancellationToken);
        var models = !doc.RootElement.TryGetProperty("models", out var list) ? [] : list.EnumerateArray()
            .Where(m => m.TryGetProperty("supportedGenerationMethods", out var methods) && methods.EnumerateArray().Any(x => x.GetString() == "generateContent"))
            .Select(m => (Id: m.GetProperty("name").GetString()!.Replace("models/", "", StringComparison.Ordinal), Name: m.TryGetProperty("displayName", out var n) ? n.GetString() : null))
            .Where(m => m.Id.StartsWith("gemini-", StringComparison.Ordinal) && !Special.Any(s => m.Id.Contains(s, StringComparison.Ordinal)))
            .Select(m => new AiModel(m.Id, string.IsNullOrWhiteSpace(m.Name) ? m.Id : m.Name))
            .OrderBy(m => m.Id == Recommended ? 0 : m.Id.EndsWith("-latest", StringComparison.Ordinal) ? 1 : 2).ThenByDescending(m => m.Id, StringComparer.Ordinal).ToList();
        return models.Count > 0 ? models : throw new AiException("Mit diesem Schlüssel ist bei Google kein passendes Modell verfügbar.");
    }

    public async Task<AiReply> AskAsync(AiQuestion question, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object>
        {
            ["systemInstruction"] = new { parts = new[] { new { text = question.Instructions } } },
            ["contents"] = new[] { new { role = "user", parts = new[] { new { text = question.Input } } } },
            ["generationConfig"] = new { responseMimeType = "application/json", responseJsonSchema = JsonSerializer.Deserialize<JsonElement>(question.Schema), maxOutputTokens = question.Search ? MaxTokens : MaxTokensShort },
            ["store"] = false,
        };
        if (question.Search) body["tools"] = new[] { new { googleSearch = new { } } };
        using var doc = await SendAsync(HttpMethod.Post, $"/v1beta/models/{Uri.EscapeDataString(question.Model)}:generateContent", question.ApiKey, body, cancellationToken);
        var root = doc.RootElement;
        if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0) throw new AiException("Die KI hat die Anfrage abgelehnt.");
        var candidate = candidates[0];
        var reason = candidate.TryGetProperty("finishReason", out var f) ? f.GetString() : null;
        // Gedanken stehen in eigenen Teilen und gehören nicht zur Antwort.
        var text = candidate.TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts)
            ? string.Concat(parts.EnumerateArray().Where(p => !(p.TryGetProperty("thought", out var t) && t.ValueKind == JsonValueKind.True)).Select(p => p.TryGetProperty("text", out var x) ? x.GetString() : ""))
            : "";
        if (reason != "STOP" || text.Length == 0)
            throw new AiException(reason switch
            {
                "MAX_TOKENS" or "CONTINUATION" => "Die Antwort wurde zu lang und deshalb abgebrochen. Ein neuer Versuch kann helfen.",
                "SAFETY" or "RECITATION" or "BLOCKLIST" or "PROHIBITED_CONTENT" or "SPII" => "Die KI hat die Anfrage abgelehnt.",
                _ => "Die KI hat keine verwertbare Antwort geliefert. Ein neuer Versuch kann helfen.",
            });

        var hasGround = candidate.TryGetProperty("groundingMetadata", out var ground);
        var sources = hasGround && ground.TryGetProperty("groundingChunks", out var chunks)
            ? chunks.EnumerateArray().Where(c => c.TryGetProperty("web", out var w) && w.TryGetProperty("uri", out _)).Select(c => c.GetProperty("web"))
                .Select(w => new AiSource(w.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "", w.GetProperty("uri").GetString()!)).DistinctBy(x => x.Url).ToList()
            : [];
        var queries = hasGround && ground.TryGetProperty("webSearchQueries", out var q) ? q.EnumerateArray().Select(x => x.GetString()!).ToList() : [];
        var usage = root.TryGetProperty("usageMetadata", out var u) ? new AiUsage(Count(u, "promptTokenCount") + Count(u, "toolUsePromptTokenCount"), Count(u, "candidatesTokenCount") + Count(u, "thoughtsTokenCount"), queries.Count, Count(u, "cachedContentTokenCount")) : new(0, 0, queries.Count);
        return new(text, root.TryGetProperty("modelVersion", out var v) ? v.GetString()! : question.Model, usage, null, sources, queries);
    }

    private static long Count(JsonElement usage, string name) => usage.TryGetProperty(name, out var v) ? v.GetInt64() : 0;

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, string apiKey, object? body, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            // Im Kopf statt in der Adresse, damit der Schlüssel in keinem Protokoll landet.
            request.Headers.Add("x-goog-api-key", apiKey);
            if (body is not null) request.Content = JsonContent.Create(body);
            using var response = await http.CreateClient(ClientName).SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode ? JsonDocument.Parse(text) : throw new AiException(Explain(response.StatusCode, text));
        }
        catch (JsonException ex)
        {
            throw new AiException("Die Antwort von Google war nicht lesbar. Ein neuer Versuch kann helfen.", inner: ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new AiException("Google ist nicht erreichbar. Besteht eine Internetverbindung?", inner: ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiException("Google hat nicht rechtzeitig geantwortet. Versuche es später noch einmal.", inner: ex);
        }
    }

    private static string Explain(HttpStatusCode status, string body) => status switch
    {
        _ when body.Contains("API_KEY_INVALID", StringComparison.Ordinal) => "Google nimmt den Schlüssel nicht an. Prüfe, ob er vollständig kopiert und noch gültig ist.",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Dein Schlüssel darf die Gemini-API oder dieses Modell nicht nutzen.",
        HttpStatusCode.NotFound => "Dieses Modell bietet Google nicht mehr an. Wähle ein anderes.",
        HttpStatusCode.TooManyRequests => "Das Kontingent deines Google-Schlüssels ist gerade aufgebraucht. Warte etwas oder wähle ein kleineres Modell.",
        >= HttpStatusCode.InternalServerError => "Der Dienst von Google ist gerade überlastet oder gestört. Versuche es später noch einmal.",
        HttpStatusCode.BadRequest when body.Contains("mime type", StringComparison.OrdinalIgnoreCase) || body.Contains("schema", StringComparison.OrdinalIgnoreCase)
            => "Dieses Modell kann die Websuche nicht mit der festen Antwortform verbinden. Wähle ein neueres.",
        _ => "Google hat die Anfrage abgelehnt.",
    };
}

public static class AiExtensions
{
    public static IServiceCollection AddAi(this IServiceCollection services)
    {
        services.AddHttpClient(GeminiAnalyst.ClientName, (sp, c) =>
        {
            var url = sp.GetRequiredService<IConfiguration>()["Ai:GeminiUrl"];
            c.BaseAddress = new Uri(string.IsNullOrWhiteSpace(url) ? "https://generativelanguage.googleapis.com" : url);
            c.Timeout = TimeSpan.FromMinutes(15);
        });
        services.AddSingleton<IAiAnalyst, GeminiAnalyst>();
        return services;
    }
}
