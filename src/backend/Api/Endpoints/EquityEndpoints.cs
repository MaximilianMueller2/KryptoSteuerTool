using KryptoSteuer.Api.Equities;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Api.Endpoints;

public sealed record SaveContactRequest(string? Contact);

public static class EquityEndpoints
{
    private const int MaxQuery = 80;

    public static void MapEquityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/equities").WithTags("Aktien-Check");
        group.MapGet("", async (string? q, EquityService equities, CancellationToken cancellationToken) => Results.Ok(await equities.ListAsync(q is { Length: > MaxQuery } ? q[..MaxQuery] : q, cancellationToken)))
            .WithName("Equities").WithSummary("Aktien suchen nach Name oder Kürzel; ohne Suche die größten der Welt").Produces<EquityList>();
        group.MapGet("/{id}", async (string id, EquityService equities, AiService ai, CancellationToken cancellationToken) => await equities.GetAsync(id, cancellationToken) is { } sheet ? Results.Ok(await ai.BlendAsync(sheet, cancellationToken)) : Results.NotFound())
            .WithName("Equity").WithSummary("Fünf Fragen zu einer Aktie: Wachstum, Gewinn, Preis, Schulden, Schwankung (nur Anzeige)").Produces<EquitySheet>().Produces(StatusCodes.Status404NotFound);
        group.MapPut("/contact", async (SaveContactRequest request, SecClient sec, EquityState state, CancellationToken cancellationToken) =>
            {
                try
                {
                    await sec.SaveContactAsync(request.Contact, cancellationToken);
                }
                catch (SecContactException ex)
                {
                    return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }

                state.Forget();
                return Results.NoContent();
            })
            .WithName("SaveSecContact").WithSummary("Kontaktangabe für die US-Börsenaufsicht prüfen und verschlüsselt speichern").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapDelete("/contact", async (SecClient sec, CancellationToken cancellationToken) =>
            {
                await sec.DeleteContactAsync(cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteSecContact").WithSummary("Kontaktangabe löschen; danach fragt die App dort nichts mehr ab").Produces(StatusCodes.Status204NoContent);
    }
}
