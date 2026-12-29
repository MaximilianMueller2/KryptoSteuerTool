using System.Text.Json;
using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;
using KryptoSteuer.Importers.Scalable;
using KryptoSteuer.Importers.Wallets;

namespace KryptoSteuer.Api.Endpoints;

public sealed record BitgetCredentialsRequest(string ApiKey, string Secret, string Passphrase);

public sealed record BitvavoCredentialsRequest(string ApiKey, string Secret);

public sealed record BybitCredentialsRequest(string ApiKey, string Secret);

/// <summary>Ohne Angaben gilt der schon gespeicherte Schlüssel (Verbindung erneuern).</summary>
public sealed record BankStartRequest(string? ApplicationId, string? PrivateKey, string? Bank = null);

public sealed record BankMoveView(DateOnly Day, decimal Amount, string Currency, string? Name, string? Purpose, string? Kind);

public sealed record BankConfirmRequest(string Address);

/// <param name="Addresses">Alle öffentlichen Adressen dieses Kontos; fehlt eine bisherige, wird sie nicht mehr abgefragt.</param>
public sealed record WalletRequest(IReadOnlyList<string> Addresses);

/// <summary>Antworten von „sc“, unverändert vom Skript; bei einem Fehler nur dessen Code in <paramref name="Problem"/>.</summary>
public sealed record ScalablePushRequest(JsonElement? Holdings, JsonElement? Cash, JsonElement? Transactions, JsonElement? Quotes, string? Problem);

public sealed record ConnectionStatusResponse(
    bool Configured, string? AccountType, IReadOnlyList<string> Warnings, DateTimeOffset? LastSyncAtUtc, string? LastSyncSummary);

/// <param name="Problem">Grund, wenn der Abruf gescheitert ist.</param>
public sealed record SyncRunView(DateTimeOffset StartedAtUtc, DateTimeOffset LastAtUtc, int Count, int New, int Duplicates, int Errors, string? Problem);

public sealed record ReviewItemResponse(
    Guid Id, string Kind, string Reason, Guid? AccountId, Guid? AssetId, string? DetailsJson, DateTimeOffset CreatedAtUtc);

