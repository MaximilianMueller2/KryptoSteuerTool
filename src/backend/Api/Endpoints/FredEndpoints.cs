using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Api.Endpoints;

public static class FredEndpoints
{
    public static void MapFredEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/fred").WithTags("FRED");
        group.MapGet("", async (FredClient fred, CancellationToken cancellationToken) => Results.Ok(await fred.StatusAsync(cancellationToken)))
            .WithName("Fred").WithSummary("Zugang zu den Daten der US-Notenbank; der Schlüssel wird nie ausgeliefert").Produces<FredStatus>();
        group.MapPut("/key", async (SaveKeyRequest request, FredClient fred, IEnumerable<IMarketSeriesSource> series, IEnumerable<IMarketSource> sources, BitcoinRefreshState bitcoin, MarketState market, CancellationToken cancellationToken) =>
            {
                try
                {
                    await fred.SaveKeyAsync(request.Key, cancellationToken);
                }
                catch (FredKeyException ex)
                {
                    return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }

                // Mit dem Schlüssel sofort neu fragen statt nach der üblichen Wartezeit.
                foreach (var s in series.Where(s => s.Provider == FredClient.Provider)) bitcoin.Remove(s.Series);
                foreach (var s in sources.Where(s => s.Provider == FredClient.Provider)) market.Remove(s.Id);
                return Results.NoContent();
            })
            .WithName("SaveFredKey").WithSummary("Schlüssel bei FRED prüfen und verschlüsselt speichern").Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapDelete("/key", async (FredClient fred, CancellationToken cancellationToken) =>
            {
                await fred.DeleteKeyAsync(cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteFredKey").WithSummary("Schlüssel löschen; danach gilt wieder der begrenzte Abruf ohne Schlüssel").Produces(StatusCodes.Status204NoContent);
    }
}
