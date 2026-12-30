using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Equities;
using KryptoSteuer.Application.Social;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Ai;

/// <summary>Einzelne Aktien. Gefragt wird zu der Firma, die jemand gerade ansieht; ob sie ihm gehört, weiß die App hier nicht und sagt es auch nicht.</summary>
public sealed class EquitySubject(EquityService equities, ChartValues charts, ILogger<EquitySubject> logger) : IAiSubject
{
    /// <summary>Kennung in Adressen, siehe <see cref="AiTarget.Kind"/>.</summary>
    public const string Kind = "equities";

    public bool Covers(AiKind kind) => kind == AiKind.Equities;
    public bool TakesPosts => false;
    public string Nothing => "Für diese Aktie liegen noch zu wenige Tageskurse vor. Ohne eigene Spanne gibt es nichts, was eine KI prüfen könnte.";

    public async Task<AiCase?> CollectAsync(AiTarget target, AiRecord? record, IReadOnlyList<PostView> posts, CancellationToken cancellationToken)
    {
        if (await equities.GetAsync(target.Id, cancellationToken) is not { Forecast: { } forecast } sheet) return null;
        var chart = await logger.OrAsync(() => charts.SummaryAsync(ChartKind.Equities, target.Id, cancellationToken), null, "Chartanalyse", cancellationToken);
        var app = EquityAiPrompt.Ranges(forecast);
        IReadOnlyList<DateOnly> days = [.. sheet.Influence?.OwnDays.Select(d => d.Day) ?? []];
        return new(EquityAiPrompt.Instructions, EquityAiPrompt.Input(new(sheet, chart?.Frames ?? [], ChartStudy.Of(ChartKind.Equities), record)), EquityAiPrompt.Schema, forecast.Through, AssetSubject.Base, app, null,
            reply => EquityAiPrompt.Read(reply, app, days));
    }

    public async Task<AiQuote?> QuoteAsync(string id, CancellationToken cancellationToken) => await equities.ClosesAsync(id, cancellationToken) is { Count: > 0 } closes ? QuoteOf(closes) : null;

    /// <summary>Gemessen wird als Verhältnis in derselben Kursreihe, der Kurs bei der Analyse ist 100. An Tagen ohne Handel gilt der letzte Kurs davor.</summary>
    public static AiQuote QuoteOf(IReadOnlyList<Bitcoin.SeriesPoint> closes)
    {
        return new(day => Close(day) is { } then ? (double)(closes[^1].Value / then) * AssetSubject.Base : null,
            (day, days) => day.AddDays(days) is var end && end <= closes[^1].Day && Close(day) is { } then ? (double)(Close(end)!.Value / then) * AssetSubject.Base : null);

        decimal? Close(DateOnly day)
        {
            for (var i = closes.Count - 1; i >= 0; i--) if (closes[i].Day <= day) return closes[i].Value;
            return null;
        }
    }
}
