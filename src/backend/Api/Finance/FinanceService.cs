using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Banking;
using KryptoSteuer.Importers.TradeRepublic;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Lädt, woraus Geldfluss und Finanzplan entstehen: Buchungen, Bankumsätze und Kartenzahlungen.</summary>
public sealed class PaymentSource(TaxRunService tax, ITaxDataStore data, IAccountRepository accounts, IBankMoveStore moves, TimeProvider clock)
{
    public async Task<(CashFlowInput Input, IReadOnlyList<Account> Accounts)> LoadAsync(CancellationToken cancellationToken)
    {
        var taxData = await tax.DataAsync(cancellationToken);
        var list = await accounts.ListAsync(cancellationToken);
        var cards = list.Any(a => string.Equals(a.Platform, "TradeRepublic", StringComparison.OrdinalIgnoreCase))
            ? (await data.GetRawRecordsAsync(TradeRepublicCsvImporter.SourceName, "", cancellationToken)).Select(r => TradeRepublicCsvImporter.CardPaymentOf(r.AccountId, r.Record)).OfType<CardPayment>().ToList() : [];
        return (new CashFlowInput(taxData.Transactions, taxData.AssetsById, BerlinTime.DateOf(clock.GetUtcNow()))
        {
            Banks = list.Where(a => a.Type == AccountType.Bank).Select(a => a.Id).ToHashSet(), Moves = await moves.ListAsync(null, DateOnly.MinValue, int.MaxValue, cancellationToken), Cards = cards,
            OwnIbans = list.Where(a => a.Type != AccountType.Wallet && !string.IsNullOrWhiteSpace(a.Identifier)).DistinctBy(a => a.Identifier).ToDictionary(a => a.Identifier!, a => a.Id),
        }, list);
    }
}

/// <summary>Alles, woraus die Rechnungen des Finanzplans entstehen. Wer mehrere davon braucht, lädt es einmal und reicht es weiter.</summary>
/// <param name="Spending"><c>null</c> ohne Zahlungen.</param>
public sealed record FinanceData(CashFlowInput Input, IReadOnlyList<Account> Accounts, SpendingView? Spending);

/// <summary>Finanzplan: Zahlungen des Alltags mit Kategorie. Nur Anzeige, geht nie in Steuer oder Report ein, an eine KI nur über <see cref="MoneyBrief"/> nach Einwilligung.</summary>
public sealed class FinanceService(PaymentSource source, IFinanceStore store, IExchangeSyncStore connections, PageLoads loads, TimeProvider clock)
{
    public async Task<SpendingView?> SpendingAsync(CancellationToken cancellationToken) => (await LoadAsync(cancellationToken)).Spending;

    /// <summary>Geteilt mit allen, die gerade dasselbe laden.</summary>
    public Task<FinanceData> LoadAsync(CancellationToken cancellationToken) => loads.FinanceAsync(cancellationToken);

    internal async Task<FinanceData> ReadAsync(CancellationToken cancellationToken)
    {
        var (input, list) = await source.LoadAsync(cancellationToken);
        return new(input, list, await SpendingOfAsync(input, cancellationToken));
    }

    private async Task<SpendingView?> SpendingOfAsync(CashFlowInput input, CancellationToken cancellationToken)
    {
        var payments = Payments.From(input);
        if (payments.Count == 0) return null;
        var rules = await store.ReadAsync<CategoryRules>(FinanceDocuments.CategoryRules, cancellationToken) ?? CategoryRules.Empty;
        var bank = input.Moves.Where(m => input.Banks.Contains(m.Move.AccountId)).ToList();
        var dismissed = (await store.ReadAsync<FinanceDecisions>(FinanceDocuments.Decisions, cancellationToken))?.Dismissed.Keys;
        var plan = await store.ReadAsync<FinancePlan>(FinanceDocuments.Plan, cancellationToken) ?? FinancePlan.Empty;
        var view = Spending.Build(payments, rules, await KnownUntilAsync(input, payments, cancellationToken), bank.Count > 0 ? bank.Min(m => m.Move.Day) : null, bank.Count(m => m.Move.Currency != "EUR"), input.Today, plan.MainAccountId);
        if (view is null) return null;
        view = view with { Dismissed = [.. dismissed ?? []] };
        return view with { Saving = SavingRate.Of(view, plan, input.Today, StandingSavings.Of(view, input)) };
    }

