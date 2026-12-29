using System.Text.Json;
using System.Xml;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Risk;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Market;

/// <summary>Hält fest, wann welche Quelle zuletzt gefragt wurde, dazu Schlagzeilen, Unternehmensliste und die zuletzt berechnete Ansicht.</summary>
public sealed class MarketState
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, (DateTimeOffset At, string? Error)> _checked = [];
    private MarketView? _view;
    private DateTimeOffset _viewAt;
    private int _version;

    public IReadOnlyList<NewsItem> News { get; internal set; } = [];
    public TreasuryList? Treasuries { get; internal set; }

    public (DateTimeOffset At, string? Error)? Of(string id)
    {
        lock (_lock) return _checked.TryGetValue(id, out var v) ? v : null;
    }

    internal void Set(string id, DateTimeOffset at, string? error)
    {
        lock (_lock) _checked[id] = (at, error);
    }

    /// <summary>Quelle beim nächsten Aktualisieren sofort wieder fragen.</summary>
    public void Remove(string id)
    {
        lock (_lock) _checked.Remove(id);
    }

    /// <summary>Neue Werte sind gespeichert: Die Ansicht wird beim nächsten Aufruf neu berechnet.</summary>
    internal void Touch()
    {
        lock (_lock) Drop();
    }

    internal int Version
    {
        get { lock (_lock) return _version; }
    }

    /// <summary>Neue Werte ändern die Ansicht sofort, sonst gilt sie eine Viertelstunde (der Bitcoin-Kurs läuft weiter).</summary>
    internal MarketView? View(DateTimeOffset now)
    {
        lock (_lock) return now - _viewAt < TimeSpan.FromMinutes(15) ? _view : null;
    }

    /// <param name="version">Stand beim Beginn der Berechnung; kamen währenddessen neue Werte, wird die Ansicht nicht behalten.</param>
    internal void Keep(MarketView view, int version, DateTimeOffset now)
    {
        lock (_lock)
            if (version == _version) (_view, _viewAt) = (view, now);
    }

    private void Drop()
    {
        _view = null;
        _version++;
    }
}

/// <summary>
/// Lädt fällige Marktreihen im Hintergrund. Beim ersten Mal kommen mehrere Jahre für rund 170 Coins zusammen, darauf soll keine Seite warten.
/// Es läuft immer nur ein Abruf.
/// </summary>
public sealed class MarketRefresher(IServiceScopeFactory scopes, ILogger<MarketRefresher> logger)
{
    private readonly Lock _lock = new();
    private Task _running = Task.CompletedTask;

    public bool Running
    {
        get { lock (_lock) return !_running.IsCompleted; }
    }

    public Task Start()
    {
        lock (_lock)
        {
            if (_running.IsCompleted) _running = Task.Run(RunAsync);
            return _running;
        }
    }

    private async Task RunAsync()
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<MarketService>().LoadAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Marktdaten nicht geladen");
        }
    }
}

