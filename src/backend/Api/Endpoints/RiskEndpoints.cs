using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Api.Endpoints;

/// <param name="Model">Leer: das empfohlene Modell.</param>
public sealed record RiskSettingsRequest(bool Weekly, string Provider, string? Model);

public static class RiskEndpoints
{
    public static void MapRiskEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/risk").WithTags("Black-Swan-Barometer");
        group.MapGet("", async (RiskService risk, CancellationToken cancellationToken) => Results.Ok(await risk.GetAsync(cancellationToken)))
            .WithName("Risk").WithSummary("Chance eines Absturzes der Aktienmärkte mit Rechenweg, Bilanz und allen Prüfungen durch die KI").Produces<RiskView>();
        group.MapGet("/input", async (string? provider, RiskService risk, CancellationToken cancellationToken) =>
                await risk.InputAsync(provider, cancellationToken) is { } input ? Results.Ok(new AiInputView(RiskPrompt.Instructions, input)) : Results.NoContent())
            .WithName("RiskInput").WithSummary("Genauer Text, der an die KI ginge").Produces<AiInputView>().Produces(StatusCodes.Status204NoContent);
        group.MapPost("/reviews", async (RiskOrder order, AiService ai, RiskRunner runner, CancellationToken cancellationToken) =>
                ai.Analyst(order.Provider) is not { } analyst || !await ai.HasKeyAsync(analyst, cancellationToken) ? Bad("Für diesen Anbieter ist kein Schlüssel hinterlegt.")
                : runner.Start(order) ? Results.Accepted() : Results.Problem("Es läuft schon eine Prüfung.", statusCode: StatusCodes.Status409Conflict))
            .WithName("StartRiskReview").WithSummary("Weltlage im Hintergrund durch eine KI prüfen lassen; kostet Geld beim Anbieter").Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/reviews/{id:guid}", async (Guid id, IRiskStore store, CancellationToken cancellationToken) => await store.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteRiskReview").WithSummary("Gespeicherte Prüfung löschen").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
        group.MapPut("/settings", async (RiskSettingsRequest request, RiskService risk, AiService ai, CancellationToken cancellationToken) =>
            {
                if (ai.Analyst(request.Provider) is null || request.Model?.Length > 100) return Bad("Diese Auswahl kennt die App nicht.");
                await risk.SaveSettingsAsync(request.Weekly, new(request.Provider, request.Model), cancellationToken);
                return Results.NoContent();
            })
            .WithName("SaveRiskSettings").WithSummary("Festlegen, ob die App die Prüfung jede Woche von selbst erneuert").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapPost("/renew", async (RiskService risk, CancellationToken cancellationToken) => Results.Ok(new AiRenewed(await risk.RenewAsync(cancellationToken))))
            .WithName("RenewRisk").WithSummary("Prüfung starten, falls die Einstellung es erlaubt und die letzte eine Woche alt ist").Produces<AiRenewed>();
    }

    private static IResult Bad(string message) => Results.Problem(message, statusCode: StatusCodes.Status400BadRequest);
}
