using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Api.Endpoints;

public sealed record CreateAccountRequest(
    string Name, AccountType Type, string Platform, string? Country, string? SubAccount, string? Identifier = null);

/// <summary>Stammdaten ändern; fehlende Felder bleiben unverändert, leere Zeichenkette leert das Feld.</summary>
public sealed record UpdateAccountRequest(
    string? Country, string? Identifier, string? Name = null, AccountType? Type = null, string? SubAccount = null);

public sealed record AccountResponse(
    Guid Id, string Name, AccountType Type, string Platform, string? Country, string? SubAccount, string? Identifier)
{
    public static AccountResponse From(Account a) => new(a.Id, a.Name, a.Type, a.Platform, a.Country, a.SubAccount, a.Identifier);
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
                        request.Name, request.Type, request.Platform, request.Country, request.SubAccount, cancellationToken, request.Identifier);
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

        group.MapPatch("/{id:guid}", async (Guid id, UpdateAccountRequest request, AccountUseCases accounts, CancellationToken cancellationToken) =>
            {
                if (request.Name is not null && string.IsNullOrWhiteSpace(request.Name))
                    return Results.Problem(detail: "Der Name darf nicht leer sein.", statusCode: StatusCodes.Status400BadRequest);
                try
                {
                    var changes = new AccountChanges(request.Name, request.Type, request.Country, request.SubAccount, request.Identifier);
                    return await accounts.UpdateAsync(id, changes, cancellationToken) is { } account
                        ? Results.Ok(AccountResponse.From(account))
                        : Results.NotFound();
                }
                catch (AccountConflictException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
                }
            })
            .WithName("UpdateAccount")
            .WithSummary("Stammdaten eines Kontos ändern: Name, Art, Land, Unterkonto, Kennung (Kunden-ID, Depotnummer, Wallet-Adresse)")
            .Produces<AccountResponse>()
            .Produces(StatusCodes.Status404NotFound)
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
