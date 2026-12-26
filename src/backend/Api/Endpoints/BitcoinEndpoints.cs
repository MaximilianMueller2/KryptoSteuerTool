using System.Text.Json;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Api.Endpoints;

public static class BitcoinEndpoints
{
    public static void MapBitcoinEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/bitcoin").WithTags("Bitcoin");
        group.MapGet("", async (BitcoinService bitcoin, CancellationToken cancellationToken) => Results.Ok(await bitcoin.GetAsync(cancellationToken)))
            .WithName("Bitcoin").WithSummary("Gespeicherter Stand: Kurse, Durchschnitte, Rainbow, Zyklen, Fear & Greed, Leitzins").Produces<BitcoinView>();
        group.MapPost("/refresh", async (BitcoinService bitcoin, CancellationToken cancellationToken) => Results.Ok(await bitcoin.RefreshAsync(cancellationToken)))
            .WithName("RefreshBitcoin").WithSummary("Fällige Marktdaten nachladen und neuen Stand liefern").Produces<BitcoinView>();
        group.MapGet("/price", async (BitcoinService bitcoin, CancellationToken cancellationToken) => await bitcoin.GetPriceAsync(cancellationToken) is { } price ? Results.Ok(price) : Results.NoContent())
            .WithName("BitcoinPrice").WithSummary("Aktueller Kurs, für die laufende Anzeige").Produces<BitcoinPrice>().Produces(StatusCodes.Status204NoContent);
        group.MapGet("/forecast", async (ForecastService forecast, CancellationToken cancellationToken) => await forecast.GetAsync(cancellationToken) is { } view ? Results.Ok(view) : Results.NoContent())
            .WithName("BitcoinForecast").WithSummary("Wahrscheinliche Kursspannen, Elliott-Wellen und Chartmuster mit ihrer bisherigen Trefferquote")
            .Produces<ForecastView>().Produces(StatusCodes.Status204NoContent);
        group.MapGet("/liquidations", async (BitcoinService bitcoin, ILogger<BitcoinService> logger, CancellationToken cancellationToken) =>
            {
                try
                {
                    return await bitcoin.GetLiquidationsAsync(cancellationToken) is { } view ? Results.Ok(view) : Results.NoContent();
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
                {
                    logger.LogWarning(ex, "Offenes Interesse nicht geladen");
                    return Results.Problem("Die Terminmarkt-Daten von OKX sind gerade nicht erreichbar.", statusCode: StatusCodes.Status502BadGateway);
                }
            })
            .WithName("BitcoinLiquidations").WithSummary("Geschätzte Liquidationsbereiche aus dem offenen Interesse der letzten 29 Tage")
            .Produces<LiquidationView>().Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status502BadGateway);
    }
}
