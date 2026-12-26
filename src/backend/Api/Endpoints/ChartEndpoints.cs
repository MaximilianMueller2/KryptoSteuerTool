using System.Text.Json;
using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Api.Endpoints;

public static class ChartEndpoints
{
    public static void MapChartEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/charts").WithTags("Chartanalyse");
        group.MapGet("/coins", () => Results.Ok(ChartService.Coins)).WithName("ChartCoins").WithSummary("Coins, für die es eine Chartanalyse gibt").Produces<IReadOnlyList<ChartCoin>>();
        group.MapGet("/study", () => Results.Ok(Study.Of(ChartStudy.Current))).WithName("ChartStudy").WithSummary("Rückrechnung aller Muster über zehn Coins und vier Zeitebenen").Produces<Study>();
        group.MapGet("/{symbol}", (string symbol, ChartService charts, ILogger<ChartService> logger, CancellationToken cancellationToken) =>
                Load(async () => await charts.SummaryAsync(symbol, cancellationToken) is { Count: > 0 } list ? list : null, logger, cancellationToken))
            .WithName("ChartSummary").WithSummary("Was auf 1 Stunde, 4 Stunden, 1 Tag und 1 Woche gerade gilt").Produces<IReadOnlyList<ChartSummary>>().Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status502BadGateway);
        group.MapGet("/{symbol}/{timeframe}", (string symbol, string timeframe, ChartService charts, ILogger<ChartService> logger, CancellationToken cancellationToken) =>
                Load(() => charts.GetAsync(symbol, timeframe, cancellationToken), logger, cancellationToken))
            .WithName("Chart").WithSummary("Kerzen mit Marktstruktur, Mustern, Kerzensignalen, Unterstützungen, Boden- und Top-Zonen").Produces<ChartView>().Produces(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status502BadGateway);
    }

    private static async Task<IResult> Load<T>(Func<Task<T?>> load, ILogger logger, CancellationToken cancellationToken) where T : class
    {
        try
        {
            return await load() is { } result ? Results.Ok(result) : Results.NotFound();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Kerzen nicht geladen");
            return Results.Problem("Die Kurse von Binance sind gerade nicht erreichbar.", statusCode: StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>Wie <see cref="StudyRow"/>, mit ausgerechnetem Urteil.</summary>
    public sealed record StudyLine(string Timeframe, PatternId Id, bool Up, int Cases, int Right, double Usual, double Average, double? Retest, int RetestCases, string Verdict);

    public sealed record Study(DateOnly Until, IReadOnlyList<string> Coins, IReadOnlyList<StudyLine> Rows, IReadOnlyList<StudyZone> Zones)
    {
        public static Study Of(ChartStudy s) =>
            new(s.Until, s.Coins, [.. s.Rows.Select(r => new StudyLine(r.Timeframe, r.Id, r.Up, r.Cases, r.Right, r.Usual, r.Average, r.Retest, r.RetestCases, r.Verdict))], s.Zones);
    }
}
