using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Wealth;

/// <summary>Cockpit: holt Kontostände und Kurse, stellt alle Besitztümer zusammen und hält den Stand des Tages für den Verlauf fest.</summary>
public sealed class WealthService(
    ExchangeHub hub, ILivePriceSource livePrices, CoinHistory history, TaxRunService tax, ITaxDataStore data, IAccountRepository accounts, IWealthStore store, TimeProvider clock)
{
    public async Task<WealthView> GetAsync(CancellationToken cancellationToken)
    {
        var balancesTask = hub.BalancesAsync(cancellationToken);
        // Der DbContext verträgt keine gleichzeitigen Abfragen; der Hub nutzt eigene.
        var computed = await tax.ComputeAsync(new TaxRunRequest { Year = clock.GetUtcNow().Year }, cancellationToken);
        var transactions = (await tax.DataAsync(cancellationToken)).Transactions;
        var accountList = await accounts.ListAsync(cancellationToken);
        var possessions = await store.ListAsync(cancellationToken);
        var quotes = await store.QuotesAsync(cancellationToken);
        var balances = await balancesTask;

        var assets = computed.Input.Assets;
        var coinQuotes = WealthBuilder.CoinQuotes(transactions, assets, quotes);
        var held = computed.Result.Lots.Where(l => l.RemainingQuantity > 0).Select(l => assets[l.AssetId].Symbol).Concat(balances.Accounts.SelectMany(a => a.Items).Select(i => i.Asset)).Concat(coinQuotes.Select(q => q.Coin));
        var prices = balances.PricesAtUtc is null ? LivePriceList.Empty : await livePrices.GetAsync([.. held.Distinct()], cancellationToken);
        var then = new Dictionary<Guid, decimal>();
        foreach (var q in coinQuotes)
            if (await history.FindAsync(q.Coin, q.AtUtc, cancellationToken) is { } price) then[q.AssetId] = price;
        var live = balances.Accounts.Where(a => a.Error is null)
            .ToDictionary(a => a.AccountId, a => (IReadOnlyDictionary<string, decimal>)a.Items.ToDictionary(i => i.Asset, i => i.Amount));
        var (groups, hints) = WealthBuilder.Build(new WealthInput(
            accountList, computed.Result, transactions, assets, live, prices.Of, quotes, possessions, then));

        var problems = balances.Accounts.Where(a => a.Error is not null)
            .Select(a => $"{accountList.FirstOrDefault(x => x.Id == a.AccountId)?.Name}: {a.Error} Angezeigt wird der Bestand laut Buchungen.").ToList();
        if (prices.AtUtc is null && groups.Any(g => g.Class == WealthClass.Crypto)) problems.Add("Die aktuellen Kurse sind gerade nicht erreichbar.");

        // Ein unvollständiger Stand ergäbe einen falschen Einbruch im Verlauf.
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        if (problems.Count == 0 && groups.Count > 0)
            await store.SaveSnapshotAsync(today, groups.ToDictionary(g => g.Class, g => g.ValueEur), cancellationToken);

        return new WealthView(prices.AtUtc ?? clock.GetUtcNow(), groups.Sum(g => g.ValueEur), groups, hints, problems, History(await store.SnapshotsAsync(cancellationToken)));
    }

    private static List<WealthDay> History(IReadOnlyList<WealthSnapshot> snapshots) =>
        snapshots.GroupBy(s => s.Day).OrderBy(g => g.Key).Select(g => new WealthDay(g.Key, g.Sum(s => s.ValueEur), g.ToDictionary(s => s.Class, s => s.ValueEur))).ToList();

    /// <summary>Speichert einen Kurs für ein Wertpapier; <c>false</c>, wenn es das Wertpapier nicht gibt.</summary>
    public async Task<bool> SaveQuoteAsync(Guid assetId, decimal price, CancellationToken cancellationToken)
    {
        if (!(await data.GetAssetsAsync(cancellationToken)).Any(a => a.Id == assetId && a.Class is AssetClass.Stock or AssetClass.Etf or AssetClass.Etn or AssetClass.Derivative))
            return false;
        await store.SaveQuoteAsync(assetId, new Quote(price, BerlinTime.DateOf(clock.GetUtcNow())), cancellationToken);
        return true;
    }
}
