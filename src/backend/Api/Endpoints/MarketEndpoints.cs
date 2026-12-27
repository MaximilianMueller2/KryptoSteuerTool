using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Api.Endpoints;

public static class MarketEndpoints
{
    public static void MapMarketEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/market").WithTags("Markt");
        group.MapGet("", async (MarketService market, CancellationToken cancellationToken) => Results.Ok(await market.GetAsync(cancellationToken)))
            .WithName("Market").WithSummary("Gespeicherter Stand: Marktlage, große Anleger, US-Wirtschaft, Aktienmarkt, Altcoins, Nachrichten").Produces<MarketView>();
        group.MapGet("/worlds", async (MarketService market, CancellationToken cancellationToken) => Results.Ok(await market.GetWorldsAsync(cancellationToken)))
            .WithName("MarketWorlds").WithSummary("Lage von Bitcoin, OG-Coins, Altcoins, Aktien und Rohstoffen für die Startseite").Produces<WorldsView>();
        group.MapGet("/returns", async (MarketService market, CancellationToken cancellationToken) => Results.Ok(await market.GetReturnsAsync(cancellationToken)))
            .WithName("MonthlyReturns").WithSummary("Monatsrenditen von Bitcoin, Nasdaq 100 und großen ETFs; fehlende Reihen laden im Hintergrund (Feld refreshing)").Produces<ReturnsView>();
        group.MapPost("/refresh", async (MarketService market, CancellationToken cancellationToken) => Results.Ok(await market.RefreshAsync(cancellationToken)))
            .WithName("RefreshMarket").WithSummary("Fällige Marktdaten im Hintergrund laden; liefert sofort den bisherigen Stand (Feld refreshing)").Produces<MarketView>();
    }
}
