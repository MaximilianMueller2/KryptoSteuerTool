namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Die Fragen eines Beraters, in seiner Reihenfolge.</summary>
public enum CheckTopic { Standing, Surplus, Safety, Goals, Investing, Routine, Growth }

/// <summary><see cref="Open"/>: Es fehlt eine Angabe oder die App weiß es noch nicht.</summary>
public enum CheckState { Good, Open, Watch, Urgent }

/// <summary>Warum ein Punkt so steht. Je Frage gilt der wichtigste Grund.</summary>
public enum CheckReason
{
    Fine, NotKnown, DebtsExceed, NothingLeft, BelowAgreement, LowRate, HighFixed, NoCushion, DearDebt, CoverMissing, ReserveShort, CoversOpen, NoGoals, GoalLate, Lump, Idle, OffPlan, NoProfile, NoRoutine, SavesLate, Creep, IncomeBehind,
}

/// <param name="Value">Zahl zum Grund: Euro, Monate, Prozent oder Tage, je nach Grund.</param>
/// <param name="Target">Vergleichswert dazu.</param>
/// <param name="Name">Kredit, Ziel, Position oder Klasse, um die es geht.</param>
public sealed record Check(CheckTopic Topic, CheckState State, CheckReason Reason, decimal? Value = null, decimal? Target = null, string? Name = null)
{
    /// <summary>Fehlende Versicherungen.</summary>
    public IReadOnlyList<CoverKind> Covers { get; init; } = [];
    /// <summary>Ab dann reichen die Umsätze voraussichtlich.</summary>
    public DateOnly? ReadyFrom { get; init; }
}

/// <param name="Checks">Alle Fragen der Reihe nach.</param>
/// <param name="Next">Was am meisten bringt, das Wichtigste zuerst; höchstens drei.</param>
public sealed record CheckupView(IReadOnlyList<Check> Checks, IReadOnlyList<CheckTopic> Next);

/// <summary>
/// Geht die Fragen eines Beraters durch und nennt je Frage den wichtigsten Grund. Erst zählt, was schützt, dann was sicher spart, dann was wächst. Reine Funktion; alle Grenzen sind gesetzt und stehen in der Erklärung.
/// </summary>
public static class Checkup
{
    private const int Most = 3;
    /// <summary>Unter 10 % Sparrate wächst wenig; über 60 % feste Kosten bleibt kaum Spielraum.</summary>
    private const decimal LeastRate = 0.10m, MostFixed = 0.60m, Agreed = 0.9m;
    /// <summary>Ab diesem Anteil hängt zu viel an einer einzelnen Aktie oder einem Coin.</summary>
    private const decimal MostLump = 0.10m;
    /// <summary>So viele Tage nach dem Gehalt gilt Sparen noch als „zuerst“.</summary>
    private const int Soon = 7;
    private const decimal LeastIdle = 1_000m;
    /// <summary>Kleinere Änderungen gehen im Rauschen der Monate unter.</summary>
    private const decimal Noticeable = 0.03m;

    /// <summary>Bei gleicher Dringlichkeit in dieser Folge.</summary>
    private static readonly CheckTopic[] Order = [CheckTopic.Surplus, CheckTopic.Safety, CheckTopic.Standing, CheckTopic.Goals, CheckTopic.Routine, CheckTopic.Investing, CheckTopic.Growth];

    /// <param name="inflation">Preisanstieg in Prozent im Jahr; <c>null</c>, wenn er nicht bekannt ist.</param>
    /// <param name="level">Gewählte oder vorgeschlagene Stufe.</param>
    public static CheckupView Of(BalanceView balance, BudgetView budget, SavingView? saving, ProtectionView protection, double? inflation, MixLevel? level, AllocationView? plan)
    {
        Check[] checks = [Standing(balance), Surplus(budget, saving), Safety(budget, protection), Goals(budget), Investing(balance, budget, level, plan), Routine(budget, saving), Growth(saving, inflation)];
        return new(checks, [.. checks.Where(c => c.State != CheckState.Good).OrderByDescending(c => c.State == CheckState.Open ? CheckState.Open : c.State).ThenBy(c => Array.IndexOf(Order, c.Topic)).Select(c => c.Topic).Take(Most)]);
    }

    private static Check Standing(BalanceView b) => b switch
    {
        { Cash: 0, Invested: 0, Tied: 0, Debts: 0 } => new(CheckTopic.Standing, CheckState.Open, CheckReason.NotKnown),
        { Net: < 0 } => new(CheckTopic.Standing, CheckState.Watch, CheckReason.DebtsExceed, b.Net),
        _ => new(CheckTopic.Standing, CheckState.Good, CheckReason.Fine, b.Net),
    };

    private static Check Surplus(BudgetView b, SavingView? s)
    {
        Check Is(CheckState state, CheckReason reason, decimal? value = null, decimal? target = null) => new(CheckTopic.Surplus, state, reason, value, target);
        if (b.Free is not { } free) return Is(CheckState.Open, CheckReason.NotKnown) with { ReadyFrom = b.ReadyFrom };
        if (free <= 0) return Is(CheckState.Urgent, CheckReason.NothingLeft, -free);
        if (s?.Usual is not { } rate) return Is(CheckState.Good, CheckReason.Fine, free);
        if ((s.Percent / 100m ?? s.Eur / s.Income) is { } agreed && rate < Agreed * agreed) return Is(CheckState.Watch, CheckReason.BelowAgreement, rate, agreed);
        if (rate < LeastRate) return Is(CheckState.Watch, CheckReason.LowRate, rate, LeastRate);
        return b.Income > 0 && b.Fixed / b.Income > MostFixed ? Is(CheckState.Watch, CheckReason.HighFixed, b.Fixed / b.Income, MostFixed) : Is(CheckState.Good, CheckReason.Fine, free, rate);
    }

