using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Wofür gespart wird.</summary>
/// <param name="By">Bis wann; <c>null</c> ohne Termin.</param>
/// <param name="Saved">Eigene Angabe, was schon da ist; ohne Bedeutung, wenn ein Konto dafür da ist.</param>
/// <param name="AccountId">Konto, das nur für dieses Ziel da ist; dann zählt sein Stand.</param>
public sealed record SavingsGoal(Guid Id, string Name, decimal Target, DateOnly? By, decimal Saved, DateOnly SavedOn, Guid? AccountId);

/// <summary>Eigene Angaben zum Finanzplan.</summary>
/// <param name="Income">Netto im Monat; <c>null</c>, solange die gemessenen Einnahmen gelten.</param>
/// <param name="ReserveMonths">So viele Monate soll die Reserve reichen.</param>
/// <param name="MainAccountId">Bankkonto, auf dem das Einkommen ankommt; <c>null</c>, solange die App es selbst erkennt.</param>
/// <param name="SavingPercent">Vereinbarte Sparrate in Prozent des Einkommens; höchstens eins von beiden ist gesetzt.</param>
/// <param name="SavingEur">Vereinbarter Betrag im Monat.</param>
/// <param name="Habits">Eigene Angaben zu Gewohnheiten, die in keiner Zahlung einzeln stehen; <c>null</c> in älteren Ständen.</param>
public sealed record FinancePlan(decimal? Income, int ReserveMonths, IReadOnlyList<SavingsGoal> Goals, Guid? MainAccountId = null, decimal? SavingPercent = null, decimal? SavingEur = null, IReadOnlyList<OwnHabit>? Habits = null)
{
    /// <summary>Kein Sparziel, auch nicht das von selbst erkannte.</summary>
    public bool SavingOff { get; init; }
    /// <summary><c>false</c>: Wie lange die Reserve reichen soll, hat noch niemand festgelegt; dann richtet sie sich nach den eigenen Schwankungen. In älteren Ständen <c>null</c>, dort gilt die Angabe.</summary>
    public bool? ReserveChosen { get; init; }

    public static readonly FinancePlan Empty = new(null, Budgets.UsualReserve, []) { ReserveChosen = false };
}

/// <param name="Value">Alles auf dem Konto.</param>
/// <param name="Cash">Davon Geld.</param>
public sealed record AccountMoney(decimal Value, decimal Cash);

/// <param name="Cash">Alles verfügbare Geld; <c>null</c>, wenn keins bekannt ist.</param>
public sealed record Holdings(decimal? Cash, IReadOnlyDictionary<Guid, AccountMoney> Accounts)
{
    /// <summary>Kredite mit bekanntem Zins. Positionen nennen Schulden als positiven Betrag, erst die Summe der Gruppe zieht sie ab.</summary>
    public IReadOnlyList<OpenDebt> Debts { get; init; } = [];

    public static Holdings From(WealthView wealth)
    {
        var known = wealth.Groups.SelectMany(g => g.Positions).Where(p => p.ValueEur is not null).ToList();
        var cash = known.Where(p => p.Class == WealthClass.Cash).ToList();
        return new(cash.Count == 0 ? null : cash.Sum(p => p.ValueEur!.Value), known.Where(p => p.AccountId is not null && p.Class != WealthClass.Debt).GroupBy(p => p.AccountId!.Value)
            .ToDictionary(g => g.Key, g => new AccountMoney(g.Sum(p => p.ValueEur!.Value), g.Where(p => p.Class == WealthClass.Cash).Sum(p => p.ValueEur!.Value))))
        {
            Debts = [.. known.Where(p => p is { Class: WealthClass.Debt, Loan: not null, ValueEur: > 0 }).Select(p => new OpenDebt(p.Name, p.ValueEur!.Value, p.Loan!.Rate, p.Loan.Payment))],
        };
    }
}

