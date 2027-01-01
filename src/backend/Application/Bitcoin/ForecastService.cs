using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Bitcoin;

/// <param name="Start">Erster Tag von <paramref name="Closes"/>; der letzte ist der heutige.</param>
/// <param name="Halvings">Bisherige Halvings und das nächste erwartete; leer bei anderen Coins.</param>
/// <param name="Since">Seit diesem Tag sind Kurse bekannt.</param>
/// <param name="Boxes">Kauf- und Verkaufsbereiche mit Chance und Zeitraum, je der am ehesten erreichbare zuerst.</param>
/// <param name="Ai">Stand der jüngsten KI-Analyse und die Rechnung mit ihrer Korrektur; <c>null</c> ohne Analyse. Die übrigen Rechnungen bleiben davon unberührt.</param>
/// <param name="Signals">Klare Signale für Boden und Top; nur bei Bitcoin.</param>
/// <param name="Grind">Zermürbende Phasen, wenn Bitcoin korrigiert; nur bei anderen Coins.</param>
/// <param name="Buy">Günstige Zonen; <c>null</c>, solange Vorgeschichte fehlt oder der Kurs kaum schwankt.</param>
public sealed record ForecastView(
    ChartCoin Coin, DateOnly Start, IReadOnlyList<double> Closes, IReadOnlyList<DateOnly> Halvings, DateOnly Since, OutlookResult Outlook, IReadOnlyList<PriceBox> Boxes, BuyView? Buy = null, AiBlendView? Ai = null, SignalsView? Signals = null, GrindView? Grind = null)
{
    /// <summary>Im Hintergrund entsteht schon ein neuerer Stand.</summary>
    public bool Refreshing { get; init; }
}

/// <summary>Tagesschlusskurse eines Coins in USD, so weit zurück wie möglich.</summary>
public interface ICoinCloseSource
{
    /// <exception cref="HttpRequestException">Quelle nicht erreichbar.</exception>
    Task<IReadOnlyList<SeriesPoint>> GetAsync(string symbol, DateOnly? from, CancellationToken cancellationToken);
}

/// <summary>Letztes Ergebnis je Coin; neu gerechnet wird nur, wenn sich die Kursreihe geändert hat.</summary>
public sealed class ForecastCache
{
    /// <summary>Marktreihen und Bitcoin-Kurse für alle Coins; <see cref="Stamp"/> ändert sich mit jedem neuen Wert.</summary>
    internal sealed record Shared(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> Series, DateOnly Start, double[] Bitcoin, IReadOnlyList<PeerSeries> Peers, string Stamp, string Group = "")
    {
        /// <summary>Kennung dessen, was davon in die Rückrechnungen eingeht.</summary>
        public Lazy<string> Inputs { get; } = new(() => OutlookHistory.InputsOf(Series.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Value), Bitcoin, Start, Group));

        /// <summary>Ob beide auf denselben Werten beruhen. Unveränderte Reihen liegen als dasselbe Objekt im Speicher.</summary>
        public bool Same(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly start, double[] bitcoin, IReadOnlyList<PeerSeries> peers) =>
            Start == start && Bitcoin.AsSpan().SequenceEqual(bitcoin) && Series.Count == series.Count && Series.All(s => ReferenceEquals(series.GetValueOrDefault(s.Key), s.Value))
            && Peers.Count == peers.Count && Peers.Zip(peers).All(p => p.First.Start == p.Second.Start && p.First.Logs.SequenceEqual(p.Second.Logs));

