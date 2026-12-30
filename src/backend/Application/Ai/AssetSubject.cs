using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Social;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Ai;

/// <summary>Aktienmärkte und Rohstoffe: Alle Spannen sind Veränderungen, der Kurs bei der Analyse ist 100. Beiträge aus sozialen Netzen gehen nie mit.</summary>
public sealed class AssetSubject(AssetForecastService forecasts, IndicatorService indicators, FactorService factors, ChartValues charts, TimeProvider clock, ILogger<AssetSubject> logger) : IAiSubject
{
    public const double Base = 100;

    public bool Covers(AiKind kind) => kind is AiKind.Stocks or AiKind.Commodities;
    public bool TakesPosts => false;
    public string Nothing => "Für diesen Wert nennt die App bis zu einem Jahr keine verlässliche Spanne, die eine KI prüfen könnte.";

    public async Task<AiCase?> CollectAsync(AiTarget target, AiRecord? record, IReadOnlyList<PostView> posts, CancellationToken cancellationToken)
    {
        var asset = target.Group == AiKind.Stocks ? AssetClass.Stocks : AssetClass.Commodities;
        if (await forecasts.GetAsync(asset, target.Id, cancellationToken) is not { } view || AssetAiPrompt.Ranges(view.Outlook) is not { Count: > 0 } app) return null;
        var kind = asset == AssetClass.Stocks ? ChartKind.Stocks : ChartKind.Commodities;
        var board = await indicators.GetBoardAsync(asset, cancellationToken);
        var chart = await logger.OrAsync(() => charts.SummaryAsync(kind, target.Id, cancellationToken), null, "Chartanalyse", cancellationToken);
        var data = new AssetFacts(target, view, board.Assets.FirstOrDefault(a => a.Id == target.Id)?.Active ?? [], view.Monthly ? board.MonthRecords : board.Records, await factors.GetAsync(asset, target.Id, cancellationToken),
            chart?.Frames ?? [], ChartStudy.Of(kind), [.. MarketCalendar.Upcoming(clock.GetUtcNow().UtcDateTime).Kinds.Where(k => k.Assets.Contains(target.Id))], record);
        return new(AssetAiPrompt.InstructionsOf(asset), AssetAiPrompt.Input(data), AssetAiPrompt.SchemaOf(asset), view.Outlook.Day, Base, app, null, reply => AssetAiPrompt.Read(asset, reply, app));
    }

    public async Task<AiQuote?> QuoteAsync(string id, CancellationToken cancellationToken) =>
        AssetCatalog.Find(id) is { } asset && await forecasts.GetAsync(asset.Class, id, cancellationToken) is { } view ? QuoteOf(view) : null;

    /// <summary>Gemessen wird immer als Verhältnis in derselben Kursreihe: Ein Index steht jeden Tag neu auf 100.</summary>
    public static AiQuote QuoteOf(AssetOutlookView view)
    {
        return new(day => Close(day) is { } then ? view.Closes[^1] / then * Base : null, (day, days) => day.AddMonths(AssetAiPrompt.MonthsOf(days)) is var end && end <= view.Outlook.Day && Close(day) is { } then ? Close(end) / then * Base : null);

        // An Tagen ohne Handel gilt der letzte Kurs davor.
        double? Close(DateOnly day)
        {
            var at = day.DayNumber - view.Start.DayNumber;
            for (var i = view.Days.Count - 1; i >= 0; i--) if (view.Days[i] <= at) return view.Closes[i];
            return null;
        }
    }
}
