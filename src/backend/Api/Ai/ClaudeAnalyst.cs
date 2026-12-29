using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Helpers;
using Anthropic.Models.Beta.Messages;
using KryptoSteuer.Application.Ai;

namespace KryptoSteuer.Api.Ai;

/// <summary>Claude von Anthropic über das offizielle SDK, mit Websuche und fester Antwortform.</summary>
public sealed class ClaudeAnalyst(IHttpClientFactory http, IConfiguration configuration) : IAiAnalyst
{
    public const string ClientName = "anthropic";
    public const string Model = "claude-opus-5-6";

    /// <summary>Begrenzt die Kosten einer Analyse zusammen mit <see cref="MaxTokens"/>.</summary>
    private const int MaxSearches = 12;

    /// <summary>Denken und Antwort zusammen; die Antwort selbst braucht nur einen Bruchteil.</summary>
    private const int MaxTokens = 32_000;

    /// <summary>Ohne Suche sind Auftrag und Antwort kurz.</summary>
    private const int MaxTokensShort = 12_000;

    /// <summary>So oft wird eine vom Dienst unterbrochene Suche fortgesetzt.</summary>
    private const int MaxResumes = 4;

    public string Id => "claude";
    public string Name => "Claude";

    public string? Reject(string apiKey) => apiKey.StartsWith("sk-ant-", StringComparison.Ordinal) ? null : "Ein Schlüssel von Anthropic beginnt mit „sk-ant-“.";

    public async Task<IReadOnlyList<AiModel>> ModelsAsync(string apiKey, CancellationToken cancellationToken)
    {
        try
        {
            await Client(apiKey).Models.Retrieve(Model, cancellationToken: cancellationToken);
            return [new(Model, "Claude Opus 5.6")];
        }
        catch (Exception ex) when (Explain(ex, cancellationToken) is { } message)
        {
            throw new AiException(message, inner: ex);
        }
    }

    public async Task<AiReply> AskAsync(AiQuestion question, CancellationToken cancellationToken)
    {
        var client = Client(question.ApiKey);
        var usage = new AiUsage(0, 0, 0);
        var cost = 0m;
        var sources = new Dictionary<string, AiSource>();
        var queries = new List<string>();
        // Bei jedem Suchschritt liest das Modell alles Bisherige noch einmal. Mit einer Marke hinter Auftrag und Daten kommt das aus dem Zwischenspeicher, für ein Zwanzigstel des Preises;
        // hinter jeden Suchtreffer setzt der Dienst dann selbst eine. Ohne Suche gibt es nur einen Schritt, und das Speichern wäre ein Aufschlag ohne Nutzen.
        List<BetaMessageParam> messages = [new BetaUserMessageParam { Content = question.Search ? new List<BetaContentBlockParam> { new BetaTextBlockParam { Text = question.Input, CacheControl = new BetaCacheControlEphemeral() } } : question.Input }];
        string? container = null;
        try
        {
            for (var round = 0; ; round++)
            {
                var parameters = new MessageCreateParams
                {
                    Model = question.Model,
                    MaxTokens = question.Search ? MaxTokens : MaxTokensShort,
                    System = question.Instructions,
                    Messages = messages,
                    OutputConfig = new BetaOutputConfig
                    {
                        Effort = Effort.Medium,
                        Format = new BetaJsonOutputFormat { Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(question.Schema)! },
                    },
                    // Lehnt das Modell eine Anfrage ab, springt ein von Anthropic empfohlenes ein.
                    Betas = ["server-side-fallback-2026-07-01"],
                    Fallbacks = new Default(),
                };
                if (question.Search) parameters = parameters with { Tools = [new BetaToolUnion(new BetaWebSearchTool20260318 { MaxUses = MaxSearches })] };
                if (container is not null) parameters = parameters with { Container = container };
                var message = await client.Beta.Messages.CreateStreaming(parameters, cancellationToken).Aggregate();

                var (read, written) = (message.Usage.CacheReadInputTokens ?? 0, message.Usage.CacheCreationInputTokens ?? 0);
                var searches = message.Usage.ServerToolUse?.WebSearchRequests ?? 0;
                usage = new(usage.Input + message.Usage.InputTokens + read + written, usage.Output + message.Usage.OutputTokens, usage.Searches + searches, usage.Cached + read);
                cost += Cost(message.Usage.InputTokens, message.Usage.OutputTokens, read, written, searches);
                foreach (var block in message.Content)
                {
                    if (block.TryPickWebSearchToolResult(out var search) && search.Content.TryPickBetaWebSearchResultBlocks(out var hits))
                        foreach (var h in hits) sources.TryAdd(h.Url, new(h.Title, h.Url));
                    if (block.TryPickServerToolUse(out var use) && use.Input.TryGetValue("query", out var query) && query.ValueKind == JsonValueKind.String) queries.Add(query.GetString()!);
                }

                var reason = message.StopReason?.Raw();
                if (reason == "pause_turn" && round < MaxResumes)
                {
                    // Unverändert zurückgeben, sonst lehnt der Dienst die Fortsetzung ab.
                    messages = [.. messages, new BetaAssistantMessageParam { Content = message.Content.Select(b => new BetaContentBlockParam(b.Json)).ToList() }];
                    container = message.Container?.ID ?? container;
                    continue;
                }

                if (reason != "end_turn") throw new AiException(StopMessage(reason), cost);
                // Vor einer Suche kann schon Text stehen; die Antwort ist der letzte Textblock.
                var text = message.Content.Select(b => b.Value).OfType<BetaTextBlock>().LastOrDefault()?.Text ?? throw new AiException(StopMessage(null), cost);
                return new AiReply(text, message.Model.Raw(), usage, cost, [.. sources.Values], queries);
            }
        }
        catch (Exception ex) when (Explain(ex, cancellationToken) is { } message)
        {
            throw new AiException(message, cost, ex);
        }
    }

