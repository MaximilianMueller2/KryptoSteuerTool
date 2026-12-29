using KryptoSteuer.Application.Finance;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Das Wichtigste aus dem Finanzplan für seinen Überblick und die Startseite.</summary>
public sealed class HintService(FinanceService finance, PlanService plan, IdeaService ideas, TimeProvider clock)
{
    public async Task<HintsView> GetAsync(CancellationToken cancellationToken) =>
        Hints.Of(await finance.SpendingAsync(cancellationToken), await plan.GetAsync(cancellationToken), await ideas.GetAsync(cancellationToken), BerlinTime.DateOf(clock.GetUtcNow()));
}
