using System.Collections.Concurrent;
using System.Text.Json;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>Stand der Anbindung eines Kontos.</summary>
/// <param name="Error">Grund, wenn der letzte Abruf gescheitert ist.</param>
/// <param name="NewTransactions">Neue Buchungen des letzten Abrufs seit dem Start der App.</param>
/// <param name="BalanceAtUtc">Von wann der angezeigte Kontostand ist.</param>
public sealed record ConnectionView(
    Guid AccountId, string Account, string Provider, string ProviderName, bool Running, DateTimeOffset? LastSyncAtUtc, string? Error, int? NewTransactions, DateTimeOffset? BalanceAtUtc = null);

public sealed record ConnectionsView(bool Running, IReadOnlyList<ConnectionView> Accounts);

public sealed record BalanceItem(string Asset, decimal Amount, decimal? EurPrice, decimal? EurValue);

/// <summary>Kontostand direkt von der Börse; <c>TotalEur</c> summiert nur Coins mit bekanntem Kurs, die übrigen stehen in <c>WithoutPrice</c>.</summary>
/// <param name="OnlyCash">Nur das Geld auf dem Verrechnungskonto; Coins und Wertpapiere daneben nennt die Schnittstelle nicht.</param>
public sealed record AccountBalance(
    Guid AccountId, DateTimeOffset AtUtc, string? Error, IReadOnlyList<BalanceItem> Items, decimal? TotalEur, IReadOnlyList<string> WithoutPrice, bool OnlyCash = false)
{
    /// <summary>Gewinn oder Verlust noch offener Futures je Coin; nicht in <see cref="TotalEur"/>.</summary>
    public IReadOnlyList<BalanceItem> OpenResults { get; init; } = [];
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
    IServiceScopeFactory scopes, ILivePriceSource prices, IConfiguration configuration, TimeProvider clock, IHostApplicationLifetime lifetime, ILogger<ExchangeHub> logger)
{
    /// <summary>Automatisch wird ein Konto höchstens so oft abgerufen; „Jetzt abrufen“ geht immer.</summary>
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
    private static readonly TimeSpan BalanceTimeout = TimeSpan.FromSeconds(30);

    private sealed class State
    {
        public SingleRun Asking { get; } = new();
        public volatile Balance? Balance;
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
    }

    private readonly ConcurrentDictionary<Guid, State> _states = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _refreshing;

    private sealed record Target(Guid AccountId, string Account, string Provider, string ProviderName, DateTimeOffset? LastSyncAtUtc, string? StoredError, TimeSpan Every, bool OnlyCash);

    public async Task<ConnectionsView> StatusAsync(CancellationToken cancellationToken)
    {
        var views = (await TargetsAsync(cancellationToken)).Select(t =>
        {
            var state = _states.GetValueOrDefault(t.AccountId);
            return new ConnectionView(t.AccountId, t.Account, t.Provider, t.ProviderName, state?.Running ?? false, t.LastSyncAtUtc,
                state?.Error ?? t.StoredError, state?.NewTransactions, state?.Balance is { Error: null } b ? b.AtUtc : null);
        }).ToList();
        return new ConnectionsView(Volatile.Read(ref _refreshing) == 1 || views.Any(v => v.Running), views);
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

    /// <summary>Banken erlauben nur wenige Abrufe am Tag; ihr Kontostand kommt mit dem Abruf und löst keinen weiteren aus.</summary>
    private static bool IsSlow(Target target) => target.Every > MinAge;

    private bool IsDue(Target target, TimeSpan minAge) => target.LastSyncAtUtc is not { } last || clock.GetUtcNow() - last >= (target.Every > minAge ? target.Every : minAge);

    private async Task RefreshCoreAsync(TimeSpan minAge, CancellationToken cancellationToken)
    {
        foreach (var target in await TargetsAsync(cancellationToken))
        {
            if (!IsDue(target, minAge)) continue;
            try
            {
                var result = await SyncAsync(target.Provider, target.AccountId, cancellationToken);
                logger.LogInformation("Abruf {Provider} für Konto {Account}: {New} neue Buchungen, {Mismatches} Abweichungen.",
                    target.Provider, target.AccountId, result.Import.New, result.BalanceMismatches.Count);
            }
            catch (ExchangeSyncException ex)
            {
                // Ohne Zugangsdaten im Log; geloggt wird nur die interne ID des Kontos.
                logger.LogWarning("Abruf {Provider} für Konto {Account} fehlgeschlagen: {Message}", target.Provider, target.AccountId, ex.Message);
            }
        }

        await FillPricesAsync(cancellationToken);
        await RecordWealthAsync(cancellationToken);
    }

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
        await using var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetService<PriceFiller>() is not { } filler) return;
        try
        {
            var result = await filler.FillAsync(cancellationToken);
            if (result.Added > 0) logger.LogInformation("{Count} fehlende Kurse ermittelt.", result.Added);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Fehlende Kurse nicht ermittelt");
        }
    }

    /// <summary>Ein Konto abrufen. Wartet, falls gerade ein anderer Abruf läuft. Fehler kommen als <see cref="ExchangeSyncException"/>.</summary>
    public async Task<ExchangeSyncResult> SyncAsync(string provider, Guid accountId, CancellationToken cancellationToken)
    {
        var state = _states.GetOrAdd(accountId, _ => new State());
        await _gate.WaitAsync(cancellationToken);
        state.Running = true;
        state.SyncedAt = clock.GetUtcNow();
        try
        {
            // Eigener Scope: ein Fehler (oder ein verworfener DbContext) betrifft nur dieses Konto.
            await using var scope = scopes.CreateAsyncScope();
            var connector = Connector(scope, provider);
            var result = await FriendlyAsync(connector, () => connector.SyncAsync(accountId, cancellationToken), cancellationToken);
            state.Error = null;
            state.NewTransactions = result.Import.New;
            state.Pending = result.Import.New > 0 ? 0 : Math.Max(0, state.Pending - 1);
            // Der Kontostand einer Bank kommt mit dem Abruf; der alte gälte sonst noch einige Sekunden.
            if (connector.RefreshEvery > MinAge) state.Balance = null;
            return result;
        }
        catch (ExchangeSyncException ex)
        {
            state.Error = ex.Message;
            throw;
        }
        finally
        {
            state.Running = false;
            _gate.Release();
        }
    }

    /// <summary>Fehlerstand vergessen, z. B. nachdem ein neuer Key gespeichert oder der alte entfernt wurde.</summary>
    public void Forget(Guid accountId)
    {
        if (_states.TryGetValue(accountId, out var state)) (state.Error, state.NewTransactions, state.Balance) = (null, null, null);
    }

    /// <summary>Prüft alle Kontostände im Hintergrund, ohne auf die Börsen zu warten, und nennt den Stand der Anbindungen.</summary>
    public async Task<ConnectionsView> WatchAsync(CancellationToken cancellationToken)
    {
        if (ExchangeServiceCollectionExtensions.AutoRefreshEnabled(configuration))
            foreach (var target in await TargetsAsync(cancellationToken))
            {
                _ = Ask(target);
                if (IsSlow(target) && IsDue(target, MinAge)) _ = Task.Run(() => FollowAsync(target), CancellationToken.None);
            }
        return await StatusAsync(cancellationToken);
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
        if (balance.Error is not null) return new AccountBalance(target.AccountId, balance.AtUtc, balance.Error, [], null, [], target.OnlyCash);
        BalanceItem Item(KeyValuePair<string, decimal> b) => new(b.Key, b.Value, list.Of(b.Key), b.Value * list.Of(b.Key));
        var items = balance.Amounts.Select(Item)
            .OrderByDescending(i => i.EurValue ?? -1).ThenBy(i => i.Asset, StringComparer.Ordinal).ToList();
        var valued = items.Where(i => i.EurValue is not null).ToList();
        return new AccountBalance(target.AccountId, balance.AtUtc, null, items, items.Count == 0 ? 0m : valued.Count == 0 ? null : valued.Sum(i => i.EurValue!.Value),
            items.Where(i => i.EurValue is null).Select(i => i.Asset).ToList(), target.OnlyCash) { OpenResults = balance.OpenResults.Select(Item).ToList() };
    }

    private async Task<Balance> BalanceAsync(Target target, CancellationToken cancellationToken)
    {
        var state = _states.GetOrAdd(target.AccountId, _ => new State());
        var asked = Ask(target);
        await SingleRun.WithinAsync(asked, state.Balance is null ? FirstBalancePatience : BalancePatience, cancellationToken);
        // Die Börse hat noch nicht geantwortet, oder der Key wurde währenddessen getauscht.
        return state.Balance ?? new(clock.GetUtcNow(), "Der Kontostand wird gerade neu geladen.", new Dictionary<string, decimal>(), default);
    }

    /// <summary>Fragt die Börse, wenn der letzte Stand alt genug ist. Hat er sich geändert, folgen die Buchungen im Hintergrund.</summary>
    private Task Ask(Target target)
    {
        var state = _states.GetOrAdd(target.AccountId, _ => new State());
        if (state.Balance is { } last && clock.GetUtcNow() - last.AskedAtUtc < BalanceAge) return Task.CompletedTask;
        return state.Asking.Start(async () =>
        {
            var next = await FetchAsync(target);
            var before = Interlocked.Exchange(ref state.Balance, next);
            if (IsSlow(target)) return;
            if (before is { Error: null } && next.Error is null && !Same(before.Amounts, next.Amounts)) state.Pending = Tries;
            if (state.Pending > 0 && clock.GetUtcNow() - state.SyncedAt >= ChangeAge && ExchangeServiceCollectionExtensions.AutoRefreshEnabled(configuration))
                _ = Task.Run(() => FollowAsync(target));
        });
    }

    private static bool Same(IReadOnlyDictionary<string, decimal> a, IReadOnlyDictionary<string, decimal> b) =>
        a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out var amount) && amount == x.Value);

    /// <summary>Holt nach einer Änderung des Kontostands die Buchungen dazu.</summary>
    private async Task FollowAsync(Target target)
    {
        if (Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0) return;
        try
        {
            await SyncAsync(target.Provider, target.AccountId, lifetime.ApplicationStopping);
            await FillPricesAsync(lifetime.ApplicationStopping);
        }
        catch (Exception ex) when (ex is ExchangeSyncException or OperationCanceledException)
        {
            // Die Meldung steht am Konto.
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Buchungen nach geändertem Kontostand nicht geholt");
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private async Task<Balance> FetchAsync(Target target)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
        timeout.CancelAfter(BalanceTimeout);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var connector = Connector(scope, target.Provider);
            var standing = await FriendlyAsync(connector, () => connector.GetStandingAsync(target.AccountId, timeout.Token), CancellationToken.None);
            var storedAt = await connector.BalancesStoredAtAsync(target.AccountId, timeout.Token);
            return new(storedAt ?? clock.GetUtcNow(), null, Coins(standing.Balances), clock.GetUtcNow()) { OpenResults = Coins(standing.OpenResults) };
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
                        c.LastSyncAtUtc, SyncSummary.ErrorOf(c.LastSyncSummary), connector.RefreshEvery, connector.OnlyCash));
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
