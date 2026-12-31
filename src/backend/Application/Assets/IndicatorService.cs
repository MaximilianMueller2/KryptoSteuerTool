using System.Globalization;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Assets;

/// <param name="Active">Signale, die beim letzten Kurs bestehen.</param>
/// <param name="Note">Was dahintersteckt; auch danach lässt sich suchen.</param>
public sealed record BoardAsset(string Id, string Name, string Note, string Group, bool Monthly, DateOnly Day, IReadOnlyList<string> Active);

/// <summary>Alle Werte einer Klasse und das Zeugnis ihrer Signale.</summary>
/// <param name="Records">Aus Tageskursen.</param>
/// <param name="MonthRecords">Aus Monatswerten; leer, wenn es keine gibt.</param>
/// <param name="Missing">Namen der Werte, zu denen noch Kurse fehlen.</param>
public sealed record IndicatorBoard(AssetClass Class, string Currency, IReadOnlyList<BoardAsset> Assets, IReadOnlyList<SignalRecord> Records, IReadOnlyList<SignalRecord> MonthRecords, IReadOnlyList<string> Missing);

/// <summary>Alle Indikatoren eines Werts samt Verlauf.</summary>
/// <param name="Unit">Einheit des Kurses; <c>null</c>, wenn er nur ein Index ist (heute = 100, mit Ausschüttungen).</param>
/// <param name="Start">Tag 0 der Reihen.</param>
/// <param name="Lines">Je Indikator so viele Werte wie <paramref name="Days"/>.</param>
/// <param name="Compared">Womit die relative Stärke vergleicht.</param>
public sealed record IndicatorView(
    string Id, string Name, string Note, bool Monthly, string Currency, string? Unit, DateOnly Start, IReadOnlyList<int> Days, IReadOnlyList<double> Closes,
    IReadOnlyDictionary<string, IReadOnlyList<double?>> Lines, IReadOnlyList<string> Active, IReadOnlyList<MonthReturn> Months, string? Compared);

/// <summary>Hält die Rechnung je Klasse, bis neue Kurse da sind.</summary>
public sealed class IndicatorCache
{
    /// <param name="Whole">Der ganze Markt zum Vergleich.</param>
    internal sealed record Entry(Asset Asset, DateOnly Day, IReadOnlyList<SeriesPoint> Points, IReadOnlyList<SeriesPoint>? Whole, IReadOnlyList<string> Active)
    {
        /// <summary>Rechnet jedes Mal neu: ein Wert braucht wenige Millisekunden, die Linien aller Werte lägen sonst mit über 60 MB im Speicher.</summary>
        public TrendLines Lines() => TrendIndicators.Calculate(Points, Asset.Monthly, Whole)!;
    }

    /// <param name="Current">Gelten die gelesenen Kurse noch unverändert?</param>
    internal sealed record Result(Func<bool> Current, DateTimeOffset At, string Currency, IReadOnlyList<Entry> Entries, IndicatorBoard Board);

    internal Dictionary<AssetClass, Result> Known { get; } = [];
    internal SemaphoreSlim Gate { get; } = new(1, 1);
}

/// <summary>Trend-Indikatoren für alle Coins, Aktienmärkte und Rohstoffe. Rechnet nur mit gespeicherten Kursen und wartet nie auf eine fremde Quelle.</summary>
public sealed class IndicatorService(IMarketSeriesStore store, IndicatorCache cache, TimeProvider clock)
{
    /// <summary>Der laufende Tag von Bitcoin ändert sich alle halbe Minute; so lange gilt die Rechnung der Coins trotzdem.</summary>
    private static readonly TimeSpan Age = TimeSpan.FromMinutes(10);

    /// <summary>Beim ersten Start kommen die Kurse nach und nach.</summary>
    private static readonly TimeSpan AgeWithGaps = TimeSpan.FromSeconds(20);

    /// <summary>Coins, für die die App lange Kursreihen pflegt.</summary>
    public static readonly IReadOnlyList<Asset> Coins =
        [.. ForecastService.Coins.Select(c => new Asset(c.Symbol.ToLowerInvariant(), c.Name, c.Symbol, AssetClass.Crypto, "", ForecastService.Prefix + c.Symbol, 0))];

    private static IReadOnlyList<Asset> Of(AssetClass kind) => kind == AssetClass.Crypto ? Coins : [.. AssetCatalog.All.Where(a => a.Class == kind)];

    /// <summary>Teilt die Geschichte in zwei Zeiträume mit je mehreren Auf- und Abschwüngen; bei Coins reicht sie nicht so weit zurück.</summary>
    internal static int SplitOf(AssetClass kind) => kind == AssetClass.Crypto ? 2021 : 2011;

    public async Task<IndicatorBoard> GetBoardAsync(AssetClass kind, CancellationToken cancellationToken) => (await ResultAsync(kind, cancellationToken)).Board;

