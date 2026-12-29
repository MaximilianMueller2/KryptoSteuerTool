using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Das Wichtigste aus dem Finanzplan für seinen Überblick und die Startseite.</summary>
public sealed class HintService(FinanceService finance, PlanService plan, IdeaService ideas, WealthService wealth, IFinanceStore store, TimeProvider clock)
{
    public async Task<HintsView> GetAsync(CancellationToken cancellationToken)
    {
        var data = await finance.LoadAsync(cancellationToken);
        var (money, computed) = await wealth.WithTaxAsync(cancellationToken);
        var last = (await store.ReadAsync<AdviceNotes>(FinanceDocuments.Advice, cancellationToken))?.Reviewed?.GetValueOrDefault(ReviewSpan.Month);
        return Hints.Of(data.Spending, await plan.GetAsync(data.Spending, money, cancellationToken), await ideas.GetAsync(data, money, computed, cancellationToken), BerlinTime.DateOf(clock.GetUtcNow()),
            last is { } day && day != default ? Reviews.NextOf(ReviewSpan.Month, day) : null);
    }
}
