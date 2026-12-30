using System.Text;
using KryptoSteuer.Application.Securities;

namespace KryptoSteuer.Api.Endpoints;

public static class SecurityEndpoints
{
    public static IEndpointRouteBuilder MapSecurityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tax/securities").WithTags("Wertpapiere");

        group.MapGet("/", async (int? year, SecurityService service, CancellationToken cancellationToken) =>
                year is { } y && !TaxEndpoints.ValidYear(y) ? TaxEndpoints.WrongYear() : Results.Ok(await service.GetAsync(year, null, cancellationToken)))
            .WithName("SecurityYear")
            .WithSummary("Aktien, Fonds und andere Wertpapiere eines Jahres: Ergebnis je Depot, Verkäufe, Erträge und offene Punkte")
            .Produces<SecurityYearView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/csv", async (int year, SecurityService service, CancellationToken cancellationToken) =>
                !TaxEndpoints.ValidYear(year) ? TaxEndpoints.WrongYear()
                    : Results.File([.. new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble(), .. Encoding.UTF8.GetBytes(await service.CsvAsync(year, cancellationToken))],
                        "text/csv; charset=utf-8", $"wertpapiere-{year}.csv"))
            .WithName("SecurityCsv")
            .WithSummary("Verkäufe und Erträge eines Jahres als CSV")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPut("/answers", async (SecurityAnswer answer, SecurityService service, CancellationToken cancellationToken) =>
            {
                try
                {
                    await service.AnswerAsync(answer, cancellationToken);
                    return Results.NoContent();
                }
                catch (SecurityException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("AnswerSecurityQuestion")
            .WithSummary("Angabe zu einem Papier oder Vorgang speichern; ohne Wert wird sie zurückgenommen")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}
