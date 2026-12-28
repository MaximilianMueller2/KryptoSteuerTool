using System.Collections.Concurrent;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Application.Charting;

/// <summary>Für jede Klasse gibt es eine eigene Rückrechnung; Trefferquoten der einen gelten nie für die andere.</summary>
public enum ChartKind { Coins, Stocks, Commodities, Equities }

/// <summary>Kerzen der Terminkontrakte in US-Dollar, auch außerhalb der Börsenzeiten.</summary>
public interface IContractCandles
{
    /// <summary>Stunden- oder Tageskerzen (UTC) ab <paramref name="from"/>, älteste zuerst, die letzte läuft noch.</summary>
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar.</exception>
    Task<IReadOnlyList<Candle>> GetAsync(string contract, bool hourly, DateTimeOffset from, CancellationToken cancellationToken);
}

/// <summary>Ein Aktienmarkt, Rohstoff oder eine Aktie mit Terminkontrakt.</summary>
/// <param name="Contract">Kürzel bei OKX, aus <see cref="Asset.Live"/> oder der dort geprüften Liste der Aktien; nie erraten.</param>
/// <param name="Factor">Macht aus dem Kurs einen Preis je <paramref name="Per"/>.</param>
/// <param name="Points">Indexpunkte, die nicht umgerechnet werden.</param>
public sealed record ChartValue(ChartKind Kind, string Id, string Contract, double Factor = 1, string? Per = null, bool Points = false)
{
    public AssetClass Class => Kind == ChartKind.Commodities ? AssetClass.Commodities : AssetClass.Stocks;

    /// <summary><c>null</c>, wenn es für den Wert keinen Kontrakt gibt.</summary>
    public static ChartValue? Of(Asset asset) => asset.Live is not { } contract ? null
        : new(asset.Class == AssetClass.Commodities ? ChartKind.Commodities : ChartKind.Stocks, asset.Id, contract, (double)asset.LiveFactor, asset.Unit == AssetCatalog.Points ? null : asset.Unit, asset.Unit == AssetCatalog.Points);
}

/// <summary>Warum es keinen Chart gibt: kein Kontrakt, noch zu wenige Kerzen, oder der Kontrakt passt nicht zum Kurs der Aktie.</summary>
public enum ChartGap { NoContract, TooFew, Mismatch }

/// <param name="Candles">So viele Kerzen gibt es schon, <paramref name="Needed"/> braucht die Auswertung.</param>
public sealed record AssetChart(ChartView? View, ChartGap? Gap = null, int Candles = 0, int Needed = ChartAnalysis.MinCandles);

public sealed record MissingFrame(string Timeframe, int Candles, int Needed);

/// <param name="Missing">Zeitebenen, für die es noch zu wenige Kerzen gibt.</param>
public sealed record AssetCharts(IReadOnlyList<ChartSummary> Frames, IReadOnlyList<MissingFrame> Missing, ChartGap? Gap = null, string Unit = "usd");

/// <summary>Geladene Rohkerzen je Kontrakt, damit mehrere Zeitebenen sich einen Abruf teilen und danach nur Neues geladen wird.</summary>
public sealed class AssetCandleBook
{
    internal sealed record Page(DateTimeOffset At, IReadOnlyList<Candle> Candles);

    internal ConcurrentDictionary<(string Contract, bool Hourly), Page> Pages { get; } = new();
    internal ConcurrentDictionary<(string Contract, bool Hourly), SingleRun> Runs { get; } = new();
}

