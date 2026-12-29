namespace KryptoSteuer.Application.Finance;

/// <summary>Kredit, der zusätzlich getilgt werden könnte.</summary>
/// <param name="Rate">Sollzins im Jahr in Prozent.</param>
/// <param name="Payment">Laufende Monatsrate; sie steckt schon in den festen Kosten.</param>
public sealed record OpenDebt(string Name, decimal Remaining, decimal Rate, decimal Payment);

/// <summary><see cref="Cushion"/>: Reserve für den ersten Monat. <see cref="Reserve"/>: der Rest bis zur gewünschten Reserve. <see cref="Invest"/>: was danach langfristig übrig ist.</summary>
public enum MoneyStepKind { Cushion, Debt, DatedGoal, Reserve, Goal, Invest }

/// <param name="Missing">Fehlt noch; 0 heißt erledigt, <c>null</c> beim langfristigen Teil.</param>
/// <param name="PerMonth">So viel bekommt der Schritt im ersten Monat, in dem er an der Reihe ist.</param>
/// <param name="From">Erster Monat, in dem er Geld bekommt; <c>null</c>, wenn er erledigt ist oder nie an die Reihe kommt.</param>
/// <param name="DoneFrom">Ab diesem Monat ist er voraussichtlich erledigt.</param>
/// <param name="Late">Der Termin ist so nicht zu schaffen.</param>
/// <param name="Rate">Sollzins eines Kredits.</param>
public sealed record MoneyStep(MoneyStepKind Kind, string? Name, decimal? Missing, decimal PerMonth, DateOnly? From, DateOnly? DoneFrom, bool Late = false, Guid? GoalId = null, decimal? Rate = null);

/// <summary>
/// Verteilt das freie Geld Monat für Monat nach fester Reihenfolge: ein Monat Polster, teure Kredite, Ziele mit Termin, volle Reserve, übrige Ziele, langfristig. Das Polster steht vorn, weil sonst jede kaputte
/// Waschmaschine neue Schulden macht; Termine vor der vollen Reserve, weil die über Jahre wachsen darf, ein Urlaub nicht. Reine Funktion, die Reihenfolge ist gesetzt.
/// </summary>
public static class MoneySteps
{
    /// <summary>Ab diesem Sollzins geht Tilgen vor: So viel bringt eine Geldanlage nicht sicher.</summary>
    public const decimal DearRate = 5m;
    private const int MostMonths = 1200;

    private sealed class Pot(MoneyStepKind kind, string? name, decimal missing)
    {
        public MoneyStepKind Kind => kind;
        public string? Name => name;
        public decimal Missing { get; } = missing;
        public decimal Left { get; set; } = missing;
        public OpenDebt? Debt { get; init; }
        public Guid? GoalId { get; init; }
        /// <summary>So viele Monate bleiben bis zum Termin.</summary>
        public int? Months { get; init; }
        public int? First { get; set; }
        public decimal PerMonth { get; set; }
        public int? Done { get; set; }
    }

    public static int MonthsUntil(DateOnly by, DateOnly today) => Math.Max(1, (by.Year - today.Year) * 12 + by.Month - today.Month);

    /// <param name="goals">Offene Ziele mit dem Betrag, der fehlt.</param>
    public static IReadOnlyList<MoneyStep> Build(decimal free, decimal costs, ReserveState? reserve, IReadOnlyList<OpenDebt> debts, IReadOnlyList<(SavingsGoal Goal, decimal Missing)> goals, DateOnly today)
    {
        if (free <= 0) return [];
        var pots = new List<Pot>();
        var (cushion, target) = (Math.Min(costs, reserve?.Target ?? 0m), reserve?.Target ?? 0m);
        var short1 = Math.Max(0m, cushion - (reserve?.Available ?? 0m));
        if (cushion > 0) pots.Add(new(MoneyStepKind.Cushion, null, short1));
        pots.AddRange(debts.Where(d => d.Rate >= DearRate && d.Remaining > 0).OrderByDescending(d => d.Rate).Select(d => new Pot(MoneyStepKind.Debt, d.Name, d.Remaining) { Debt = d }));
        pots.AddRange(goals.Where(g => g.Goal.By is not null).OrderBy(g => g.Goal.By).Select(g => new Pot(MoneyStepKind.DatedGoal, g.Goal.Name, g.Missing) { GoalId = g.Goal.Id, Months = MonthsUntil(g.Goal.By!.Value, today) }));
        if (target > cushion) pots.Add(new(MoneyStepKind.Reserve, null, Math.Max(0m, reserve!.Missing!.Value - short1)));
        pots.AddRange(goals.Where(g => g.Goal.By is null).Select(g => new Pot(MoneyStepKind.Goal, g.Goal.Name, g.Missing) { GoalId = g.Goal.Id }));
        var rest = new Pot(MoneyStepKind.Invest, null, 0m);

        for (var month = 0; month < MostMonths && (rest.First is null || pots.Any(p => p.Left > 0)); month++)
        {
            var left = free;
            foreach (var pot in pots.Where(p => p.Left > 0))
            {
                if (pot.Debt is { } debt) pot.Left = Math.Max(0m, pot.Left * (1 + debt.Rate / 1200m) - debt.Payment);
                Give(pot, Math.Min(left, pot.Months is { } months ? pot.Left / Math.Max(1, months - month) : pot.Left));
                if (pot.Left > 0) continue;
                pot.Done = month;
            }

            if (left > 0 && rest.First is null) Give(rest, left);

            void Give(Pot pot, decimal amount)
            {
                left -= amount;
                pot.Left -= amount;
                if (amount <= 0 || pot.First is not null) return;
                (pot.First, pot.PerMonth) = (month, amount);
            }
        }

        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        return [.. pots.Append(rest).Select(p => new MoneyStep(p.Kind, p.Name, p == rest ? null : p.Missing, Math.Round(p.PerMonth, 2), p.First is { } first ? thisMonth.AddMonths(first) : null, p.Done is { } done ? thisMonth.AddMonths(done + 1) : null,
            p.Months is { } due && !(p.Done < due), p.GoalId, p.Debt?.Rate))];
    }
}