/// <param name="Cash">Alles verfügbare Geld.</param>
/// <param name="ForGoals">Davon schon für Ziele gedacht.</param>
/// <param name="Months">So lange reicht der Rest; <c>null</c>, solange die Kosten nicht bekannt sind.</param>
/// <param name="Missing">Fehlt bis zur gewünschten Reserve.</param>
public sealed record ReserveState(decimal Cash, decimal ForGoals, decimal Available, decimal? Months, int TargetMonths, decimal? Target, decimal? Missing);

/// <param name="Saved"><c>null</c>, wenn der Stand des Kontos nicht bekannt ist.</param>
/// <param name="PerMonth">So viel braucht es je Monat bis zum Termin.</param>
/// <param name="Fits">Ob das freie Geld dafür reicht, nachdem frühere Termine bedient sind.</param>
/// <param name="Reached">Ohne Termin: ab diesem Monat reicht es, wenn das übrige freie Geld der Reihe nach in die Ziele geht.</param>
/// <param name="Overdue">Der Termin ist vorbei, der Betrag nicht erreicht.</param>
public sealed record GoalState(SavingsGoal Goal, decimal? Saved, decimal? Missing, bool Done, decimal? PerMonth, bool? Fits, DateOnly? Reached, bool Overdue);

/// <summary>Was im Monat bleibt. Alle Beträge in Euro je Monat; <c>null</c> heißt unbekannt, nie 0.</summary>
/// <param name="Months">Volle Monate, aus denen gerechnet ist, höchstens zwölf.</param>
/// <param name="ReadyFrom">Ab dann reichen die Monate voraussichtlich; <c>null</c>, wenn es schon genug sind.</param>
/// <param name="IncomeStated">Einkommen vom Nutzer angegeben, sonst gemessen.</param>
/// <param name="Fixed">Verträge und feste Kosten, Jährliches auf den Monat verteilt.</param>
/// <param name="Everyday">Übliche übrige Ausgaben (Mitte der Monate).</param>
/// <param name="Rare">Zuschlag für Seltenes und Großes: Abstand vom Schnitt zur Mitte.</param>
/// <param name="Saving">Davon im Schnitt gespart oder angelegt; in <paramref name="Free"/> enthalten.</param>
public sealed record BudgetView(int Months, DateOnly? From, DateOnly? To, DateOnly? ReadyFrom, decimal? Income, bool IncomeStated, decimal? MeasuredIncome, decimal? Fixed, decimal? Everyday, decimal? Rare, decimal? Costs, decimal? Free,
    decimal Saving, int ReserveMonths, ReserveState? Reserve, IReadOnlyList<GoalState> Goals)
{
    /// <summary>Kontostände werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
    /// <summary>Wohin das freie Geld der Reihe nach geht; leer, solange nichts frei ist.</summary>
    public IReadOnlyList<MoneyStep> Steps { get; init; } = [];
    /// <summary>Guthaben der nächsten zwölf Monate; <c>null</c>, solange Einkommen, Kosten oder Guthaben fehlen.</summary>
    public LiquidityView? Outlook { get; init; }
    /// <summary>Sparrate der nächsten zwölf Monate, wenn alles bleibt wie bisher; <c>null</c>, solange Einkommen oder Kosten fehlen.</summary>
    public SavingForecast? Forecast { get; init; }
    /// <summary>Die Reserve hat die App selbst bemessen.</summary>
    public bool ReserveAutomatic { get; init; }
    /// <summary>Woraus <see cref="Costs"/> besteht; <c>null</c>, solange die Kosten nicht bekannt sind.</summary>
    public CostMakeup? Makeup { get; init; }
}