/// <summary>Chartanalyse für Aktienmärkte, Rohstoffe und Aktien. Reine Anzeige, keine Empfehlung; geht nie in die Steuer ein.</summary>
public sealed class AssetChartService(IContractCandles source, AssetCandleBook book, ChartCache cache, TimeProvider clock)
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(45), Hourly = TimeSpan.FromDays(200), Daily = TimeSpan.FromDays(4 * 365);

    /// <param name="usdPerEur">Heutiger Kurs für die ganze Reihe: Muster bleiben so dieselben. Fehlt er, stehen die Preise in US-Dollar.</param>
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar und nichts zwischengespeichert.</exception>
    public async Task<AssetChart> GetAsync(ChartValue value, string timeframe, decimal? usdPerEur, CancellationToken cancellationToken)
    {
        var frame = Timeframe.Of(timeframe) ?? throw new ArgumentException("Unbekannte Zeitebene.", nameof(timeframe));
        var page = await PageAsync(value.Contract, AssetFrames.IsHourly(frame), cancellationToken);
        var key = (value.Kind, value.Id, frame.Id);
        var unit = value.Points ? "points" : usdPerEur is > 0 ? "eur" : "usd";
        if (cache.Views.GetValueOrDefault(key) is { } known && known.LoadedAt == page.At && known.Unit == unit) return new(known);

        var candles = AssetFrames.Build(value.Class, frame, value.Class == AssetClass.Stocks ? StockCloses.Unsplit(page.Candles) : page.Candles).TakeLast(ChartService.Shown);
        var factor = value.Factor / (unit == "eur" ? (double)usdPerEur!.Value : 1);
        Candle[] shown = [.. candles.Select(c => c with { Open = c.Open * factor, High = c.High * factor, Low = c.Low * factor, Close = c.Close * factor })];
        if (ChartService.View(value.Id, frame, shown, page.At) is not { } view) return new(null, ChartGap.TooFew, ChartService.Closed(frame, shown, page.At).Count);
        return new(cache.Views[key] = view with { Unit = unit, Per = value.Per, Sessions = true });
    }

    public async Task<AssetCharts> SummaryAsync(ChartValue value, decimal? usdPerEur, CancellationToken cancellationToken)
    {
        var charts = await Task.WhenAll(Timeframe.All.Select(async t => (Frame: t.Id, Chart: await GetAsync(value, t.Id, usdPerEur, cancellationToken))));
        var views = charts.Select(c => c.Chart.View).OfType<ChartView>().ToArray();
        return new([.. views.Select(ChartService.Summarize)], [.. charts.Where(c => c.Chart.View is null).Select(c => new MissingFrame(c.Frame, c.Chart.Candles, c.Chart.Needed))], Unit: views.FirstOrDefault()?.Unit ?? "usd");
    }

    /// <summary>Schluss eines Handelstags, um den Kontrakt mit dem Kurs der Aktie zu vergleichen.</summary>
    public async Task<IReadOnlyList<Candle>> DaysAsync(string contract, CancellationToken cancellationToken) => (await PageAsync(contract, false, cancellationToken)).Candles;

    private async Task<AssetCandleBook.Page> PageAsync(string contract, bool hourly, CancellationToken cancellationToken)
    {
        var key = (contract, hourly);
        if (Fresh() is { } fresh) return fresh;
        var known = book.Pages.GetValueOrDefault(key);
        try
        {
            var run = book.Runs.GetOrAdd(key, _ => new()).Start(LoadAsync);
            if (known is null) await ChartService.FirstAsync(run, cancellationToken);
            else await SingleRun.WithinAsync(run, ChartService.Patience, cancellationToken);
            return book.Pages[key];
        }
        catch (Exception ex) when (known is not null && !cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
        {
            // Der letzte Stand ist besser als nichts; sein Zeitpunkt steht dabei.
            return known!;
        }

        async Task LoadAsync()
        {
            if (Fresh() is not null) return;
            var last = book.Pages.GetValueOrDefault(key);
            var now = clock.GetUtcNow();
            var from = now - (hourly ? Hourly : Daily);
            // Die letzte bekannte Kerze lief beim Abruf noch und kommt deshalb noch einmal.
            var since = last is { Candles.Count: > 0 } ? last.Candles[^1].At : from;
            var loaded = await source.GetAsync(contract, hourly, since, CancellationToken.None);
            book.Pages[key] = new(now, last is null ? loaded : [.. last.Candles.Where(c => c.At >= from && c.At < since), .. loaded]);
        }

        AssetCandleBook.Page? Fresh() => book.Pages.GetValueOrDefault(key) is { } page && clock.GetUtcNow() - page.At < MaxAge ? page : null;
    }
}
