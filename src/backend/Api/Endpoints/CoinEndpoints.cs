using KryptoSteuer.Application.Coins;

namespace KryptoSteuer.Api.Endpoints;

public static class CoinEndpoints
{
    public static void MapCoinEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/coins").WithTags("Coins");
        group.MapGet("", async (CoinService coins, CancellationToken cancellationToken) => Results.Ok(await coins.ListAsync(cancellationToken)))
            .WithName("Coins").WithSummary("Alle Coins mit Steckbrief: Kurzbeschreibung, Einstufung und aktuelle Zahlen (nur Anzeige)").Produces<IReadOnlyList<CoinCard>>();
        group.MapGet("/{symbol}", async (string symbol, CoinService coins, CancellationToken cancellationToken) =>
                await coins.GetAsync(symbol, cancellationToken) is { } sheet ? Results.Ok(sheet) : Results.NotFound())
            .WithName("Coin").WithSummary("Steckbrief eines Coins, auch über ein früheres Kürzel; ohne eigenen Steckbrief die Beschreibung von CoinGecko")
            .Produces<CoinSheet>().Produces(StatusCodes.Status404NotFound);
    }
}
