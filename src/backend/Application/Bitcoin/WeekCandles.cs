using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Wochenkerzen spaltenweise in USD, die letzte läuft noch, dazu die Tagesschlusskurse für Moving Averages.</summary>
/// <param name="Start">Montag der ersten Kerze und erster Tag von <paramref name="Days"/>.</param>
public sealed record WeekCandleView(DateOnly Start, IReadOnlyList<double> Open, IReadOnlyList<double> High, IReadOnlyList<double> Low, IReadOnlyList<double> Close, IReadOnlyList<double> Days, string Provider, string Website);

/// <summary>Bitcoin-Wochenkerzen seit 2010.</summary>
public interface IWeekCandleSource
{
    string Provider { get; }
    string Website { get; }

    /// <exception cref="HttpRequestException">Quelle nicht erreichbar.</exception>
    Task<IReadOnlyList<Candle>> GetAsync(CancellationToken cancellationToken);
}

public sealed class WeekCandleCache
{
    internal sealed class Entry
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public (DateTimeOffset At, IReadOnlyList<Candle> Candles, string Provider, string Website)? Known { get; set; }
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Entry> _entries = new();
    internal Entry Of(string symbol) => _entries.GetOrAdd(symbol, _ => new());

    public void Forget() => _entries.Clear();
}

/// <summary>Wochenkerzen für den Chart der Kauf- und Verkaufsbereiche. Bitcoin kommt aus einer Quelle seit 2010; fällt sie aus und für alle anderen Coins springt Binance mit Kursen seit 2017 ein.</summary>
public sealed class WeekCandles(IWeekCandleSource source, ICandleSource binance, IMarketSeriesStore store, WeekCandleCache cache, ForecastCache forecasts, TimeProvider clock)
{
    private const string Bitcoin = "BTC";
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(10);
    private static readonly DateTimeOffset BinanceFrom = new(2017, 8, 14, 0, 0, 0, TimeSpan.Zero);

    /// <summary><c>null</c>, solange keine Tageskurse gespeichert sind.</summary>
    /// <exception cref="HttpRequestException">Keine Quelle erreichbar und nichts zwischengespeichert.</exception>
    public async Task<WeekCandleView?> GetAsync(CancellationToken cancellationToken, string symbol = Bitcoin)
    {
        var (candles, provider, website) = await LoadAsync(symbol, cancellationToken);
        var (first, closes, _) = symbol == Bitcoin
            ? BitcoinService.Combine(await store.LoadAsync(MarketSeries.History, cancellationToken), await store.LoadAsync(MarketSeries.Recent, cancellationToken))
            : BitcoinService.Combine(await store.LoadAsync(ForecastService.Prefix + symbol, cancellationToken), forecasts.Of(symbol).Recent);
        return closes.Length == 0 ? null : View(candles, first, closes, provider, website);
    }

    private async Task<(IReadOnlyList<Candle> Candles, string Provider, string Website)> LoadAsync(string symbol, CancellationToken cancellationToken)
    {
        var entry = cache.Of(symbol);
        await entry.Gate.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow();
            if (entry.Known is { } known && now - known.At < MaxAge) return (known.Candles, known.Provider, known.Website);
            try
            {
                entry.Known = symbol == Bitcoin ? (now, await source.GetAsync(cancellationToken), source.Provider, source.Website) : await FromBinance();
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or FormatException)
            {
                // Der letzte Stand reicht weiter zurück als die Ersatzquelle.
                if (entry.Known is null)
                {
                    if (symbol != Bitcoin) throw;
                    entry.Known = await FromBinance();
                }
            }

            return (entry.Known!.Value.Candles, entry.Known.Value.Provider, entry.Known.Value.Website);

            async Task<(DateTimeOffset, IReadOnlyList<Candle>, string, string)> FromBinance() => (now, await binance.GetAsync(symbol, Timeframe.Of("1w")!, BinanceFrom, cancellationToken), "Binance", "https://www.binance.com/");
        }
        finally
        {
            entry.Gate.Release();
        }
    }

    /// <summary>Kerzen und Tageskurse ab derselben Woche. Die laufende Kerze folgt dem neuesten Kurs, fehlende Wochen am Ende entstehen aus den Tageskursen.</summary>
    public static WeekCandleView? View(IReadOnlyList<Candle> candles, DateOnly first, IReadOnlyList<double> closes, string provider, string website)
    {
        var from = first.AddDays((7 - ((int)first.DayOfWeek + 6) % 7) % 7);
        var weeks = candles.Select(c => (Day: DateOnly.FromDateTime(c.At.UtcDateTime), Candle: c)).Where(c => c.Day >= from).ToArray();
        if (weeks.Length == 0) return null;
        var start = weeks[0].Day;
        double[] days = [.. closes.Skip(start.DayNumber - first.DayNumber)];
        if (days.Length == 0) return null;
        List<double> open = [], high = [], low = [], close = [];
        for (int week = 0, next = 0; week * 7 < days.Length; week++)
        {
            var own = days.Skip(week * 7).Take(7).ToArray();
            var day = start.AddDays(week * 7);
            while (next < weeks.Length && weeks[next].Day < day) next++;
            var known = next < weeks.Length && weeks[next].Day == day ? weeks[next].Candle : (Candle?)null;
            var last = (week + 1) * 7 >= days.Length;
            open.Add(known?.Open ?? (week == 0 ? own[0] : close[^1]));
            close.Add(last || known is null ? own[^1] : known.Value.Close);
            high.Add(Math.Max(known?.High ?? 0, Math.Max(own.Max(), open[^1])));
            low.Add(Math.Min(known?.Low ?? double.MaxValue, Math.Min(own.Min(), open[^1])));
        }

        return new(start, open, high, low, close, days, provider, website);
    }
}
