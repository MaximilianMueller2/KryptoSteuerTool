namespace KryptoSteuer.Application.Bitcoin;

/// <param name="Start">Erster Tag von <paramref name="Closes"/>; der letzte ist der heutige.</param>
/// <param name="Halvings">Bisherige Halvings und das nächste erwartete.</param>
public sealed record ForecastView(DateOnly Start, IReadOnlyList<double> Closes, IReadOnlyList<DateOnly> Halvings, OutlookResult Outlook, IReadOnlyList<WaveCount> Waves, IReadOnlyList<PatternStats> Patterns);

/// <summary>Letztes Ergebnis; neu gerechnet wird nur, wenn sich die Kursreihe geändert hat.</summary>
public sealed class ForecastCache
{
    private readonly Lock _lock = new();
    private ((DateOnly Start, int Count, double Last) Key, ForecastView? View)? _entry;

    internal ForecastView? Get(DateOnly start, double[] closes, Func<ForecastView?> calculate)
    {
        var key = (start, closes.Length, closes.LastOrDefault());
        lock (_lock)
        {
            if (_entry is not { } entry || entry.Key != key) _entry = entry = (key, calculate());
            return entry.View;
        }
    }
}

/// <summary>Kursspannen, Elliott-Wellen und Chartmuster aus den gespeicherten Tageskursen. Nur Anzeige, keine Empfehlung.</summary>
public sealed class ForecastService(IMarketSeriesStore store, ForecastCache cache)
{
    /// <summary>So viele Tage Vorgeschichte zeigen die Schaubilder mindestens: gut zwei Zyklen, damit sich der nächste daneben einordnen lässt.</summary>
    private const int ShownDays = 3400;

    /// <summary><c>null</c>, solange weniger als vier Jahre Kurse gespeichert sind.</summary>
    public async Task<ForecastView?> GetAsync(CancellationToken cancellationToken)
    {
        var (start, closes, _) = BitcoinService.Combine(await store.LoadAsync(MarketSeries.History, cancellationToken), await store.LoadAsync(MarketSeries.Recent, cancellationToken));
        return cache.Get(start, closes, () =>
        {
            if (PriceOutlook.Calculate(closes, start) is not { } outlook) return null;
            var waves = ElliottWaves.Open(closes, start);
            var from = waves.Select(w => w.Points[0].Day.DayNumber - start.DayNumber - 30).Append(closes.Length - 1 - ShownDays).Min();
            from = Math.Max(0, from);
            return new ForecastView(start.AddDays(from), closes[from..], [.. BitcoinCycles.Halvings, BitcoinCycles.NextHalving], outlook, waves, ChartPatterns.Analyze(closes, start));
        });
    }
}
