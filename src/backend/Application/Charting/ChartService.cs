using System.Collections.Concurrent;

namespace KryptoSteuer.Application.Charting;

public sealed record ChartCoin(string Symbol, string Name);

/// <summary>Kerzen spaltenweise, in USDT; die letzte läuft noch. <c>Time</c> ist der Beginn der Kerze in Sekunden seit 1970.</summary>
public sealed record CandleColumns(IReadOnlyList<long> Time, IReadOnlyList<double> Open, IReadOnlyList<double> High, IReadOnlyList<double> Low, IReadOnlyList<double> Close, IReadOnlyList<double> Volume);

public sealed record SwingView(int Index, double Price, bool IsTop, string? Label);
public sealed record TrendView(TrendState State, int Since, double? BreakAt, bool Broken);
public sealed record LevelView(double Price, int Touches, bool IsSupport);
public sealed record PatternView(
    PatternId Id, bool? Up, int Start, int Known, int? Entry, double Trigger, double? Stop, double? Target, PatternState State, int? Exit, IReadOnlyList<IReadOnlyList<ChartPoint>> Outline);
public sealed record ZoneView(bool IsTop, int From, int Signal, int To, double Low, double High, int Score, int? Confirmed, int? Broken);

/// <summary>Kurse in USDT, Stellen beziehen sich auf <see cref="CandleColumns"/>.</summary>
/// <param name="Bottom">Anzeichen für einen Boden, die gerade erfüllt sind.</param>
public sealed record ChartView(
    string Symbol, string Timeframe, DateTimeOffset LoadedAt, CandleColumns Candles, TrendView Trend, IReadOnlyList<SwingView> Swings, IReadOnlyList<LevelView> Levels, IReadOnlyList<PatternView> Patterns,
    IReadOnlyList<ChartSignal> Signals, IReadOnlyList<ZoneView> Zones, IReadOnlyList<TurnSign> Bottom, IReadOnlyList<TurnSign> Top)
{
    public double Price => Candles.Close[^1];
    /// <summary><c>usd</c>, <c>eur</c> oder <c>points</c>.</summary>
    public string Unit { get; init; } = "usd";
    /// <summary>Menge, für die der Preis gilt, z. B. Unze.</summary>
    public string? Per { get; init; }
    /// <summary>Zwischen den Kerzen liegen Pausen, weil nur Handelszeiten zählen.</summary>
    public bool Sessions { get; init; }
    /// <summary>Die letzte Kerze läuft noch und ist nicht ausgewertet.</summary>
    public bool Running { get; init; } = true;
}

/// <summary>Kurzfassung einer Zeitebene für die Prognose: nur, was gerade gilt.</summary>
/// <param name="Patterns">Muster in Bildung, laufende Ausbrüche und Kerzensignale der letzten Kerzen.</param>
public sealed record ChartSummary(
    string Timeframe, double Price, TrendView Trend, IReadOnlyList<TurnSign> Bottom, IReadOnlyList<TurnSign> Top, ZoneView? BottomZone, ZoneView? TopZone, IReadOnlyList<PatternView> Patterns, IReadOnlyList<ChartSignal> Signals,
    double? Support, double? Resistance);

/// <summary>Zuletzt geladene Kerzen samt Auswertung, damit nicht jeder Aufruf die Börse fragt.</summary>
public sealed class ChartCache
{
    internal ConcurrentDictionary<(ChartKind Kind, string Id, string Timeframe), ChartView> Views { get; } = new();
    internal ConcurrentDictionary<(ChartKind Kind, string Id, string Timeframe), SingleRun> Runs { get; } = new();
}

/// <summary>Chartanalyse je Coin und Zeitebene. Reine Anzeige, keine Empfehlung; geht nie in die Steuer ein.</summary>
public sealed class ChartService(ICandleSource source, ChartCache cache, TimeProvider clock)
{
    public const int Shown = 1000;
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(45);
    /// <summary>So lange wartet eine Seite auf neue Kerzen, wenn es schon einen Stand gibt.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(400);
    /// <summary>Ohne jeden Stand gibt es nichts zu zeigen; dann wartet sie länger und meldet danach eine Störung. Der Abruf läuft weiter, der nächste Versuch hat die Kerzen.</summary>
    internal static readonly TimeSpan FirstPatience = TimeSpan.FromSeconds(6);

    internal static async Task FirstAsync(Task run, CancellationToken cancellationToken)
    {
        if (!await SingleRun.WithinAsync(run, FirstPatience, cancellationToken)) throw new HttpRequestException("Die Quelle hat noch nicht geantwortet.");
    }


    /// <summary>Feste Auswahl. Die ersten zehn sind die Coins der Rückrechnung.</summary>
    public static readonly IReadOnlyList<ChartCoin> Coins =
    [
        new("BTC", "Bitcoin"), new("ETH", "Ethereum"), new("SOL", "Solana"), new("XRP", "XRP"), new("BNB", "BNB"), new("DOGE", "Dogecoin"), new("ADA", "Cardano"), new("LINK", "Chainlink"), new("AVAX", "Avalanche"), new("LTC", "Litecoin"),
        new("DOT", "Polkadot"), new("SUI", "Sui"), new("TRX", "Tron"), new("XLM", "Stellar"), new("BCH", "Bitcoin Cash"), new("HBAR", "Hedera"), new("NEAR", "NEAR"), new("UNI", "Uniswap"), new("AAVE", "Aave"), new("SHIB", "Shiba Inu"), new("PEPE", "Pepe"),
    ];

