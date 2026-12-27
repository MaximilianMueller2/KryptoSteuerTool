using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Importers.Bitget;
using KryptoSteuer.Importers.Bitvavo;
using KryptoSteuer.Importers.Bybit;

namespace KryptoSteuer.Api.Endpoints;

public sealed record BitgetCredentialsRequest(string ApiKey, string Secret, string Passphrase);

public sealed record BitvavoCredentialsRequest(string ApiKey, string Secret);

public sealed record BybitCredentialsRequest(string ApiKey, string Secret);

public sealed record ConnectionStatusResponse(
    bool Configured, string? AccountType, IReadOnlyList<string> Warnings, DateTimeOffset? LastSyncAtUtc, string? LastSyncSummary);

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

        app.MapGet("/api/review-items", async (IExchangeSyncStore store, CancellationToken cancellationToken) =>
                (await store.ListOpenReviewItemsAsync(cancellationToken)).Select(r => new ReviewItemResponse(
                    r.Id, r.Kind.ToString(), r.Reason, r.AccountId, r.AssetId, r.DetailsJson, r.CreatedAtUtc)))
            .WithTags("Review")
            .WithName("ListReviewItems")
            .WithSummary("Offene Einträge der Review-Queue (z. B. Saldo-Abweichungen)");

        return app;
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
                hub.Forget(accountId);
                return Results.NoContent();
            })
            .WithName($"Delete{name}Credentials")
            .WithSummary($"{name}-Key und Sync-Zustand entfernen (importierte Buchungen bleiben)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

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

        return group;
    }

    private static async Task<IResult> SaveAsync(Guid accountId, ExchangeHub hub, Func<Task<ConnectionStatusResponse>> save)
    {
        try
        {
            var status = await save();
            hub.Forget(accountId);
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
