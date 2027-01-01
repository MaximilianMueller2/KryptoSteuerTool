using KryptoSteuer.Api.Knowledge;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Knowledge;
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
        group.MapGet("/live", async (AssetLivePrices prices, CancellationToken cancellationToken) => Results.Ok(await prices.GetAsync(cancellationToken)))
            .WithName("LiveAssets").WithSummary("Laufende Kurse von Aktienmärkten und Rohstoffen über Terminkontrakte, nur zur Anzeige").Produces<LiveAssets>();
        group.MapGet("/assets/{id}/history", async (string id, AssetHistoryService history, CancellationToken cancellationToken) =>
            await history.GetAsync(id, cancellationToken) is { } h ? Results.Ok(h) : Results.NotFound())
            .WithName("AssetHistory").WithSummary("Verlauf eines Aktienmarkts oder Rohstoffs in Euro, dazu der ganze Markt zum Vergleich").Produces<AssetHistory>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/assets/{id}/story", async (string id, AssetStoryService stories, CancellationToken cancellationToken) =>
            await stories.GetAsync(id, cancellationToken) is { } s ? Results.Ok(s) : Results.NotFound())
            .WithName("AssetStory").WithSummary("Woher die Entwicklung kam (Kurs, Ausschüttungen, Währung), größte Werte, Branchen, Wirtschaft des Landes, Lagerbestand").Produces<AssetStory>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/table", async (AssetStoryService stories, CancellationToken cancellationToken) => Results.Ok(await stories.GetTableAsync(cancellationToken)))
            .WithName("MarketTable").WithSummary("Alle Aktienmärkte nebeneinander: Dividendenrendite, Zinsen, Gleichlauf mit dem Weltmarkt").Produces<IReadOnlyList<MarketRow>>();
        group.MapGet("/calendar", (TimeProvider clock) => Results.Ok(MarketCalendar.Upcoming(clock.GetUtcNow().UtcDateTime)))
            .WithName("MarketCalendar").WithSummary("Nächste feste Termine: Zinsentscheide, US-Inflation, US-Arbeitsmarkt, OPEC+, Lagerberichte, Ernteschätzung").Produces<CalendarView>();
        group.MapGet("/indicators/{kind}", async (string kind, IndicatorService indicators, CancellationToken cancellationToken) =>
            KindOf(kind) is { } k ? Results.Ok(await indicators.GetBoardAsync(k, cancellationToken)) : Results.NotFound())
            .WithName("IndicatorBoard").WithSummary("Trend-Signale aller Coins (crypto), Aktienmärkte (stocks) oder Rohstoffe (commodities) und ob sie früher halfen").Produces<IndicatorBoard>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/indicators/{kind}/{id}", async (string kind, string id, IndicatorService indicators, CancellationToken cancellationToken) =>
            KindOf(kind) is { } k && await indicators.GetAsync(k, id, cancellationToken) is { } view ? Results.Ok(view) : Results.NotFound())
            .WithName("Indicators").WithSummary("Trend-Indikatoren eines Werts mit Verlauf und Monatsrenditen").Produces<IndicatorView>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/factors/{kind}/{id}", async (string kind, string id, FactorService factors, CancellationToken cancellationToken) =>
            KindOf(kind) is { } k && await factors.GetAsync(k, id, cancellationToken) is { } view ? Results.Ok(view) : Results.NotFound())
            .WithName("Factors").WithSummary("Bewertung, Stimmung, Umfeld und Saison eines Aktienmarkts (stocks) oder Rohstoffs (commodities), jeweils mit Zeugnis").Produces<FactorView>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/outlook/{kind}", async (string kind, AssetForecastService forecasts, CancellationToken cancellationToken) =>
            KindOf(kind) is { } k and not AssetClass.Crypto ? Results.Ok(await forecasts.GetBoardAsync(k, cancellationToken)) : Results.NotFound())
            .WithName("OutlookBoard").WithSummary("Kursprognose aller Aktienmärkte (stocks) oder Rohstoffe (commodities) für ein Jahr").Produces<OutlookBoard>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/outlook/{kind}/{id}", async (string kind, string id, AssetForecastService forecasts, AiService ai, CancellationToken cancellationToken) =>
            KindOf(kind) is { } k and not AssetClass.Crypto && await forecasts.GetAsync(k, id, cancellationToken) is { } view ? Results.Ok(await ai.BlendAsync(k, view, cancellationToken)) : Results.NotFound())
            .WithName("AssetOutlook").WithSummary("Kursspannen, günstige Zonen und Rückrechnung eines Aktienmarkts oder Rohstoffs, dazu der Stand der KI-Korrektur").Produces<AssetOutlookView>().Produces(StatusCodes.Status404NotFound);
        group.MapGet("/knowledge", async (KnowledgeService knowledge, CancellationToken cancellationToken) => await knowledge.GetAsync(cancellationToken) is { } view ? Results.Ok(view) : Results.NoContent())
            .WithName("Knowledge").WithSummary("Allgemeines zur Geldanlage aus gemessener Geschichte, für alle gleich und ohne eigene Daten; 204, solange die Reihen fehlen").Produces<KnowledgeView>().Produces(StatusCodes.Status204NoContent);
        group.MapPost("/refresh", async (MarketService market, CancellationToken cancellationToken, bool again = false) => Results.Ok(await market.RefreshAsync(cancellationToken, again)))
            .WithName("RefreshMarket").WithSummary("Fällige Marktdaten im Hintergrund laden; liefert sofort den bisherigen Stand (Feld refreshing). Mit again=true auch gestörte Quellen, ohne ihre Pause abzuwarten").Produces<MarketView>();
    }

    private static AssetClass? KindOf(string kind) => kind switch { "crypto" => AssetClass.Crypto, "stocks" => AssetClass.Stocks, "commodities" => AssetClass.Commodities, _ => null };
}
