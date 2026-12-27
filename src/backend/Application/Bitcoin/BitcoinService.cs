using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Wann welche Quelle zuletzt gefragt wurde, samt Fehler und Kurzzeitwerten. Ein Abruf zur Zeit.</summary>
public sealed class BitcoinRefreshState
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, (DateTimeOffset At, string? Error)> _checked = [];

    /// <summary>Eigene Sperre für den Kurs, damit er weiterläuft, während lange Reihen laden.</summary>
    internal SemaphoreSlim PriceGate { get; } = new(1, 1);

    public BitcoinPrice? Price { get; internal set; }
    internal (DateTimeOffset At, LiquidationView? View)? Liquidations { get; set; }

    public async Task RunAsync(Func<BitcoinRefreshState, Task> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await action(this);
        }
        finally
        {
            _gate.Release();
        }
    }

    public (DateTimeOffset At, string? Error)? Of(string id)
    {
        lock (_checked) return _checked.TryGetValue(id, out var v) ? v : null;
    }

    internal void Set(string id, DateTimeOffset at, string? error)
    {
        lock (_checked) _checked[id] = (at, error);
    }

    public void Remove(string id)
    {
        lock (_checked) _checked.Remove(id);
    }

    public void Forget()
    {
        lock (_checked) _checked.Clear();
        Liquidations = null;
    }
}

