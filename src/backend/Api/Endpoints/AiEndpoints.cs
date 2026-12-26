using KryptoSteuer.Application.Ai;

namespace KryptoSteuer.Api.Endpoints;

public sealed record SaveAiKeyRequest(string? Key);

public sealed record AiInputView(string Instructions, string Input);

public static class AiEndpoints
{
    public static void MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai").WithTags("KI-Analyse");
        group.MapGet("", async (AiService ai, CancellationToken cancellationToken) => Results.Ok(await ai.GetAsync(cancellationToken)))
            .WithName("Ai").WithSummary("Stand der KI-Analyse und alle gespeicherten Analysen; der Schlüssel wird nie ausgeliefert").Produces<AiView>();
        group.MapPut("/key", async (SaveAiKeyRequest request, AiService ai, CancellationToken cancellationToken) =>
            {
                var key = request.Key?.Trim() ?? "";
                if (!key.StartsWith("sk-ant-", StringComparison.Ordinal) || key.Any(char.IsWhiteSpace) || key.Length > 500)
                    return Results.Problem("Ein Schlüssel von Anthropic beginnt mit „sk-ant-“ und enthält keine Leerzeichen.", statusCode: StatusCodes.Status400BadRequest);
                try
                {
                    await ai.SaveKeyAsync(key, cancellationToken);
                    return Results.NoContent();
                }
                catch (AiException ex)
                {
                    return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("SaveAiKey").WithSummary("Schlüssel für Anthropic prüfen und verschlüsselt speichern").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapDelete("/key", async (AiService ai, CancellationToken cancellationToken) =>
            {
                await ai.DeleteKeyAsync(cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteAiKey").WithSummary("Schlüssel löschen; gespeicherte Analysen bleiben").Produces(StatusCodes.Status204NoContent);
        group.MapGet("/input", async (AiService ai, CancellationToken cancellationToken) =>
                await ai.InputAsync(cancellationToken) is { } input ? Results.Ok(new AiInputView(AiPrompt.Instructions, input)) : Results.NoContent())
            .WithName("AiInput").WithSummary("Genauer Text, der an die KI ginge").Produces<AiInputView>().Produces(StatusCodes.Status204NoContent);
        group.MapPost("/analyses", async (IAiStore store, AiRunner runner, CancellationToken cancellationToken) =>
                await store.EncryptedKeyAsync(cancellationToken) is null ? Results.Problem("Es ist kein Schlüssel hinterlegt.", statusCode: StatusCodes.Status400BadRequest)
                : runner.Start() ? Results.Accepted() : Results.Problem("Es läuft schon eine Analyse.", statusCode: StatusCodes.Status409Conflict))
            .WithName("StartAiAnalysis").WithSummary("Analyse im Hintergrund starten; kostet Geld beim Anbieter").Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/analyses/{id:guid}", async (Guid id, IAiStore store, CancellationToken cancellationToken) =>
                await store.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteAiAnalysis").WithSummary("Gespeicherte Analyse löschen").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
    }
}
