using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Api.Finance;
using KryptoSteuer.Application;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.TradeRepublic;
using KryptoSteuer.TaxEngine.Time;
using AssetClass = KryptoSteuer.Domain.Ledger.AssetClass;

namespace KryptoSteuer.Api.Wealth;

/// <summary>Cockpit: holt Kontostände und Kurse, stellt alle Besitztümer zusammen und hält den Stand des Tages für den Verlauf fest.</summary>
public sealed class WealthService(
    ExchangeHub hub, ILivePriceSource livePrices, CoinHistory history, DailyCoinPrices daily, DailyPriceState dailyState, IServiceScopeFactory scopes, TaxRunService tax, ITaxDataStore data, IAccountRepository accounts, IWealthStore store,
    IMarketSeriesStore series, IFundReportStore funds, IBankMoveStore moves, PaymentSource payments, MetalPrices metals, PageLoads loads, TimeProvider clock)
{
    /// <summary>Reihe mit der Summe der eigenen Einträge in Bereichen, die auch Buchungen haben: Der Rest des Bereichs lässt sich nachrechnen, sie nicht.</summary>
    private const string ManualPrefix = "manual:";
    /// <summary>Reihe mit dem Gewinn oder Verlust offener Futures; keine Buchung nennt ihn, nachrechnen lässt er sich nicht.</summary>
    private const string OpenFutures = "open-futures";
    /// <summary>So lange wartet eine Seite auf frühere Kurse; der Abruf läuft danach weiter, und die nächste Frage bekommt den Rest.</summary>
    private static readonly TimeSpan CoinPatience = TimeSpan.FromSeconds(1), DailyPatience = TimeSpan.FromSeconds(1.5);
    /// <summary>So alt darf ein Tageskurs höchstens sein, um bei einer Störung einzuspringen.</summary>
    private const int LastPriceDays = 7;
    /// <summary>Älter heißt ein Kontostand nicht mehr „live“.</summary>
    private static readonly TimeSpan LiveFor = TimeSpan.FromMinutes(15);
    private static readonly WealthClass[] Booked = [WealthClass.Crypto, WealthClass.Securities];

    internal sealed record Loaded(
        WealthView View, TaxRunService.ComputedRun Computed, IReadOnlyList<Transaction> Transactions, IReadOnlyList<Account> Accounts, IReadOnlyDictionary<Guid, IReadOnlyList<Quote>> Quotes, bool OpenFuturesKnown);

    public async Task<WealthView> GetAsync(CancellationToken cancellationToken) => (await LoadAsync(cancellationToken)).View;

    /// <summary>Geteilt mit allen, die gerade dasselbe laden.</summary>
    private Task<Loaded> LoadAsync(CancellationToken cancellationToken) => loads.WealthAsync(cancellationToken);

    internal async Task<Loaded> ReadAsync(CancellationToken cancellationToken)
    {
        var balancesTask = hub.BalancesAsync(cancellationToken);
        // Der DbContext verträgt keine gleichzeitigen Abfragen; der Hub nutzt eigene.
        var computed = await tax.ComputeAsync(TaxRunRequest.Current(clock), cancellationToken);
        var taxData = await tax.DataAsync(cancellationToken);
        var transactions = taxData.Transactions;
        var accountList = await accounts.ListAsync(cancellationToken);
        var possessions = await store.ListAsync(cancellationToken);
        var allQuotes = await store.QuotesAsync(cancellationToken);
        var quotes = allQuotes.ToDictionary(q => q.Key, q => q.Value[^1]);
        var balances = await balancesTask;

        var assets = computed.Input.Assets;
        var coinQuotes = WealthBuilder.CoinQuotes(transactions, assets, quotes);
        var results = balances.Accounts.SelectMany(a => a.OpenResults.Select(i => i.Asset).Concat(a.LastKnown?.Standing.OpenResults.Keys ?? []));
        var held = WealthBuilder.CoinStock(transactions, assets, taxData.Openings, taxData.EngineDecisions.OwnAccountTransfers).Select(s => assets[s.Key.Asset].Symbol)
            .Concat(balances.Accounts.SelectMany(a => a.Items).Select(i => i.Asset)).Concat(coinQuotes.Select(q => q.Coin)).Concat(results).Distinct().ToList();
        var prices = balances.PricesAtUtc is null ? LivePriceList.Empty : await livePrices.GetAsync(held, cancellationToken);
        var lastPrices = await daily.LatestAsync(held.Where(s => prices.Of(s) is null), Today.AddDays(-LastPriceDays), cancellationToken);
        var (found, complete) = await history.WithinAsync([.. coinQuotes.Select(q => (q.Coin, q.AtUtc))], CoinPatience, cancellationToken);
        var refreshing = balances.Waiting || prices.Waiting || !complete;
        var then = new Dictionary<Guid, decimal>();
        foreach (var q in coinQuotes)
            // Antwortet keine Börse, genügt der Schlusskurs des Tages; ohne ihn spränge der Wert auf den alten Handelskurs.
            if ((found.TryGetValue((q.Coin, q.AtUtc), out var exact) ? exact : await daily.StoredAsync(q.Coin, BerlinTime.DateOf(q.AtUtc), cancellationToken)) is { } price) then[q.AssetId] = price;
        var lastBooking = transactions.GroupBy(t => t.AccountId).ToDictionary(g => g.Key, g => g.Max(t => t.TimestampUtc));
        // Bei einer Störung gilt der letzte bestätigte Stand, solange keine Buchung jünger ist; dann wissen die Buchungen mehr.
        var stored = balances.Accounts.Where(a => a.Error is not null && a.LastKnown is { } known && known.AtUtc >= lastBooking.GetValueOrDefault(a.AccountId)).ToDictionary(a => a.AccountId, a => a.LastKnown!);
        var live = balances.Accounts.Where(a => a.Error is null)
            .ToDictionary(a => a.AccountId, a => (IReadOnlyDictionary<string, decimal>)a.Items.ToDictionary(i => i.Asset, i => i.Amount));
        foreach (var (id, known) in stored) live[id] = known.Standing.Balances;
        var (estimated, openMoves) = await PendingAsync(accountList.Where(a => a.Type == AccountType.Broker && live.ContainsKey(a.Id) && lastBooking.ContainsKey(a.Id) && balances.Accounts.Any(b => b.AccountId == a.Id && b.OnlyCash)),
            transactions, assets, lastBooking, cancellationToken);
        var metalPrices = await metals.GetAsync([.. possessions.Select(p => p.Metal).OfType<Metal>()], cancellationToken);
        var wealth = new WealthInput(
            accountList, computed.Result, transactions, assets, live, prices.Of, quotes, possessions, then)
        {
            OpenResults = balances.Accounts.Where(a => a.Error is null || stored.ContainsKey(a.AccountId)).ToDictionary(a => a.AccountId, a => stored.TryGetValue(a.AccountId, out var known)
                ? known.Standing.OpenResults : a.OpenResults.ToDictionary(i => i.Asset, i => i.Amount)),
            LastPrices = lastPrices, Openings = taxData.Openings, OwnTransfers = taxData.EngineDecisions.OwnAccountTransfers,
            Papers = balances.Accounts.Where(a => live.ContainsKey(a.AccountId)).Select(a => (a.AccountId, Papers: stored.TryGetValue(a.AccountId, out var known) ? known.Standing.Papers : a.Papers)).Where(a => a.Papers is not null).ToDictionary(a => a.AccountId, a => a.Papers!),
            Covers = balances.Accounts.Where(a => a.Covers is not null).ToDictionary(a => a.AccountId, a => a.Covers!),
            Estimated = estimated, Metals = metalPrices, Today = Today,
            CashOnly = balances.Accounts.Where(a => a.OnlyCash).Select(a => a.AccountId).ToHashSet(),
            Positions = balances.Accounts.Where(a => live.ContainsKey(a.AccountId)).Select(a => (a.AccountId, Positions: stored.TryGetValue(a.AccountId, out var known) ? known.Standing.Positions : a.Positions)).Where(a => a.Positions is not null).ToDictionary(a => a.AccountId, a => a.Positions!),
        };
        var (groups, hints) = WealthBuilder.Build(wealth);

        var problems = balances.Accounts.Where(a => a.Error is not null)
            .Select(a => $"{accountList.FirstOrDefault(x => x.Id == a.AccountId)?.Name}: {a.Error} Angezeigt wird der {(stored.ContainsKey(a.AccountId) ? "letzte bekannte Stand" : "Bestand laut Buchungen")}.").ToList();
        if (prices.AtUtc is null && groups.Any(g => g.Class == WealthClass.Crypto)) problems.Add($"Die aktuellen Kurse sind gerade nicht erreichbar.{(lastPrices.Count > 0 ? " Gerechnet wird mit den letzten bekannten." : "")}");

        if (possessions.Any(p => p.Metal is { } m && (metalPrices.GetValueOrDefault(m) is not { } known || known.Day < Today.AddDays(-MetalPrices.MaxAgeDays)))) problems.Add("Der Kurs deiner Edelmetalle ist gerade nicht erreichbar.");

        // Ein unvollständiger Stand ergäbe einen falschen Einbruch im Verlauf.
        if (problems.Count == 0 && !refreshing && groups.Count > 0)
        {
            await store.SaveSnapshotAsync(Today, groups.ToDictionary(g => g.Class, g => g.ValueEur), cancellationToken);
            var open = groups.SelectMany(g => g.Positions).Where(p => p.Basis == WealthBasis.OpenFutures).ToList();
            if (open.All(p => p.ValueEur is not null) && (open.Count > 0 || await series.LastDayAsync(OpenFutures, cancellationToken) is not null))
                await series.SaveAsync(OpenFutures, [new(Today, open.Sum(p => p.ValueEur!.Value))], cancellationToken);
            foreach (var c in Booked)
            {
                var sum = possessions.Where(p => p.Class == c).Sum(p => p.ValueEur);
                if (sum > 0 || await series.LastDayAsync(ManualPrefix + c, cancellationToken) is not null) await series.SaveAsync(ManualPrefix + c, [new(Today, sum)], cancellationToken);
            }
        }

        var view = new WealthView(prices.AtUtc ?? clock.GetUtcNow(), groups.Sum(g => g.ValueEur), groups, hints, problems) { Refreshing = refreshing, Places = [.. accountList.Select(Place)], OpenMoves = openMoves, Futures = WealthBuilder.Futures(wealth) };
        WealthPlace Place(Account a)
        {
            var balance = balances.Accounts.FirstOrDefault(b => b.AccountId == a.Id);
            var last = lastBooking.TryGetValue(a.Id, out var at) ? at : (DateTimeOffset?)null;
            var (source, atUtc) = balance is null || !live.ContainsKey(a.Id) ? (PlaceSource.Bookings, (DateTimeOffset?)null)
                : stored.TryGetValue(a.Id, out var known) ? (PlaceSource.Stored, known.AtUtc)
                : balance.OnlyCash && a.Type != AccountType.Bank ? (PlaceSource.CashLive, balance.AtUtc)
                // Kurz nach dem Start gilt noch der gespeicherte Stand.
                : (clock.GetUtcNow() - balance.AtUtc > LiveFor ? PlaceSource.Stored : PlaceSource.Live, balance.AtUtc);
            return new(a.Id, a.Name, a.Platform, a.Type, source, atUtc, last);
        }

        return new Loaded(view, computed, transactions, accountList, allQuotes,
            balances.Accounts.All(a => a.Error is null) && groups.SelectMany(g => g.Positions).All(p => p.Basis != WealthBasis.OpenFutures || p.ValueEur is not null));
    }

    /// <summary>Bewegungen seit dem letzten Export bei Brokern, deren Guthaben die Bank nennt: erkannte Sparpläne und der offene Rest.</summary>
    private async Task<(List<EstimatedBuy> Estimated, List<OpenMoves> Open)> PendingAsync(
        IEnumerable<Account> brokers, IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Domain.Ledger.Asset> assets, Dictionary<Guid, DateTimeOffset> lastBooking, CancellationToken cancellationToken)
    {
        var (estimated, open) = (new List<EstimatedBuy>(), new List<OpenMoves>());
        foreach (var a in brokers)
        {
            var since = BankSyncService.NewSince(lastBooking[a.Id]);
            var found = (await moves.AmountsAsync(a.Id, since, cancellationToken)).Where(m => m.Currency == "EUR").ToList();
            if (found.Count == 0) continue;
            var (bought, rest) = PendingMoves.Explain(found, PendingMoves.PlansOf([.. transactions.Where(t => t.AccountId == a.Id)], assets), Today);
            estimated.AddRange(bought);
            if (rest.Count > 0) open.Add(new(a.Id, a.Name, rest.Count, rest.Sum(m => m.Amount), rest.Min(m => m.Day)));
        }

        return (estimated, open);
    }

    /// <summary>Wertpapiere im Bestand, erkennbar an ihrer ISIN.</summary>
    public async Task<IReadOnlyList<string>> IsinsAsync(CancellationToken cancellationToken) =>
        [.. (await GetAsync(cancellationToken)).Groups.Where(g => g.Class == WealthClass.Securities).SelectMany(g => g.Positions).Select(p => p.Symbol).OfType<string>().Where(s => s.Length == 12).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>Hält Kurse von Wertpapieren fest, die es in den Buchungen gibt; unbekannte Papiere bringen ihren Kurs selbst mit.</summary>
    public async Task SaveQuotesAsync(IReadOnlyList<(string Isin, decimal EurPrice, DateTimeOffset AtUtc)> quotes, CancellationToken cancellationToken)
    {
        var assets = (await data.GetAssetsAsync(cancellationToken)).Where(a => a.Isin is not null).ToLookup(a => a.Isin!, StringComparer.OrdinalIgnoreCase);
        foreach (var q in quotes)
            foreach (var asset in assets[q.Isin])
                await store.SaveQuoteAsync(asset.Id, new Quote(q.EurPrice, BerlinTime.DateOf(q.AtUtc)), cancellationToken);
    }

    private DateOnly Today => BerlinTime.DateOf(clock.GetUtcNow());

    /// <summary>Verlauf seit der ersten Buchung; fehlende Tageskurse holt der erste Aufruf nach. <c>null</c>, solange es nichts zu zeigen gibt.</summary>
    public async Task<WealthHistory?> HistoryAsync(CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(cancellationToken);
        var taxData = await tax.DataAsync(cancellationToken);
        var assets = loaded.Computed.Input.Assets;
        var quotes = loaded.Quotes.ToDictionary(q => q.Key, q => q.Value);
        foreach (var g in taxData.Prices.Where(p => assets.GetValueOrDefault(p.AssetId)?.Class is AssetClass.Crypto or AssetClass.Stablecoin).GroupBy(p => p.AssetId))
            quotes[g.Key] = g.OrderBy(p => p.TimestampUtc).Select(p => new Quote(p.EurPrice, BerlinTime.DateOf(p.TimestampUtc))).ToList();
        var manual = new Dictionary<WealthClass, IReadOnlyList<SeriesPoint>>();
        foreach (var c in Booked) manual[c] = await series.LoadAsync(ManualPrefix + c, cancellationToken);

        var builder = new WealthHistoryBuilder(new WealthHistoryInput(loaded.Transactions, assets, loaded.View.Groups.SelectMany(g => g.Positions).ToList(), Today)
        {
            Openings = taxData.Openings, OwnTransfers = taxData.EngineDecisions.OwnAccountTransfers, Snapshots = await store.SnapshotsAsync(cancellationToken), Quotes = quotes, Manual = manual,
            OpenFutures = await series.LoadAsync(OpenFutures, cancellationToken), OpenFuturesKnown = loaded.OpenFuturesKnown,
        });
        var midnightTask = MidnightAsync(builder.Needs, cancellationToken);
        var (prices, complete) = await DailyAsync(builder.Needs, PlatformsOf(loaded.Accounts), cancellationToken);
        var (midnight, allMidnight) = await midnightTask;
        return builder.Build((coin, day) => day == Today.AddDays(-1) && midnight.TryGetValue(coin, out var price) ? price : prices.Of(coin, day)) is { } result ? result with { Incomplete = prices.Failed, Refreshing = loaded.View.Refreshing || !complete || !allMidnight } : null;
    }

    /// <summary>Tageskurse; fehlende lädt ein eigener Lauf mit eigenem Datenbankkontext. Dauert er zu lange, gilt vorerst, was schon gespeichert ist.</summary>
    private async Task<(DailyCoinPrices.Result Prices, bool Complete)> DailyAsync(
        IReadOnlyDictionary<string, (DateOnly From, DateOnly To)> needs, IReadOnlyCollection<string> platforms, CancellationToken cancellationToken)
    {
        DailyCoinPrices.Result? own = null;
        var run = dailyState.Run.Start(async () =>
        {
            await using var scope = scopes.CreateAsyncScope();
            own = await scope.ServiceProvider.GetRequiredService<DailyCoinPrices>().GetAsync(needs, platforms, CancellationToken.None);
        });
        // War es der Lauf einer anderen Anfrage, kann hier noch etwas fehlen.
        return await SingleRun.WithinAsync(run, DailyPatience, cancellationToken) && own is not null ? (own, true) : (await daily.StoredAsync(needs.Keys, cancellationToken), false);
    }

    /// <summary>
    /// Kurse um 0 Uhr Berliner Zeit, der Vergleich für „heute“. Die Tageskerzen der Börsen enden erst um 1 oder 2 Uhr; bis dahin kann ein großer Teil der
    /// Bewegung des Tages schon gelaufen sein. Ohne Euro-Kurs für einen Coin bleibt es bei der Tageskerze.
    /// </summary>
    private async Task<(Dictionary<string, decimal> Prices, bool Complete)> MidnightAsync(IReadOnlyDictionary<string, (DateOnly From, DateOnly To)> needs, CancellationToken cancellationToken)
    {
        var at = BerlinTime.ToUtc(Today, TimeOnly.MinValue);
        var (found, complete) = await history.WithinAsync([.. needs.Where(n => n.Value.To >= Today.AddDays(-1)).Select(n => (n.Key, at))], DailyPatience, cancellationToken);
        return (found.ToDictionary(f => f.Key.Coin, f => f.Value, StringComparer.OrdinalIgnoreCase), complete);
    }

    /// <summary>Geldfluss je Monat aus Buchungen, Bankumsätzen und den Kartenzahlungen im Export von Trade Republic; <c>null</c> ohne Buchungen.</summary>
    public async Task<CashFlowView?> CashFlowAsync(CancellationToken cancellationToken)
    {
        var (input, accountList) = await payments.LoadAsync(cancellationToken);
        var needs = CashFlow.Needs(input.Transactions, input.Assets);
        var (prices, complete) = needs.Count == 0 ? (null, true) : await DailyAsync(needs, PlatformsOf(accountList), cancellationToken);
        var flow = CashFlow.Build(input, (coin, day) => prices?.Of(coin, day));
        return flow is null ? null : flow with { Refreshing = !complete };
    }

    /// <summary>Gebühren, Funding und einbehaltene Steuern je Konto; Beträge in Coins vor <paramref name="since"/> können fehlen.</summary>
    public async Task<(IReadOnlyList<AccountCost> Costs, bool Complete)> CostsAsync(CashFlowInput input, IReadOnlyList<Account> accountList, DateOnly since, CancellationToken cancellationToken)
    {
        var needs = CashFlow.CostNeeds(input.Transactions, input.Assets, since);
        var (prices, complete) = needs.Count == 0 ? (null, true) : await DailyAsync(needs, PlatformsOf(accountList), cancellationToken);
        return (CashFlow.Costs(input, (coin, day) => prices?.Of(coin, day)), complete);
    }

    private static HashSet<string> PlatformsOf(IReadOnlyList<Account> accountList) => accountList.Select(a => a.Platform).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Was über alle Fonds und Aktien zusammen im Depot steckt; <c>null</c> ohne Wertpapiere.</summary>
    public async Task<DepotView?> DepotAsync(CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(cancellationToken);
        var assets = loaded.Computed.Input.Assets;
        var items = loaded.View.Groups.Where(g => g.Class == WealthClass.Securities).SelectMany(g => g.Positions)
            .Select(p => new DepotItem(p.Name, p.AssetId is { } id ? assets[id].Isin : null, p.AssetId is { } asset ? assets[asset].Class : null, p.ValueEur)).ToArray();
        if (items.Length == 0) return null;
        return DepotLens.Look(items, (await funds.LoadAsync(FundIndexes.Files, cancellationToken)).ToDictionary(r => r.Fund));
    }

    /// <summary>Speichert einen Kurs für ein Wertpapier; <c>false</c>, wenn es das Wertpapier nicht gibt.</summary>
    public async Task<bool> SaveQuoteAsync(Guid assetId, decimal price, CancellationToken cancellationToken)
    {
        if (!(await data.GetAssetsAsync(cancellationToken)).Any(a => a.Id == assetId && a.Class is AssetClass.Stock or AssetClass.Etf or AssetClass.Etn or AssetClass.Derivative))
            return false;
        await store.SaveQuoteAsync(assetId, new Quote(price, Today), cancellationToken);
        return true;
    }
}