/// <summary>Markt-Bereich: Reihen aktuell halten und daraus die Lage beschreiben. Nur Anzeige, nichts davon geht in die Steuer ein.</summary>
public sealed class MarketService(
    IEnumerable<IMarketSource> sources, INewsSource news, ITreasurySource treasuries, IMarketSeriesStore store, Assets.IFundReportStore funds, Equities.IEquityStore equities, BitcoinService bitcoin, BitcoinRefresher bitcoinRefresher,
    MarketState state, MarketRefresher refresher, TimeProvider clock, ILogger<MarketService> logger)
{
    /// <summary>Tag 0 der ausgelieferten Reihen.</summary>
    public static readonly DateOnly Start = new(2000, 1, 1);

    private const string NewsId = "news";
    private const int Parallel = 4;
    private static readonly TimeSpan NewsAge = TimeSpan.FromHours(1);
    private static readonly TimeSpan TreasuryAge = TimeSpan.FromHours(6);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);

    /// <summary>Diese Reihen zeigt die Oberfläche als Schaubild; die übrigen gehen nur in Aussagen ein.</summary>
    private static readonly string[] Shown =
    [
        MarketIds.WorldEtf, MarketIds.TechEtf, MarketIds.ExchangeSupply, MarketIds.Mvrv, MarketIds.DominanceBitcoin, MarketIds.DominanceEther, MarketIds.DominanceStable, MarketIds.AltcoinSeason,
        MarketIds.WhaleSupply, MarketIds.SmallSupply, HolderClasses.Count(10_000), HolderClasses.Count(1_000), HolderClasses.Count(1), HolderClasses.Count(0.1m), HolderClasses.Count(0.01m),
        MarketIds.Treasuries, MarketIds.Growth, MarketIds.Debt, MarketIds.Unemployment, MarketIds.RecessionRisk, MarketIds.Leading, MarketIds.Recession, MarketIds.Curve, MarketIds.Yield10,
        MarketIds.RealYield10, MarketIds.Dollar, MarketIds.Vix, MarketIds.Nasdaq100, MarketIds.FedAssets, MarketIds.Attention,
    ];

    /// <summary>Wechselkurse braucht nur die Seite eines einzelnen Markts.</summary>
    private static readonly HashSet<string> OnDemand = [.. Assets.Countries.EcbCurrencies.Select(Assets.StoryIds.PerEuro), Assets.StoryIds.TaiwanPerDollar];

    /// <summary>Stößt fällige Abrufe an, ohne auf sie zu warten, und liefert den bisherigen Stand.</summary>
    public async Task<MarketView> RefreshAsync(CancellationToken cancellationToken)
    {
        StartDue();
        return await GetAsync(cancellationToken);
    }

    /// <summary>Stößt fällige Abrufe an, ohne auf sie zu warten.</summary>
    internal void StartDue()
    {
        if (sources.Any(s => IsDue(s.Id, s.MaxAge)) || IsDue(NewsId, NewsAge) || IsDue(MarketIds.Treasuries, TreasuryAge)) _ = refresher.Start();
    }

    /// <summary>Nur die Lage je Markt, für die Startseite. Stößt fällige Abrufe ebenfalls an.</summary>
    public async Task<WorldsView> GetWorldsAsync(CancellationToken cancellationToken)
    {
        var view = await RefreshAsync(cancellationToken);
        return new(view.Worlds, view.Refreshing);
    }

    public async Task<MarketView> GetAsync(CancellationToken cancellationToken)
    {
        // Endet der Abruf, während hier gerechnet wird, fehlen der Ansicht noch Werte; dann soll die Seite erneut fragen.
        var running = refresher.Running;
        if (state.View(clock.GetUtcNow()) is { } cached) return cached with { Sources = Statuses(), Refreshing = running || refresher.Running };
        var version = state.Version;
        var series = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        string[] ids = [.. sources.SelectMany(s => s.Series).Where(id => !RiskIds.All.Contains(id) && !OnDemand.Contains(id)).Concat(WorldDrivers.Extra), MarketIds.Treasuries, MarketSeries.FearGreed, MarketSeries.FedRate];
        await store.PreloadAsync(ids, cancellationToken);
        foreach (var id in ids)
            series[id] = await store.LoadAsync(id, cancellationToken);
        var btc = await bitcoin.GetAsync(cancellationToken);
        var data = new MarketData(btc.Start ?? Start, [.. btc.Closes], series, btc.Extremes, btc.Theory);

        var shown = Shown.ToDictionary(id => id, id => ViewOf(series[id]));
        shown["ibit-holdings"] = ViewOf(MarketSignals.Holdings(series[MarketIds.IbitShares], series[MarketIds.IbitBitcoin]));
        shown["ibit-flow-usd"] = ViewOf(Flows(series[MarketIds.IbitShares], series[MarketIds.IbitNav]));
        shown["inflation"] = ViewOf(MarketMath.YearOverYear(series[MarketIds.Cpi]));
        shown["m2-growth"] = ViewOf(MarketMath.YearOverYear(series[MarketIds.MoneySupply]));
        shown["net-liquidity"] = ViewOf(NetLiquidity(series));
        shown["btc-usd"] = ViewOf([.. btc.Closes.Select((c, i) => new SeriesPoint(data.Start.AddDays(i), Math.Round((decimal)c, 2)))]);
        shown[MarketWorlds.OgIndex] = ViewOf(MarketWorlds.Chain(series[MarketIds.OgReturn]));
        shown[MarketWorlds.AltIndex] = ViewOf(MarketWorlds.Chain(series[MarketIds.AltReturn]));
        shown["nasdaq-correlation"] = ViewOf(Correlation(data));
        var signals = MarketSignals.Build(data);
        var view = new MarketView(Start, shown, signals, MarketSignals.Phase(series[MarketIds.Leading]), state.Treasuries, state.News,
            Statuses(), running || refresher.Running,
            HolderClasses.Build(series), btc.Extremes, btc.Halvings, MarketWorlds.Build(data, signals));
        state.Keep(view, version, clock.GetUtcNow());
        return view;
    }

    /// <summary>Monatsrenditen von Bitcoin, Aktienindizes und großen ETFs. Fehlende Reihen lädt die App im Hintergrund nach (<see cref="ReturnsView.Refreshing"/>).</summary>
    public async Task<ReturnsView> GetReturnsAsync(CancellationToken cancellationToken)
    {
        if (sources.Where(s => s.Series.Any(id => MonthlyReturns.Assets.Any(a => a.Id == id))).Any(s => IsDue(s.Id, s.MaxAge))) _ = refresher.Start();
        var running = refresher.Running;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var btc = await bitcoin.GetAsync(cancellationToken);
        var tables = new List<ReturnTable>();
        if (btc.Start is { } start)
            tables.Add(new("btc", "Bitcoin", "Coin Metrics, Binance", "https://coinmetrics.io/community-network-data/", MonthlyReturns.Calculate([.. btc.Closes.Select((c, i) => new SeriesPoint(start.AddDays(i), (decimal)c))], today)));
        await store.PreloadAsync(MonthlyReturns.Assets.Select(a => a.Id), cancellationToken);
        foreach (var (id, name) in MonthlyReturns.Assets)
            if (sources.FirstOrDefault(s => s.Series.Contains(id)) is { } source && MonthlyReturns.Calculate(await store.LoadAsync(id, cancellationToken), today) is { Count: > 0 } months)
                tables.Add(new(id, name, source.Provider, source.Website, months));
        return new(tables, running || refresher.Running);
    }

    /// <summary>Fragt alle fälligen Quellen ab und speichert jede Antwort sofort. Eine gestörte Quelle hält die anderen nicht auf.</summary>
    internal async Task LoadAsync(CancellationToken cancellationToken)
    {
        await bitcoinRefresher.Start();
        var due = new List<(IMarketSource Source, DateOnly? Last)>();
        IMarketSource[] waiting = [.. sources.Where(s => IsDue(s.Id, s.MaxAge))];
        var days = await store.LastDaysAsync([.. waiting.SelectMany(s => s.Series)], cancellationToken);
        foreach (var source in waiting) due.Add((source, LastKnown(source, days)));

        using var slots = new SemaphoreSlim(Parallel);
        var open = due.Select(async d =>
        {
            await slots.WaitAsync(cancellationToken);
            try
            {
                return (d.Source, Series: await TryAsync(d.Source.Id, () => d.Source.FetchAsync(d.Last, cancellationToken), cancellationToken));
            }
            finally
            {
                slots.Release();
            }
        }).ToList();
        var headlines = IsDue(NewsId, NewsAge) ? TryAsync(NewsId, () => news.GetAsync(cancellationToken), cancellationToken) : null;
        var companies = IsDue(MarketIds.Treasuries, TreasuryAge) ? TryAsync(MarketIds.Treasuries, () => treasuries.GetAsync(cancellationToken), cancellationToken) : null;

        // Abrufen gleichzeitig, speichern nacheinander (ein Datenbankkontext).
        await foreach (var done in Task.WhenEach(open).WithCancellation(cancellationToken))
            if (await done is (var source, { } result))
            {
                // Meist bestätigt eine Quelle nur, was schon gespeichert ist; dann gilt alles Gerechnete weiter.
                var changed = false;
                foreach (var (id, points) in result) changed |= await store.SaveAsync(id, points, cancellationToken);
                if (source is IFundSource { Report: { } report })
                {
                    await funds.SaveAsync(report, cancellationToken);
                    if (report.Fund == Wealth.FundIndexes.AllWorld) await equities.SaveDayAsync(report.Day, Equities.EquityDirectory.ClosesOf(report), clock.GetUtcNow(), cancellationToken);
                    changed = true;
                }

                if (changed) state.Touch();
            }

        if (companies is not null && await companies is { } list)
        {
            state.Treasuries = list;
            await store.SaveAsync(MarketIds.Treasuries, [new(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), (decimal)list.Total)], cancellationToken);
            state.Touch();
        }

        if (headlines is not null && await headlines is { } items)
        {
            state.News = items;
            state.Touch();
        }
    }

    /// <summary>Gleichlauf von Bitcoin und Nasdaq 100 über je 90 Tage.</summary>
    private static SeriesPoint[] Correlation(MarketData data)
    {
        if (data.Series[MarketIds.Nasdaq100] is not { Count: > 0 } nasdaq) return [];
        return [.. MarketMath.Correlation(data.Closes, MarketMath.Align(nasdaq, data.Start, data.Closes.Length), 90)
            .Select((v, i) => (Day: data.Start.AddDays(i), Value: v)).Where(p => double.IsFinite(p.Value)).Select(p => new SeriesPoint(p.Day, Math.Round((decimal)p.Value, 3)))];
    }

    /// <summary>Tägliche Zuflüsse in USD: neue Anteile mal Wert je Anteil.</summary>
    public static IReadOnlyList<SeriesPoint> Flows(IReadOnlyList<SeriesPoint> shares, IReadOnlyList<SeriesPoint> nav)
    {
        var values = nav.ToDictionary(p => p.Day, p => p.Value);
        return shares.Skip(1).Select((s, i) => (s.Day, New: s.Value - shares[i].Value)).Where(s => values.ContainsKey(s.Day))
            .Select(s => new SeriesPoint(s.Day, Math.Round(s.New * values[s.Day]))).ToArray();
    }

    /// <summary>Bilanz der Notenbank abzüglich Regierungskonto und geparktem Geld, in Milliarden USD je Bilanzstichtag.</summary>
    public static IReadOnlyList<SeriesPoint> NetLiquidity(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        var assets = series[MarketIds.FedAssets];
        if (assets.Count == 0) return [];
        var count = assets[^1].Day.DayNumber - assets[0].Day.DayNumber + 1;
        var treasury = MarketMath.Align(series[MarketIds.FedTreasury], assets[0].Day, count);
        var repo = MarketMath.Align(series[MarketIds.FedReverseRepo], assets[0].Day, count);
        return assets.Select(a => (a.Day, Value: (double)a.Value / 1000 - treasury[a.Day.DayNumber - assets[0].Day.DayNumber] / 1000 - repo[a.Day.DayNumber - assets[0].Day.DayNumber]))
            .Where(a => double.IsFinite(a.Value)).Select(a => new SeriesPoint(a.Day, (decimal)Math.Round(a.Value, 1))).ToArray();
    }

    private static SeriesView ViewOf(IReadOnlyList<SeriesPoint> points)
    {
        var shown = points.Where(p => p.Day >= Start).ToArray();
        return new([.. shown.Select(p => p.Day.DayNumber - Start.DayNumber)], [.. shown.Select(p => (double)p.Value)]);
    }

    /// <summary>Der älteste letzte Tag aller Reihen einer Quelle; fehlt eine ganz, wird alles geladen.</summary>
    private static DateOnly? LastKnown(IMarketSource source, IReadOnlyDictionary<string, DateOnly> days) =>
        source.Series.Any() && source.Series.All(days.ContainsKey) ? source.Series.Min(id => days[id]) : null;

    private SourceStatus[] Statuses() => [.. sources.Select(s => Status(s.Id, s.Provider, s.Website)), Status(NewsId, news.Provider, news.Website), Status(MarketIds.Treasuries, treasuries.Provider, treasuries.Website)];

    private SourceStatus Status(string id, string provider, string website) => new(id, provider, website, state.Of(id)?.At, state.Of(id)?.Error);

    private bool IsDue(string id, TimeSpan maxAge) => state.Of(id) is not { } last || clock.GetUtcNow() - last.At >= (last.Error is null ? maxAge : RetryAfter);

    private async Task<T?> TryAsync<T>(string id, Func<Task<T>> fetch, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var result = await fetch();
            state.Set(id, clock.GetUtcNow(), null);
            return result;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
            && ex is HttpRequestException or TaskCanceledException or JsonException or XmlException or FormatException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Marktdaten {Quelle} nicht geladen", id);
            state.Set(id, clock.GetUtcNow(), ex is HttpRequestException or TaskCanceledException ? "Nicht erreichbar" : "Antwort nicht lesbar");
            return null;
        }
    }
}
