using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Wann welche Quelle zuletzt gefragt wurde, samt Fehler, Kurzzeitwerten und zuletzt berechneter Ansicht.</summary>
public sealed class BitcoinRefreshState
{
    private readonly Dictionary<string, (DateTimeOffset At, string? Error)> _checked = [];

    /// <summary>Eigene Sperre für den Kurs, damit er weiterläuft, während lange Reihen laden.</summary>
    internal SingleRun PriceRun { get; } = new();
    internal SemaphoreSlim LiquidationGate { get; } = new(1, 1);

    public BitcoinPrice? Price { get; internal set; }
    internal (DateTimeOffset At, LiquidationView? View)? Liquidations { get; set; }

    private readonly Lock _viewLock = new();
    private BitcoinView? _view;
    private int _version;

    /// <summary>Zuletzt berechnete Ansicht; sie gilt, bis neue Werte gespeichert sind.</summary>
    internal (BitcoinView? View, int Version) Known
    {
        get { lock (_viewLock) return (_view, _version); }
    }

    /// <param name="version">Stand beim Beginn der Berechnung; kamen währenddessen neue Werte, wird die Ansicht nicht behalten.</param>
    internal void Keep(BitcoinView view, int version)
    {
        lock (_viewLock)
            if (version == _version) _view = view;
    }

    internal void Touch()
    {
        lock (_viewLock) (_view, _version) = (null, _version + 1);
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

/// <summary>Lädt fällige Reihen im Hintergrund, damit keine Seite auf eine langsame Quelle wartet. Es läuft immer nur ein Abruf.</summary>
public sealed class BitcoinRefresher(IServiceScopeFactory scopes, ILogger<BitcoinRefresher> logger)
{
    private readonly SingleRun _run = new();

    public bool Running => _run.Running;

    public Task Start() => _run.Start(async () =>
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<BitcoinService>().LoadAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Bitcoin-Daten nicht geladen");
        }
    });
}

