using System.Text.Json;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Social;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Ai;

/// <summary>Holt Teile der Eingabe, ohne die eine Prüfung trotzdem läuft.</summary>
internal static class AiParts
{
    public static async Task<T> OrAsync<T>(this ILogger logger, Func<Task<T>> load, T nothing, string what, CancellationToken cancellationToken)
    {
        try
        {
            return await load();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "KI-Analyse ohne {Teil}", what);
            return nothing;
        }
    }
}

/// <summary>Bitcoin: Spannen in US-Dollar, dazu Szenarien, günstige Zonen und auf Wunsch Beiträge von X.</summary>
public sealed class BitcoinSubject(ForecastService forecast, ForecastRefresher forecasts, MarketService market, BitcoinService bitcoin, ChartService charts, ILogger<BitcoinSubject> logger) : IAiSubject
{
    public bool Covers(AssetClass kind) => kind == AssetClass.Crypto;
    public bool TakesPosts => true;
    public string Nothing => "Es sind noch nicht genug Kurse gespeichert. Öffne zuerst die Prognose.";

    public async Task<AiCase?> CollectAsync(AiTarget target, AiRecord? record, IReadOnlyList<PostView> posts, CancellationToken cancellationToken)
    {
        if (await forecast.GetAsync(ForecastService.Coins[0], cancellationToken) is not { } view) return null;
        var liquidations = await logger.OrAsync<LiquidationView?>(() => bitcoin.GetLiquidationsAsync(cancellationToken), null, "Liquidationsbereiche", cancellationToken);
        var chart = await logger.OrAsync(() => charts.SummaryAsync(target.Id, cancellationToken), [], "Chartanalyse", cancellationToken);
        var (outlook, app) = (view.Outlook, AiPrompt.Ranges(view.Outlook));
        var h = outlook.Models[0].Horizons.Single(x => x.Days == AiPrompt.Days);
        return new(AiPrompt.Instructions, AiPrompt.Input(view, await market.GetAsync(cancellationToken), liquidations, chart, posts, record), AiPrompt.Schema, outlook.Day, outlook.Price, app,
            new(h.RiseShare, 1 - h.RiseShare - h.FallShare, h.FallShare), reply => AiPrompt.Read(reply, app, [.. posts.Select(p => p.Url)]));
    }

    public async Task<AiQuote?> QuoteAsync(string id, CancellationToken cancellationToken) => await forecasts.GetAsync(ForecastService.Coins[0], cancellationToken) is { } view ? QuoteOf(view) : null;

    internal static AiQuote QuoteOf(ForecastView view) => new(_ => view.Outlook.Price, (day, days) => day.AddDays(days).DayNumber - view.Start.DayNumber is >= 0 and var i && i < view.Closes.Count ? view.Closes[i] : null);
}
