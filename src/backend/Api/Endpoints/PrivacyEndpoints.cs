using KryptoSteuer.Api.Privacy;
using KryptoSteuer.Application.Privacy;
using KryptoSteuer.TaxEngine.Time;
using Microsoft.AspNetCore.Http.Features;

namespace KryptoSteuer.Api.Endpoints;

/// <param name="Confirmation">Muss <see cref="PrivacyEndpoints.EraseWord"/> lauten, damit niemand aus Versehen alles löscht.</param>
public sealed record EraseRequest(string? Confirmation);

public static class PrivacyEndpoints
{
    public const string EraseWord = "LÖSCHEN";

    public static IEndpointRouteBuilder MapPrivacyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/privacy").WithTags("Datenschutz");

        group.MapGet("/", async (PrivacyService privacy, CancellationToken cancellationToken) => Results.Ok(await privacy.ViewAsync(cancellationToken)))
            .WithName("Privacy")
            .WithSummary("Was gespeichert ist und welche Verbindungen nach außen bestehen; Schlüssel werden nie genannt")
            .Produces<PrivacyView>();

        group.MapGet("/export", (HttpContext context, IPersonalDataStore data, TimeProvider clock, CancellationToken cancellationToken) =>
            {
                // Das ZIP geht Stück für Stück hinaus, statt mit allen Originaldateien im Speicher zu liegen. Beim Abschluss eines Eintrags schreibt ZipArchive ohne await.
                if (context.Features.Get<IHttpBodyControlFeature>() is { } body) body.AllowSynchronousIO = true;
                return Results.Stream(stream => data.ExportAsync(stream, cancellationToken), "application/zip", $"Benouly-Daten-{BerlinTime.DateOf(clock.GetUtcNow()):yyyy-MM-dd}.zip");
            })
            .WithName("ExportPersonalData")
            .WithSummary("Alle eigenen Daten als ZIP: JSON je Tabelle und die Originaldateien, ohne Schlüssel");

        group.MapPost("/revoke", async (PrivacyService privacy, CancellationToken cancellationToken) =>
            {
                await privacy.RevokeAsync(cancellationToken);
                return Results.Ok(await privacy.ViewAsync(cancellationToken));
            })
            .WithName("RevokeAccesses")
            .WithSummary("Alle Zugänge zu Börsen, Banken, Wallets und Diensten löschen und die KI-Einwilligung widerrufen; Buchungen bleiben")
            .Produces<PrivacyView>();

        group.MapPost("/erase", async (EraseRequest request, PrivacyService privacy, CancellationToken cancellationToken) =>
            {
                if (request.Confirmation?.Trim() != EraseWord)
                    return Results.Problem(detail: $"Bitte „{EraseWord}“ eintippen. Es wurde nichts gelöscht.", statusCode: StatusCodes.Status400BadRequest);
                await privacy.EraseAsync(cancellationToken);
                return Results.NoContent();
            })
            .WithName("ErasePersonalData")
            .WithSummary("Alle eigenen Daten endgültig löschen; Marktdaten und die Zählung der Bankabrufe bleiben")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}
