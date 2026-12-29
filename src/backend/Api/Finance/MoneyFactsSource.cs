using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Trägt die eigenen Zahlen zusammen. Was davon eine KI sehen darf, entscheidet allein <see cref="MoneyBrief"/>.</summary>
public sealed class MoneyFactsSource(FinanceService finance, PlanService plan, IdeaService ideas, WealthService wealth, TimeProvider clock) : IMoneyFacts
{
    public async Task<MoneyFacts?> LoadAsync(CancellationToken cancellationToken) =>
        await finance.SpendingAsync(cancellationToken) is { BankSince: not null } spending && await plan.GetAsync(cancellationToken) is { } budget
            ? new(spending, budget, await ideas.GetAsync(cancellationToken), await wealth.GetAsync(cancellationToken), BerlinTime.DateOf(clock.GetUtcNow())) : null;
}