/// <summary>Was die vollen Monate hergeben; <c>null</c> heißt unbekannt.</summary>
/// <param name="AllWhole">Alle vollen Monate mit Bankumsätzen.</param>
/// <param name="Whole">Davon höchstens die letzten zwölf.</param>
/// <param name="Shown">Regelmäßiges ohne Ausgeblendetes.</param>
/// <param name="Rest">Ausgaben ohne Verträge, je Monat aus <paramref name="Whole"/>.</param>
internal sealed record MonthBasis(IReadOnlyList<SpendingMonth> AllWhole, IReadOnlyList<SpendingMonth> Whole, IReadOnlyList<RegularPayment> Shown, IReadOnlyList<decimal> Rest, decimal? Income, decimal? Fixed, decimal? Everyday, decimal? Rare)
{
    private const int CostMonths = 12;
    /// <summary>Kürzer als bei den Kosten, damit ein neues Gehalt bald zählt.</summary>
    private const int IncomeMonths = 6;
    /// <summary>So weit darf ein Gehalt schwanken und gilt noch als dasselbe.</summary>
    private const decimal SameWage = 0.02m;
    /// <summary>Urlaubs- und Weihnachtsgeld im Jahr.</summary>
    private const int MostExtras = 2;
    /// <summary>Beginnen die Umsätze der Bank bis zum fünften, gilt der Monat als bekannt; dieselbe Grenze wie im Geldfluss.</summary>
    private const int BankSlack = 4;

    public bool Enough => Whole.Count >= Budgets.LeastMonths;

    /// <summary>Ob ein Monat zählt, sobald er vorbei ist: nicht der erste und keiner vor den Umsätzen der Bank.</summary>
    public static bool Counts(SpendingView view, DateOnly month) => month != view.Months[0].Month && month.AddDays(BankSlack) >= view.BankSince;

    public static MonthBasis Of(SpendingView view)
    {
        var all = view.Months.Where(m => Counts(view, m.Month) && m.Month.AddMonths(1).AddDays(-1) <= view.KnownUntil).ToList();
        var whole = all.TakeLast(CostMonths).ToList();
        var shown = view.Regular.Where(r => !view.Dismissed.Contains($"regular:{r.Id}")).ToList();
        if (whole.Count < Budgets.LeastMonths) return new(all, whole, shown, [], null, null, null, null);

        // Verträge zählen über ihren Jahresbetrag, auch beendete stehen sonst weiter im Alltag.
        var contracts = shown.Where(r => r.Amount < 0 && !Categorizer.IsKept(r.Category)).ToList();
        var ids = contracts.SelectMany(r => r.PaymentIds).ToHashSet();
        // Geliehenes zahlt man zurück, bis es weg ist; danach gehören die Raten nicht zum Alltag.
        var byMonth = view.Payments.Where(p => ids.Contains(p.Id) || p.Category == C.Repayment).GroupBy(p => new DateOnly(p.Day.Year, p.Day.Month, 1)).ToDictionary(g => g.Key, g => -g.Sum(p => p.Amount));
        var rest = whole.Select(m => m.Spent.Values.Sum() - byMonth.GetValueOrDefault(m.Month)).ToList();
        var (income, everyday) = (IncomeOf(view, all, shown), Math.Max(0m, Median(rest)));
        return new(all, whole, shown, rest, income > 0 ? income : null, -contracts.Where(r => !r.Ended).Sum(r => r.PerYear) / 12m, everyday, Math.Max(0m, rest.Average() - everyday));
    }

    /// <summary>
    /// Seit einer Gehaltserhöhung zählen nur die Monate danach. Wochenlöhne zählen über das Jahr, weil in manche Monate fünf fallen.
    /// Schwankt der Rest, gilt der Schnitt des letzten Jahres: Bei Selbstständigen gehören gute Monate ebenso dazu wie leere.
    /// </summary>
    private static decimal IncomeOf(SpendingView view, IReadOnlyList<SpendingMonth> months, IReadOnlyList<RegularPayment> shown)
    {
        var uneven = shown.Where(r => r is { Amount: > 0, Ended: false, Category: C.Income } && Recurring.IsUneven(r.Rhythm)).ToList();
        var ids = uneven.SelectMany(r => r.PaymentIds).ToHashSet();
        var counted = ids.Count == 0 ? [] : view.Payments.Where(p => ids.Contains(p.Id)).GroupBy(p => new DateOnly(p.Day.Year, p.Day.Month, 1)).ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
        var rest = months.TakeLast(CostMonths).Select(m => m.Income - counted.GetValueOrDefault(m.Month)).ToList();
        return uneven.Sum(r => r.PerYear) / 12m + UsualOf(rest, Seasonal([.. months.Select(m => m.Income)]));
    }