    /// <summary>Die Quelle, die am weitesten zurückliegt, bestimmt, bis wann nichts fehlt. Eine Bank ist bis zum Tag vor dem letzten Abruf vollständig, auch ohne neue Umsätze; der Tag selbst läuft noch.</summary>
    private async Task<DateOnly> KnownUntilAsync(CashFlowInput input, IReadOnlyList<Payment> payments, CancellationToken cancellationToken)
    {
        var until = input.Today.AddDays(-1);
        foreach (var account in payments.GroupBy(p => p.AccountId))
        {
            var last = account.Max(p => p.Day);
            if (input.Transactions.Where(t => t.AccountId == account.Key).Select(t => BerlinTime.DateOf(t.TimestampUtc)).DefaultIfEmpty().Max() is var booked && booked > last) last = booked;
            if (input.Banks.Contains(account.Key) && (await connections.GetCredentialAsync(account.Key, BankSyncService.ProviderKey, cancellationToken))?.LastSyncAtUtc is { } sync && BerlinTime.DateOf(sync).AddDays(-1) is var complete && complete > last) last = complete;
            if (last < until) until = last;
        }
        return until;
    }

    /// <summary>Blendet einen Hinweis dauerhaft aus oder zeigt ihn wieder.</summary>
    public Task DismissAsync(string id, bool dismissed, CancellationToken cancellationToken) => store.UpdateAsync<FinanceDecisions>(FinanceDocuments.Decisions, before =>
    {
        var all = new Dictionary<string, DateOnly>(before?.Dismissed ?? new Dictionary<string, DateOnly>());
        if (!dismissed) all.Remove(id);
        else all.TryAdd(id, BerlinTime.DateOf(clock.GetUtcNow()));
        return new(all, before?.Accepted);
    }, cancellationToken);

    /// <summary>Ordnet eine Zahlung zu, mit <paramref name="all"/> alle desselben Ladens, mit <paramref name="same"/> alle mit diesem Betrag beim selben Empfänger. Ohne Kategorie gilt wieder, was die App erkennt. <paramref name="name"/>: eigener Name, leer nimmt ihn zurück, <c>null</c> lässt ihn, wie er ist. <c>false</c>, wenn es die Zahlung nicht gibt.</summary>
    public async Task<bool> AssignAsync(string paymentId, PaymentCategory? category, bool all, bool same, string? name, CancellationToken cancellationToken)
    {
        var payment = Payments.From((await source.LoadAsync(cancellationToken)).Input).FirstOrDefault(p => p.Id == paymentId);
        if (payment is null) return false;
        // Ohne Namen lässt sich keine Regel bilden; dann gilt die Zuordnung nur hier.
        var shop = Merchants.ShopOf(payment)?.Key;
        var series = shop is null ? null : People.SeriesKey(shop, payment.Amount);
        var merchant = category is null || (all && !same) ? shop : same ? series : null;
        await store.UpdateAsync<CategoryRules>(FinanceDocuments.CategoryRules, before =>
        {
            var (merchants, payments) = (new Dictionary<string, PaymentCategory>(before?.Merchants ?? CategoryRules.Empty.Merchants), new Dictionary<string, PaymentCategory>(before?.Payments ?? CategoryRules.Empty.Payments));
            payments.Remove(paymentId);
            if (category is null)
            {
                if (merchant is not null) merchants.Remove(merchant);
                if (series is not null) merchants.Remove(series);
                // Regeln aus der Zeit, als jede Filiale einzeln zählte.
                if (Merchants.KeyOf(payment) is { } former) merchants.Remove(former);
            }
            else if (merchant is not null) merchants[merchant] = category.Value;
            else payments[paymentId] = category.Value;
            var names = new Dictionary<string, string>(before?.Names ?? new Dictionary<string, string>());
            if (name is not null)
            {
                names.Remove(paymentId);
                var whole = all || same || category is null ? shop : null;
                if (whole is not null) names.Remove(whole);
                if (name.Length > 0) names[whole ?? paymentId] = name;
            }

            return new(merchants, payments, names) { Sorted = before?.Sorted };
        }, cancellationToken);
        return true;
    }
}

/// <summary>Freies Geld, Reserve und Ziele aus Bankumsätzen, Vermögen und wenigen eigenen Angaben.</summary>
public sealed class PlanService(FinanceService finance, WealthService wealth, IFinanceStore store, IAccountRepository accounts, TimeProvider clock)
{
    private const int MostGoals = 20, MostHabits = 10;

    public async Task<BudgetView?> GetAsync(CancellationToken cancellationToken) =>
        await finance.SpendingAsync(cancellationToken) is { BankSince: not null } spending ? await GetAsync(spending, await wealth.GetAsync(cancellationToken), cancellationToken) : null;

