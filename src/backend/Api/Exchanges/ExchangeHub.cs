using System.Collections.Concurrent;
using System.Text.Json;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>Stand der Anbindung eines Kontos.</summary>
/// <param name="Error">Grund, wenn der letzte Abruf gescheitert ist.</param>
/// <param name="NewTransactions">Neue Buchungen des letzten Abrufs seit dem Start der App.</param>
/// <param name="BalanceAtUtc">Von wann der angezeigte Kontostand ist.</param>
/// <param name="Bookings">Der Anbieter liefert Buchungen; sonst nur einen Stand.</param>
/// <param name="Live">Er nennt den Kontostand laufend, nicht nur beim Abruf.</param>
public sealed record ConnectionView(
    Guid AccountId, string Account, string Provider, string ProviderName, bool Running, DateTimeOffset? LastSyncAtUtc, string? Error, int? NewTransactions, DateTimeOffset? BalanceAtUtc = null,
    bool Bookings = true, bool Live = true);

public sealed record ConnectionsView(bool Running, IReadOnlyList<ConnectionView> Accounts);

public sealed record BalanceItem(string Asset, decimal Amount, decimal? EurPrice, decimal? EurValue);

/// <summary>Kontostand direkt von der Börse; <c>TotalEur</c> summiert nur Coins mit bekanntem Kurs, die übrigen stehen in <c>WithoutPrice</c>.</summary>
/// <param name="OnlyCash">Nur das Geld auf dem Verrechnungskonto; Coins und Wertpapiere daneben nennt die Schnittstelle nicht.</param>
public sealed record AccountBalance(
    Guid AccountId, DateTimeOffset AtUtc, string? Error, IReadOnlyList<BalanceItem> Items, decimal? TotalEur, IReadOnlyList<string> WithoutPrice, bool OnlyCash = false)
{
    /// <summary>Gewinn oder Verlust noch offener Futures je Coin; nicht in <see cref="TotalEur"/>.</summary>
    public IReadOnlyList<BalanceItem> OpenResults { get; init; } = [];

    /// <summary>Wertpapiere im Depot, wenn der Anbieter sie nennt; nicht in <see cref="TotalEur"/>.</summary>
    public IReadOnlyList<StandingPaper>? Papers { get; init; }

    /// <summary>Siehe <see cref="ExchangeStanding.Covers"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlySet<string>? Covers { get; init; }

    /// <summary>Siehe <see cref="ExchangeStanding.Positions"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<FuturesPosition>? Positions { get; init; }

    /// <summary>Letzter bestätigter Stand, solange der Anbieter gestört ist (<see cref="Error"/>); sonst <c>null</c>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public StoredStanding? LastKnown { get; init; }
}

public sealed record BalancesView(DateTimeOffset? PricesAtUtc, IReadOnlyDictionary<string, decimal> EurPrices, IReadOnlyList<AccountBalance> Accounts)
{
    /// <summary>Eine Börse hat noch nicht geantwortet, der Stand ist also unvollständig.</summary>
    public bool Waiting { get; init; }
}

