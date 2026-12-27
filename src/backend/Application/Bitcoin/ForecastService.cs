using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Bitcoin;

/// <param name="Start">Erster Tag von <paramref name="Closes"/>; der letzte ist der heutige.</param>
/// <param name="Halvings">Bisherige Halvings und das nächste erwartete; leer bei anderen Coins.</param>
/// <param name="Since">Seit diesem Tag sind Kurse bekannt.</param>
/// <param name="Buy">Kaufzonen; <c>null</c>, solange Vorgeschichte fehlt oder der Kurs kaum schwankt.</param>
public sealed record ForecastView(
    ChartCoin Coin, DateOnly Start, IReadOnlyList<double> Closes, IReadOnlyList<DateOnly> Halvings, DateOnly Since, OutlookResult Outlook, IReadOnlyList<WaveCount> Waves, BuyView? Buy = null);

/// <summary>Tagesschlusskurse eines Coins in USD, so weit zurück wie möglich.</summary>
public interface ICoinCloseSource
{
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar.</exception>
    Task<IReadOnlyList<SeriesPoint>> GetAsync(string symbol, DateOnly? from, CancellationToken cancellationToken);
}

/// <summary>Letztes Ergebnis je Coin; neu gerechnet wird nur, wenn sich die Kursreihe geändert hat.</summary>
public sealed class ForecastCache
{
    internal sealed class Entry
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public DateTimeOffset HistoryAt { get; set; }
        public DateTimeOffset RecentAt { get; set; }
        public IReadOnlyList<SeriesPoint> Recent { get; set; } = [];
        private ((DateOnly Start, int Count, double Last, decimal? Mvrv) Key, ForecastView? View)? _result;

        public ForecastView? Get(DateOnly start, double[] closes, decimal? mvrv, Func<ForecastView?> calculate)
        {
            var key = (start, closes.Length, closes.LastOrDefault(), mvrv);
            if (_result is not { } known || known.Key != key) _result = known = (key, calculate());
            return known.View;
        }
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Entry> _entries = new();
    internal Entry Of(string symbol) => _entries.GetOrAdd(symbol, _ => new());
}

/// <summary>Kursspannen, Kaufzonen und Elliott-Wellen aus Tageskursen. Nur Anzeige, keine Empfehlung.</summary>
public sealed class ForecastService(IMarketSeriesStore store, ForecastCache cache, ICoinCloseSource history, ICandleSource candles, TimeProvider clock)
{
    private const string Prefix = "usd-day:", Bitcoin = "BTC";

    /// <summary>So viele Tage Vorgeschichte zeigen die Schaubilder mindestens: gut zwei Zyklen, damit sich der nächste daneben einordnen lässt.</summary>
    private const int ShownDays = 3400;
    private static readonly TimeSpan HistoryAge = TimeSpan.FromHours(3), RecentAge = TimeSpan.FromMinutes(2);

    /// <summary>Coins der Chartanalyse mit mehr als vier Jahren Kursen; jüngere hätten für Spannen und Rückrechnung zu wenig Vorgeschichte.</summary>
    public static readonly IReadOnlyList<ChartCoin> Coins = [.. ChartService.Coins.Where(c => c.Symbol is not ("SUI" or "PEPE"))];

    public static ChartCoin? CoinOf(string symbol) => Coins.FirstOrDefault(c => c.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));

    /// <summary><c>null</c>, solange nicht mehr als vier Jahre Kurse vorliegen.</summary>
    /// <exception cref="HttpRequestException">Noch nichts gespeichert und keine Quelle erreichbar.</exception>
    public async Task<ForecastView?> GetAsync(ChartCoin coin, CancellationToken cancellationToken)
    {
        var entry = cache.Of(coin.Symbol);
        await entry.Gate.WaitAsync(cancellationToken);
        try
        {
            var bitcoin = coin.Symbol == Bitcoin;
            // Bitcoin pflegt der Bereich „Indikatoren“, die übrigen Coins lädt die Prognose selbst.
            var (start, closes, _) = bitcoin
                ? BitcoinService.Combine(await store.LoadAsync(MarketSeries.History, cancellationToken), await store.LoadAsync(MarketSeries.Recent, cancellationToken))
                : await LoadAsync(coin.Symbol, entry, cancellationToken);
            var mvrv = bitcoin ? await store.LoadAsync(MarketIds.Mvrv, cancellationToken) : [];
            return entry.Get(start, closes, mvrv.Count > 0 ? mvrv[^1].Value : null, () => Calculate(coin, start, closes, mvrv));
        }
        finally
        {
            entry.Gate.Release();
        }
    }

    internal static ForecastView? Calculate(ChartCoin coin, DateOnly start, double[] closes, IReadOnlyList<SeriesPoint> mvrv)
    {
        var bitcoin = coin.Symbol == Bitcoin;
        var buy = BuyZones.Calculate(closes, start, mvrv);
        if (PriceOutlook.Calculate(closes, start, buy?.Zones.Select(z => z.To).ToArray(), bitcoin) is not { } outlook) return null;
        if (buy is not null)
        {
            var at = BuyZones.ReachDays.Select(d => PriceOutlook.HorizonDays.ToList().IndexOf(d)).ToArray();
            buy = buy with { Zones = [.. buy.Zones.Select((z, i) => z with { Reached = [.. at.Select(h => closes[^1] <= z.To ? 1 : outlook.Reached[i][h])] })] };
        }

        var waves = ElliottWaves.Open(closes, start);
        var from = Math.Max(0, waves.Select(w => w.Points[0].Day.DayNumber - start.DayNumber - 30).Append(closes.Length - 1 - ShownDays).Min());
        return new ForecastView(coin, start.AddDays(from), closes[from..], bitcoin ? [.. BitcoinCycles.Halvings, BitcoinCycles.NextHalving] : [], start, outlook, waves, buy);
    }

    private async Task<(DateOnly Start, double[] Closes, int Filled)> LoadAsync(string symbol, ForecastCache.Entry entry, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var known = await store.LoadAsync(Prefix + symbol, cancellationToken);
        Exception? failure = null;
        if (now - entry.HistoryAt >= HistoryAge)
            await TryAsync(async () =>
            {
                // Die letzten Tage gelten beim Anbieter als vorläufig.
                await store.SaveAsync(Prefix + symbol, await history.GetAsync(symbol, known.Count > 0 ? known[^1].Day.AddDays(-7) : null, cancellationToken), cancellationToken);
                known = await store.LoadAsync(Prefix + symbol, cancellationToken);
                entry.HistoryAt = now;
            });
        if (now - entry.RecentAt >= RecentAge)
            await TryAsync(async () =>
            {
                var from = known.Count > 0 ? known[^1].Day : new DateOnly(2017, 1, 1);
                var rows = await candles.GetAsync(symbol, Timeframe.Of("1d")!, new(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), cancellationToken);
                entry.Recent = [.. rows.Select(c => new SeriesPoint(DateOnly.FromDateTime(c.At.UtcDateTime), (decimal)c.Close))];
                entry.RecentAt = now;
            });
        // Der gespeicherte Stand ist besser als nichts; sein Tag steht am Schaubild.
        if (known.Count == 0 && entry.Recent.Count == 0 && failure is not null) throw new HttpRequestException("Keine Kursquelle erreichbar.", failure);
        return BitcoinService.Combine(known, entry.Recent);

        async Task TryAsync(Func<Task> load)
        {
            try
            {
                await load();
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                failure = ex;
            }
        }
    }
}
