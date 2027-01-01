using System.Collections.Concurrent;

namespace KryptoSteuer.Application.Charting;

/// <summary>Höchster und tiefster Kurs je Kalendertag als Vielfaches des Tagesschlusses. So passen sie auch zu Reihen, die umgerechnet oder aus einer anderen Quelle sind.</summary>
/// <param name="High">Ein Wert je Tag ab <paramref name="Start"/>; <c>null</c> an Tagen ohne Kerze.</param>
public sealed record DayRangeView(DateOnly Start, IReadOnlyList<double?> High, IReadOnlyList<double?> Low, string Provider, string Website);

public sealed class DayRangeCache
{
    internal sealed class Entry
    {
        public SingleRun Run { get; } = new();
        public volatile Loaded? Known;
    }

    internal sealed record Loaded(DateTimeOffset At, IReadOnlyList<Candle> Candles, DayRangeView? View);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();
    internal Entry Of(string symbol) => _entries.GetOrAdd(symbol, _ => new());
}

/// <summary>Tageshoch und -tief der Coins für die Kerzen in allen Kursdiagrammen. Nur Anzeige.</summary>
public sealed class DayRanges(ICandleSource source, DayRangeCache cache, TimeProvider clock)
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(10);
    private static readonly DateTimeOffset First = new(2017, 8, 14, 0, 0, 0, TimeSpan.Zero);

    /// <summary><c>null</c>, wenn es den Coin nicht gibt oder er dort nicht gehandelt wird.</summary>
    /// <exception cref="HttpRequestException">Börse nicht erreichbar und nichts zwischengespeichert.</exception>
    public async Task<DayRangeView?> GetAsync(string symbol, CancellationToken cancellationToken)
    {
        if (ChartService.Coins.FirstOrDefault(c => c.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)) is not { } coin) return null;
        var entry = cache.Of(coin.Symbol);
        if (entry.Known is { } fresh && clock.GetUtcNow() - fresh.At < MaxAge) return fresh.View;
        var run = entry.Run.Start(async () =>
        {
            var known = entry.Known?.Candles ?? [];
            // Nur die letzte, noch laufende Kerze und neue Tage; die Geschichte ändert sich nicht.
            var news = await source.GetAsync(coin.Symbol, Timeframe.Of("1d")!, known.Count > 0 ? known[^1].At : First, CancellationToken.None);
            IReadOnlyList<Candle> all = news.Count == 0 ? known : [.. known.Where(c => c.At < news[0].At), .. news];
            entry.Known = new(clock.GetUtcNow(), all, View(all));
        });
        try
        {
            if (entry.Known is null) await ChartService.FirstAsync(run, cancellationToken);
            else await SingleRun.WithinAsync(run, ChartService.Patience, cancellationToken);
        }
        catch (Exception ex) when (entry.Known is not null && !cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
        {
            // Der letzte Stand reicht für die Anzeige.
        }

        return entry.Known?.View;
    }

    public static DayRangeView? View(IReadOnlyList<Candle> candles)
    {
        if (candles.Count == 0) return null;
        var start = Day(candles[0]);
        var days = Day(candles[^1]).DayNumber - start.DayNumber + 1;
        double?[] high = new double?[days], low = new double?[days];
        foreach (var c in candles)
        {
            if (c.Close <= 0) continue;
            var i = Day(c).DayNumber - start.DayNumber;
            (high[i], low[i]) = (Math.Round(c.High / c.Close, 5), Math.Round(c.Low / c.Close, 5));
        }

        return new(start, high, low, "Binance", "https://www.binance.com/");

        static DateOnly Day(Candle c) => DateOnly.FromDateTime(c.At.UtcDateTime);
    }
}
