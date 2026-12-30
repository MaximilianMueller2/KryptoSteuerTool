using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Trägt die eigenen Zahlen zusammen. Was davon eine KI sehen darf, entscheidet allein <see cref="MoneyBrief"/>.</summary>
public sealed class MoneyFactsSource(FinanceService finance, PlanService plan, IdeaService ideas, WealthService wealth, TimeProvider clock) : IMoneyFacts
{
    public async Task<MoneyFacts?> LoadAsync(CancellationToken cancellationToken)
    {
        var data = await finance.LoadAsync(cancellationToken);
        if (data.Spending is not { BankSince: not null } spending) return null;
        var money = await wealth.GetAsync(cancellationToken);
        return await plan.GetAsync(spending, money, cancellationToken) is { } budget ? new(spending, budget, await ideas.GetAsync(data, money, cancellationToken), BerlinTime.DateOf(clock.GetUtcNow())) : null;
    }
}
