using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// <see cref="Shortfall"/>: Das Guthaben könnte unter null fallen. <see cref="Double"/>: vielleicht doppelt bezahlt. <see cref="Due"/>: seltene große Abbuchung steht an. <see cref="Raised"/>: teurer geworden.
/// <see cref="GoalLate"/>: Bis zum Termin reicht es nicht. <see cref="IncomeLow"/>: Im letzten Monat kam viel weniger herein als sonst. <see cref="Slipping"/>: Zwei Monate hintereinander deutlich unter der vereinbarten Sparrate.
/// <see cref="ReviewDue"/>: Der eigene Prüftermin steht an.
/// </summary>
public enum HintKind { Shortfall, Double, Due, Raised, GoalLate, Idea, IncomeLow, Slipping, ReviewDue }

/// <param name="Id">Daran hängt das Ausblenden; dieselbe Kennung wie an den anderen Stellen.</param>
/// <param name="Amount">Euro: was fehlt, abgebucht wird, im Jahr mehr kostet oder je Monat nötig wäre.</param>
/// <param name="Day">Wann es so weit ist.</param>
public sealed record Hint(string Id, HintKind Kind, string? Name, decimal? Amount, DateOnly? Day)
{
    /// <summary>Beim Guthaben: voraussichtlich, sonst nur möglich.</summary>
    public bool Likely { get; init; }
    public Idea? Idea { get; init; }
}

/// <summary>Ausgaben, die nur der Nutzer zuordnen kann.</summary>
/// <param name="Count">Fragen; Zahlungen beim selben Laden sind eine.</param>
public sealed record OpenPayments(int Count, decimal Spent);

/// <param name="Left">Einnahmen minus Ausgaben, ohne Umbuchungen.</param>
public sealed record MonthResult(DateOnly Month, decimal Left);

/// <param name="Bank">Es gibt Umsätze eines verbundenen Bankkontos; ohne sie bleibt freies Geld unbekannt.</param>
/// <param name="Last">Der letzte volle Monat.</param>
/// <param name="Hints">Höchstens drei, das Dringendste zuerst.</param>
public sealed record HintsView(bool Bank, decimal? Free, DateOnly? ReadyFrom, MonthResult? Last, IReadOnlyList<Hint> Hints)
{
    /// <summary>Kurse oder Kontostände werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
    /// <summary><c>null</c>, wenn alles zugeordnet ist.</summary>
    public OpenPayments? Unclear { get; init; }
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
    /// <summary>Darunter ist es mehr als eine Schwankung; verglichen wird mit mindestens drei Monaten davor.</summary>
    private const decimal IncomeLeast = 0.7m;
    private const int LeastBefore = 3;

