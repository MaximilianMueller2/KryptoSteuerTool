using System.Collections.Concurrent;
using System.Text.Json;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Application.Wealth;

namespace KryptoSteuer.Api.Wealth;

/// <summary>Was der Abruf früherer Tageskurse sich bis zum Neustart merkt: eine Sperre und wann welcher Coin zuletzt gefragt wurde.</summary>
public sealed class DailyPriceState
{
    internal SemaphoreSlim Gate { get; } = new(1, 1);
    /// <summary>Abruf für den Verlauf; er läuft weiter, auch wenn die Seite nicht mehr darauf wartet.</summary>
    internal SingleRun Run { get; } = new();
    internal ConcurrentDictionary<string, (DateOnly From, DateTimeOffset RetryAt)> Asked { get; } = new(StringComparer.Ordinal);

    /// <summary>Nach dem Löschen aller Daten wieder von vorn fragen.</summary>
    internal void Forget() => Asked.Clear();
}

/// <summary>
/// Euro-Tageskurse von Coins für den Verlauf im Cockpit. Einmal geholte Kurse bleiben als Marktreihe gespeichert, gefragt wird nur nach fehlenden Tagen.
/// Übertragen werden nur Handelspaar und Zeitraum. Nur Anzeige, getrennt von den Kursen der Steuer.
/// </summary>
public sealed class DailyCoinPrices(IEnumerable<IMarketPriceSource> markets, IMarketSeriesStore store, DailyPriceState state, TimeProvider clock, ILogger<DailyCoinPrices> logger)
{
    private const string Prefix = "eur-day:";
    private const string Dollar = "USDT";
    private const int AtOnce = 4;
    private static readonly TimeSpan RetryUnknown = TimeSpan.FromHours(12);
    private static readonly TimeSpan RetryFailed = TimeSpan.FromMinutes(5);

    /// <param name="Failed">Eine Börse war nicht erreichbar, es können Kurse fehlen.</param>
    public sealed record Result(IReadOnlyDictionary<string, IReadOnlyDictionary<DateOnly, decimal>> Prices, bool Failed)
    {
        public decimal? Of(string symbol, DateOnly day) => Prices.GetValueOrDefault(symbol)?.TryGetValue(day, out var price) == true ? price : null;
    }

    /// <summary>Gespeicherter Schlusskurs dieses Tages, ohne Abruf.</summary>
    public async Task<decimal?> StoredAsync(string symbol, DateOnly day, CancellationToken cancellationToken)
    {
        var points = await store.LoadAsync(Prefix + symbol.ToUpperInvariant(), cancellationToken);
        return points.FirstOrDefault(p => p.Day == day) is { Value: > 0 } point ? point.Value : null;
    }

    /// <summary>Jüngster gespeicherter Kurs je Coin ab <paramref name="since"/>, ohne Abruf.</summary>
    public async Task<IReadOnlyDictionary<string, Quote>> LatestAsync(IEnumerable<string> symbols, DateOnly since, CancellationToken cancellationToken)
    {
        var latest = new Dictionary<string, Quote>(StringComparer.OrdinalIgnoreCase);
        var wanted = symbols.Select(s => s.ToUpperInvariant()).Distinct().ToList();
        await store.PreloadAsync([.. wanted.Select(s => Prefix + s)], cancellationToken);
        foreach (var symbol in wanted)
            if ((await store.LoadAsync(Prefix + symbol, cancellationToken)).Where(p => p.Day >= since && p.Value > 0).Select(p => (SeriesPoint?)p).MaxBy(p => p!.Value.Day) is { } point) latest[symbol] = new(point.Value, point.Day);
        return latest;
    }