    /// <summary><c>null</c>, wenn es Coin oder Zeitebene nicht gibt oder zu wenige Kerzen vorliegen.</summary>
    /// <exception cref="HttpRequestException">Börse nicht erreichbar und nichts zwischengespeichert.</exception>
    public async Task<ChartView?> GetAsync(string symbol, string timeframe, CancellationToken cancellationToken)
    {
        if (Coins.FirstOrDefault(c => c.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)) is not { } coin || Timeframe.Of(timeframe) is not { } frame) return null;
        var key = (ChartKind.Coins, coin.Symbol, frame.Id);
        var known = cache.Views.GetValueOrDefault(key);
        if (known is not null && clock.GetUtcNow() - known.LoadedAt < MaxAge) return known;
        try
        {
            var run = cache.Runs.GetOrAdd(key, _ => new()).Start(async () =>
            {
                var now = clock.GetUtcNow();
                var candles = await source.GetAsync(coin.Symbol, frame, now - frame.Length * (Shown - 1), CancellationToken.None);
                if (View(coin.Symbol, frame, candles, now) is { } view) cache.Views[key] = view;
            });
            if (known is null) await FirstAsync(run, cancellationToken);
            else await SingleRun.WithinAsync(run, Patience, cancellationToken);
            return cache.Views.GetValueOrDefault(key);
        }
        catch (Exception ex) when (known is not null && !cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
        {
            // Der letzte Stand ist besser als nichts; sein Zeitpunkt steht dabei.
            return known;
        }
    }

    public async Task<IReadOnlyList<ChartSummary>> SummaryAsync(string symbol, CancellationToken cancellationToken)
    {
        var views = await Task.WhenAll(Timeframe.All.Select(t => GetAsync(symbol, t.Id, cancellationToken)));
        return [.. views.OfType<ChartView>().Select(Summarize)];
    }

    /// <summary>Muster gelten erst mit dem Schluss einer Kerze, deshalb bleibt die laufende außen vor.</summary>
    internal static IReadOnlyList<Candle> Closed(Timeframe timeframe, IReadOnlyList<Candle> candles, DateTimeOffset now) =>
        candles.Count > 0 && candles[^1].At + timeframe.Length > now ? [.. candles.Take(candles.Count - 1)] : candles;

    internal static ChartView? View(string symbol, Timeframe timeframe, IReadOnlyList<Candle> candles, DateTimeOffset now)
    {
        var closed = Closed(timeframe, candles, now);
        if (ChartAnalysis.Analyze(closed) is not { } f) return null;
        double[] Column(Func<Candle, double> of) => [.. candles.Select(of)];
        var last = closed.Count - 1;
        var close = f.Series.Close[^1];
        return new(symbol, timeframe.Id, now, new([.. candles.Select(c => c.At.ToUnixTimeSeconds())], Column(c => c.Open), Column(c => c.High), Column(c => c.Low), Column(c => c.Close), Column(c => c.Volume)),
            new(f.Trend.State, f.Trend.Since, Usd(f.Trend.BreakAt), f.Trend.Broken),
            [.. f.Swings.Select((p, k) => new SwingView(p.Index, Usd(p.Price), p.IsTop, Structure.Label(f.Swings, k)))],
            // Nur Linien in Reichweite: Weiter entfernte sagen gerade nichts.
            [.. f.Levels.Where(l => l.Touches >= 3).OrderBy(l => Math.Abs(l.Price - close)).Take(8).Select(l => new LevelView(Usd(l.Price), l.Touches, l.Price < close)).OrderByDescending(l => l.Price)],
            [.. f.Patterns.Select(p => new PatternView(p.Id, p.Up, p.Start, p.Known, p.Entry, Usd(p.Trigger), Usd(p.Stop), Usd(p.Target), p.State, p.Exit, [.. p.Outline.Select(line => line.Select(o => o with { Price = Usd(o.Price) }).ToArray())]))],
            f.Signals,
            [.. f.Zones.Select(z => new ZoneView(z.IsTop, Math.Max(0, z.Signal - 3), z.Signal, Math.Min(last, z.Last), Usd(z.Low), Usd(z.High), z.Score, z.Confirmed, z.Broken))],
            f.Bottom.Signs, f.Top.Signs) { Running = closed.Count < candles.Count };
    }

    internal static ChartSummary Summarize(ChartView v)
    {
        var last = v.Candles.Close.Count - 1;
        ZoneView? Zone(bool isTop) => v.Zones.LastOrDefault(z => z.IsTop == isTop && z.Broken is null && last - z.To <= 30);
        return new(v.Timeframe, v.Price, v.Trend, v.Bottom, v.Top, Zone(false), Zone(true),
            [.. v.Patterns.Where(p => p.State is PatternState.Forming or PatternState.Active).OrderByDescending(p => p.Entry ?? p.Known).DistinctBy(p => (p.Id, p.Up)).Take(6)],
            [.. v.Signals.Where(s => s.Up is not null && last - s.At <= 3)],
            v.Levels.Where(l => l.Price < v.Price).Select(l => (double?)l.Price).Max(), v.Levels.Where(l => l.Price > v.Price).Select(l => (double?)l.Price).Min());
    }

    private static double Usd(double log) => Math.Exp(log);
    private static double? Usd(double? log) => log is { } v ? Math.Exp(v) : null;
}
