using System.Collections.Concurrent;
using System.Text.Json;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Prices;

namespace KryptoSteuer.Api.Exchanges;

/// <summary>Stand der Anbindung eines Kontos.</summary>
/// <param name="Error">Grund, wenn der letzte Abruf gescheitert ist.</param>
/// <param name="NewTransactions">Neue Buchungen des letzten Abrufs seit dem Start der App.</param>
public sealed record ConnectionView(
    Guid AccountId, string Account, string Provider, string ProviderName, bool Running, DateTimeOffset? LastSyncAtUtc, string? Error, int? NewTransactions);

public sealed record ConnectionsView(bool Running, IReadOnlyList<ConnectionView> Accounts);

public sealed record BalanceItem(string Asset, decimal Amount, decimal? EurPrice, decimal? EurValue);

/// <summary>Kontostand direkt von der Börse; <c>TotalEur</c> summiert nur Coins mit bekanntem Kurs, die übrigen stehen in <c>WithoutPrice</c>.</summary>
public sealed record AccountBalance(
    Guid AccountId, DateTimeOffset AtUtc, string? Error, IReadOnlyList<BalanceItem> Items, decimal? TotalEur, IReadOnlyList<string> WithoutPrice);

public sealed record BalancesView(DateTimeOffset? PricesAtUtc, IReadOnlyDictionary<string, decimal> EurPrices, IReadOnlyList<AccountBalance> Accounts);

/// <summary>
/// Zentrale Stelle für alle angebundenen Börsen: automatische und von Hand gestartete Abrufe laufen nacheinander (gleichzeitige Importe
/// könnten Buchungen oder Assets doppelt anlegen), ein Fehler betrifft nur sein Konto.
/// </summary>
public sealed class ExchangeHub(
    IServiceScopeFactory scopes, ILivePriceSource prices, TimeProvider clock, IHostApplicationLifetime lifetime, ILogger<ExchangeHub> logger)
{
    /// <summary>Automatisch wird ein Konto höchstens so oft abgerufen; „Jetzt abrufen“ geht immer.</summary>
    public static readonly TimeSpan MinAge = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan BalanceTimeout = TimeSpan.FromSeconds(30);

    private sealed class State
    {
        public volatile bool Running;
        public volatile string? Error;
        public int? NewTransactions;
    }

    private readonly ConcurrentDictionary<Guid, State> _states = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _refreshing;

    private sealed record Target(Guid AccountId, string Account, string Provider, string ProviderName, DateTimeOffset? LastSyncAtUtc, string? StoredError);

    public async Task<ConnectionsView> StatusAsync(CancellationToken cancellationToken)
    {
        var views = (await TargetsAsync(cancellationToken)).Select(t =>
        {
            var state = _states.GetValueOrDefault(t.AccountId);
            return new ConnectionView(t.AccountId, t.Account, t.Provider, t.ProviderName, state?.Running ?? false, t.LastSyncAtUtc,
                state?.Error ?? t.StoredError, state?.NewTransactions);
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

    private bool IsDue(Target target, TimeSpan minAge) => target.LastSyncAtUtc is not { } last || clock.GetUtcNow() - last >= minAge;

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
        try
        {
            // Eigener Scope: ein Fehler (oder ein verworfener DbContext) betrifft nur dieses Konto.
            await using var scope = scopes.CreateAsyncScope();
            var connector = Connector(scope, provider);
            var result = await FriendlyAsync(connector, () => connector.SyncAsync(accountId, cancellationToken), cancellationToken);
            state.Error = null;
            state.NewTransactions = result.Import.New;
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
        if (_states.TryGetValue(accountId, out var state)) (state.Error, state.NewTransactions) = (null, null);
    }

    /// <summary>Kontostände direkt von den Börsen, mit ungefährem EUR-Wert.</summary>
    public async Task<BalancesView> BalancesAsync(CancellationToken cancellationToken)
    {
        var priceTask = prices.GetAsync(cancellationToken);
        var targets = await TargetsAsync(cancellationToken);
        var list = await priceTask;
        var accounts = await Task.WhenAll(targets.Select(t => BalanceAsync(t, list, cancellationToken)));
        if (list.AtUtc is not null && accounts.SelectMany(a => a.WithoutPrice).Distinct().ToList() is { Count: > 0 } missing)
        {
            // Coins, die die beiden schnellen Kurslisten nicht führen, haben oft noch anderswo einen Kurs.
            list = await prices.GetAsync(missing, cancellationToken);
            accounts = [.. accounts.Select(a => a.Error is null ? Valued(a.AccountId, a.AtUtc, a.Items, list) : a)];
        }

        return new BalancesView(list.AtUtc, list.EurPrices, accounts);
    }

    private static AccountBalance Valued(Guid accountId, DateTimeOffset at, IEnumerable<BalanceItem> balances, LivePriceList list)
    {
        var items = balances.Select(b => b with { EurPrice = list.Of(b.Asset), EurValue = b.Amount * list.Of(b.Asset) })
            .OrderByDescending(i => i.EurValue ?? -1).ThenBy(i => i.Asset, StringComparer.Ordinal).ToList();
        var valued = items.Where(i => i.EurValue is not null).ToList();
        return new AccountBalance(accountId, at, null, items, items.Count == 0 ? 0m : valued.Count == 0 ? null : valued.Sum(i => i.EurValue!.Value),
            items.Where(i => i.EurValue is null).Select(i => i.Asset).ToList());
    }

    private async Task<AccountBalance> BalanceAsync(Target target, LivePriceList list, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(BalanceTimeout);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var connector = Connector(scope, target.Provider);
            var balances = await FriendlyAsync(connector, () => connector.GetBalancesAsync(target.AccountId, timeout.Token), cancellationToken);
            return Valued(target.AccountId, clock.GetUtcNow(), balances.Where(b => b.Value != 0).Select(b => new BalanceItem(b.Key.ToUpperInvariant(), b.Value, null, null)), list);
        }
        catch (ExchangeSyncException ex)
        {
            return new AccountBalance(target.AccountId, clock.GetUtcNow(), ex.Message, [], null, []);
        }
    }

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
                        c.LastSyncAtUtc, SyncSummary.ErrorOf(c.LastSyncSummary)));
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
