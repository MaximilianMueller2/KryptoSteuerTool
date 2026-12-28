using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.News;

namespace KryptoSteuer.Api.Endpoints;

public static class NewsEndpoints
{
    public static void MapNewsEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/news/{symbol}", async (string symbol, NewsService news, CancellationToken cancellationToken) =>
                ChartService.Coins.FirstOrDefault(c => c.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)) is { } coin ? Results.Ok(await news.GetAsync(coin, cancellationToken)) : Results.NotFound())
            .WithTags("Meldungen").WithName("News").WithSummary("Meldungen der letzten drei Tage nach Thema und üblicher Lesart, mit der Kursbewegung seither; holt neue im Hintergrund, höchstens alle fünf Minuten").Produces<NewsView>().Produces(StatusCodes.Status404NotFound);
}