    /// <summary>Gespeicherte Kurse der gefragten Coins, ohne Abruf.</summary>
    public async Task<Result> StoredAsync(IEnumerable<string> symbols, CancellationToken cancellationToken)
    {
        var prices = new Dictionary<string, IReadOnlyDictionary<DateOnly, decimal>>(StringComparer.OrdinalIgnoreCase);
        foreach (var symbol in symbols) prices[symbol] = (await store.LoadAsync(Prefix + symbol, cancellationToken)).ToDictionary(p => p.Day, p => p.Value);
        return new Result(prices, false);
    }

    /// <param name="needs">Coins mit erstem und letztem gebrauchten Tag.</param>
    /// <param name="platforms">Eigene Börsen; ihre Kurse gehen vor, weil Kürzel nicht überall denselben Coin meinen.</param>
    public async Task<Result> GetAsync(IReadOnlyDictionary<string, (DateOnly From, DateOnly To)> needs, IReadOnlyCollection<string> platforms, CancellationToken cancellationToken)
    {
        await state.Gate.WaitAsync(cancellationToken);
        try
        {
            var yesterday = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-1);
            var order = markets.OrderBy(m => !platforms.Contains(m.Platform, StringComparer.OrdinalIgnoreCase)).ToList();
            var prices = new Dictionary<string, IReadOnlyDictionary<DateOnly, decimal>>(StringComparer.OrdinalIgnoreCase);
            var failed = false;
            if (needs.Count == 0) return new Result(prices, false);

            // Zuerst der Dollar: Die meisten Börsen nennen Kurse nur in USDT.
            var all = (From: needs.Values.Min(n => n.From), To: needs.Values.Max(n => n.To));
            var (dollar, dollarFailed) = await LoadAsync(Dollar, all, yesterday, (from, to) => DollarAsync(from, to, cancellationToken), cancellationToken);
            failed |= dollarFailed;
            prices[Dollar] = dollar;
            foreach (var batch in needs.Where(n => !n.Key.Equals(Dollar, StringComparison.OrdinalIgnoreCase)).OrderBy(n => n.Key, StringComparer.Ordinal).Chunk(AtOnce))
            {
                var plans = new List<(string Symbol, (DateOnly From, DateOnly To) Need, Dictionary<DateOnly, decimal> Known, Task<(List<SeriesPoint> Points, bool Failed)>? Fetch)>();
                // Lesen und speichern nacheinander (ein Datenbankkontext), abrufen gleichzeitig.
                foreach (var (symbol, need) in batch)
                {
                    var (known, missing) = await MissingAsync(symbol, need, yesterday, cancellationToken);
                    plans.Add((symbol, need, known, missing is { } m ? CoinAsync(symbol, m.From, m.To, order, dollar, cancellationToken) : null));
                }

                await Task.WhenAll(plans.Select(p => p.Fetch ?? Task.CompletedTask));
                foreach (var p in plans)
                {
                    if (p.Fetch is not null)
                    {
                        var (points, coinFailed) = await p.Fetch;
                        failed |= coinFailed;
                        await KeepAsync(p.Symbol, p.Need.From, p.Known, points, coinFailed, cancellationToken);
                    }

                    prices[p.Symbol] = p.Known;
                }
            }

            return new Result(prices, failed);
        }
        finally
        {
            state.Gate.Release();
        }
    }

    private async Task<(Dictionary<DateOnly, decimal> Known, bool Failed)> LoadAsync(
        string symbol, (DateOnly From, DateOnly To) need, DateOnly yesterday, Func<DateOnly, DateOnly, Task<(List<SeriesPoint>, bool)>> fetch, CancellationToken cancellationToken)
    {
        var (known, missing) = await MissingAsync(symbol, need, yesterday, cancellationToken);
        if (missing is not { } m) return (known, false);
        var (points, failed) = await fetch(m.From, m.To);
        await KeepAsync(symbol, need.From, known, points, failed, cancellationToken);
        return (known, failed);
    }

    /// <summary>Gespeicherte Kurse und der Zeitraum, der noch fehlt. Der laufende Tag gehört nicht dazu, er hat noch keinen Schlusskurs.</summary>
    private async Task<(Dictionary<DateOnly, decimal> Known, (DateOnly From, DateOnly To)? Missing)> MissingAsync(
        string symbol, (DateOnly From, DateOnly To) need, DateOnly yesterday, CancellationToken cancellationToken)
    {
        var known = (await store.LoadAsync(Prefix + symbol, cancellationToken)).ToDictionary(p => p.Day, p => p.Value);
        var to = need.To < yesterday ? need.To : yesterday;
        if (need.From > to) return (known, null);
        var (first, last) = known.Count > 0 ? (known.Keys.Min(), known.Keys.Max()) : (DateOnly.MaxValue, DateOnly.MinValue);
        if (first <= need.From && last >= to) return (known, null);
        // Vor der Börseneinführung und nach dem Ende des Handels gibt es nichts; danach wird nicht bei jedem Aufruf neu gefragt.
        if (state.Asked.TryGetValue(symbol, out var asked) && asked.From <= need.From && clock.GetUtcNow() < asked.RetryAt) return (known, null);
        return (known, (first <= need.From ? last.AddDays(1) : need.From, last >= to ? first.AddDays(-1) : to));
    }

    private async Task KeepAsync(string symbol, DateOnly from, Dictionary<DateOnly, decimal> known, List<SeriesPoint> points, bool failed, CancellationToken cancellationToken)
    {
        var added = points.Where(p => known.TryAdd(p.Day, p.Value)).ToList();
        await store.SaveAsync(Prefix + symbol, added, cancellationToken);
        state.Asked[symbol] = (from, clock.GetUtcNow() + (failed ? RetryFailed : RetryUnknown));
    }

    /// <summary>Euro je USDT aus dem Handelspaar EUR/USDT, das nur Binance durchgehend führt.</summary>
    private async Task<(List<SeriesPoint> Points, bool Failed)> DollarAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var failed = false;
        foreach (var market in markets.Where(m => m.DailyQuote == Dollar).OrderBy(m => m.Platform, StringComparer.Ordinal))
        {
            var (closes, error) = await TryAsync(market, "EUR", from, to, cancellationToken);
            if (closes.Count > 0) return (closes.Select(c => new SeriesPoint(c.Day, 1m / c.Price)).ToList(), false);
            failed |= error;
        }

        return ([], failed);
    }

    /// <summary>Die erste Börse, die den Coin führt; weitere ergänzen nur die Zeit davor.</summary>
    private async Task<(List<SeriesPoint> Points, bool Failed)> CoinAsync(
        string symbol, DateOnly from, DateOnly to, IReadOnlyList<IMarketPriceSource> order, Dictionary<DateOnly, decimal> dollar, CancellationToken cancellationToken)
    {
        var points = new List<SeriesPoint>();
        var failed = false;
        foreach (var market in order)
        {
            var (closes, error) = await TryAsync(market, symbol, from, to, cancellationToken);
            failed |= error;
            foreach (var c in closes)
                if (market.DailyQuote == "EUR") points.Add(new SeriesPoint(c.Day, c.Price));
                else if (dollar.TryGetValue(c.Day, out var rate)) points.Add(new SeriesPoint(c.Day, c.Price * rate));
            if (points.Count == 0) continue;
            to = points.Min(p => p.Day).AddDays(-1);
            if (to < from) break;
        }

        // Fehlt nichts, war die Störung einer anderen Börse egal.
        return (points, failed && (points.Count == 0 || to >= from));
    }

    private async Task<(IReadOnlyList<DailyClose> Closes, bool Failed)> TryAsync(IMarketPriceSource market, string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        try
        {
            return (await market.DailyAsync(symbol, from, to, cancellationToken), false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Tageskurse von {Symbol} bei {Market} nicht abrufbar: {Message}", symbol, market.Platform, ex.Message);
            return ([], true);
        }
    }
}