    /// <param name="view"><c>null</c> ohne Zahlungen.</param>
    /// <param name="plan"><c>null</c> ohne Bank.</param>
    /// <param name="nextReview">Nächster Monatsblick; <c>null</c>, wenn der Nutzer noch nie einen gemacht hat. Dann drängt sich nichts auf.</param>
    public static HintsView Of(SpendingView? view, BudgetView? plan, IdeasView ideas, DateOnly today, DateOnly? nextReview = null)
    {
        var gone = view?.Dismissed ?? [];
        // Was sich nur vielleicht lohnt, drängt sich nicht auf; es steht unter „Sparen“.
        var open = ideas.Open.Where(i => i.Kind is not (IdeaKind.Compare or IdeaKind.Cheaper)).Select(i => new Hint(i.Id, HintKind.Idea, i.Name, i.Amount, null) { Idea = i }).ToList();
        var regular = (view?.Regular ?? []).Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category) && !gone.Contains($"regular:{r.Id}")).ToList();
        var all = Shortfall(plan?.Outlook).Concat((view?.Doubles ?? []).Select(d => new Hint($"double:{d.Id}", HintKind.Double, d.Merchant, -d.Amount, d.Second))).Concat(IncomeLow(view?.Saving)).Concat(Due(regular, today, view?.Yardstick ?? new(1m))).Concat(Raised(regular, today)).Concat(Late(plan)).Concat(Slipping(view?.Saving)).Concat(open)
            .Concat(plan is not null && nextReview <= today ? [new Hint($"review:{nextReview:yyyy-MM}", HintKind.ReviewDue, null, null, nextReview)] : []);
        return new(plan is not null, plan?.Free, plan?.ReadyFrom, plan is not null && view is { Months.Count: > 0 } ? LastOf(view) : null, [.. all.Where(h => !gone.Contains(h.Id)).Take(Most)]) { Unclear = UnclearOf(view), Refreshing = ideas.Refreshing || plan?.Refreshing == true, Saving = view?.Saving?.Now?.End is { Level: not null } end ? end : null };
    }

    private static OpenPayments? UnclearOf(SpendingView? view)
    {
        var open = (view?.Payments ?? []).Where(p => p.Category == C.Unknown && p.Amount < 0).ToList();
        return open.Count == 0 ? null : new(open.Select(p => p.Shop is not { Service: false } s || (p.Private && !p.Series) ? p.Id : p.Private ? People.SeriesKey(s.Key, p.Amount) : s.Key).Distinct().Count(), -open.Sum(p => p.Amount));
    }

    private static IEnumerable<Hint> IncomeLow(SavingView? saving)
    {
        // Wer sein Einkommen selbst angibt, hat jeden Monat dasselbe.
        if (saving?.Months is not { Count: > LeastBefore } months) yield break;
        var last = months[^1];
        var usual = MonthBasis.Median(months.SkipLast(1).TakeLast(12).Select(m => m.Income));
        if (usual > 0 && last.Income < IncomeLeast * usual) yield return new($"income:{last.Month:yyyy-MM}", HintKind.IncomeLow, null, usual - last.Income, last.Month);
    }

    private static IEnumerable<Hint> Slipping(SavingView? saving)
    {
        if (saving?.Months is not { Count: >= 2 } months || !months.TakeLast(2).All(m => m.Level is SavingLevel.Missed or SavingLevel.Under)) yield break;
        yield return new($"slip:{months[^1].Month:yyyy-MM}", HintKind.Slipping, null, months.TakeLast(2).Average(m => m.Target!.Value - m.Left), months[^1].Month);
    }

    private static MonthResult? LastOf(SpendingView view) => MonthBasis.Of(view).AllWhole.LastOrDefault() is { } m ? new(m.Month, m.Income - m.Spent.Values.Sum()) : null;

    private static IEnumerable<Hint> Shortfall(LiquidityView? outlook)
    {
        if (outlook?.Months.Select((m, i) => (Month: m, Index: i)).FirstOrDefault(x => x.Month.Expected < 0 || (x.Index < MonthsSure && x.Month.Low < 0)).Month is not { } month) yield break;
        yield return new($"short:{month.Day:yyyy-MM}", HintKind.Shortfall, null, month.Expected < 0 ? -month.Expected : null, month.Day) { Likely = month.Expected < 0 };
    }

    private static IEnumerable<Hint> Due(IEnumerable<RegularPayment> regular, DateOnly today, Yardstick yardstick) => regular
        .Where(r => Recurring.TimesPerYear(r.Rhythm) <= 4 && -r.Amount >= yardstick.Of(LeastDue) && r.Next >= today && r.Next <= today.AddDays(DueDays)).OrderBy(r => r.Next)
        .Select(r => new Hint($"due:{r.Id}:{r.Next:yyyy-MM-dd}", HintKind.Due, r.Merchant, -r.Amount, r.Next));

    private static IEnumerable<Hint> Raised(IEnumerable<RegularPayment> regular, DateOnly today) => regular
        .Where(r => r.Step is { } s && s.To > s.From && s.Since >= today.AddDays(-RaisedDays))
        .Select(r => new Hint($"raised:{r.Id}:{r.Step!.Since:yyyy-MM-dd}", HintKind.Raised, r.Merchant, (r.Step.To - r.Step.From) * Recurring.TimesPerYear(r.Rhythm), r.Step.Since)).OrderByDescending(h => h.Amount);

    private static IEnumerable<Hint> Late(BudgetView? plan) => (plan?.Goals ?? []).Where(g => g.Fits == false).Select(g => new Hint($"goal:{g.Goal.Id}:{g.Goal.By:yyyy-MM-dd}", HintKind.GoalLate, g.Goal.Name, g.PerMonth, g.Goal.By));
}
