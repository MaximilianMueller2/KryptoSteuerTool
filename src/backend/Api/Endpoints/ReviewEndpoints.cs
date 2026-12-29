using KryptoSteuer.Application.Tax;

namespace KryptoSteuer.Api.Endpoints;

public sealed record OwnTransferRequest(Guid? TargetAccountId, string? NewAccountName, string? Note);

public sealed record NoteRequest(string? Note);

/// <summary>Kauf eines Anfangsbestands; ohne Datum und Betrag gilt der Kurs des ersten bekannten Tags.</summary>
public sealed record OpeningRequest(DateOnly? AcquiredOn, decimal? CostEur, string? Note);

public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/review").WithTags("Prüfung");

        group.MapGet("/", async (int? year, ReviewService service, CancellationToken cancellationToken) =>
                year is { } y && !TaxEndpoints.ValidYear(y) ? TaxEndpoints.WrongYear() : Results.Ok(await service.ListAsync(cancellationToken, year)))
            .WithName("ListReview")
            .WithSummary("Offene Befunde der Steuerberechnung mit möglichen Aktionen und bereits getroffene Entscheidungen")
            .Produces<ReviewList>();

        group.MapGet("/trail/{transactionId:guid}/{assetId:guid}", async (Guid transactionId, Guid assetId, CoinTrailService service, CancellationToken cancellationToken) =>
                await service.GetAsync(transactionId, assetId, cancellationToken) is { } trail ? Results.Ok(trail) : Results.NotFound())
            .WithName("GetCoinTrail")
            .WithSummary("Spur eines Coins bis zu einem Abgang, für den Coins fehlen: alle Bewegungen, Bestand laut Datei und mögliche Herkunft")
            .Produces<CoinTrail>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/transfers/{transactionId:guid}/own-account", async (
                Guid transactionId, OwnTransferRequest request, ReviewService service, CancellationToken cancellationToken) =>
            {
                try
                {
                    return Results.Ok(await service.DecideOwnTransferAsync(transactionId, request.TargetAccountId, request.NewAccountName, request.Note, cancellationToken));
                }
                catch (ReviewException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("DecideOwnTransfer")
            .WithSummary("Auszahlung als steuerneutralen Transfer auf ein eigenes Konto markieren (bestehendes Konto oder neues Wallet-Konto)")
            .Produces<DecisionView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPut("/transactions/{transactionId:guid}/acknowledge", async (
                Guid transactionId, NoteRequest request, ReviewService service, CancellationToken cancellationToken) =>
            {
                try
                {
                    return Results.Ok(await service.AcknowledgeAsync(transactionId, request.Note, cancellationToken));
                }
                catch (ReviewException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("AcknowledgeTransaction")
            .WithSummary("Buchung zur Prüfung als geprüft bestätigen (ohne Wirkung auf die Berechnung)")
            .Produces<DecisionView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPut("/openings/{accountId:guid}/{assetId:guid}", async (
                Guid accountId, Guid assetId, DateTimeOffset? heldAt, OpeningRequest request, ReviewService service, CancellationToken cancellationToken) =>
            {
                try
                {
                    await service.DecideOpeningAsync(accountId, assetId, heldAt?.ToUniversalTime(), request.AcquiredOn, request.CostEur, request.Note, cancellationToken);
                    return Results.NoContent();
                }
                catch (ReviewException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("DecideOpening")
            .WithSummary("Kaufdatum und Kaufpreis von Coins ohne Kauf in den Daten festlegen (heldAt: welcher Bestand); ohne Angaben gilt der Kurs des ersten bekannten Tags")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapDelete("/openings/{accountId:guid}/{assetId:guid}", async (
                Guid accountId, Guid assetId, DateTimeOffset? heldAt, ReviewService service, CancellationToken cancellationToken) =>
                await service.RevokeOpeningAsync(accountId, assetId, heldAt?.ToUniversalTime(), cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("RevokeOpening")
            .WithSummary("Angabe zu einem Anfangsbestand zurücknehmen (mit Audit-Eintrag)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/decisions/{transactionId:guid}", async (Guid transactionId, ReviewService service, CancellationToken cancellationToken) =>
                await service.RevokeAsync(transactionId, null, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .WithName("RevokeDecision")
            .WithSummary("Entscheidung zurücknehmen (mit Audit-Eintrag)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