    /// <summary>Dasselbe Gehalt gab es schon einmal, dazwischen mindestens drei Monate lang ein anderes: Saisonarbeit, keine Gehaltserhöhung.</summary>
    private static bool Seasonal(IReadOnlyList<decimal> months)
    {
        if (Level.Of(Level.Evened(months, Median(months.TakeLast(IncomeMonths))), SameWage) is not { } level || level.From <= months.Count - CostMonths) return false;
        bool Same(decimal m) => Math.Abs(m - level.Value) <= SameWage * level.Value;
        var (gap, before) = (0, months.Take(level.From).Reverse().ToList());
        while (gap < before.Count && !Same(before[gap])) gap++;
        return gap is >= 3 and <= CostMonths && before.Skip(gap).Count(Same) >= 2;
    }

    private static decimal UsualOf(IReadOnlyList<decimal> months, bool seasonal)
    {
        var usual = Median(months.TakeLast(IncomeMonths));
        if (!seasonal && Level.Of(Level.Evened(months, usual), SameWage) is { } level) return level.Value;
        // Eine Sonderzahlung hebt den Schnitt nur, wenn ohnehin jeder Monat anders ist.
        var middle = Median(months);
        var near = months.Where(m => Math.Abs(m - middle) <= 0.3m * middle).ToList();
        return months.Count - near.Count <= MostExtras ? near.Average() : months.Average();
    }

    internal static decimal Median(IEnumerable<decimal> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }
}

/// <summary>Freies Geld, Reserve und Ziele. Reine Funktion, nur Anzeige: geht nie in Steuer oder Report ein, an eine KI nur über <see cref="MoneyBrief"/> nach Einwilligung.</summary>
public static class Budgets
{
    public const int LeastMonths = 3;
    /// <summary>Reserve bei gleichmäßigem Einkommen, in Monaten; und so viele höchstens, wenn es stark schwankt.</summary>
    internal const int UsualReserve = 3;
    private const int MostReserve = 12;

    /// <returns><c>null</c> ohne Umsätze einer Bank: Dann fehlen Gehalt und Miete, und jede Zahl wäre falsch.</returns>
    public static BudgetView? Build(SpendingView view, FinancePlan plan, Holdings money, DateOnly today)
    {
        if (view.BankSince is null) return null;
        var basis = MonthBasis.Of(view);
        var income = plan.Income ?? basis.Income;
        var costs = basis.Fixed + basis.Everyday + basis.Rare;
        var free = income - costs;
        if (plan.ReserveChosen == false) plan = plan with { ReserveMonths = ReserveFor(basis, costs) };
        var (reserve, goals) = (ReserveOf(plan, money, costs), GoalsOf(plan.Goals, money, today));
        IReadOnlyList<MoneyStep> steps = free is null ? [] : MoneySteps.Build(free.Value, costs!.Value, reserve, money.Debts, [.. goals.Where(g => g.Missing > 0).Select(g => (g.Overdue ? g.Goal with { By = null } : g.Goal, g.Missing!.Value))], today);
        var before = basis.Enough && income is not null ? Hindsight.Of(view, basis) : [];
        return new(basis.Whole.Count, basis.Enough ? basis.Whole[0].Month : null, basis.Enough ? basis.Whole[^1].Month : null, basis.Enough ? null : ReadyFrom(view, basis.Whole.Count, today), income, plan.Income is not null, basis.Income,
            basis.Fixed, basis.Everyday, basis.Rare, costs, free, SavingOf(basis), plan.ReserveMonths, reserve, [.. goals.Select(g => Judged(g, steps.FirstOrDefault(s => s.GoalId == g.Goal.Id), free))])
        {
            Steps = steps,
            Outlook = Liquidity.Build(view, basis, before, income, plan.Income is not null, money.Cash, today),
            Forecast = SavingForecasts.Build(basis, before, income, today),
            Makeup = CostMakeup.Of(view, basis),
            ReserveAutomatic = plan.ReserveChosen == false,
        };
    }