        /// <summary>Bitcoin-Prognose, der die übrigen Coins folgen; <c>null</c> ohne genug Kurse.</summary>
        public Lazy<BitcoinLead?> Lead { get; } = new(() => Bitcoin.Length == 0 ? null : new([.. Bitcoin], Start, [.. OutlookDrivers.ForBitcoin(Bitcoin, Start, Series), OutlookDrivers.HalvingRhythm(Start, Bitcoin.Length)], Peers));
    }

    internal SemaphoreSlim SharedGate { get; } = new(1, 1);
    internal (DateTimeOffset At, int Version, Shared Data)? Known { get; set; }

    internal sealed class Entry
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public DateTimeOffset HistoryAt { get; set; }
        public DateTimeOffset RecentAt { get; set; }
        public IReadOnlyList<SeriesPoint> Recent { get; set; } = [];
        /// <summary>Abruf neuer Kurse; er läuft weiter, auch wenn die Rechnung nicht mehr darauf wartet.</summary>
        public SingleRun Fetch { get; } = new();
        /// <summary>Abgerufen, aber noch nicht gespeichert.</summary>
        public IReadOnlyList<SeriesPoint>? Fetched;
        public Exception? Failure { get; set; }
        /// <summary>Gerechnet wurde mit gespeicherten Kursen, neuere sind unterwegs.</summary>
        public bool Waiting { get; set; }
        /// <summary>Wann zuletzt nach neuen Kursen gesehen wurde.</summary>
        public DateTimeOffset CheckedAt { get; set; }

        /// <summary>Zuletzt gerechneter Stand, auch wenn es inzwischen neuere Kurse gibt.</summary>
        public ForecastView? Last => _result?.View;
        /// <param name="Inputs">Kennung der Angaben, aus denen die Rückrechnung entstand.</param>
        internal sealed record Result((DateOnly Start, int Count, double Last, string Stamp) Key, string Inputs, ForecastView? View);
        private volatile Result? _result;

        /// <summary>Jüngster Stand; <c>null</c>, solange nichts gerechnet ist.</summary>
        public Result? Known { get => _result; set => _result = value; }
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Entry> _entries = new();
    internal Entry Of(string symbol) => _entries.GetOrAdd(symbol, _ => new());

    /// <summary>Beim nächsten Aufruf nach neuen Kursen sehen.</summary>
    public void Expire(string symbol) => Of(symbol).CheckedAt = default;
}

/// <summary>Kursspannen, Szenarien und günstige Zonen aus Tageskursen. Nur Anzeige, keine Empfehlung.</summary>
public sealed class ForecastService(IMarketSeriesStore store, ForecastCache cache, ICoinCloseSource history, ICandleSource candles, MarketState market, ICalculationStore calculations, TimeProvider clock)
{
    internal const string Prefix = "usd-day:";
    private const string Bitcoin = "BTC";

    /// <summary>So viele Tage Vorgeschichte zeigen die Schaubilder mindestens: gut zwei Zyklen, damit sich der nächste daneben einordnen lässt.</summary>
    private const int ShownDays = 3400;
    private static readonly TimeSpan HistoryAge = TimeSpan.FromHours(3), RecentAge = TimeSpan.FromMinutes(2), SharedAge = TimeSpan.FromMinutes(5);
    /// <summary>So lange wartet die Rechnung auf neue Kurse, wenn schon welche gespeichert sind.</summary>
    private static readonly TimeSpan FetchPatience = TimeSpan.FromSeconds(1);

    /// <summary>Coins der Chartanalyse mit mehr als vier Jahren Kursen; jüngere hätten für Spannen und Rückrechnung zu wenig Vorgeschichte.</summary>
    public static readonly IReadOnlyList<ChartCoin> Coins = [.. ChartService.Coins.Where(c => c.Symbol is not ("SUI" or "PEPE"))];