    /// <returns><c>null</c>, wenn die App den Wert nicht kennt oder noch keine Kurse hat.</returns>
    public async Task<IndicatorView?> GetAsync(AssetClass kind, string id, CancellationToken cancellationToken)
    {
        var result = await ResultAsync(kind, cancellationToken);
        if (result.Entries.FirstOrDefault(e => e.Asset.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) is not { } entry) return null;
        var (asset, lines) = (entry.Asset, entry.Lines());
        var index = kind != AssetClass.Crypto && AssetPoints.IsIndex(asset);
        var factor = index ? 100 / lines.Closes[^1] : (double)(asset.Factor ?? 1);
        var start = lines.Days[0];
        string[] prices = [TrendIndicators.Ma50, TrendIndicators.Ma200, TrendIndicators.Week200, TrendIndicators.Month10, TrendIndicators.BandUpper, TrendIndicators.BandLower];
        return new(
            asset.Id, asset.Name, asset.Note, asset.Monthly, result.Currency, index ? null : asset.Unit ?? "", start, [.. lines.Days.Select(d => d.DayNumber - start.DayNumber)], [.. lines.Closes.Select(c => Short(c * factor))],
            lines.Values.ToDictionary(v => v.Key, v => (IReadOnlyList<double?>)[.. v.Value.Select(x => x is { } y ? Short(prices.Contains(v.Key) ? y * factor : y) : (double?)null)]),
            entry.Active, MonthlyReturns.Calculate(entry.Points, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)), lines.Values.ContainsKey(TrendIndicators.Relative) ? WholeOf(kind).Name : null);
    }

    /// <summary>Kurse und Trend-Indikatoren aller Werte einer Klasse, für die Fach-Indikatoren.</summary>
    internal async Task<IReadOnlyList<IndicatorCache.Entry>> EntriesAsync(AssetClass kind, CancellationToken cancellationToken)
    {
        // Kommt das Ergebnis aus dem Speicher, hat diese Instanz nichts gelesen; der Aufrufer soll trotzdem merken, wenn sich diese Kurse ändern (Unchanged).
        foreach (var id in Of(kind).Select(a => a.Series).Append(MarketIds.UsdPerEur)) await store.LoadAsync(id, cancellationToken);
        return (await ResultAsync(kind, cancellationToken)).Entries;
    }

    internal static Asset WholeOf(AssetClass kind) => kind switch { AssetClass.Crypto => Coins[0], AssetClass.Stocks => AssetCatalog.World, _ => AssetCatalog.Goods };

    private async Task<IndicatorCache.Result> ResultAsync(AssetClass kind, CancellationToken cancellationToken)
    {
        await cache.Gate.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow();
            if (cache.Known.TryGetValue(kind, out var known) && (known.Current() || kind == AssetClass.Crypto && now - known.At < (known.Board.Missing.Count > 0 ? AgeWithGaps : Age))) return known;
            return cache.Known[kind] = await CalculateAsync(kind, now, cancellationToken);
        }
        finally
        {
            cache.Gate.Release();
        }
    }

    private async Task<IndicatorCache.Result> CalculateAsync(AssetClass kind, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var whole = WholeOf(kind);
        var (series, currency) = kind == AssetClass.Crypto ? (await CoinsAsync(cancellationToken), "USD") : await AssetPoints.LoadAsync(store, Of(kind), cancellationToken);
        var signals = new Dictionary<bool, IReadOnlyList<TrendSignal>> { [false] = SignalRecords.Of(kind, false), [true] = SignalRecords.Of(kind, true) };
        var entries = new List<IndicatorCache.Entry>();
        var all = new List<(Asset Asset, TrendLines Lines)>();
        foreach (var asset in Of(kind))
        {
            var beside = asset == whole || asset.Monthly ? null : series[whole.Id];
            if (TrendIndicators.Calculate(series[asset.Id], asset.Monthly, beside) is not { } lines) continue;
            all.Add((asset, lines));
            entries.Add(new(asset, lines.Days[^1], series[asset.Id], beside, [.. signals[asset.Monthly].Where(s => s.Active(lines, lines.Days.Count - 1) is true).Select(s => s.Id)]));
        }

        // Der ganze Markt ist nur die Summe der übrigen und zählt im Zeugnis nicht als eigener Fall.
        IReadOnlyList<SignalRecord> Records(bool monthly) => all.Where(e => e.Asset.Monthly == monthly && (kind == AssetClass.Crypto || e.Asset != whole && !e.Asset.Extra)).Select(e => e.Lines).ToArray() is { Length: > 0 } markets
            ? SignalRecords.Calculate(signals[monthly], markets, SplitOf(kind)) : [];
        return new(store.Unchanged(kind == AssetClass.Crypto ? [MarketSeries.History, MarketSeries.Recent, .. Coins.Select(c => c.Series)] : [MarketIds.UsdPerEur, .. Of(kind).Select(a => a.Series)]), now, currency, entries, new(
            kind, currency, [.. entries.Select(e => new BoardAsset(e.Asset.Id, e.Asset.Name, e.Asset.Note, e.Asset.Group, e.Asset.Monthly, e.Day, e.Active))], Records(false), Records(true),
            [.. Of(kind).Where(a => entries.All(e => e.Asset != a)).Select(a => a.Name)]));
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> CoinsAsync(CancellationToken cancellationToken)
    {
        var series = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        await store.PreloadAsync([MarketSeries.History, MarketSeries.Recent, .. Coins.Select(c => c.Series)], cancellationToken);
        foreach (var coin in Coins)
            series[coin.Id] = coin == Coins[0]
                ? BitcoinPoints(await store.LoadAsync(MarketSeries.History, cancellationToken), await store.LoadAsync(MarketSeries.Recent, cancellationToken))
                : await store.LoadAsync(coin.Series, cancellationToken);
        return series;
    }

    private static IReadOnlyList<SeriesPoint> BitcoinPoints(IReadOnlyList<SeriesPoint> history, IReadOnlyList<SeriesPoint> recent)
    {
        var (start, closes, _) = BitcoinService.Combine(history, recent);
        return [.. closes.Select((c, i) => new SeriesPoint(start.AddDays(i), (decimal)c))];
    }

    private static double Short(double value) => double.Parse(value.ToString("G5", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