/// <summary>Bitcoin-Bereich: hält die Tagesreihen aktuell und rechnet daraus die Kennzahlen. Nur Anzeige, nichts davon geht in die Steuer ein.</summary>
public sealed class BitcoinService(
    IEnumerable<IMarketSeriesSource> sources, IBitcoinTicker ticker, IOpenInterestSource openInterest, IMarketSeriesStore store,
    BitcoinRefreshState state, TimeProvider clock, ILogger<BitcoinService> logger)
{
    private const string TickerId = "ticker";
    private static readonly TimeSpan TickerAge = TimeSpan.FromSeconds(1.5);
    /// <summary>Ältere Bilanzen der Notenbank liegen vor dem ersten Bitcoin-Kurs.</summary>
    private static readonly DateOnly FirstBalance = new(2010, 1, 1);
    private static readonly TimeSpan LiquidationAge = TimeSpan.FromMinutes(15);

    /// <summary>Nach einem Fehler wird schneller erneut gefragt als nach einem Erfolg.</summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    /// <summary>Holt fällige Daten nach und gibt den neuen Stand zurück. Eine gestörte Quelle hält die anderen nicht auf.</summary>
    public async Task<BitcoinView> RefreshAsync(CancellationToken cancellationToken)
    {
        await state.RunAsync(async _ =>
        {
            var due = new List<(IMarketSeriesSource Source, DateOnly? Last)>();
            foreach (var source in sources)
                if (IsDue(source.Series, source.MaxAge)) due.Add((source, await store.LastDayAsync(source.Series, cancellationToken)));
            var price = GetPriceAsync(cancellationToken);
            // Abrufen gleichzeitig, speichern nacheinander (ein Datenbankkontext).
            var fetched = await Task.WhenAll(due.Select(async d => (d.Source, Points: await TryAsync(d.Source.Series, () => d.Source.FetchAsync(d.Last, cancellationToken), cancellationToken))));
            foreach (var (source, points) in fetched)
                if (points is { Count: > 0 }) await store.SaveAsync(source.Series, points, cancellationToken);
            await price;
        }, cancellationToken);
        return await GetAsync(cancellationToken);
    }

    /// <summary>Aktueller Kurs, höchstens alle anderthalb Sekunden neu geholt; bei einer Störung der letzte bekannte mit seinem Zeitpunkt.</summary>
    public async Task<BitcoinPrice?> GetPriceAsync(CancellationToken cancellationToken)
    {
        await state.PriceGate.WaitAsync(cancellationToken);
        try
        {
            if (IsDue(TickerId, TickerAge) && await TryAsync(TickerId, () => ticker.GetAsync(cancellationToken), cancellationToken) is { } price) state.Price = price;
            return state.Price;
        }
        finally
        {
            state.PriceGate.Release();
        }
    }

    public async Task<BitcoinView> GetAsync(CancellationToken cancellationToken)
    {
        var history = await store.LoadAsync(MarketSeries.History, cancellationToken);
        var recent = await store.LoadAsync(MarketSeries.Recent, cancellationToken);
        var (start, closes, filled) = Combine(history, recent);
        var fear = await store.LoadAsync(MarketSeries.FearGreed, cancellationToken);
        var fed = Changes(await store.LoadAsync(MarketSeries.FedRate, cancellationToken));

        var balance = (await store.LoadAsync(MarketSeries.FedBalance, cancellationToken)).Where(p => p.Day >= FirstBalance).ToArray();
        var balanced = Aligned(await store.LoadAsync(MarketSeries.Balanced, cancellationToken), start, closes.Length);
        var terminal = Aligned(await store.LoadAsync(MarketSeries.Terminal, cancellationToken), start, closes.Length);

        var year2 = BitcoinIndicators.Sma(closes, 730);
        var year2x5 = Times(year2, 5);
        var pi111 = BitcoinIndicators.Sma(closes, 111);
        var pi350 = Times(BitcoinIndicators.Sma(closes, 350), 2);
        var lines = new BitcoinLines(
            Rounded(BitcoinIndicators.Sma(closes, 50)), Rounded(BitcoinIndicators.Sma(closes, 200)), Rounded(BitcoinIndicators.Sma(closes, 1400)),
            Rounded(BitcoinIndicators.Sma(closes, 140)), Rounded(BitcoinIndicators.Ema(closes, 147)), Rounded(year2), Rounded(year2x5), Rounded(pi111), Rounded(pi350),
            Rounded(BitcoinIndicators.Strength(closes)), Rounded(balanced), Rounded(terminal));
        var rainbow = BitcoinIndicators.FitRainbow(closes, start);
        var position = rainbow is not null ? rainbow.PositionOf(closes[^1], start.AddDays(closes.Length - 1)) : (double?)null;
        var extremes = BitcoinCycles.Extremes(closes, start);

        return new BitcoinView(
            closes.Length > 0 ? start : null, closes, filled, state.Price, lines, rainbow, position, extremes, BitcoinCycles.Halvings, BitcoinCycles.Theory(extremes),
            BitcoinIndicators.CrossesAbove(pi111, pi350).Select(i => start.AddDays(i)).ToArray(), fear, fed, balance,
            Gauge(position, closes.Length > 0 ? closes[^1] : null, year2.LastOrDefault(), fear.Count > 0 ? (double)fear[^1].Value : null),
            sources.Select(s => new SourceStatus(s.Series, s.Provider, s.Website, state.Of(s.Series)?.At, state.Of(s.Series)?.Error)).ToArray());
    }

    /// <summary>Schätzung der Liquidationsbereiche; <c>null</c>, wenn die Quelle zu wenig liefert.</summary>
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar.</exception>
    public async Task<LiquidationView?> GetLiquidationsAsync(CancellationToken cancellationToken)
    {
        LiquidationView? view = null;
        await state.RunAsync(async s =>
        {
            if (s.Liquidations is { } cached && clock.GetUtcNow() - cached.At < LiquidationAge)
            {
                view = cached.View;
                return;
            }

            var hours = await openInterest.GetAsync(cancellationToken);
            view = LiquidationEstimate.Calculate(hours);
            var (_, closes, _) = Combine(await store.LoadAsync(MarketSeries.History, cancellationToken), await store.LoadAsync(MarketSeries.Recent, cancellationToken));
            if (view is not null && LiquidationTargets.PhaseOf(closes) is { } phase) view = view with { Phase = phase, Targets = LiquidationTargets.Calculate(view, hours, phase) };
            s.Liquidations = (clock.GetUtcNow(), view);
        }, cancellationToken);
        return view;
    }

    private bool IsDue(string id, TimeSpan maxAge) =>
        state.Of(id) is not { } last || clock.GetUtcNow() - last.At >= (last.Error is null || maxAge < RetryAfter ? maxAge : RetryAfter);

    private async Task<T?> TryAsync<T>(string id, Func<Task<T>> fetch, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var result = await fetch();
            state.Set(id, clock.GetUtcNow(), null);
            return result;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
            && ex is HttpRequestException or TaskCanceledException or JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Bitcoin-Daten {Quelle} nicht geladen", id);
            state.Set(id, clock.GetUtcNow(), ex is HttpRequestException or TaskCanceledException ? "Nicht erreichbar" : "Antwort nicht lesbar");
            return null;
        }
    }

    /// <summary>Historie, danach die Tage der Börse; Lücken übernehmen den Vortag und werden gezählt.</summary>
    internal static (DateOnly Start, double[] Closes, int Filled) Combine(IReadOnlyList<SeriesPoint> history, IReadOnlyList<SeriesPoint> recent)
    {
        var end = history.Count > 0 ? history[^1].Day : DateOnly.MinValue;
        var points = history.Concat(recent.Where(p => p.Day > end)).Where(p => p.Value > 0).ToArray();
        if (points.Length == 0) return (DateOnly.MinValue, [], 0);
        var closes = new List<double>(points[^1].Day.DayNumber - points[0].Day.DayNumber + 1);
        foreach (var p in points)
        {
            while (closes.Count < p.Day.DayNumber - points[0].Day.DayNumber) closes.Add(closes[^1]);
            closes.Add((double)p.Value);
        }

        return (points[0].Day, closes.ToArray(), closes.Count - points.Length);
    }

    /// <summary>Werte je Kurstag; an Tagen ohne Wert bleibt die Stelle leer.</summary>
    private static double?[] Aligned(IReadOnlyList<SeriesPoint> points, DateOnly start, int count)
    {
        var values = new double?[count];
        foreach (var p in points)
            if (p.Day.DayNumber - start.DayNumber is >= 0 and var i && i < count && p.Value > 0) values[i] = (double)p.Value;
        return values;
    }

    /// <summary>Nur Tage mit neuem Wert, dazu der letzte Stand.</summary>
    private static SeriesPoint[] Changes(IReadOnlyList<SeriesPoint> points) =>
        points.Where((p, i) => i == 0 || p.Value != points[i - 1].Value || i == points.Count - 1).ToArray();

    private static CycleGauge? Gauge(double? rainbow, double? close, double? year2, double? fear)
    {
        double? band = rainbow * 100;
        double? twoYear = close is { } c && year2 is { } m ? Math.Clamp(Math.Log(c / m) / Math.Log(5), 0, 1) * 100 : null;
        var parts = new[] { band, twoYear, fear }.OfType<double>().ToArray();
        return parts.Length == 0 ? null : new CycleGauge(parts.Average(), band, twoYear, fear);
    }

    private static double?[] Times(double?[] values, double factor) => values.Select(v => v * factor).ToArray();

    /// <summary>Fünf gültige Stellen genügen für ein Schaubild und halten die Antwort klein.</summary>
    private static double?[] Rounded(double?[] values) =>
        values.Select(v => v is { } x && x != 0 ? Math.Round(x, Math.Clamp(4 - (int)Math.Floor(Math.Log10(Math.Abs(x))), 0, 15)) : v).ToArray();
}
