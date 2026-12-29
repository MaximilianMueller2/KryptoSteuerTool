using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// <see cref="Shortfall"/>: Das Guthaben könnte unter null fallen. <see cref="Double"/>: vielleicht doppelt bezahlt. <see cref="Due"/>: seltene große Abbuchung steht an. <see cref="Raised"/>: teurer geworden.
/// <see cref="GoalLate"/>: Bis zum Termin reicht es nicht.
/// </summary>
public enum HintKind { Shortfall, Double, Due, Raised, GoalLate, Idea }

/// <param name="Id">Daran hängt das Ausblenden; dieselbe Kennung wie an den anderen Stellen.</param>
/// <param name="Amount">Euro: was fehlt, abgebucht wird, im Jahr mehr kostet oder je Monat nötig wäre.</param>
/// <param name="Day">Wann es so weit ist.</param>
public sealed record Hint(string Id, HintKind Kind, string? Name, decimal? Amount, DateOnly? Day)
{
    /// <summary>Beim Guthaben: voraussichtlich, sonst nur möglich.</summary>
    public bool Likely { get; init; }
    public Idea? Idea { get; init; }
}

/// <param name="Left">Einnahmen minus Ausgaben, ohne Umbuchungen.</param>
public sealed record MonthResult(DateOnly Month, decimal Left);

/// <param name="Bank">Es gibt Umsätze eines verbundenen Bankkontos; ohne sie bleibt freies Geld unbekannt.</param>
/// <param name="Last">Der letzte volle Monat.</param>
/// <param name="Hints">Höchstens drei, das Dringendste zuerst.</param>
public sealed record HintsView(bool Bank, decimal? Free, DateOnly? ReadyFrom, MonthResult? Last, IReadOnlyList<Hint> Hints)
{
    /// <summary>Kurse oder Kontostände werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
    /// <summary>Laufender Monat, bis zum Ende gedacht; <c>null</c>, solange keine Sparrate vereinbart ist.</summary>
    public SavingMonth? Saving { get; init; }
}

/// <summary>Sucht aus allem, was der Finanzplan weiß, das Wichtigste aus. Reine Funktion; Reihenfolge und Grenzen sind gesetzt.</summary>
public static class Hints
{
    private const int Most = 3;
    /// <summary>Weiter voraus ist die Spanne so breit, dass ihr unteres Ende fast immer unter null liegt.</summary>
    private const int MonthsSure = 3;
    private const int DueDays = 30, RaisedDays = 120;
    private const decimal LeastDue = 100m;

    /// <param name="view"><c>null</c> ohne Zahlungen.</param>
    /// <param name="plan"><c>null</c> ohne Bank.</param>
    public static HintsView Of(SpendingView? view, BudgetView? plan, IdeasView ideas, DateOnly today)
    {
        var gone = view?.Dismissed ?? [];
        // Was sich nur vielleicht lohnt, drängt sich nicht auf; es steht unter „Sparen“.
        var open = ideas.Open.Where(i => i.Kind is not (IdeaKind.Compare or IdeaKind.Cheaper)).Select(i => new Hint(i.Id, HintKind.Idea, i.Name, i.Amount, null) { Idea = i }).ToList();
        var (soon, later) = (open.Where(h => Ideas.EndsSoon(h.Idea!, today)), open.Where(h => !Ideas.EndsSoon(h.Idea!, today)));
        var regular = (view?.Regular ?? []).Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category) && !gone.Contains($"regular:{r.Id}")).ToList();
        var all = Shortfall(plan?.Outlook).Concat((view?.Doubles ?? []).Select(d => new Hint($"double:{d.Id}", HintKind.Double, d.Merchant, -d.Amount, d.Second))).Concat(soon).Concat(Due(regular, today)).Concat(Raised(regular, today)).Concat(Late(plan)).Concat(later);
        return new(plan is not null, plan?.Free, plan?.ReadyFrom, plan is not null && view is { Months.Count: > 0 } ? LastOf(view) : null, [.. all.Where(h => !gone.Contains(h.Id)).Take(Most)]) { Refreshing = ideas.Refreshing || plan?.Refreshing == true, Saving = view?.Saving?.Now?.End is { Level: not null } end ? end : null };
    }

    private static MonthResult? LastOf(SpendingView view) => MonthBasis.Of(view).AllWhole.LastOrDefault() is { } m ? new(m.Month, m.Income - m.Spent.Values.Sum()) : null;

    private static IEnumerable<Hint> Shortfall(LiquidityView? outlook)
    {
        if (outlook?.Months.Select((m, i) => (Month: m, Index: i)).FirstOrDefault(x => x.Month.Expected < 0 || (x.Index < MonthsSure && x.Month.Low < 0)).Month is not { } month) yield break;
        yield return new($"short:{month.Day:yyyy-MM}", HintKind.Shortfall, null, month.Expected < 0 ? -month.Expected : null, month.Day) { Likely = month.Expected < 0 };
    }

    private static IEnumerable<Hint> Due(IEnumerable<RegularPayment> regular, DateOnly today) => regular
        .Where(r => r.Rhythm is not (Rhythm.Weekly or Rhythm.Monthly) && -r.Amount >= LeastDue && r.Next >= today && r.Next <= today.AddDays(DueDays)).OrderBy(r => r.Next)
        .Select(r => new Hint($"due:{r.Id}:{r.Next:yyyy-MM-dd}", HintKind.Due, r.Merchant, -r.Amount, r.Next));

    private static IEnumerable<Hint> Raised(IEnumerable<RegularPayment> regular, DateOnly today) => regular
        .Where(r => r.Step is { } s && s.To > s.From && s.Since >= today.AddDays(-RaisedDays))
        .Select(r => new Hint($"raised:{r.Id}:{r.Step!.Since:yyyy-MM-dd}", HintKind.Raised, r.Merchant, (r.Step.To - r.Step.From) * Recurring.TimesPerYear(r.Rhythm), r.Step.Since)).OrderByDescending(h => h.Amount);

    private static IEnumerable<Hint> Late(BudgetView? plan) => (plan?.Goals ?? []).Where(g => g.Fits == false).Select(g => new Hint($"goal:{g.Goal.Id}:{g.Goal.By:yyyy-MM-dd}", HintKind.GoalLate, g.Goal.Name, g.PerMonth, g.Goal.By));
}
