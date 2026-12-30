using KryptoSteuer.Application.Ai;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Api.Endpoints;

public sealed record SaveKeyRequest(string? Key)
{
    /// <summary>Schlüssel ohne Rand; <c>null</c>, wenn er so nicht in einen Anfragekopf passt.</summary>
    internal string? Clean() => Key?.Trim() is { Length: > 0 and <= 500 } key && key.All(c => c is > ' ' and < '\u007f') ? key : null;
}

/// <param name="Model">Leer: das empfohlene Modell.</param>
/// <param name="Kind">Klasse und <paramref name="Id"/> des Werts; ohne beides Bitcoin.</param>
public sealed record StartAiRequest(string Provider, string? Model, bool Posts, string? Kind = null, string? Id = null);

/// <param name="Model">Leer: das empfohlene Modell.</param>
/// <param name="Kind">Klasse und <paramref name="Id"/> des Werts; ohne beides Bitcoin.</param>
public sealed record AiRenewalRequest(AiRenewal Renewal, string Provider, string? Model, bool Posts, string? Kind = null, string? Id = null);

public sealed record AiRenewed(bool Started);

public sealed record AiInputView(string Instructions, string Input);

public static class AiEndpoints
{
    public static void MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai").WithTags("KI in der Prognose");
        group.MapGet("", async (string? kind, string? id, AiService ai, CancellationToken cancellationToken) => await ai.FindAsync(kind, id, cancellationToken) is { } target ? Results.Ok(await ai.GetAsync(target, cancellationToken)) : Results.NotFound())
            .WithName("Ai").WithSummary("Anbieter, Stand und alle gespeicherten Analysen eines Werts (kind und id wie bei /api/market/outlook, bei Aktien equities, ohne beides Bitcoin); Schlüssel werden nie ausgeliefert").Produces<AiView>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/providers", (AiService ai, CancellationToken cancellationToken) => ai.ProvidersAsync(cancellationToken))
            .WithName("AiProviders").WithSummary("Anbieter und ob ein Schlüssel hinterlegt ist, ohne Analysen und nie mit dem Schlüssel");
        group.MapPut("/{provider}/key", async (string provider, SaveKeyRequest request, AiService ai, CancellationToken cancellationToken) =>
            {
                if (ai.Analyst(provider) is not { } analyst) return Results.NotFound();
                if (request.Clean() is not { } key) return Bad("Der Schlüssel enthält Leerzeichen oder ungültige Zeichen.");
                if (analyst.Reject(key) is { } reason) return Bad(reason);
                try
                {
                    await ai.SaveKeyAsync(analyst, key, cancellationToken);
                    return Results.NoContent();
                }
                catch (AiException ex)
                {
                    return Bad(ex.Message);
                }
            })
            .WithName("SaveAiKey").WithSummary("Schlüssel beim Anbieter prüfen und verschlüsselt speichern").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);
        group.MapDelete("/{provider}/key", async (string provider, AiService ai, CancellationToken cancellationToken) =>
            {
                if (ai.Analyst(provider) is not { } analyst) return Results.NotFound();
                await ai.DeleteKeyAsync(analyst, cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteAiKey").WithSummary("Schlüssel löschen; gespeicherte Analysen bleiben").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
        group.MapGet("/{provider}/models", async (string provider, AiService ai, CancellationToken cancellationToken) =>
            {
                if (ai.Analyst(provider) is not { } analyst) return Results.NotFound();
                try
                {
                    return Results.Ok(await ai.ModelsAsync(analyst, cancellationToken));
                }
                catch (AiException ex)
                {
                    return Bad(ex.Message);
                }
            })
            .WithName("AiModels").WithSummary("Modelle, die der hinterlegte Schlüssel nutzen kann, das empfohlene zuerst").Produces<IReadOnlyList<AiModel>>()
            .ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        group.MapGet("/input", async (string provider, bool posts, string? kind, string? id, AiService ai, CancellationToken cancellationToken) =>
                await ai.FindAsync(kind, id, cancellationToken) is not { } target ? Results.NotFound() : await ai.InputAsync(target, provider, posts, cancellationToken) is { } c ? Results.Ok(new AiInputView(c.Instructions, c.Input)) : Results.NoContent())
            .WithName("AiInput").WithSummary("Genauer Text, der an die KI ginge").Produces<AiInputView>().Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
        group.MapPost("/analyses", async (StartAiRequest request, AiService ai, AiRunner runner, CancellationToken cancellationToken) =>
            {
                if (await ai.FindAsync(request.Kind, request.Id, cancellationToken) is not { } target) return Results.NotFound();
                if (ai.Analyst(request.Provider) is not { } analyst || !await ai.HasKeyAsync(analyst, cancellationToken)) return Bad("Für diesen Anbieter ist kein Schlüssel hinterlegt.");
                var order = new AiOrder(request.Provider, request.Model, request.Posts);
                if (!runner.Start(target, order)) return Results.Problem("Es läuft schon eine Analyse.", statusCode: StatusCodes.Status409Conflict);
                await ai.RememberAsync(target, order, cancellationToken);
                return Results.Accepted();
            })
            .WithName("StartAiAnalysis").WithSummary("Analyse im Hintergrund starten; kostet Geld beim Anbieter").Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPut("/renewal", async (AiRenewalRequest request, AiService ai, CancellationToken cancellationToken) =>
            {
                if (await ai.FindAsync(request.Kind, request.Id, cancellationToken) is not { } target) return Results.NotFound();
                if (ai.Analyst(request.Provider) is null || request.Model?.Length > 100) return Bad("Diese Auswahl kennt die App nicht.");
                await ai.SaveRenewalAsync(target, request.Renewal, new(request.Provider, request.Model, request.Posts), cancellationToken);
                return Results.NoContent();
            })
            .WithName("SaveAiRenewal").WithSummary("Festlegen, wann die App von selbst eine neue Analyse dieses Werts startet").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapPost("/renew", async (string? kind, string? id, AiService ai, CancellationToken cancellationToken) =>
                await ai.FindAsync(kind, id, cancellationToken) is { } target ? Results.Ok(new AiRenewed(await ai.RenewAsync(target, cancellationToken))) : Results.NotFound())
            .WithName("RenewAi").WithSummary("Analyse starten, falls die Einstellung es erlaubt und die letzte überholt ist").Produces<AiRenewed>().Produces(StatusCodes.Status404NotFound);
        group.MapDelete("/analyses/{id:guid}", async (Guid id, IAiStore store, CancellationToken cancellationToken) =>
                await store.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteAiAnalysis").WithSummary("Gespeicherte Analyse löschen").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
    }

    private static IResult Bad(string message) => Results.Problem(message, statusCode: StatusCodes.Status400BadRequest);
}
