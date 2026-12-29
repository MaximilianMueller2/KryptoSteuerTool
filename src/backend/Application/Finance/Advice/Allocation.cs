namespace KryptoSteuer.Application.Finance.Advice;

/// <param name="Value">Heute, ohne Reserve und Geld für Ziele.</param>
/// <param name="Share">Anteil heute, <paramref name="Target"/> laut Stufe.</param>
/// <param name="Once">Davon jetzt einmalig aus dem, was über der Reserve liegt.</param>
/// <param name="PerMonth">Vorschlag für den monatlichen Betrag, auf 5 € gerundet.</param>
public sealed record AllocationRow(MoneyKind Kind, decimal Value, decimal Share, decimal Target, decimal Once, decimal PerMonth);

/// <summary>Vorschlag nach Anlageklassen; nie bestimmte Produkte.</summary>
/// <param name="Base">Alles, was angelegt ist oder angelegt werden könnte.</param>
/// <param name="Simple">Für kleine Beträge genügen Aktien weltweit und Tagesgeld.</param>
/// <param name="Repay">Freies Guthaben, das zuerst in teure Kredite gehört.</param>
/// <param name="ForGoals">Freies Guthaben, das für Ziele der nächsten Jahre liegen bleiben sollte.</param>
/// <param name="Once">Freies Guthaben, das sich einmalig anlegen ließe.</param>
/// <param name="PerMonth">Im Monat zum Anlegen übrig, nach allen Schritten davor.</param>
/// <param name="From">Ab diesem Monat; <c>null</c>, wenn nichts übrig bleibt.</param>
/// <param name="Off">Klasse, die am weitesten vom Ziel weg ist, wenn es zehn Punkte oder mehr sind.</param>
/// <param name="Months">So viele Monate dauert es, allein über neue Beträge ans Ziel zu kommen; <c>null</c>, wenn das nicht geht oder zu lange dauert.</param>
public sealed record AllocationView(decimal Base, IReadOnlyList<AllocationRow> Rows, bool Simple, decimal Repay, decimal ForGoals, decimal Once, decimal PerMonth, DateOnly? From, MoneyKind? Off, int? Months);

/// <summary>Wohin Geld für ein Ziel gehört.</summary>
/// <param name="Level">Höchstens diese Stufe; <c>null</c>, solange für lange Ziele keine gewählt ist.</param>
public sealed record GoalForm(Guid Id, string Name, DateOnly By, int Months, MixLevel? Level);

/// <summary>
/// Vergleicht Ist und Ziel und verteilt neues Geld auf die Lücken. Umgeschichtet wird nur über neue Beträge: Verkaufen kostet Steuern und Gebühren und brachte in der Geschichte keine höhere Rendite. Reine Funktion, die Grenzen sind gesetzt.
/// </summary>
public static class Allocation
{
    /// <summary>Wer Krypto hat und nichts angibt, behält höchstens so viel als Ziel; neu vorgeschlagen wird es nie.</summary>
    public const decimal UsualCrypto = 0.05m, MostCrypto = 0.10m;
    private const decimal Off = 0.10m, LeastBase = 5_000m, LeastOnce = 500m, LeastPart = 25m, Step = 5m;
    private const int Ahead = 12, MostMonths = 120, Soon = 36, Middle = 84;

    /// <param name="crypto">Selbst gewählter Anteil; <c>null</c> ohne Angabe.</param>
    /// <returns><c>null</c>, solange Reserve oder Kosten unbekannt sind.</returns>
    public static AllocationView? Of(BalanceView balance, BudgetView budget, IReadOnlyList<OpenDebt> debts, MixLevel level, decimal? crypto, DateOnly today)
    {
        if (budget.Reserve is not { Target: { } reserve } r) return null;
        var spare = Math.Max(0m, balance.Of(MoneyKind.Cash) - r.ForGoals - reserve);
        var repay = Math.Min(spare, debts.Where(d => d.Rate >= MoneySteps.DearRate).Sum(d => d.Remaining));
        var forGoals = Math.Min(spare - repay, budget.Goals.Where(g => g is { Done: false, Overdue: false, Missing: not null, Goal.By: { } by } && MoneySteps.MonthsUntil(by, today) < Soon).Sum(g => g.Missing!.Value));
        var values = Enum.GetValues<MoneyKind>().ToDictionary(k => k, k => k == MoneyKind.Cash ? spare - repay - forGoals : balance.Of(k));
        var all = values.Values.Sum();
        var (monthly, from) = MonthlyOf(budget);

        var simple = level != MixLevel.Savings && all + Ahead * monthly < LeastBase;
        var targets = TargetsOf(level, simple, crypto ?? Math.Min(UsualCrypto, all > 0 ? values[MoneyKind.Crypto] / all : 0m));
        var idle = values[MoneyKind.Cash] - targets[MoneyKind.Cash] * all;
        var once = idle >= LeastOnce ? Spread(Math.Floor(idle / 50m) * 50m, Gaps(values, targets, 0m, MoneyKind.Cash), 50m) : [];
        var after = values.ToDictionary(v => v.Key, v => v.Value + (v.Key == MoneyKind.Cash ? -once.Values.Sum() : once.GetValueOrDefault(v.Key)));
        var parts = Spread(monthly, Gaps(after, targets, Ahead * monthly), Step);

        var rows = values.Where(v => v.Value > 0 || targets[v.Key] > 0).Select(v => new AllocationRow(v.Key, v.Value, all > 0 ? v.Value / all : 0m, targets[v.Key], once.GetValueOrDefault(v.Key), parts.GetValueOrDefault(v.Key))).ToList();
        var worst = rows.MaxBy(x => Math.Abs(x.Share - x.Target));
        return new(all, rows, simple, repay, forGoals, once.Values.Sum(), monthly, from, all >= LeastOnce && worst is not null && Math.Abs(worst.Share - worst.Target) >= Off ? worst.Kind : null, MonthsTo(after, targets, monthly));
    }

