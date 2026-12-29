using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Das Wichtigste aus dem Finanzplan für seinen Überblick und die Startseite.</summary>
public sealed class HintService(FinanceService finance, PlanService plan, IdeaService ideas, WealthService wealth, TimeProvider clock)
{
    public async Task<HintsView> GetAsync(CancellationToken cancellationToken)
    {
        var data = await finance.LoadAsync(cancellationToken);
        var (money, computed) = await wealth.WithTaxAsync(cancellationToken);
        return Hints.Of(data.Spending, await plan.GetAsync(data.Spending, money, cancellationToken), await ideas.GetAsync(data, money, computed, cancellationToken), BerlinTime.DateOf(clock.GetUtcNow()));
    }
}