public static class ExchangeEndpoints
{
    public static IEndpointRouteBuilder MapExchangeEndpoints(this IEndpointRouteBuilder app)
    {
        // Zugangsdaten werden geprüft und nur verschlüsselt gespeichert; nie zurückgegeben.
        MapProvider(app, BitgetSyncService.ProviderKey, "Bitget")
            .MapPut("/", (Guid accountId, BitgetCredentialsRequest request, BitgetSyncService sync, ExchangeHub hub, CancellationToken cancellationToken) =>
                SaveAsync(accountId, hub, async () =>
                {
                    var check = await sync.SaveCredentialsAsync(
                        accountId, new BitgetCredentials(request.ApiKey, request.Secret, request.Passphrase), cancellationToken);
                    return new ConnectionStatusResponse(true, check.AccountType, check.Warnings, null, null);
                }))
            .WithName("SaveBitgetCredentials")
            .WithSummary("Bitget-API-Key hinterlegen (nur Leserechte empfohlen; Warnung bei weitergehenden Rechten)")
            .Produces<ConnectionStatusResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        MapProvider(app, BitvavoSyncService.ProviderKey, "Bitvavo")
            .MapPut("/", (Guid accountId, BitvavoCredentialsRequest request, BitvavoSyncService sync, ExchangeHub hub, CancellationToken cancellationToken) =>
                SaveAsync(accountId, hub, async () =>
                {
                    await sync.SaveCredentialsAsync(accountId, new BitvavoCredentials(request.ApiKey, request.Secret), cancellationToken);
                    return new ConnectionStatusResponse(true, null, [], null, null);
                }))
            .WithName("SaveBitvavoCredentials")
            .WithSummary("Bitvavo-API-Key hinterlegen (nur Leserechte vergeben)")
            .Produces<ConnectionStatusResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        MapProvider(app, BybitSyncService.ProviderKey, "Bybit")
            .MapPut("/", (Guid accountId, BybitCredentialsRequest request, BybitSyncService sync, ExchangeHub hub, CancellationToken cancellationToken) =>
                SaveAsync(accountId, hub, async () =>
                {
                    var check = await sync.SaveCredentialsAsync(accountId, new BybitCredentials(request.ApiKey, request.Secret), cancellationToken);
                    return new ConnectionStatusResponse(true, check.Site, check.Warnings, null, null);
                }))
            .WithName("SaveBybitCredentials")
            .WithSummary("Bybit-API-Key hinterlegen (bybit.eu oder bybit.com wird erkannt; nur Leserechte empfohlen)")
            .Produces<ConnectionStatusResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        MapBank(app);
        MapScalable(app);
        MapWallet(app);

        var connections = app.MapGroup("/api/connections").WithTags("Anbindungen");

        connections.MapGet("/", async (ExchangeHub hub, CancellationToken cancellationToken) => Results.Ok(await hub.StatusAsync(cancellationToken)))
            .WithName("Connections")
            .WithSummary("Alle angebundenen Konten: läuft gerade ein Abruf, wann war der letzte, ist er gescheitert")
            .Produces<ConnectionsView>();

        connections.MapPost("/refresh", async (ExchangeHub hub, IConfiguration configuration, CancellationToken cancellationToken) =>
            {
                if (ExchangeServiceCollectionExtensions.AutoRefreshEnabled(configuration)) await hub.StartRefreshAsync(cancellationToken);
                return Results.Ok(await hub.StatusAsync(cancellationToken));
            })
            .WithName("RefreshConnections")
            .WithSummary("Automatischer Abruf im Hintergrund für alle Konten, deren letzter Abruf älter als 15 Minuten ist")
            .Produces<ConnectionsView>();

        connections.MapPost("/watch", async (ExchangeHub hub, CancellationToken cancellationToken) => Results.Ok(await hub.WatchAsync(cancellationToken)))
            .WithName("WatchConnections")
            .WithSummary("Für die geöffnete App: Kontostände im Hintergrund prüfen und bei einer Änderung sofort die Buchungen holen")
            .Produces<ConnectionsView>();

        connections.MapGet("/balances", async (ExchangeHub hub, CancellationToken cancellationToken) => Results.Ok(await hub.BalancesAsync(cancellationToken)))
            .WithName("LiveBalances")
            .WithSummary("Aktuelle Kontostände direkt von den Börsen mit ungefährem EUR-Wert, dazu die aktuellen Kurse")
            .Produces<BalancesView>();

        connections.MapGet("/{accountId:guid}/runs", async (Guid accountId, IConnectionStore store, CancellationToken cancellationToken) =>
                Results.Ok((await store.RunsAsync(accountId, 20, cancellationToken)).Select(r => new SyncRunView(r.StartedAtUtc, r.LastAtUtc, r.Count, r.New, r.Duplicates, r.Errors, r.Problem))))
            .WithName("ConnectionRuns")
            .WithSummary("Protokoll der letzten Abrufe eines Kontos, neueste zuerst; gleiche Ergebnisse nacheinander stehen als eine Zeile")
            .Produces<IEnumerable<SyncRunView>>();

        app.MapGet("/api/review-items", async (IExchangeSyncStore store, CancellationToken cancellationToken) =>
                (await store.ListOpenReviewItemsAsync(cancellationToken)).Select(r => new ReviewItemResponse(
                    r.Id, r.Kind.ToString(), r.Reason, r.AccountId, r.AssetId, r.DetailsJson, r.CreatedAtUtc)))
            .WithTags("Review")
            .WithName("ListReviewItems")
            .WithSummary("Offene Einträge der Review-Queue (z. B. Saldo-Abweichungen)");

        return app;
    }