    public static ChartCoin? CoinOf(string symbol) => Coins.FirstOrDefault(c => c.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));

    /// <summary><c>null</c>, solange nicht mehr als vier Jahre Kurse vorliegen.</summary>
    /// <exception cref="HttpRequestException">Noch nichts gespeichert und keine Quelle erreichbar.</exception>
    public Task<ForecastView?> GetAsync(ChartCoin coin, CancellationToken cancellationToken) => RunAsync(coin, prepare: false, cancellationToken);

    /// <summary>Sorgt dafür, dass die Rückrechnung bereitliegt. Die Prognose selbst entsteht dann beim ersten Besuch in Sekundenbruchteilen, und wer sie nicht ansieht, zahlt nichts dafür.</summary>
    public Task PrepareAsync(ChartCoin coin, CancellationToken cancellationToken) => RunAsync(coin, prepare: true, cancellationToken);

    private async Task<ForecastView?> RunAsync(ChartCoin coin, bool prepare, CancellationToken cancellationToken)
    {
        var entry = cache.Of(coin.Symbol);
        await entry.Gate.WaitAsync(cancellationToken);
        try
        {
            var bitcoin = coin.Symbol == Bitcoin;
            // Bitcoin pflegt der Bereich „Indikatoren“, die übrigen Coins lädt die Prognose selbst.
            var (start, closes, _) = bitcoin ? await BitcoinAsync(cancellationToken) : await LoadAsync(coin.Symbol, entry, cancellationToken);
            var shared = await SharedAsync(cancellationToken);
            var key = (start, closes.Length, closes.LastOrDefault(), shared.Stamp);
            if (entry.Known is { } known && known.Key == key) return known.View;
            // Ein neuer Kurs ändert nur die Spannen, nicht die Rückrechnung: Die gilt den ganzen Tag, auch nach einem Neustart.
            var (name, inputs) = ("outlook:" + coin.Symbol, OutlookHistory.InputsOf(coin.Symbol, start, closes, shared.Inputs.Value));
            var history = entry.Known is { } before && before.Inputs == inputs ? before.View?.Outlook.History : await calculations.ReadAsync(name, inputs, cancellationToken) is { } stored ? OutlookHistory.Read(stored) : null;
            if (prepare && history is not null) return null;
            var view = Calculate(coin, start, closes, shared, history);
            entry.Known = new(key, inputs, view);
            if (history is null && view?.Outlook.History is { } fresh) await calculations.SaveAsync(name, inputs, fresh.Write(), cancellationToken);
            return view;
        }
        finally
        {
            entry.Gate.Release();
        }
    }

    private async Task<(DateOnly Start, double[] Closes, int Filled)> BitcoinAsync(CancellationToken cancellationToken) =>
        BitcoinService.Combine(await store.LoadAsync(MarketSeries.History, cancellationToken), await store.LoadAsync(MarketSeries.Recent, cancellationToken));

    private async Task<ForecastCache.Shared> SharedAsync(CancellationToken cancellationToken)
    {
        await cache.SharedGate.WaitAsync(cancellationToken);
        try
        {
            var (now, version) = (clock.GetUtcNow(), market.Version);
            if (cache.Known is { } known && known.Version == version && now - known.At < SharedAge) return known.Data;
            var series = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
            await store.PreloadAsync([.. OutlookDrivers.Series, MarketSeries.History, MarketSeries.Recent, .. Coins.Select(c => Prefix + c.Symbol)], cancellationToken);
            foreach (var id in OutlookDrivers.Series) series[id] = await store.LoadAsync(id, cancellationToken);
            var (start, closes, _) = await BitcoinAsync(cancellationToken);
            var peers = new List<PeerSeries>();
            foreach (var coin in Coins.Where(c => c.Symbol != Bitcoin))
                if (BitcoinService.Combine(await store.LoadAsync(Prefix + coin.Symbol, cancellationToken), []) is { Closes.Length: > 0 } peer) peers.Add(new(peer.Start, [.. peer.Closes.Select(c => Math.Log(c))]));
            // Neue Tage der übrigen Coins ändern den Durchschnitt kaum; nur zusätzliche Coins sind eine neue Rechnung wert.
            var group = peers.Count == Coins.Count - 1 ? "all" : peers.Count < BitcoinLead.MinPeers ? "none" : "some";
            // Dieselben Werte wie vorhin: Dann gilt auch die Bitcoin-Prognose noch, der die übrigen Coins folgen.
            if (cache.Known is { } old && old.Data.Same(series, start, closes, peers))
            {
                cache.Known = (now, version, old.Data);
                return old.Data;
            }

            var data = new ForecastCache.Shared(series, start, closes, peers, string.Join('|', series.Values.Select(p => p.Count == 0 ? "" : $"{p.Count}:{p[^1].Value}").Append(group)), group);
            cache.Known = (now, version, data);
            return data;
        }
        finally
        {
            cache.SharedGate.Release();
        }
    }

    internal static ForecastView? Calculate(ChartCoin coin, DateOnly start, double[] closes, ForecastCache.Shared market, OutlookHistory? history = null)
    {
        if (closes.Length == 0) return null;
        var bitcoin = coin.Symbol == Bitcoin;
        var buy = bitcoin ? BuyZones.ForBitcoin(closes, start, market.Series[MarketIds.Mvrv]) : BuyZones.Calculate(closes, start, []);
        var drivers = bitcoin ? OutlookDrivers.ForBitcoin(closes, start, market.Series) : OutlookDrivers.ForCoin(start, closes.Length, market.Bitcoin, market.Start, market.Series);
        if (PriceOutlook.Calculate(closes, start, buy?.Zones.Select(z => z.To).ToArray(), bitcoin, drivers, history, bitcoin ? null : market.Lead.Value) is not { } outlook) return null;
        // Die Verläufe dafür belegen je Coin knapp 20 MB, und nur Bitcoin prüft die KI.
        if (!bitcoin) outlook = outlook with { Corrected = null };
        if (buy is not null)
        {
            var at = BuyZones.ReachDays.Select(d => PriceOutlook.HorizonDays.ToList().IndexOf(d)).ToArray();
            buy = buy with { Zones = [.. buy.Zones.Select((z, i) => z with { Reached = [.. at.Select(h => closes[^1] <= z.To ? 1 : outlook.Reached[i][h])] })] };
        }

        var from = Math.Max(0, outlook.Scenarios.Select(s => s.Points[0].Day.DayNumber - start.DayNumber - 30).Append(closes.Length - 1 - ShownDays).Min());
        return new ForecastView(coin, start.AddDays(from), closes[from..], bitcoin ? [.. BitcoinCycles.Halvings, BitcoinCycles.NextHalving] : [], start, outlook, outlook.Boxes, buy, Signals: bitcoin ? ClearSignals.Calculate(closes, start, market.Series) : null, Grind: outlook.Grind);
    }

    private async Task<(DateOnly Start, double[] Closes, int Filled)> LoadAsync(string symbol, ForecastCache.Entry entry, CancellationToken cancellationToken)
    {
        var known = await store.LoadAsync(Prefix + symbol, cancellationToken);
        entry.Waiting = false;
        if (clock.GetUtcNow() is var now && (now - entry.HistoryAt >= HistoryAge || now - entry.RecentAt >= RecentAge))
        {
            var last = known.Count > 0 ? known[^1].Day : (DateOnly?)null;
            var fetch = entry.Fetch.Start(() => FetchAsync(symbol, entry, last));
            if (known.Count == 0) await fetch.WaitAsync(cancellationToken);
            else entry.Waiting = !await SingleRun.WithinAsync(fetch, FetchPatience, cancellationToken);
        }

        if (Interlocked.Exchange(ref entry.Fetched, null) is { } fetched)
        {
            await store.SaveAsync(Prefix + symbol, fetched, cancellationToken);
            known = await store.LoadAsync(Prefix + symbol, cancellationToken);
        }

        // Der gespeicherte Stand ist besser als nichts; sein Tag steht am Schaubild.
        if (known.Count == 0 && entry.Recent.Count == 0 && entry.Failure is { } failure) throw new HttpRequestException("Keine Kursquelle erreichbar.", failure);
        return BitcoinService.Combine(known, entry.Recent);
    }

    /// <summary>Holt neue Kurse, ohne die Datenbank zu brauchen: Der Abruf kann die Anfrage überdauern, zu der er gehört.</summary>
    private async Task FetchAsync(string symbol, ForecastCache.Entry entry, DateOnly? last)
    {
        var now = clock.GetUtcNow();
        entry.Failure = null;
        if (now - entry.HistoryAt >= HistoryAge)
            await TryAsync(async () =>
            {
                // Die letzten Tage gelten beim Anbieter als vorläufig.
                var rows = await history.GetAsync(symbol, last?.AddDays(-7), CancellationToken.None);
                if (rows.Count > 0) last = rows[^1].Day;
                entry.Fetched = rows;
                entry.HistoryAt = now;
            });
        if (now - entry.RecentAt >= RecentAge)
            await TryAsync(async () =>
            {
                var rows = await candles.GetAsync(symbol, Timeframe.Of("1d")!, new((last ?? new DateOnly(2017, 1, 1)).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), CancellationToken.None);
                entry.Recent = [.. rows.Select(c => new SeriesPoint(DateOnly.FromDateTime(c.At.UtcDateTime), (decimal)c.Close))];
                entry.RecentAt = now;
            });

        async Task TryAsync(Func<Task> load)
        {
            try
            {
                await load();
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                entry.Failure = ex;
            }
        }
    }
}