    /// <summary>Dasselbe aus schon Geladenem.</summary>
    public async Task<BudgetView?> GetAsync(SpendingView? spending, WealthView money, CancellationToken cancellationToken)
    {
        if (spending is not { BankSince: not null }) return null;
        var plan = await store.ReadAsync<FinancePlan>(FinanceDocuments.Plan, cancellationToken) ?? FinancePlan.Empty;
        return Budgets.Build(spending, plan, Holdings.From(money), BerlinTime.DateOf(clock.GetUtcNow()))! with { Refreshing = money.Refreshing };
    }

    /// <param name="reserveMonths">Ohne Angabe bemisst die App die Reserve selbst.</param>
    public Task SaveAsync(decimal? income, int? reserveMonths, CancellationToken cancellationToken) => ChangeAsync(p => p with { Income = income, ReserveMonths = reserveMonths ?? FinancePlan.Empty.ReserveMonths, ReserveChosen = reserveMonths is not null }, cancellationToken);

    /// <summary>Vereinbart die Sparrate als Prozentsatz oder Betrag; ohne beides gilt, was die App selbst erkennt, mit <paramref name="off"/> gar keine.</summary>
    public Task SaveRateAsync(decimal? percent, decimal? eur, bool off, CancellationToken cancellationToken) => ChangeAsync(p => p with { SavingPercent = percent, SavingEur = percent is null ? eur : null, SavingOff = off && percent is null && eur is null }, cancellationToken);

    /// <returns>Was dagegen spricht, sonst <c>null</c>.</returns>
    public async Task<string?> SaveHabitAsync(string name, decimal perMonth, CancellationToken cancellationToken)
    {
        string? problem = null;
        await ChangeAsync(p =>
        {
            var habits = p.Habits ?? [];
            problem = habits.Count >= MostHabits ? $"Mehr als {MostHabits} eigene Angaben sind nicht möglich." : null;
            return problem is null ? p with { Habits = [.. habits, new(Guid.NewGuid(), name, perMonth)] } : p;
        }, cancellationToken);
        return problem;
    }

    public Task DeleteHabitAsync(Guid id, CancellationToken cancellationToken) => ChangeAsync(p => p with { Habits = [.. (p.Habits ?? []).Where(h => h.Id != id)] }, cancellationToken);

    /// <summary>Legt das Hauptkonto fest; ohne Konto erkennt die App es wieder selbst.</summary>
    /// <returns>Was dagegen spricht, sonst <c>null</c>.</returns>
    public async Task<string?> SaveMainAsync(Guid? accountId, CancellationToken cancellationToken)
    {
        if (accountId is { } id && !(await accounts.ListAsync(cancellationToken)).Any(a => a.Id == id && a.Type == AccountType.Bank)) return "Dieses Bankkonto gibt es nicht.";
        await ChangeAsync(p => p with { MainAccountId = accountId }, cancellationToken);
        return null;
    }

    /// <returns>Was dagegen spricht, sonst <c>null</c>.</returns>
    public async Task<string?> SaveGoalAsync(Guid? id, string name, decimal target, DateOnly? by, decimal saved, Guid? accountId, CancellationToken cancellationToken)
    {
        if (accountId is { } account && (await accounts.ListAsync(cancellationToken)).All(a => a.Id != account)) return "Dieses Konto gibt es nicht.";
        string? problem = null;
        await ChangeAsync(p =>
        {
            var before = p.Goals.FirstOrDefault(g => g.Id == id);
            problem = id is not null && before is null ? "Dieses Ziel gibt es nicht mehr."
                // Sonst zählte derselbe Stand zweimal.
                : accountId is not null && p.Goals.Any(g => g.Id != id && g.AccountId == accountId) ? "Dieses Konto gehört schon zu einem anderen Ziel."
                : before is null && p.Goals.Count >= MostGoals ? $"Mehr als {MostGoals} Ziele sind nicht möglich." : null;
            if (problem is not null) return p;
            var goal = new SavingsGoal(before?.Id ?? Guid.NewGuid(), name, target, by, saved, before is not null && before.Saved == saved ? before.SavedOn : BerlinTime.DateOf(clock.GetUtcNow()), accountId);
            return p with { Goals = before is null ? [.. p.Goals, goal] : [.. p.Goals.Select(g => g.Id == goal.Id ? goal : g)] };
        }, cancellationToken);
        return problem;
    }

    public Task DeleteGoalAsync(Guid id, CancellationToken cancellationToken) => ChangeAsync(p => p with { Goals = [.. p.Goals.Where(g => g.Id != id)] }, cancellationToken);

    private Task ChangeAsync(Func<FinancePlan, FinancePlan> change, CancellationToken cancellationToken) => store.UpdateAsync<FinancePlan>(FinanceDocuments.Plan, before => change(before ?? FinancePlan.Empty), cancellationToken);
}