    /// <summary>Was bis zum Termin nicht mehr aufzuholen wäre, gehört nicht in Aktien.</summary>
    public static IReadOnlyList<GoalForm> FormsOf(BudgetView budget, MixLevel? level, DateOnly today) => [.. budget.Goals.Where(g => g is { Done: false, Overdue: false, Goal.By: not null }).Select(g =>
    {
        var months = MoneySteps.MonthsUntil(g.Goal.By!.Value, today);
        return new GoalForm(g.Goal.Id, g.Goal.Name, g.Goal.By.Value, months, months < Soon ? MixLevel.Savings : months <= Middle ? level is MixLevel.Savings ? level : MixLevel.Cautious : level);
    })];

    /// <summary>Beginnt das Anlegen erst später, zählt nicht der angebrochene erste Monat, sondern was danach übrig bleibt.</summary>
    private static (decimal PerMonth, DateOnly? From) MonthlyOf(BudgetView budget)
    {
        if (budget.Steps.FirstOrDefault(s => s.Kind == MoneyStepKind.Invest) is not { From: { } from } invest || budget.Free is not { } free) return (0m, null);
        var goals = budget.Steps.Where(s => s.Kind == MoneyStepKind.DatedGoal && s.DoneFrom > from).Sum(s => budget.Goals.FirstOrDefault(g => g.Goal.Id == s.GoalId)?.PerMonth ?? 0m);
        return (Math.Floor(Math.Max(invest.PerMonth, free - goals) / Step) * Step, from);
    }

    private static Dictionary<MoneyKind, decimal> TargetsOf(MixLevel level, bool simple, decimal crypto)
    {
        var w = Mixes.Weights[level];
        var stocks = (decimal)w.Stocks;
        // Krypto schwankt noch stärker als Aktien und geht deshalb von ihnen ab.
        var coins = Math.Clamp(crypto, 0m, Math.Min(MostCrypto, stocks));
        var (bonds, gold) = simple ? (0m, 0m) : ((decimal)w.Bonds, (decimal)w.Gold);
        return new() { [MoneyKind.Cash] = 1m - stocks - bonds - gold, [MoneyKind.Bonds] = bonds, [MoneyKind.Stocks] = stocks - coins, [MoneyKind.Gold] = gold, [MoneyKind.Crypto] = coins };
    }

    private static Dictionary<MoneyKind, decimal> Gaps(Dictionary<MoneyKind, decimal> values, Dictionary<MoneyKind, decimal> targets, decimal extra, MoneyKind? without = null)
    {
        var all = values.Values.Sum() + extra;
        return values.Where(v => v.Key != without).Select(v => (v.Key, Gap: targets[v.Key] * all - v.Value)).Where(g => g.Gap > 0).ToDictionary(g => g.Key, g => g.Gap);
    }

    /// <summary>Verteilt nach Größe der Lücken. Zu kleine Teile lohnen keinen eigenen Dauerauftrag und gehen in die größte.</summary>
    private static Dictionary<MoneyKind, decimal> Spread(decimal amount, Dictionary<MoneyKind, decimal> gaps, decimal step)
    {
        if (amount <= 0 || gaps.Count == 0) return [];
        var (sum, largest) = (gaps.Values.Sum(), gaps.MaxBy(g => g.Value).Key);
        var parts = gaps.Where(g => g.Key != largest).Select(g => (g.Key, Part: Math.Round(amount * g.Value / sum / step, MidpointRounding.AwayFromZero) * step)).Where(p => p.Part >= LeastPart).ToDictionary(p => p.Key, p => p.Part);
        parts[largest] = amount - parts.Values.Sum();
        return parts;
    }

    /// <summary>Bis die größte Klasse durch das Wachsen der anderen auf ihren Anteil geschrumpft ist.</summary>
    private static int? MonthsTo(Dictionary<MoneyKind, decimal> values, Dictionary<MoneyKind, decimal> targets, decimal monthly)
    {
        var all = values.Values.Sum();
        var over = values.Where(v => v.Value > targets[v.Key] * all + 1m).ToList();
        if (over.Count == 0) return 0;
        if (monthly <= 0 || over.Any(v => targets[v.Key] == 0)) return null;
        var months = Math.Ceiling(over.Max(v => v.Value / targets[v.Key] - all) / monthly);
        return months <= MostMonths ? (int)months : null;
    }
}
