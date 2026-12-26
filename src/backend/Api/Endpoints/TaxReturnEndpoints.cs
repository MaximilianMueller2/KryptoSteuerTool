using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.Reports;

namespace KryptoSteuer.Api.Endpoints;

public sealed record CreateReturnRequest(Guid ProfileId, int Year);

public sealed record SubmittedRequest(bool Submitted);

public sealed record CreatedId(Guid Id);

/// <summary>Steuerprofile und Einkommensteuererklärungen. Fehlertexte sind für die Oberfläche; Eingaben werden nie protokolliert.</summary>
public static class TaxReturnEndpoints
{
    public static IEndpointRouteBuilder MapTaxReturnEndpoints(this IEndpointRouteBuilder app)
    {
        var profiles = app.MapGroup("/api/tax-profiles").WithTags("Steuererklärung").AddEndpointFilter(Errors);

        profiles.MapGet("/", (TaxReturnService s, CancellationToken ct) => s.OverviewAsync(ct))
            .WithName("ListTaxProfiles").WithSummary("Steuerprofile mit ihren Steuererklärungen (Steuer-ID gekürzt)");
        profiles.MapGet("/{id:guid}", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.GetProfileAsync(id, ct) is { } p ? Results.Ok(p) : Results.NotFound())
            .WithName("GetTaxProfile").WithSummary("Stammdaten eines Profils zum Bearbeiten").Produces<ProfileDetail>().Produces(StatusCodes.Status404NotFound);
        profiles.MapPost("/", async (SaveProfileRequest r, TaxReturnService s, CancellationToken ct) =>
            {
                var id = await s.SaveProfileAsync(null, r, ct);
                return Results.Created($"/api/tax-profiles/{id}", new CreatedId(id));
            })
            .WithName("CreateTaxProfile").WithSummary("Steuerprofil anlegen (Stammdaten verschlüsselt)")
            .Produces<CreatedId>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest);
        profiles.MapPut("/{id:guid}", async (Guid id, SaveProfileRequest r, TaxReturnService s, CancellationToken ct) =>
                Results.Ok(new CreatedId(await s.SaveProfileAsync(id, r, ct))))
            .WithName("UpdateTaxProfile").WithSummary("Steuerprofil ändern").Produces<CreatedId>()
            .ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        profiles.MapDelete("/{id:guid}", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.DeleteProfileAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteTaxProfile").WithSummary("Profil mit seinen Steuererklärungen löschen; Konten und Buchungen bleiben")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);

        var returns = app.MapGroup("/api/tax-returns").WithTags("Steuererklärung").AddEndpointFilter(Errors);

        returns.MapPost("/", async (CreateReturnRequest r, TaxReturnService s, CancellationToken ct) =>
            {
                var id = await s.CreateReturnAsync(r.ProfileId, r.Year, ct);
                return Results.Created($"/api/tax-returns/{id}", new CreatedId(id));
            })
            .WithName("CreateTaxReturn").WithSummary("Steuererklärung anlegen; Bereiche mit Daten sind vorausgewählt")
            .Produces<CreatedId>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        returns.MapGet("/{id:guid}", (Guid id, TaxReturnService s, CancellationToken ct) => View(id, s, ct))
            .WithName("GetTaxReturn").WithSummary("Steuererklärung mit Schätzung, Hinweisen und ELSTER-Zeilen, frisch gerechnet")
            .Produces<TaxReturnView>().Produces(StatusCodes.Status404NotFound);
        returns.MapPut("/{id:guid}", async (Guid id, SaveReturnRequest r, TaxReturnService s, CancellationToken ct) =>
                await s.SaveReturnAsync(id, r, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("SaveTaxReturn").WithSummary("Bereiche und Angaben speichern und neu rechnen")
            .Produces<TaxReturnView>().ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapPost("/{id:guid}/submitted", async (Guid id, SubmittedRequest r, TaxReturnService s, CancellationToken ct) =>
                await s.SetSubmittedAsync(id, r.Submitted, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("MarkTaxReturnSubmitted").WithSummary("Als abgegeben markieren oder zurücknehmen").Produces<TaxReturnView>().Produces(StatusCodes.Status404NotFound);
        returns.MapPost("/{id:guid}/documents", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.CreateDocumentsAsync(id, ct) is { } filing ? Results.Ok(new CreatedId(filing)) : Results.NotFound())
            .WithName("CreateTaxReturnDocuments").WithSummary("Unterlagen fürs Finanzamt als Krypto-Report speichern; Download über /api/tax/filings/{id}/zip")
            .Produces<CreatedId>().Produces(StatusCodes.Status404NotFound);
        returns.MapGet("/{id:guid}/pdf", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.ViewAsync(id, ct) is { } v ? Results.File(ReturnSheetRenderer.Render(v), "application/pdf", $"Ausfuellhilfe-{v.Year}.pdf") : Results.NotFound())
            .WithName("TaxReturnPdf").WithSummary("Ausfüllhilfe für Mein ELSTER als PDF");
        returns.MapDelete("/{id:guid}", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.DeleteReturnAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteTaxReturn").WithSummary("Steuererklärung löschen").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
        return app;
    }

    private static async Task<IResult> View(Guid id, TaxReturnService s, CancellationToken ct) =>
        await s.ViewAsync(id, ct) is { } v ? Results.Ok(v) : Results.NotFound();

    private static async ValueTask<object?> Errors(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (TaxReturnException ex)
        {
            return Results.Problem(detail: ex.Message, statusCode: ex.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound();
        }
    }
}