    /// <summary>Drei Monate, dazu so viele, wie im letzten Jahr am Stück gefehlt haben. Ein Selbstständiger mit langen Flauten braucht mehr als eine Beamtin.</summary>
    private static int ReserveFor(MonthBasis basis, decimal? costs)
    {
        if (costs is not > 0m) return UsualReserve;
        var (missing, deepest) = (0m, 0m);
        foreach (var month in basis.Whole)
        {
            missing = Math.Max(0m, missing + month.Spent.Values.Sum() - month.Income);
            deepest = Math.Max(deepest, missing);
        }

        return Math.Min(MostReserve, UsualReserve + (int)Math.Round(deepest / costs.Value, MidpointRounding.AwayFromZero));
    }

    /// <summary>Gemessen an den vollen Monaten; ohne erkanntes Sparen gilt, was regelmäßig umgebucht wird.</summary>
    private static decimal SavingOf(MonthBasis basis) => basis.Enough && basis.Whole.Any(m => m.Saved != 0m) ? Math.Max(0m, basis.Whole.Average(m => m.Saved))
        : -basis.Shown.Where(r => !r.Ended && r.Amount < 0 && Categorizer.IsKept(r.Category)).Sum(r => r.PerYear) / 12m;

    /// <summary>Der laufende Monat zählt mit, sobald er vorbei ist; Monate, die nur auf neue Daten warten, zählen ebenso.</summary>
    private static DateOnly ReadyFrom(SpendingView view, int whole, DateOnly today)
    {
        var next = view.Months.Where(m => MonthBasis.Counts(view, m.Month) && m.Month.AddMonths(1).AddDays(-1) > view.KnownUntil).Select(m => m.Month).ToList();
        var missing = LeastMonths - whole;
        return (next.Count >= missing ? next[missing - 1] : new DateOnly(today.Year, today.Month, 1).AddMonths(missing - next.Count)).AddMonths(1);
    }

    private static ReserveState? ReserveOf(FinancePlan plan, Holdings money, decimal? costs)
    {
        if (money.Cash is not { } cash) return null;
        var forGoals = Math.Clamp(plan.Goals.Sum(g => g.AccountId is { } id ? money.Accounts.GetValueOrDefault(id)?.Cash ?? 0m : g.Saved), 0m, Math.Max(0m, cash));
        var available = cash - forGoals;
        var target = costs * plan.ReserveMonths;
        return new(cash, forGoals, available, costs > 0 ? Math.Max(0m, available) / costs : null, plan.ReserveMonths, target, target is null ? null : Math.Max(0m, target.Value - available));
    }

    /// <summary>Stand der Ziele; Termine der Reihe nach, danach alles ohne Termin in der Reihenfolge der Eingabe.</summary>
    private static List<GoalState> GoalsOf(IReadOnlyList<SavingsGoal> goals, Holdings money, DateOnly today) => [.. goals.OrderBy(g => g.By ?? DateOnly.MaxValue).Select(goal =>
    {
        var saved = goal.AccountId is { } id ? money.Accounts.GetValueOrDefault(id)?.Value : goal.Saved;
        decimal? missing = saved is null ? null : Math.Max(0m, goal.Target - saved.Value);
        var overdue = missing > 0 && goal.By < today;
        return new GoalState(goal, saved, missing, missing == 0, missing > 0 && !overdue && goal.By is { } by ? missing / MoneySteps.MonthsUntil(by, today) : null, null, null, overdue);
    })];

    /// <param name="step">Wann das Ziel Geld bekommt; <c>null</c>, solange nichts frei ist.</param>
    private static GoalState Judged(GoalState goal, MoneyStep? step, decimal? free) =>
        goal.PerMonth is not null ? goal with { Fits = free is null ? null : step is { Late: false } } : goal.Overdue ? goal : goal with { Reached = step?.DoneFrom };
}