    private static Check Safety(BudgetView b, ProtectionView p)
    {
        Check Is(CheckState state, CheckReason reason, decimal? value = null, decimal? target = null, string? name = null) => new(CheckTopic.Safety, state, reason, value, target, name);
        var missing = p.Covers.Where(c => c is { State: CoverState.Missing, Need: CoverNeed.Must }).Select(c => c.Kind).ToList();
        if (missing.Count > 0) return Is(CheckState.Urgent, CheckReason.CoverMissing) with { Covers = missing };
        // Wer sich weniger als einen Monat Reserve vorgenommen hat, wird daran nicht gemessen.
        if (b.Reserve is { Months: < 1 and { } few, TargetMonths: >= 1 }) return Is(CheckState.Urgent, CheckReason.NoCushion, few, b.Reserve.TargetMonths);
        if (p.Debts.Where(d => d.Rate >= MoneySteps.DearRate && d.Remaining > 0).MaxBy(d => d.Rate) is { } dear) return Is(CheckState.Urgent, CheckReason.DearDebt, dear.Rate, dear.Remaining, dear.Name);
        if (b.Reserve is { Missing: > 0 } r) return Is(CheckState.Watch, CheckReason.ReserveShort, r.Months, r.TargetMonths);
        var advised = p.Covers.Where(c => c is { State: CoverState.Missing, Need: CoverNeed.Advised }).Select(c => c.Kind).ToList();
        if (advised.Count > 0) return Is(CheckState.Watch, CheckReason.CoverMissing) with { Covers = advised };
        if (b.Reserve?.Months is null) return Is(CheckState.Open, CheckReason.NotKnown) with { ReadyFrom = b.ReadyFrom };
        return p.Life is null || p.Covers.Any(c => c is { State: CoverState.Unknown, Need: not CoverNeed.Optional }) ? Is(CheckState.Open, CheckReason.CoversOpen) : Is(CheckState.Good, CheckReason.Fine, b.Reserve.Months);
    }

    private static Check Goals(BudgetView b)
    {
        if (b.Goals.Count == 0) return new(CheckTopic.Goals, CheckState.Open, CheckReason.NoGoals);
        var late = b.Goals.FirstOrDefault(g => g.Overdue || g.Fits == false);
        return late is null ? new(CheckTopic.Goals, CheckState.Good, CheckReason.Fine, b.Goals.Count) : new(CheckTopic.Goals, CheckState.Watch, CheckReason.GoalLate, late.PerMonth, null, late.Goal.Name);
    }

    private static Check Investing(BalanceView balance, BudgetView budget, MixLevel? level, AllocationView? plan)
    {
        if (balance.Lump is { Share: >= MostLump } lump) return new(CheckTopic.Investing, CheckState.Watch, CheckReason.Lump, lump.Share, MostLump, lump.Name);
        if (budget.Reserve is not { Target: { } target, Available: var available }) return new(CheckTopic.Investing, CheckState.Open, CheckReason.NotKnown) { ReadyFrom = budget.ReadyFrom };
        if (available - target is var idle && idle >= Math.Max(LeastIdle, budget.Costs ?? 0m) && level != MixLevel.Savings) return new(CheckTopic.Investing, CheckState.Watch, CheckReason.Idle, idle);
        if (level is null) return new(CheckTopic.Investing, CheckState.Open, CheckReason.NoProfile);
        return plan is { Off: { } off } && plan.Rows.First(r => r.Kind == off) is var row ? new(CheckTopic.Investing, CheckState.Watch, CheckReason.OffPlan, row.Share, row.Target, off.ToString()) : new(CheckTopic.Investing, CheckState.Good, CheckReason.Fine, balance.Invested);
    }

    /// <summary>Wer gleich nach dem Gehalt spart, muss nicht jeden Monat neu entscheiden.</summary>
    private static Check Routine(BudgetView b, SavingView? s) => s?.SavesAfter switch
    {
        _ when b.Free is null => new(CheckTopic.Routine, CheckState.Open, CheckReason.NotKnown) { ReadyFrom = b.ReadyFrom },
        _ when b.Free <= 0 => new(CheckTopic.Routine, CheckState.Open, CheckReason.NothingLeft),
        null => new(CheckTopic.Routine, CheckState.Watch, CheckReason.NoRoutine),
        > Soon and var days => new(CheckTopic.Routine, CheckState.Watch, CheckReason.SavesLate, days, Soon),
        var days => new(CheckTopic.Routine, CheckState.Good, CheckReason.Fine, days),
    };

    private static Check Growth(SavingView? s, double? inflation)
    {
        if (s?.Drift is not { IncomeBefore: > 0 } d) return new(CheckTopic.Growth, CheckState.Open, CheckReason.NotKnown);
        var (income, extra) = (d.IncomeNow / d.IncomeBefore - 1, d.SpentNow - d.SpentBefore);
        if (income > Noticeable && extra > (d.IncomeNow - d.IncomeBefore) / 2) return new(CheckTopic.Growth, CheckState.Watch, CheckReason.Creep, d.IncomeNow - d.IncomeBefore, extra);
        // Zwischen den beiden Halbjahren liegt ein halbes Jahr.
        return inflation is { } p && income < (decimal)p / 200m - 0.005m ? new(CheckTopic.Growth, CheckState.Watch, CheckReason.IncomeBehind, income, (decimal)p / 200m) : new(CheckTopic.Growth, CheckState.Good, CheckReason.Fine, income);
    }
}