    /// <summary>Bankkonten und Trade Republic über Enable Banking: statt eines Keys mit Leserecht gibt es eine Anmeldung bei der Bank mit begrenzter Dauer.</summary>
    private static void MapBank(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup($"/api/accounts/{{accountId:guid}}/{BankSyncService.ProviderKey}").WithTags("Bank");

        group.MapGet("/", async (Guid accountId, BankSyncService bank, CancellationToken cancellationToken) => Results.Ok(await bank.StatusAsync(accountId, cancellationToken)))
            .WithName("GetBankStatus")
            .WithSummary("Stand der Verbindung: Freigabe gültig bis, letzter Abruf, Bewegungen seit dem letzten Export")
            .Produces<BankStatus>();

        group.MapPost("/start", (Guid accountId, BankStartRequest request, BankSyncService bank, IAccountRepository accounts, CancellationToken cancellationToken) => ProblemAsync(async () =>
            {
                var platform = (await accounts.ListAsync(cancellationToken)).FirstOrDefault(a => a.Id == accountId)?.Platform ?? "";
                // Beim Erneuern bleibt es bei der Bank, für die sich der Nutzer entschieden hat.
                var name = string.IsNullOrWhiteSpace(request.Bank) ? (await bank.StatusAsync(accountId, cancellationToken)).Bank ?? platform : request.Bank;
                var key = string.IsNullOrWhiteSpace(request.ApplicationId) || string.IsNullOrWhiteSpace(request.PrivateKey) ? null : new BankKey(request.ApplicationId, request.PrivateKey);
                return Results.Ok(await bank.StartAsync(accountId, key, name, cancellationToken));
            }))
            .WithName("StartBankLogin")
            .WithSummary("Schlüssel prüfen, verschlüsselt speichern und die Anmeldeseite der Bank nennen; ist die Bank nicht eindeutig, kommt eine Auswahl")
            .Produces<BankStart>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/confirm", (Guid accountId, BankConfirmRequest request, BankSyncService bank, ExchangeHub hub, CancellationToken cancellationToken) => ProblemAsync(async () =>
            {
                await bank.ConfirmAsync(accountId, request.Address, cancellationToken);
                await hub.ForgetAsync(accountId, CancellationToken.None);
                return Results.Ok(await bank.StatusAsync(accountId, cancellationToken));
            }))
            .WithName("ConfirmBankLogin")
            .WithSummary("Anmeldung abschließen mit der Adresse, auf der der Browser danach gelandet ist")
            .Produces<BankStatus>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapDelete("/", async (Guid accountId, BankSyncService bank, ExchangeHub hub, CancellationToken cancellationToken) =>
            {
                if (!await bank.RemoveAsync(accountId, cancellationToken)) return Results.NotFound();
                await hub.ForgetAsync(accountId, CancellationToken.None);
                return Results.NoContent();
            })
            .WithName("DeleteBankAccess")
            .WithSummary("Freigabe beenden und Schlüssel löschen")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/moves", async (Guid accountId, IBankMoveStore moves, CancellationToken cancellationToken) =>
                Results.Ok((await moves.ListAsync(accountId, DateOnly.MinValue, 30, cancellationToken)).Select(m => new BankMoveView(m.Move.Day, m.Move.Amount, m.Move.Currency, m.Details.Name, m.Details.Purpose, m.Details.Kind))))
            .WithName("BankMoves")
            .WithSummary("Die letzten 30 Umsätze eines Bankkontos, neueste zuerst")
            .Produces<IEnumerable<BankMoveView>>();

        MapSync(group, BankSyncService.ProviderKey, "Bank");
    }

    /// <summary>Scalable Capital: Ein Skript auf dem Rechner bringt den Stand, siehe docs/04-importe.md.</summary>
    private static void MapScalable(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup($"/api/accounts/{{accountId:guid}}/{ScalableSyncService.ProviderKey}").WithTags("Scalable");

        group.MapGet("/", async (Guid accountId, ScalableSyncService scalable, CancellationToken cancellationToken) => Results.Ok(await scalable.StatusAsync(accountId, cancellationToken)))
            .WithName("GetScalableStatus")
            .WithSummary("Stand der Verbindung: letzter Abruf, Käufe und Verkäufe seit dem letzten Export")
            .Produces<ScalableStatus>();

        group.MapGet("/isins", async (WealthService wealth, CancellationToken cancellationToken) => Results.Ok(await wealth.IsinsAsync(cancellationToken)))
            .WithName("ScalableIsins")
            .WithSummary("Wertpapiere im Bestand, für die das Skript Kurse holen soll")
            .Produces<IReadOnlyList<string>>();

        group.MapPost("/", (Guid accountId, ScalablePushRequest request, ExchangeHub hub, WealthService wealth, CancellationToken cancellationToken) => ProblemAsync(async () =>
            {
                ScalableReport? report = null;
                await hub.RunAsync(ScalableSyncService.ProviderKey, accountId, async (_, services) =>
                {
                    var scalable = services.GetRequiredService<ScalableSyncService>();
                    try
                    {
                        if (request.Problem is { } code) throw new ExchangeSyncException(ScalableCli.ProblemOf(code));
                        report = ScalableCli.Read(request.Holdings ?? default, request.Cash ?? default, request.Transactions, request.Quotes);
                    }
                    catch (ExchangeSyncException ex)
                    {
                        return await scalable.RejectAsync(accountId, ex.Message, cancellationToken);
                    }

                    return await scalable.AcceptAsync(accountId, report, cancellationToken);
                }, cancellationToken);
                await wealth.SaveQuotesAsync([.. report!.Quotes.Select(q => (q.Isin, q.EurPrice, q.AtUtc))], cancellationToken);
                return Results.Ok(new { papers = report.Papers.Count, quotes = report.Quotes.Count });
            }))
            .WithName("PushScalable")
            .WithSummary("Stand vom Skript übernehmen: Depot, Guthaben und Kurse, nur zur Anzeige")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapDelete("/", async (Guid accountId, IExchangeSyncStore store, ExchangeHub hub, CancellationToken cancellationToken) =>
            {
                if (!await store.DeleteCredentialAsync(accountId, ScalableSyncService.ProviderKey, cancellationToken)) return Results.NotFound();
                await hub.ForgetAsync(accountId, CancellationToken.None);
                return Results.NoContent();
            })
            .WithName("DeleteScalable")
            .WithSummary("Gemeldeten Stand löschen; Buchungen bleiben")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);
    }

    /// <summary>Wallets über öffentliche Adressen, siehe docs/04-importe.md.</summary>
    private static void MapWallet(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup($"/api/accounts/{{accountId:guid}}/{WalletSyncService.ProviderKey}").WithTags("Wallet");

        group.MapGet("/", async (Guid accountId, WalletSyncService wallet, CancellationToken cancellationToken) => Results.Ok(await wallet.StatusAsync(accountId, cancellationToken)))
            .WithName("GetWalletStatus")
            .WithSummary("Hinterlegte Adressen mit ihrem Stand und Abweichungen zu den Buchungen")
            .Produces<WalletStatus>();

        group.MapPut("/", (Guid accountId, WalletRequest request, WalletSyncService wallet, ExchangeHub hub, CancellationToken cancellationToken) => ProblemAsync(async () =>
            {
                var addresses = await wallet.CheckAsync(accountId, request.Addresses, cancellationToken);
                await hub.RunAsync(WalletSyncService.ProviderKey, accountId, (_, services) => services.GetRequiredService<WalletSyncService>().SaveAsync(accountId, addresses, cancellationToken), cancellationToken);
                return Results.Ok(await wallet.StatusAsync(accountId, cancellationToken));
            }, wallet.DisplayName))
            .WithName("SaveWallet")
            .WithSummary("Öffentliche Adressen hinterlegen und ihren Stand lesen; Seed-Phrasen und private Schlüssel werden abgewiesen")
            .Produces<WalletStatus>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapDelete("/", async (Guid accountId, IExchangeSyncStore store, ExchangeHub hub, CancellationToken cancellationToken) =>
            {
                if (!await store.DeleteCredentialAsync(accountId, WalletSyncService.ProviderKey, cancellationToken)) return Results.NotFound();
                await hub.ForgetAsync(accountId, CancellationToken.None);
                return Results.NoContent();
            })
            .WithName("DeleteWallet")
            .WithSummary("Adressen und ihren Stand löschen; Buchungen bleiben")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        MapSync(group, WalletSyncService.ProviderKey, "Wallet");
    }

    /// <summary>Status, Entfernen und „Jetzt abrufen“ sind für alle Börsen gleich.</summary>
    private static RouteGroupBuilder MapProvider(IEndpointRouteBuilder app, string provider, string name)
    {
        var group = app.MapGroup($"/api/accounts/{{accountId:guid}}/{provider}").WithTags(name);

        group.MapGet("/", async (Guid accountId, IExchangeSyncStore store, CancellationToken cancellationToken) =>
            {
                var c = await store.GetCredentialAsync(accountId, provider, cancellationToken);
                return Results.Ok(c is null
                    ? new ConnectionStatusResponse(false, null, [], null, null)
                    : new ConnectionStatusResponse(true, c.AccountType, c.PermissionWarnings?.Split('\n') ?? [], c.LastSyncAtUtc, c.LastSyncSummary));
            })
            .WithName($"Get{name}Status")
            .WithSummary($"Status der {name}-Anbindung eines Kontos")
            .Produces<ConnectionStatusResponse>();

        group.MapDelete("/", async (Guid accountId, IExchangeSyncStore store, ExchangeHub hub, CancellationToken cancellationToken) =>
            {
                if (!await store.DeleteCredentialAsync(accountId, provider, cancellationToken)) return Results.NotFound();
                await hub.ForgetAsync(accountId, CancellationToken.None);
                return Results.NoContent();
            })
            .WithName($"Delete{name}Credentials")
            .WithSummary($"{name}-Key und Sync-Zustand entfernen (importierte Buchungen bleiben)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        MapSync(group, provider, name);
        return group;
    }

    private static void MapSync(RouteGroupBuilder group, string provider, string name) =>
        group.MapPost("/sync", async (Guid accountId, ExchangeHub hub, CancellationToken cancellationToken) =>
            {
                try
                {
                    return Results.Ok(await hub.SyncAsync(provider, accountId, cancellationToken));
                }
                catch (ExchangeSyncException ex)
                {
                    return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName($"Sync{name}")
            .WithSummary("Jetzt synchronisieren: abrufen, importieren, Salden abgleichen")
            .Produces<ExchangeSyncResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

    private static async Task<IResult> ProblemAsync(Func<Task<IResult>> action, string service = "Enable Banking")
    {
        try
        {
            return await action();
        }
        catch (ExchangeSyncException ex)
        {
            return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (HttpRequestException)
        {
            return Results.Problem(detail: $"{service} ist gerade nicht erreichbar. Prüfe deine Internetverbindung.", statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<IResult> SaveAsync(Guid accountId, ExchangeHub hub, Func<Task<ConnectionStatusResponse>> save)
    {
        try
        {
            var status = await save();
            await hub.ForgetAsync(accountId, CancellationToken.None);
            return Results.Ok(status);
        }
        catch (ExchangeSyncException ex)
        {
            return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (HttpRequestException)
        {
            return Results.Problem(detail: "Die Börse ist gerade nicht erreichbar. Der Key wurde nicht gespeichert.", statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
