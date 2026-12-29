using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;

namespace KryptoSteuer.Api.Finance;

/// <summary>Der Finanzberater: lädt einmal, was der Finanzplan ohnehin kennt, und merkt sich die freiwilligen Angaben.</summary>
public sealed class AdviceService(FinanceService finance, PlanService plan, WealthService wealth, IFinanceStore store, IMarketSeriesStore series)
{
    private static readonly string Inflation = StoryIds.Oecd(StoryIds.Prices, "deu");
    private const int InflationMonths = 12;

    /// <returns><c>null</c> ohne Bankumsätze: Ohne sie wäre jede Aussage geraten.</returns>
    public async Task<AdviceView?> GetAsync(CancellationToken cancellationToken)
    {
        var data = await finance.LoadAsync(cancellationToken);
        if (data.Spending is not { BankSince: not null } spending) return null;
        var money = await wealth.GetAsync(cancellationToken);
        var budget = (await plan.GetAsync(spending, money, cancellationToken))!;
        var notes = await store.ReadAsync<AdviceNotes>(FinanceDocuments.Advice, cancellationToken) ?? AdviceNotes.Empty;
        var balance = Balance.Of(money, id => data.Input.Assets.TryGetValue(id, out var asset) ? asset.Class : null);
        var protection = Protection.Of(spending, notes, Holdings.From(money).Debts);
        var prices = (await series.LoadAsync(Inflation, cancellationToken)).TakeLast(InflationMonths).Select(p => (double)p.Value).ToList();
        return new(Checkup.Of(balance, budget, spending.Saving, protection, prices.Count == InflationMonths ? prices.Average() : null), balance, protection) { Refreshing = money.Refreshing };
    }

    public Task SaveLifeAsync(LifeFacts? life, CancellationToken cancellationToken) => ChangeAsync(n => n with { Life = life }, cancellationToken);

    /// <summary>Ohne <paramref name="has"/> gilt wieder, was die Umsätze sagen.</summary>
    public Task SaveCoverAsync(CoverKind kind, bool? has, CancellationToken cancellationToken) => ChangeAsync(n =>
    {
        var covers = new Dictionary<CoverKind, bool>(n.Covers ?? new Dictionary<CoverKind, bool>());
        if (has is { } known) covers[kind] = known;
        else covers.Remove(kind);
        return n with { Covers = covers };
    }, cancellationToken);

    private Task ChangeAsync(Func<AdviceNotes, AdviceNotes> change, CancellationToken cancellationToken) => store.UpdateAsync<AdviceNotes>(FinanceDocuments.Advice, before => change(before ?? AdviceNotes.Empty), cancellationToken);
}
