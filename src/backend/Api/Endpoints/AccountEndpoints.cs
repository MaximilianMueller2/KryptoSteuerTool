using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Api.Endpoints;

public sealed record CreateAccountRequest(
    string Name, AccountType Type, string Platform, string? Country, string? SubAccount);

public sealed record AccountResponse(
    Guid Id, string Name, AccountType Type, string Platform, string? Country, string? SubAccount)
{
    public static AccountResponse From(Account a) => new(a.Id, a.Name, a.Type, a.Platform, a.Country, a.SubAccount);
}

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/accounts").WithTags("Accounts");

        group.MapGet("/", async (AccountUseCases accounts, CancellationToken cancellationToken) =>
                (await accounts.ListAsync(cancellationToken)).Select(AccountResponse.From))
            .WithName("ListAccounts")
            .WithSummary("Alle Konten (Wallets, Börsen, Depots)");

        group.MapPost("/", async (CreateAccountRequest request, AccountUseCases accounts, CancellationToken cancellationToken) =>
            {
                if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Platform))
                    return Results.Problem(detail: "Name und Plattform sind Pflicht.", statusCode: StatusCodes.Status400BadRequest);

                try
                {
                    var account = await accounts.CreateAsync(
                        request.Name, request.Type, request.Platform, request.Country, request.SubAccount, cancellationToken);
                    return Results.Created($"/api/accounts/{account.Id}", AccountResponse.From(account));
                }
                catch (AccountConflictException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
                }
            })
            .WithName("CreateAccount")
            .WithSummary("Konto anlegen (Name je Konto eindeutig)")
            .Produces<AccountResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:guid}", async (Guid id, AccountUseCases accounts, CancellationToken cancellationToken) =>
                await accounts.DeleteAsync(id, cancellationToken) switch
                {
                    AccountDeleteResult.Deleted => Results.NoContent(),
                    AccountDeleteResult.NotFound => Results.NotFound(),
                    AccountDeleteResult.HasTransactions => Results.Problem(
                        detail: "Das Konto hat Buchungen und kann nicht gelöscht werden (Rohdaten bleiben erhalten).", statusCode: StatusCodes.Status409Conflict),
                    AccountDeleteResult.HasImports => Results.Problem(
                        detail: "Zum Konto gibt es Importe. Offene Importe zuerst verwerfen.", statusCode: StatusCodes.Status409Conflict),
                    _ => Results.Problem(
                        detail: "Das Konto ist Ziel eines markierten Transfers. Die Entscheidung zuerst zurücknehmen.", statusCode: StatusCodes.Status409Conflict),
                })
            .WithName("DeleteAccount")
            .WithSummary("Leeres Konto löschen (ohne Buchungen, Importe und Transfer-Entscheidungen)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