    /// <summary>Preisliste von Anthropic, Stand Dezember 2026, in USD je Million Token; eine Suche kostet einen Cent.</summary>
    internal static decimal Cost(long input, long output, long cacheRead, long cacheWrite, long searches) =>
        (input * 4m + output * 20m + cacheRead * 0.2m + cacheWrite * 5m) / 1_000_000 + searches * 0.01m;

    private AnthropicClient Client(string apiKey)
    {
        var url = configuration["Ai:BaseUrl"];
        var client = new AnthropicClient { ApiKey = apiKey, HttpClient = http.CreateClient(ClientName), Timeout = TimeSpan.FromMinutes(15) };
        return string.IsNullOrWhiteSpace(url) ? client : new AnthropicClient { ApiKey = apiKey, HttpClient = http.CreateClient(ClientName), Timeout = TimeSpan.FromMinutes(15), BaseUrl = url };
    }

    private static string StopMessage(string? reason) => reason switch
    {
        "refusal" => "Die KI hat die Anfrage abgelehnt.",
        "max_tokens" => "Die Antwort wurde zu lang und deshalb abgebrochen. Ein neuer Versuch kann helfen.",
        "pause_turn" => "Die Websuche der KI kam nicht zum Ende. Versuche es später noch einmal.",
        _ => "Die KI hat keine verwertbare Antwort geliefert. Ein neuer Versuch kann helfen.",
    };

    /// <summary>Meldung für bekannte Fehler; <c>null</c> für alles, was ein Programmfehler wäre.</summary>
    private static string? Explain(Exception ex, CancellationToken cancellationToken) => ex switch
    {
        AnthropicUnauthorizedException => "Anthropic nimmt den Schlüssel nicht an. Prüfe, ob er vollständig kopiert und noch gültig ist.",
        AnthropicApiException when ex.Message.Contains("credit balance", StringComparison.OrdinalIgnoreCase) => "Das Guthaben bei Anthropic reicht nicht. Aufladen geht in der Claude Console unter „Billing“.",
        AnthropicPaymentRequiredException => "Das Guthaben bei Anthropic reicht nicht. Aufladen geht in der Claude Console unter „Billing“.",
        AnthropicApiException when ex.Message.Contains("web search", StringComparison.OrdinalIgnoreCase) => "In deinem Anthropic-Konto ist die Websuche ausgeschaltet. Einschalten geht in der Claude Console unter „Capabilities“.",
        AnthropicForbiddenException or AnthropicNotFoundException => "Dein Schlüssel darf das Modell Claude Opus 5.6 nicht nutzen.",
        AnthropicRateLimitException => "Anthropic nimmt gerade keine weiteren Anfragen an. Versuche es in ein paar Minuten noch einmal.",
        Anthropic5xxException => "Der Dienst von Anthropic ist gerade überlastet oder gestört. Versuche es später noch einmal.",
        AnthropicApiException => "Anthropic hat die Anfrage abgelehnt.",
        AnthropicException or JsonException => "Die Antwort von Anthropic war nicht lesbar. Ein neuer Versuch kann helfen.",
        HttpRequestException or IOException => "Anthropic ist nicht erreichbar. Besteht eine Internetverbindung?",
        TaskCanceledException when !cancellationToken.IsCancellationRequested => "Anthropic hat nicht rechtzeitig geantwortet. Versuche es später noch einmal.",
        _ => null,
    };
}

public static class AiExtensions
{
    public static IServiceCollection AddAi(this IServiceCollection services)
    {
        // Die Antwort kommt über Minuten; die Zeitgrenze setzt das SDK.
        services.AddHttpClient(ClaudeAnalyst.ClientName, c => c.Timeout = Timeout.InfiniteTimeSpan);
        services.AddHttpClient(GeminiAnalyst.ClientName, (sp, c) =>
        {
            var url = sp.GetRequiredService<IConfiguration>()["Ai:GeminiUrl"];
            c.BaseAddress = new Uri(string.IsNullOrWhiteSpace(url) ? "https://generativelanguage.googleapis.com" : url);
            c.Timeout = TimeSpan.FromMinutes(15);
        });
        services.AddSingleton<IAiAnalyst, ClaudeAnalyst>();
        services.AddSingleton<IAiAnalyst, GeminiAnalyst>();
        return services;
    }
}
