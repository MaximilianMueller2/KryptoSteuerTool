using System.Collections.Concurrent;
using System.Text.Json;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Wealth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KryptoSteuer.Application.Equities;

/// <summary>Merkt sich die Aktienliste und welche Abrufe gerade laufen oder zuletzt scheiterten.</summary>
public sealed class EquityState
{
    internal readonly ConcurrentDictionary<string, SingleRun> Runs = new();
    internal readonly ConcurrentDictionary<string, DateTimeOffset> Failed = new();
    internal (int Version, IReadOnlyList<EquityRef> All)? List { get; set; }

    /// <summary>Nach einer neuen Kontaktangabe sofort wieder fragen.</summary>
    public void Forget() => Failed.Clear();
}

/// <summary>Aktien-Check: Suche in den Fondsdateien, Zahlen aus Pflichtmeldungen und die fünf Fragen. Keine Anfrage wartet lange auf eine fremde Quelle.</summary>
public sealed class EquityService(
    IFundReportStore funds, IMarketSeriesStore series, IEquityStore store, ISecSource sec, MarketState market, EquityState state, IServiceScopeFactory scopes, TimeProvider clock, ILogger<EquityService> logger)
{
    private const int Shown = 24;
    private static readonly TimeSpan NumbersAge = TimeSpan.FromHours(24), ClosesAge = TimeSpan.FromHours(12), EventsAge = TimeSpan.FromHours(12), RetryAfter = TimeSpan.FromMinutes(10), Patience = TimeSpan.FromSeconds(3);

    public async Task<EquityList> ListAsync(string? query, CancellationToken cancellationToken)
    {
        var all = await AllAsync(cancellationToken);
        var rate = await EuroAsync(cancellationToken);
        return new([.. EquityDirectory.Search(all, query, Shown).Select(e => CardOf(e, rate))], all.Count, await sec.StatusAsync(cancellationToken));
    }

    public async Task<EquityRef?> FindAsync(string id, CancellationToken cancellationToken) => (await AllAsync(cancellationToken)).FirstOrDefault(e => e.Id == id);

    public async Task<EquitySheet?> GetAsync(string id, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not { } equity) return null;
        var status = await sec.StatusAsync(cancellationToken);
        SecDirectory? directory = null;
        var unreachable = false;
        if (status.HasContact)
            try
            {
                directory = await sec.DirectoryAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                unreachable = true;
            }

        var cik = directory?.Find(equity.Ticker, equity.FullName, equity.American);
        var symbol = StockContracts.SymbolOf(equity);
        var (numbersKey, eventsKey, closesKey) = ($"sec:{cik}", $"sec-events:{cik}", ClosesKey(equity));
        var numbers = cik is null ? null : Start(numbersKey, NumbersAge, async (sp, token) => JsonSerializer.Serialize(await sp.GetRequiredService<ISecSource>().NumbersAsync(cik.Value, token)), await store.LoadAsync(numbersKey, cancellationToken));
        var before = cik is null ? null : await store.LoadAsync(eventsKey, cancellationToken);
        var events = cik is null ? null : Start(eventsKey, EventsAge, async (sp, token) => JsonSerializer.Serialize(await sp.GetRequiredService<ISecSource>().EventsAsync(cik.Value, Read<CompanyEvents>(before), token)), before);
        var closes = !equity.American ? null : Start(closesKey, ClosesAge, async (sp, token) => JsonSerializer.Serialize(await sp.GetRequiredService<IStockCandles>().GetAsync(symbol, token)), await store.LoadAsync(closesKey, cancellationToken));
        if (numbers is not null || closes is not null) await SingleRun.WithinAsync(Task.WhenAll(numbers ?? Task.CompletedTask, closes ?? Task.CompletedTask), Patience, cancellationToken);

        // Vor dem Lesen festhalten: Wird ein Abruf danach fertig, ist das Gelesene alt, und die Seite muss noch einmal fragen.
        var (numbersRun, eventsRun, closesRun) = (Runs(numbers), Runs(events), Runs(closes));
        var known = cik is null ? null : Read<CompanyNumbers>(await store.LoadAsync(numbersKey, cancellationToken));
        if (known?.Latest is null) known = null;
        var points = await PointsAsync(equity, cancellationToken);

        var told = cik is null ? null : Read<CompanyEvents>(await store.LoadAsync(eventsKey, cancellationToken));
        static bool Runs(Task? work) => work is { IsCompleted: false };
        NumbersState StateOf(bool there, string key, bool running) => !status.HasContact ? NumbersState.NoContact
            : there ? NumbersState.Ready
            : unreachable || state.Failed.ContainsKey(key) ? NumbersState.Unreachable
            : running ? NumbersState.Loading : NumbersState.NotListed;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var clean = StockCloses.Unsplit(points).Closes;
        var check = CompanyChecks.Of(new(known, equity.PriceUsd, known is null ? null : await UsdPerAsync(known.Currency, cancellationToken), equity.Sector, points));
        return new(CardOf(equity, await EuroAsync(cancellationToken)), StateOf(known is not null, numbersKey, numbersRun), known, check, cik, numbersRun || eventsRun || closesRun, await sec.StatusAsync(cancellationToken),
            StockOutlook.Of(clean, today), StateOf(told is not null, eventsKey, eventsRun), told is null ? null : CompanyFilings.DatesOf(told.Results, clean, today), told is null ? null : CompanyFilings.InsiderOf(told, today),
            equity.American ? StockForces.Of(clean, await FundAsync(MarketIds.LargeCapEtf, cancellationToken), await FundAsync(MarketIds.TechEtf, cancellationToken), told?.Results ?? [], today) : null);
    }

    /// <summary>Gespeicherte Schlusskurse einer Aktie in US-Dollar, um Splits bereinigt, ältester zuerst; fragt keine fremde Quelle.</summary>
    public async Task<IReadOnlyList<SeriesPoint>> ClosesAsync(string id, CancellationToken cancellationToken) =>
        await FindAsync(id, cancellationToken) is { } equity ? StockCloses.Unsplit(await PointsAsync(equity, cancellationToken)).Closes : [];

    private async Task<IReadOnlyList<SeriesPoint>> PointsAsync(EquityRef equity, CancellationToken cancellationToken)
    {
        var points = equity.American ? Checked(Read<SeriesPoint[]>(await store.LoadAsync(ClosesKey(equity), cancellationToken)) ?? [], equity) : [];
        // Die eigene Aufzeichnung springt ein, wenn es keinen Kontrakt gibt oder sie länger reicht.
        var recorded = await store.ClosesAsync(equity.Id, cancellationToken);
        return recorded.Count > points.Count ? recorded : points;
    }

    private static string ClosesKey(EquityRef equity) => $"okx:{StockContracts.SymbolOf(equity)}";

    /// <summary>Ein Fonds zum Vergleich, um Splits bereinigt: Hier zählt der reine Wert, wie beim Kurs der Aktie.</summary>
    private async Task<IReadOnlyList<SeriesPoint>> FundAsync(string id, CancellationToken cancellationToken) =>
        StockCloses.Unsplit([.. (await series.LoadAsync(id, cancellationToken)).Where(p => p.Day >= DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddYears(-2))]).Closes;

    /// <summary>Startet den Abruf im Hintergrund, wenn der Stand fehlt oder zu alt ist; <c>null</c>, wenn nichts zu tun ist.</summary>
    private Task? Start(string key, TimeSpan age, Func<IServiceProvider, CancellationToken, Task<string>> fetch, (DateTimeOffset AtUtc, string Json)? known)
    {
        var now = clock.GetUtcNow();
        if (known is { } k && now - k.AtUtc < age || state.Failed.TryGetValue(key, out var at) && now - at < RetryAfter) return null;
        return state.Runs.GetOrAdd(key, _ => new()).Start(async () =>
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var json = await fetch(scope.ServiceProvider, CancellationToken.None);
                await scope.ServiceProvider.GetRequiredService<IEquityStore>().SaveAsync(key, json, clock.GetUtcNow(), CancellationToken.None);
                state.Failed.TryRemove(key, out _);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
            {
                state.Failed[key] = clock.GetUtcNow();
                logger.LogWarning("Aktien-Check: {Key} nicht abrufbar: {Message}", key, ex.Message);
            }
        });
    }

    private static T? Read<T>((DateTimeOffset AtUtc, string Json)? document) => document is { } d ? JsonSerializer.Deserialize<T>(d.Json) : default;

    /// <summary>Vergleicht den Kontrakt mit dem Tageskurs der Fondsdatei, bevor er zählt.</summary>
    private static IReadOnlyList<SeriesPoint> Checked(IReadOnlyList<SeriesPoint> points, EquityRef equity) => StockContracts.Fits(points, equity) ? points : [];

    private async Task<IReadOnlyList<EquityRef>> AllAsync(CancellationToken cancellationToken)
    {
        var version = market.Version;
        if (state.List is { } known && known.Version == version) return known.All;
        var all = EquityDirectory.Build(await funds.LoadAsync(FundIndexes.Files, cancellationToken));
        state.List = (version, all);
        return all;
    }

    private static EquityCard CardOf(EquityRef e, decimal? usdPerEur) => new(e.Id, e.Name, e.Ticker, e.Country, e.Sector, e.Weight, e.PriceUsd, usdPerEur is > 0 ? e.PriceUsd / usdPerEur : null, e.Day);

    private async Task<decimal?> LastAsync(string id, CancellationToken cancellationToken) => (await series.LoadAsync(id, cancellationToken)) is { Count: > 0 } points ? points[^1].Value : null;
    private Task<decimal?> EuroAsync(CancellationToken cancellationToken) => LastAsync(MarketIds.UsdPerEur, cancellationToken);

    private async Task<decimal?> UsdPerAsync(string currency, CancellationToken cancellationToken) => currency switch
    {
        "USD" => 1,
        "EUR" => await EuroAsync(cancellationToken),
        "TWD" => await LastAsync(StoryIds.TaiwanPerDollar, cancellationToken) is > 0 and var perDollar ? 1 / perDollar : null,
        _ when Countries.EcbCurrencies.Contains(currency) => await LastAsync(StoryIds.PerEuro(currency), cancellationToken) is > 0 and var perEuro ? await EuroAsync(cancellationToken) / perEuro : null,
        _ => null,
    };
}