/// <summary>
/// Zentrale Stelle für alle angebundenen Börsen: automatische und von Hand gestartete Abrufe laufen nacheinander (gleichzeitige Importe
/// könnten Buchungen oder Assets doppelt anlegen), ein Fehler betrifft nur sein Konto. Solange die App offen ist, prüft sie laufend die Kontostände und
/// holt die Buchungen, sobald sich einer ändert.
/// </summary>
public sealed class ExchangeHub(
    IServiceScopeFactory scopes, ILivePriceSource prices, IConfiguration configuration, TimeProvider clock, IHostApplicationLifetime lifetime, PageLoads loads, ILogger<ExchangeHub> logger)
{
    /// <summary>Automatisch wird ein Konto höchstens so oft abgerufen; „Jetzt abrufen“ geht auch vorher, außer bei Banken.</summary>
    public static readonly TimeSpan MinAge = TimeSpan.FromMinutes(15);

    /// <summary>So lange gilt ein Kontostand, bevor die Börse erneut gefragt wird.</summary>
    public static readonly TimeSpan BalanceAge = TimeSpan.FromSeconds(8);

    /// <summary>Nach einer Änderung des Kontostands folgen die Buchungen, je Konto höchstens in diesem Abstand.</summary>
    public static readonly TimeSpan ChangeAge = TimeSpan.FromMinutes(1);

    /// <summary>So lange wartet eine Seite auf den neuen Kontostand, bevor sie den vorigen mit seiner Uhrzeit zeigt.</summary>
    private static readonly TimeSpan BalancePatience = TimeSpan.FromMilliseconds(300);
    /// <summary>Ohne früheren Stand lohnt es sich, etwas länger zu warten.</summary>
    private static readonly TimeSpan FirstBalancePatience = TimeSpan.FromSeconds(2.5);
    private const int Tries = 3;
    /// <summary>Ein unveränderter Stand wird nur ab und zu mit neuer Uhrzeit gespeichert, nicht bei jeder Nachfrage.</summary>
    private static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan BalanceTimeout = TimeSpan.FromSeconds(30);

    private sealed class State
    {
        public SingleRun Asking { get; } = new();
        /// <summary>Je Konto läuft nur ein Abruf; ein zweiter wartet.</summary>
        public SemaphoreSlim Turn { get; } = new(1, 1);
        /// <summary>1, solange die App selbst abruft oder darauf wartet: Ein zweiter Anstoß wäre überflüssig.</summary>
        public int Automatic;
        public volatile Balance? Balance;
        /// <summary>Der gespeicherte Stand wird nach dem Start der App nur einmal gelesen.</summary>
        public volatile bool Restored;
        public DateTimeOffset SavedAt;
        /// <summary>So oft ist nach einer Änderung noch nach den Buchungen zu sehen; manche Börse nennt sie erst etwas später.</summary>
        public volatile int Pending;
        public DateTimeOffset SyncedAt;

        public volatile bool Running;
        public volatile string? Error;
        public int? NewTransactions;
    }

    /// <param name="AskedAtUtc">Wann die App zuletzt nachgesehen hat; bei Banken ist der Stand selbst älter.</param>
    private sealed record Balance(DateTimeOffset AtUtc, string? Error, IReadOnlyDictionary<string, decimal> Amounts, DateTimeOffset AskedAtUtc)
    {
        /// <summary>Zählt beim Vergleich zweier Stände nicht mit: Es ändert sich mit jedem Kurs, ohne dass etwas gebucht wurde.</summary>
        public IReadOnlyDictionary<string, decimal> OpenResults { get; init; } = new Dictionary<string, decimal>();

        public IReadOnlyList<StandingPaper>? Papers { get; init; }

        public IReadOnlySet<string>? Covers { get; init; }

        public IReadOnlyList<FuturesPosition>? Positions { get; init; }

        /// <summary>Bei einer Störung der letzte Stand, den der Anbieter noch genannt hat.</summary>
        public StoredStanding? LastKnown { get; init; }

        public StoredStanding? Confirmed => Error is null ? new(AtUtc, new ExchangeStanding(Amounts, OpenResults) { Papers = Papers, Covers = Covers, Positions = Positions }) : LastKnown;
    }

    private readonly ConcurrentDictionary<Guid, State> _states = new();
    /// <summary>Eine Spur je Anbieter: Seine Grenzen gelten für alle Konten zusammen. Verschiedene Anbieter warten nie aufeinander.</summary>
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _lanes = new();
    private readonly SemaphoreSlim _filling = new(1, 1);
    private int _refreshing;
    private int _following;

    private sealed record Target(Guid AccountId, string Account, string Provider, string ProviderName, DateTimeOffset? LastSyncAtUtc, string? StoredError, ConnectorTraits Traits, DateTimeOffset? RestsUntilUtc);

    public async Task<ConnectionsView> StatusAsync(CancellationToken cancellationToken)
    {
        var views = (await TargetsAsync(cancellationToken)).Select(t =>
        {
            var state = _states.GetValueOrDefault(t.AccountId);
            return new ConnectionView(t.AccountId, t.Account, t.Provider, t.ProviderName, state?.Running ?? false, t.LastSyncAtUtc,
                state?.Error ?? t.StoredError, state?.NewTransactions, state?.Balance is { Error: null } b ? b.AtUtc : null, t.Traits.Bookings, t.Traits.Live);
        }).ToList();
        return new ConnectionsView(Volatile.Read(ref _refreshing) == 1 || Volatile.Read(ref _following) > 0 || views.Any(v => v.Running), views);
    }

    /// <summary>Startet den automatischen Abruf im Hintergrund; läuft schon einer oder sind alle Konten aktuell, passiert nichts.</summary>
    public async Task StartRefreshAsync(CancellationToken cancellationToken)
    {
        if (!(await TargetsAsync(cancellationToken)).Any(t => IsDue(t, MinAge))) return;
        if (Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await RefreshCoreAsync(MinAge, lifetime.ApplicationStopping);
            }
            catch (OperationCanceledException)
            {
                // Die App wird beendet.
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Automatischer Abruf fehlgeschlagen");
            }
            finally
            {
                Volatile.Write(ref _refreshing, 0);
            }
        }, CancellationToken.None);
    }

    /// <summary>Ruft alle angebundenen Konten ab, deren letzter Abruf älter als <paramref name="minAge"/> ist.</summary>
    public async Task RefreshAsync(TimeSpan minAge, CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0) return;
        try
        {
            await RefreshCoreAsync(minAge, cancellationToken);
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private bool IsDue(Target target, TimeSpan minAge) => (target.RestsUntilUtc is not { } rest || clock.GetUtcNow() >= rest)
        && (target.LastSyncAtUtc is not { } last || clock.GetUtcNow() - last >= (target.Traits.Every > minAge ? target.Traits.Every : minAge));

    private async Task RefreshCoreAsync(TimeSpan minAge, CancellationToken cancellationToken)
    {
        // Alle Anbieter zugleich: Eine langsame Börse hält die anderen nicht auf.
        await Task.WhenAll((await TargetsAsync(cancellationToken)).Where(t => IsDue(t, minAge)).Select(t => AutomaticAsync(t, onlyIfDue: true, cancellationToken)));
        await FillPricesAsync(cancellationToken);
        await RecordWealthAsync(cancellationToken);
    }

    /// <summary>Abruf ohne Zutun des Nutzers. Ein Fehler steht am Konto und im Log und betrifft kein anderes Konto.</summary>
    /// <param name="onlyIfDue">Entfällt, wenn das Konto inzwischen auf anderem Weg abgerufen wurde.</param>
    private async Task AutomaticAsync(Target target, bool onlyIfDue, CancellationToken cancellationToken)
    {
        var state = StateOf(target.AccountId);
        if (Interlocked.CompareExchange(ref state.Automatic, 1, 0) != 0) return;
        try
        {
            if (onlyIfDue && clock.GetUtcNow() - state.SyncedAt < MinAge) return;
            var result = await SyncAsync(target.Provider, target.AccountId, cancellationToken);
            logger.LogInformation("Abruf {Provider} für Konto {Account}: {New} neue Buchungen, {Mismatches} Abweichungen.",
                target.Provider, target.AccountId, result.Import.New, result.BalanceMismatches.Count);
        }
        catch (ExchangeSyncException ex)
        {
            // Ohne Zugangsdaten im Log; geloggt wird nur die interne ID des Kontos.
            logger.LogWarning("Abruf {Provider} für Konto {Account} fehlgeschlagen: {Message}", target.Provider, target.AccountId, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Abruf {Provider} für Konto {Account} fehlgeschlagen", target.Provider, target.AccountId);
        }
        finally
        {
            Volatile.Write(ref state.Automatic, 0);
        }
    }

    private State StateOf(Guid accountId) => _states.GetOrAdd(accountId, _ => new State());

    /// <summary>Hält den heutigen Stand fürs Cockpit fest, damit der Verlauf auch an Tagen weiterläuft, an denen niemand die Seite öffnet.</summary>
    private async Task RecordWealthAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetService<Wealth.WealthService>() is not { } wealth) return;
        try
        {
            await wealth.GetAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Tagesstand fürs Cockpit nicht gespeichert");
        }
    }

    /// <summary>Kurse für neue Buchungen gleich mit ermitteln. Fehler sind nicht schlimm: der Schritt „Prüfen“ versucht es erneut.</summary>
    private async Task FillPricesAsync(CancellationToken cancellationToken)
    {
        await _filling.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (scope.ServiceProvider.GetService<PriceFiller>() is not { } filler) return;
            var result = await filler.FillAsync(cancellationToken);
            if (result.Added > 0) logger.LogInformation("{Count} fehlende Kurse ermittelt.", result.Added);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Fehlende Kurse nicht ermittelt");
        }
        finally
        {
            _filling.Release();
        }
    }

    /// <summary>
    /// Ein Konto abrufen. Wartet, falls bei diesem Anbieter gerade ein anderer Abruf läuft. Fehler kommen als <see cref="ExchangeSyncException"/>.
    /// Wer nicht mehr wartet (geschlossene Seite), bricht den Abruf nicht ab: Der erste holt oft Jahre an Buchungen.
    /// </summary>
    public Task<ExchangeSyncResult> SyncAsync(string provider, Guid accountId, CancellationToken cancellationToken) =>
        RunAsync(provider, accountId, (connector, _) => connector.SyncAsync(accountId, lifetime.ApplicationStopping), lifetime.ApplicationStopping).WaitAsync(cancellationToken);

    /// <summary>Wie <see cref="SyncAsync"/>, aber mit eigener Arbeit: So kommen Stände herein, die ein Skript bringt.</summary>
    public async Task<ExchangeSyncResult> RunAsync(
        string provider, Guid accountId, Func<IExchangeConnector, IServiceProvider, Task<ExchangeSyncResult>> work, CancellationToken cancellationToken)
    {
        var state = StateOf(accountId);
        // Immer erst das Konto, dann der Anbieter: So können sich zwei Abrufe nie gegenseitig blockieren.
        using var turn = await EnterAsync(state.Turn, cancellationToken);
        using var lane = await EnterAsync(_lanes.GetOrAdd(provider, _ => new SemaphoreSlim(1, 1)), cancellationToken);
        state.Running = true;
        var started = state.SyncedAt = clock.GetUtcNow();
        ExchangeSyncResult? done = null;
        string? problem = null;
        try
        {
            // Eigener Scope: ein Fehler (oder ein verworfener DbContext) betrifft nur dieses Konto.
            await using var scope = scopes.CreateAsyncScope();
            var connector = Connector(scope, provider);
            var result = await FriendlyAsync(connector, () => work(connector, scope.ServiceProvider), cancellationToken);
            done = result;
            state.Error = null;
            state.NewTransactions = result.Import.New;
            state.Pending = result.Import.New > 0 ? 0 : Math.Max(0, state.Pending - 1);
            // Der Kontostand einer Bank kommt mit dem Abruf; der alte gälte sonst noch einige Sekunden.
            if (!connector.Traits.Live && state.Balance is { } known) state.Balance = known with { AskedAtUtc = default };
            return result;
        }
        catch (ExchangeSyncException ex)
        {
            state.Error = problem = ex.Message;
            throw;
        }
        finally
        {
            if (done is not null || problem is not null) await LogAsync(provider, accountId, started, done, problem);
            loads.Changed();
            state.Running = false;
        }
    }

    private static async Task<IDisposable> EnterAsync(SemaphoreSlim gate, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        return new Exit(gate);
    }

    private sealed class Exit(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }

    /// <summary>Hält den Abruf im Protokoll fest. Klappt das nicht, ist der Abruf selbst trotzdem gültig.</summary>
    private async Task LogAsync(string provider, Guid accountId, DateTimeOffset started, ExchangeSyncResult? result, string? problem)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IConnectionStore>().AddRunAsync(new SyncRun
            {
                AccountId = accountId, Provider = provider, StartedAtUtc = started, LastAtUtc = started, New = result?.Import.New ?? 0, Duplicates = result?.Import.Duplicates ?? 0,
                Errors = result?.Import.Errors.Count ?? 0, Problem = problem is { Length: > 500 } ? problem[..500] : problem,
            }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Abruf nicht im Protokoll festgehalten");
        }
    }

    /// <summary>Fehler und Kontostand vergessen, z. B. nachdem ein neuer Key gespeichert oder der alte entfernt wurde.</summary>
    public async Task ForgetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var state = StateOf(accountId);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IConnectionStore>().DeleteStandingAsync(accountId, cancellationToken);
        (state.Error, state.NewTransactions, state.Balance, state.Restored, state.SavedAt, state.SyncedAt) = (null, null, null, true, default, default);
    }

    /// <summary>Nach dem Start gilt zuerst der gespeicherte Stand; die erste Nachfrage ersetzt ihn.</summary>
    private async Task RestoreAsync(Target target, State state)
    {
        // Banken und das Skript legen ihren Stand selbst ab, verschlüsselt beim Zugang.
        if (state.Restored || !target.Traits.Live) return;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<IConnectionStore>().StandingAsync(target.AccountId, target.Provider, CancellationToken.None) is { } s && !state.Restored)
                Interlocked.CompareExchange(ref state.Balance, new Balance(s.AtUtc, null, s.Standing.Balances, default) { OpenResults = s.Standing.OpenResults, Positions = s.Standing.Positions }, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gespeicherter Kontostand nicht gelesen");
        }

        state.Restored = true;
    }

    private async Task KeepAsync(Target target, State state, Balance? before, Balance next)
    {
        var now = clock.GetUtcNow();
        if (!target.Traits.Live || next.Error is not null || (before is not null && now - state.SavedAt < SaveEvery && Same(before.Amounts, next.Amounts))) return;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IConnectionStore>().SaveStandingAsync(target.AccountId, target.Provider, next.Confirmed!, CancellationToken.None);
            state.SavedAt = now;
        }
        catch (Exception ex)
        {
            // Zum Beispiel, weil das Konto gerade gelöscht wurde.
            logger.LogWarning(ex, "Kontostand nicht gespeichert");
        }
    }

    /// <summary>Prüft alle Kontostände im Hintergrund, ohne auf die Börsen zu warten, und nennt den Stand der Anbindungen.</summary>
    public async Task<ConnectionsView> WatchAsync(CancellationToken cancellationToken)
    {
        if (ExchangeServiceCollectionExtensions.AutoRefreshEnabled(configuration))
            foreach (var target in await TargetsAsync(cancellationToken))
            {
                _ = Ask(target);
                if (!target.Traits.Live && IsDue(target, MinAge)) _ = Task.Run(() => FollowAsync(target, onlyIfDue: true), CancellationToken.None);
            }
        return await StatusAsync(cancellationToken);
    }

    /// <summary>
    /// Kontostände der Börsen, die auch die Buchungen liefern, ohne Werte in Euro. Bei einer Störung gilt der letzte bestätigte Stand,
    /// solange keine Buchung jünger ist (<paramref name="lastBooking"/>); sonst fehlt das Konto und die Buchungen gelten.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, ExchangeStanding>> StandingsAsync(IReadOnlyDictionary<Guid, DateTimeOffset> lastBooking, CancellationToken cancellationToken)
    {
        var targets = (await TargetsAsync(cancellationToken)).Where(t => t.Traits is { Bookings: true, Live: true }).ToList();
        var known = await Task.WhenAll(targets.Select(t => BalanceAsync(t, cancellationToken)));
        return targets.Zip(known, (t, b) => (t.AccountId, Standing: b.Error is null || b.LastKnown?.AtUtc >= lastBooking.GetValueOrDefault(t.AccountId) ? b.Confirmed?.Standing : null))
            .Where(x => x.Standing is not null).ToDictionary(x => x.AccountId, x => x.Standing!);
    }

    /// <summary>Kontostände direkt von den Börsen, mit ungefährem EUR-Wert. Antwortet eine Börse langsam, gilt so lange ihr voriger Stand mit seiner Uhrzeit.</summary>
    public async Task<BalancesView> BalancesAsync(CancellationToken cancellationToken)
    {
        var priceTask = prices.GetAsync(cancellationToken);
        var targets = await TargetsAsync(cancellationToken);
        var known = await Task.WhenAll(targets.Select(t => BalanceAsync(t, cancellationToken)));
        var list = await priceTask;
        AccountBalance[] accounts = [.. targets.Select((t, i) => Valued(t, known[i], list))];
        if (list.AtUtc is not null && accounts.SelectMany(a => a.WithoutPrice).Distinct().ToList() is { Count: > 0 } missing)
        {
            // Coins, die die beiden schnellen Kurslisten nicht führen, haben oft noch anderswo einen Kurs.
            list = await prices.GetAsync(missing, cancellationToken);
            accounts = [.. targets.Select((t, i) => Valued(t, known[i], list))];
        }

        return new BalancesView(list.AtUtc, list.EurPrices, accounts) { Waiting = list.Waiting || known.Any(b => b.AskedAtUtc == default) };
    }

    private static AccountBalance Valued(Target target, Balance balance, LivePriceList list)
    {
        if (balance.Error is not null) return new AccountBalance(target.AccountId, balance.AtUtc, balance.Error, [], null, [], target.Traits.OnlyCash) { LastKnown = balance.LastKnown };
        BalanceItem Item(KeyValuePair<string, decimal> b) => new(b.Key, b.Value, list.Of(b.Key), b.Value * list.Of(b.Key));
        var items = balance.Amounts.Select(Item)
            .OrderByDescending(i => i.EurValue ?? -1).ThenBy(i => i.Asset, StringComparer.Ordinal).ToList();
        var valued = items.Where(i => i.EurValue is not null).ToList();
        return new AccountBalance(target.AccountId, balance.AtUtc, null, items, items.Count == 0 ? 0m : valued.Count == 0 ? null : valued.Sum(i => i.EurValue!.Value),
            items.Where(i => i.EurValue is null).Select(i => i.Asset).ToList(), target.Traits.OnlyCash) { OpenResults = balance.OpenResults.Select(Item).ToList(), Papers = balance.Papers, Covers = balance.Covers, Positions = balance.Positions };
    }

    private async Task<Balance> BalanceAsync(Target target, CancellationToken cancellationToken)
    {
        var state = StateOf(target.AccountId);
        await RestoreAsync(target, state);
        var asked = Ask(target);
        await SingleRun.WithinAsync(asked, state.Balance is null ? FirstBalancePatience : BalancePatience, cancellationToken);
        // Die Börse hat noch nicht geantwortet, oder der Key wurde währenddessen getauscht.
        return state.Balance ?? new(clock.GetUtcNow(), "Der Kontostand wird gerade neu geladen.", new Dictionary<string, decimal>(), default);
    }

    /// <summary>Fragt die Börse, wenn der letzte Stand alt genug ist. Hat er sich geändert, folgen die Buchungen im Hintergrund.</summary>
    private Task Ask(Target target)
    {
        var state = StateOf(target.AccountId);
        if (state.Balance is { } last && clock.GetUtcNow() - last.AskedAtUtc < BalanceAge) return Task.CompletedTask;
        return state.Asking.Start(async () =>
        {
            await RestoreAsync(target, state);
            var next = await FetchAsync(target);
            if (next.Error is not null) next = next with { LastKnown = state.Balance?.Confirmed };
            var before = Interlocked.Exchange(ref state.Balance, next);
            await KeepAsync(target, state, before, next);
            if (!target.Traits.Live) return;
            if (before is { Error: null } && next.Error is null && !Same(before.Amounts, next.Amounts)) state.Pending = Tries;
            if (state.Pending > 0 && clock.GetUtcNow() - state.SyncedAt >= ChangeAge && ExchangeServiceCollectionExtensions.AutoRefreshEnabled(configuration))
                _ = Task.Run(() => FollowAsync(target, onlyIfDue: false));
        });
    }

    private static bool Same(IReadOnlyDictionary<string, decimal> a, IReadOnlyDictionary<string, decimal> b) =>
        a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out var amount) && amount == x.Value);

    /// <summary>Holt nach einer Änderung des Kontostands die Buchungen dazu; bei Banken und Wallets den Stand, wenn es Zeit ist.</summary>
    private async Task FollowAsync(Target target, bool onlyIfDue)
    {
        Interlocked.Increment(ref _following);
        try
        {
            await AutomaticAsync(target, onlyIfDue, lifetime.ApplicationStopping);
            if (target.Traits.Bookings) await FillPricesAsync(lifetime.ApplicationStopping);
        }
        catch (OperationCanceledException)
        {
            // Die App wird beendet.
        }
        finally
        {
            Interlocked.Decrement(ref _following);
        }
    }

    private async Task<Balance> FetchAsync(Target target)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
        timeout.CancelAfter(QuietDebugging.IsOn(configuration) ? QuietDebugging.Limit : BalanceTimeout);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var connector = Connector(scope, target.Provider);
            var standing = await FriendlyAsync(connector, () => connector.GetStandingAsync(target.AccountId, timeout.Token), CancellationToken.None);
            var storedAt = await connector.BalancesStoredAtAsync(target.AccountId, timeout.Token);
            return new(storedAt ?? clock.GetUtcNow(), null, Coins(standing.Balances), clock.GetUtcNow()) { OpenResults = Coins(standing.OpenResults), Papers = standing.Papers, Covers = standing.Covers, Positions = standing.Positions };
        }
        catch (ExchangeSyncException ex)
        {
            return new(clock.GetUtcNow(), ex.Message, new Dictionary<string, decimal>(), clock.GetUtcNow());
        }
    }

    private static Dictionary<string, decimal> Coins(IReadOnlyDictionary<string, decimal> amounts) =>
        amounts.Where(b => b.Value != 0).GroupBy(b => b.Key.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.Sum(b => b.Value));

    private async Task<List<Target>> TargetsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IExchangeSyncStore>();
        var names = (await scope.ServiceProvider.GetRequiredService<IAccountRepository>().ListAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Name);
        var targets = new List<Target>();
        foreach (var connector in scope.ServiceProvider.GetServices<IExchangeConnector>())
            foreach (var id in await store.AccountsWithCredentialsAsync(connector.Provider, cancellationToken))
                if (await store.GetCredentialAsync(id, connector.Provider, cancellationToken) is { } c)
                    targets.Add(new Target(id, names.GetValueOrDefault(id, connector.DisplayName), connector.Provider, connector.DisplayName,
                        c.LastSyncAtUtc, SyncSummary.ErrorOf(c.LastSyncSummary), connector.Traits, await connector.RestsUntilAsync(id, cancellationToken)));
        return targets;
    }

    private static IExchangeConnector Connector(AsyncServiceScope scope, string provider) =>
        scope.ServiceProvider.GetServices<IExchangeConnector>().First(c => c.Provider == provider);

    /// <summary>Netzwerkfehler und Unerwartetes werden zu verständlichen Meldungen; die Ursache steht im Log.</summary>
    private async Task<T> FriendlyAsync<T>(IExchangeConnector connector, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is not ExchangeSyncException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Zugriff auf {Provider} fehlgeschlagen", connector.Provider);
            throw new ExchangeSyncException(ex switch
            {
                HttpRequestException or OperationCanceledException => $"{connector.DisplayName} ist gerade nicht erreichbar. Prüfe deine Internetverbindung.",
                System.Security.Cryptography.CryptographicException => "Der gespeicherte Key lässt sich nicht mehr entschlüsseln. Bitte entfernen und neu eintragen.",
                JsonException or KeyNotFoundException or FormatException or InvalidOperationException =>
                    $"{connector.DisplayName} hat unerwartet geantwortet. Einzelheiten stehen im Log.",
                _ => $"Der Abruf bei {connector.DisplayName} ist fehlgeschlagen. Einzelheiten stehen im Log.",
            });
        }
    }
}
