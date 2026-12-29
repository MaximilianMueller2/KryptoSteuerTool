using KryptoSteuer.Api.Finance;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.TaxReturns;

namespace KryptoSteuer.Api.Endpoints;

/// <param name="Category">Ohne Angabe gilt wieder, was die App selbst erkennt.</param>
/// <param name="All">Für alle Zahlungen bei diesem Händler, auch künftige.</param>
public sealed record AssignCategoryRequest(string? PaymentId, PaymentCategory? Category, bool All);

/// <param name="Id">Art und Kennung, zum Beispiel <c>regular:NETFLIX</c>.</param>
public sealed record DismissRequest(string? Id, bool Dismissed);

public static class FinanceEndpoints
{
    public static IEndpointRouteBuilder MapFinanceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/finance").WithTags("Finanzplan");

        group.MapGet("/spending", async (FinanceService finance, CancellationToken cancellationToken) => await finance.SpendingAsync(cancellationToken) is { } view ? Results.Ok(view) : Results.NoContent())
            .WithName("Spending").WithSummary("Zahlungen des Alltags mit Kategorie, je Monat zusammengefasst; 204 ohne Zahlungen").Produces<SpendingView>().Produces(StatusCodes.Status204NoContent);

        group.MapPut("/categories", async (AssignCategoryRequest request, FinanceService finance, CancellationToken cancellationToken) =>
            {
                if (string.IsNullOrWhiteSpace(request.PaymentId)) return Problem("Bitte eine Zahlung angeben.");
                if (request.Category is { } c && !Enum.IsDefined(c)) return Problem("Unbekannte Kategorie.");
                try
                {
                    return await finance.AssignAsync(request.PaymentId, request.Category, request.All, cancellationToken) ? Results.NoContent() : Results.NotFound();
                }
                catch (TaxReturnException e)
                {
                    return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
                }
            })
            .WithName("AssignCategory").WithSummary("Kategorie einer Zahlung oder aller Zahlungen bei einem Händler festlegen").Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/dismissed", async (DismissRequest request, FinanceService finance, CancellationToken cancellationToken) =>
            {
                if (request.Id is not { Length: > 0 and <= 300 } id || !Kinds.Any(k => id.StartsWith(k, StringComparison.Ordinal))) return Problem("Unbekannter Hinweis.");
                try
                {
                    await finance.DismissAsync(id, request.Dismissed, cancellationToken);
                    return Results.NoContent();
                }
                catch (TaxReturnException e)
                {
                    return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
                }
            })
            .WithName("DismissHint").WithSummary("Einen Hinweis des Finanzplans dauerhaft ausblenden oder wieder zeigen").Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        return app;
    }

    private static readonly string[] Kinds = ["regular:", "raised:", "double:"];

    private static IResult Problem(string text) => Results.Problem(text, statusCode: StatusCodes.Status400BadRequest);
}
