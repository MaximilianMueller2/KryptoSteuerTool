using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Api.Endpoints;

public static class ForecastEndpoints
{
    public static void MapForecastEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/forecast").WithTags("Prognose");
        group.MapGet("/coins", () => Results.Ok(ForecastService.Coins)).WithName("ForecastCoins").WithSummary("Coins mit genug Vorgeschichte für eine Prognose").Produces<IReadOnlyList<ChartCoin>>();
        group.MapGet("/{symbol}", async (string symbol, ForecastRefresher forecast, AiService ai, ILogger<ForecastService> logger, CancellationToken cancellationToken) =>
            {
                if (ForecastService.CoinOf(symbol) is not { } coin) return Results.NotFound();
                try
                {
                    return await forecast.GetAsync(coin, cancellationToken) is { } view ? Results.Ok(coin == ForecastService.Coins[0] ? await ai.BlendAsync(view, cancellationToken) : view) : Results.NoContent();
                }
                catch (HttpRequestException ex)
                {
                    logger.LogWarning(ex, "Tageskurse für {Coin} nicht geladen", coin.Symbol);
                    return Results.Problem("Die Kurse dieses Coins sind gerade nicht erreichbar.", statusCode: StatusCodes.Status502BadGateway);
                }
            })
            .WithName("Forecast").WithSummary("Wahrscheinliche Kursspannen, Szenarien nach Elliott und Kaufzonen mit ihrer bisherigen Trefferquote; ein neuerer Stand entsteht im Hintergrund (Feld refreshing)")
            .Produces<ForecastView>().Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status502BadGateway);
    }
}