/// <summary>Bitcoin-Bereich: hält die Tagesreihen aktuell und rechnet daraus die Kennzahlen. Nur Anzeige, nichts davon geht in die Steuer ein.</summary>
public sealed class BitcoinService(
    IEnumerable<IMarketSeriesSource> sources, IBitcoinTicker ticker, IOpenInterestSource openInterest, IMarketSeriesStore store,
    BitcoinRefreshState state, BitcoinRefresher refresher, TimeProvider clock, ILogger<BitcoinService> logger)
{
    /// <summary>So lange wartet eine Seite höchstens auf neue Werte, bevor sie den bisherigen Stand zeigt.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(300);

    private const string TickerId = "ticker";
    /// <summary>So lange wartet eine Seite auf den Kurs; ein langsamer kommt mit der nächsten Frage.</summary>
    private static readonly TimeSpan PricePatience = TimeSpan.FromMilliseconds(400), FirstPricePatience = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan TickerAge = TimeSpan.FromSeconds(1.5);
    /// <summary>Ältere Bilanzen der Notenbank liegen vor dem ersten Bitcoin-Kurs.</summary>
    private static readonly DateOnly FirstBalance = new(2010, 1, 1);
    private static readonly TimeSpan LiquidationAge = TimeSpan.FromMinutes(15);

    /// <summary>Nach einem Fehler wird schneller erneut gefragt als nach einem Erfolg.</summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    /// <summary>Stößt fällige Abrufe an und liefert den Stand. Antworten alle Quellen schnell, ist es schon der neue, sonst läuft der Abruf weiter (<see cref="BitcoinView.Refreshing"/>).</summary>
    /// <param name="again">Gestörte Quellen sofort neu fragen, statt ihre Pause abzuwarten.</param>
    public async Task<BitcoinView> RefreshAsync(CancellationToken cancellationToken, bool again = false)
    {
        if (again) foreach (var s in sources.Where(s => state.Of(s.Series)?.Error is not null)) state.Remove(s.Series);
        await SingleRun.WithinAsync(refresher.Start(), Patience, cancellationToken);
        return await GetAsync(cancellationToken);
    }

    /// <summary>Holt fällige Daten nach und speichert jede Antwort sofort. Eine gestörte Quelle hält die anderen nicht auf.</summary>
    internal async Task LoadAsync(CancellationToken cancellationToken)
    {
        var due = new List<(IMarketSeriesSource Source, DateOnly? Last)>();
        foreach (var source in sources)
            if (IsDue(source.Series, source.MaxAge)) due.Add((source, await store.LastDayAsync(source.Series, cancellationToken)));
        var price = GetPriceAsync(cancellationToken);
        // Abrufen gleichzeitig, speichern nacheinander (ein Datenbankkontext).
        var open = due.Select(async d => (d.Source, Points: await TryAsync(d.Source.Series, () => d.Source.FetchAsync(d.Last, cancellationToken), cancellationToken))).ToList();
        await foreach (var done in Task.WhenEach(open).WithCancellation(cancellationToken))
            if (await done is (var source, { Count: > 0 } points))
            {
                if (await store.SaveAsync(source.Series, points, cancellationToken)) state.Touch();
            }

        await price;
    }

    /// <summary>Aktueller Kurs, höchstens alle anderthalb Sekunden neu geholt; bei einer Störung der letzte bekannte mit seinem Zeitpunkt.</summary>
    public async Task<BitcoinPrice?> GetPriceAsync(CancellationToken cancellationToken)
    {
        if (IsDue(TickerId, TickerAge))
            await SingleRun.WithinAsync(state.PriceRun.Start(async () =>
            {
                if (IsDue(TickerId, TickerAge) && await TryAsync(TickerId, () => ticker.GetAsync(CancellationToken.None), CancellationToken.None) is { } price) state.Price = price;
            }), state.Price is null ? FirstPricePatience : PricePatience, cancellationToken);
        return state.Price;
    }

    /// <summary>Bisheriger Stand; Kurs, Quellen und laufender Abruf sind immer aktuell.</summary>
    public async Task<BitcoinView> GetAsync(CancellationToken cancellationToken)
    {
        // Endet der Abruf, während hier gerechnet wird, fehlen der Ansicht noch Werte; dann soll die Seite erneut fragen.
        var running = refresher.Running;
        var (view, version) = state.Known;
        if (view is null)
        {
            view = await CalculateAsync(cancellationToken);
            if (view.Start is not null) state.Keep(view, version);
        }

        return view with
        {
            Price = state.Price, Refreshing = running || refresher.Running,
            Sources = [.. sources.Select(s => new SourceStatus(s.Series, s.Provider, s.Website, state.Of(s.Series)?.At, state.Of(s.Series)?.Error, Outdated: state.Of(s.Series)?.Error is not null))],
        };
    }

    private async Task<BitcoinView> CalculateAsync(CancellationToken cancellationToken)
    {
        await store.PreloadAsync([MarketSeries.History, MarketSeries.Recent, MarketSeries.FearGreed, MarketSeries.FedRate, MarketSeries.FedBalance, MarketSeries.Balanced, MarketSeries.Terminal], cancellationToken);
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
            closes.Length > 0 ? start : null, closes, filled, null, lines, rainbow, position, extremes, BitcoinCycles.Halvings, BitcoinCycles.Theory(extremes),
            BitcoinIndicators.CrossesAbove(pi111, pi350).Select(i => start.AddDays(i)).ToArray(), fear, fed, balance,
            Gauge(position, closes.Length > 0 ? closes[^1] : null, year2.LastOrDefault(), fear.Count > 0 ? (double)fear[^1].Value : null), []);
    }

    /// <summary>Schätzung der Liquidationsbereiche; <c>null</c>, wenn die Quelle zu wenig liefert.</summary>
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar.</exception>
    public async Task<LiquidationView?> GetLiquidationsAsync(CancellationToken cancellationToken)
    {
        await state.LiquidationGate.WaitAsync(cancellationToken);
        try
        {
            if (state.Liquidations is { } cached && clock.GetUtcNow() - cached.At < LiquidationAge) return cached.View;
            var hours = await openInterest.GetAsync(cancellationToken);
            var view = LiquidationEstimate.Calculate(hours);
            var (_, closes, _) = Combine(await store.LoadAsync(MarketSeries.History, cancellationToken), await store.LoadAsync(MarketSeries.Recent, cancellationToken));
            if (view is not null && LiquidationTargets.PhaseOf(closes) is { } phase) view = view with { Phase = phase, Targets = LiquidationTargets.Calculate(view, hours, phase) };
            state.Liquidations = (clock.GetUtcNow(), view);
            return view;
        }
        finally
        {
            state.LiquidationGate.Release();
        }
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
            state.Set(id, clock.GetUtcNow(), Market.SourceErrors.Of(ex));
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
