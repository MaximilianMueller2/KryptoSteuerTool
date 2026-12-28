using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Ledger;

namespace KryptoSteuer.Api.Endpoints;

public static class LedgerEndpoints
{
    public static IEndpointRouteBuilder MapLedgerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ledger").WithTags("Datenbestand");

        group.MapGet("/", async (LedgerService ledger, CancellationToken ct) => Results.Ok(await ledger.StatusAsync(ct)))
            .WithName("LedgerStatus")
            .WithSummary("Datenbestand je Konto: Buchungen, lückenlos bis, zuletzt aktualisiert, Lücken, Dateien und API-Abrufe")
            .Produces<IReadOnlyList<AccountLedgerStatus>>();

        group.MapGet("/{accountId:guid}", async (Guid accountId, LedgerService ledger, CancellationToken ct) =>
                await ledger.StatusAsync(accountId, ct) is { } status ? Results.Ok(status) : Results.NotFound())
            .WithName("LedgerStatusOfAccount")
            .WithSummary("Datenbestand eines Kontos")
            .Produces<AccountLedgerStatus>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/{accountId:guid}/csv", async (Guid accountId, LedgerService ledger, CancellationToken ct) =>
                await ledger.CsvAsync(accountId, ct) is { } file
                    ? Results.File(file.Content, "text/csv; charset=utf-8", file.FileName)
                    : Results.NotFound())
            .WithName("LedgerCsv")
            .WithSummary("Fortlaufende CSV eines Kontos: alle Buchungen aus Dateien und API-Abrufen, zusammengeführt, ohne Duplikate")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/{accountId:guid}/checked", async (Guid accountId, AccountUseCases accounts, CancellationToken ct) =>
                await accounts.ConfirmUpToDateAsync(accountId, ct) ? Results.NoContent() : Results.NotFound())
            .WithName("LedgerConfirm")
            .WithSummary("Bestätigt, dass es bei diesem Konto keine neuen Buchungen gibt")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
