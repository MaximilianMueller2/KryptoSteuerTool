using KryptoSteuer.Api.Knowledge;
using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Fahrplan, Bilanz, Versicherungen und Prüftermine: lädt einmal, was der Finanzplan ohnehin kennt, und merkt sich die freiwilligen Angaben. Kennt außer dem Preisanstieg bewusst keine Marktdaten.</summary>
public sealed class AdviceService(FinanceService finance, PlanService plan, WealthService wealth, IFinanceStore store, IWealthStore days, IMarketSeriesStore series, TimeProvider clock)
{
    /// <returns><c>null</c> ohne Bankumsätze: Ohne sie wäre jede Aussage geraten.</returns>
    public async Task<AdviceView?> GetAsync(CancellationToken cancellationToken)
    {
        var data = await finance.LoadAsync(cancellationToken);
        if (data.Spending is not { BankSince: not null } spending) return null;
        var money = await wealth.GetAsync(cancellationToken);
        var budget = (await plan.GetAsync(spending, money, cancellationToken))!;
        var notes = await store.ReadAsync<AdviceNotes>(FinanceDocuments.Advice, cancellationToken) ?? AdviceNotes.Empty;
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        var balance = Balance.Of(money);
        var protection = Protection.Of(spending, notes, Holdings.From(money).Debts);
        var checkup = Checkup.Of(balance, budget, spending.Saving, protection.Debts, await GermanPrices.LastYearAsync(series, cancellationToken));
        // Ein lückenhafter Stand sähe aus wie ein Verlust.
        var worth = money.Refreshing || money.Problems.Count > 0 || money.Groups.Count == 0 ? null : new WorthDay(today, money.Groups.ToDictionary(g => g.Class, g => g.ValueEur));
        var reviews = Reviews.Of(spending, budget, spending.Saving, protection, checkup, worth, Reviews.Days(await days.SnapshotsAsync(cancellationToken)), notes, today);
        return new(checkup, balance, protection, reviews) { Refreshing = money.Refreshing };
    }

    /// <summary>Ohne <paramref name="has"/> gilt wieder, was die Umsätze sagen.</summary>
    public Task SaveCoverAsync(CoverKind kind, bool? has, CancellationToken cancellationToken) => ChangeAsync(n =>
    {
        var covers = new Dictionary<CoverKind, bool>(n.Covers ?? new Dictionary<CoverKind, bool>());
        if (has is { } known) covers[kind] = known;
        else covers.Remove(kind);
        return n with { Covers = covers };
    }, cancellationToken);

    /// <summary>Wer das Jahr durchgeht, hat auch Vierteljahr und Monat gesehen.</summary>
    /// <param name="done"><c>false</c> nimmt es für genau diesen Abschnitt zurück.</param>
    public Task SaveReviewAsync(ReviewSpan span, bool done, CancellationToken cancellationToken) => ChangeAsync(n =>
    {
        var reviewed = new Dictionary<ReviewSpan, DateOnly>(n.Reviewed ?? new Dictionary<ReviewSpan, DateOnly>());
        if (!done) reviewed.Remove(span);
        else foreach (var s in Enum.GetValues<ReviewSpan>().Where(s => s <= span)) reviewed[s] = BerlinTime.DateOf(clock.GetUtcNow());
        return n with { Reviewed = reviewed };
    }, cancellationToken);

    private Task ChangeAsync(Func<AdviceNotes, AdviceNotes> change, CancellationToken cancellationToken) => store.UpdateAsync<AdviceNotes>(FinanceDocuments.Advice, before => change(before ?? AdviceNotes.Empty), cancellationToken);
}
