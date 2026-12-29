using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Finance.Advice;

public enum ReviewSpan { Month, Quarter, Year }

/// <summary><see cref="Raised"/>: teurer gewordene Verträge. <see cref="Life"/>: Lebenslage und Versicherungen. <see cref="Level"/>: ob die Stufe noch passt.</summary>
public enum ReviewTopic { Saved, Reserve, Goals, Raised, Mix, Income, Life, Level }

/// <param name="Ok"><c>null</c>: Das weiß nur der Nutzer selbst.</param>
/// <param name="Value">Je nach Punkt Euro, Monate, Anzahl oder Anteil.</param>
/// <param name="Target">Vergleichswert dazu.</param>
/// <param name="Name">Klasse, Ziel oder Vertrag, um den es geht.</param>
public sealed record ReviewPoint(ReviewTopic Topic, bool? Ok, decimal? Value = null, decimal? Target = null, string? Name = null);

/// <summary>Reinvermögen damals und heute.</summary>
/// <param name="Saved">Davon selbst übrig behalten; <c>null</c>, solange nicht alle Monate dazwischen bekannt sind.</param>
/// <param name="New">Damals noch gar nicht erfasst; ihr Wert ist deshalb kein echter Zuwachs.</param>
public sealed record WorthChange(DateOnly Since, decimal Before, decimal Now, decimal? Saved, IReadOnlyList<WealthClass> New);

/// <summary>Gespeicherter Tag: Wert je Klasse, Schulden negativ.</summary>
public sealed record WorthDay(DateOnly Day, IReadOnlyDictionary<WealthClass, decimal> Values);

/// <param name="Last">Zuletzt als erledigt markiert.</param>
/// <param name="Next">Ab dann wieder; <c>null</c>, solange es noch nie erledigt wurde.</param>
/// <param name="Due">Jetzt an der Reihe.</param>
public sealed record Review(ReviewSpan Span, DateOnly? Last, DateOnly? Next, bool Due, IReadOnlyList<ReviewPoint> Points)
{
    /// <summary>Beim Vierteljahr und beim Jahr; <c>null</c> ohne gespeicherten Stand von damals.</summary>
    public WorthChange? Worth { get; init; }
}

/// <summary>
/// Was ein Berater jeden Monat, jedes Vierteljahr und jedes Jahr nachsieht. Was die App selbst prüfen kann, steht mit Ergebnis da, der Rest als Frage. Reine Funktion; Abstände und Grenzen sind gesetzt.
/// </summary>
public static class Reviews
{
    /// <summary>So weit darf der gespeicherte Tag vom gesuchten abweichen; die App läuft nicht jeden Tag.</summary>
    private const int Slack = 21;
    private const int RaisedDays = 92;

    private static int MonthsOf(ReviewSpan span) => span switch { ReviewSpan.Month => 1, ReviewSpan.Quarter => 3, _ => 12 };

    /// <summary>Ein neuer Abschnitt beginnt immer am Monatsersten.</summary>
    public static DateOnly NextOf(ReviewSpan span, DateOnly last) => new DateOnly(last.Year, last.Month, 1).AddMonths(MonthsOf(span));

    /// <param name="now">Heutige Werte je Klasse; <c>null</c>, solange sie noch laden oder lückenhaft sind.</param>
    public static IReadOnlyList<Review> Of(SpendingView spending, BudgetView budget, SavingView? saving, ProtectionView protection, CheckupView checkup, MixLevel? level, AllocationView? plan,
        WorthDay? now, IReadOnlyList<WorthDay> days, AdviceNotes notes, DateOnly today)
    {
        Review Is(ReviewSpan span, params ReviewPoint?[] points)
        {
            var last = notes.Reviewed is { } done && done.TryGetValue(span, out var day) ? day : (DateOnly?)null;
            DateOnly? next = last is { } l ? NextOf(span, l) : null;
            return new(span, last, next, next is null || next <= today, [.. points.OfType<ReviewPoint>()]) { Worth = span == ReviewSpan.Month ? null : Worth(days, now, saving, MonthsOf(span)) };
        }
        return [
            Is(ReviewSpan.Month, Saved(saving), Reserve(budget)),
            Is(ReviewSpan.Quarter, Goals(budget), Raised(spending, today), Mix(plan)),
            Is(ReviewSpan.Year, Income(checkup), Life(protection), level is { } own ? new(ReviewTopic.Level, null, Name: own.ToString()) : null),
        ];
    }

    private static ReviewPoint? Saved(SavingView? s)
    {
        if (s?.Months.LastOrDefault() is not { } m) return null;
        return new(ReviewTopic.Saved, m.Level is { } level ? level == SavingLevel.Kept : m.Left > 0, m.Left, m.Target, m.Month.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
    }

    private static ReviewPoint? Reserve(BudgetView b) => b.Reserve is { Months: { } months } r ? new(ReviewTopic.Reserve, r.Missing is null or <= 0, months, r.TargetMonths) : null;

    private static ReviewPoint? Goals(BudgetView b) => b.Goals.Count == 0 || b.Goals.All(g => g.Fits is null && !g.Overdue) ? null
        : b.Goals.Count(g => g.Overdue || g.Fits == false) is var late ? new(ReviewTopic.Goals, late == 0, b.Goals.Count - late, b.Goals.Count, b.Goals.FirstOrDefault(g => g.Overdue || g.Fits == false)?.Goal.Name) : null;

    private static ReviewPoint Raised(SpendingView view, DateOnly today)
    {
        var up = view.Regular.Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category) && r.Step is { } s && s.To > s.From && s.Since >= today.AddDays(-RaisedDays))
            .Select(r => (r.Merchant, PerYear: (r.Step!.To - r.Step.From) * Recurring.TimesPerYear(r.Rhythm))).OrderByDescending(r => r.PerYear).ToList();
        return new(ReviewTopic.Raised, up.Count == 0, up.Sum(r => r.PerYear), up.Count, up.Count > 0 ? up[0].Merchant : null);
    }

    private static ReviewPoint? Mix(AllocationView? plan) => plan switch
    {
        null => null,
        { Off: { } off } when plan.Rows.First(r => r.Kind == off) is var row => new(ReviewTopic.Mix, false, row.Share, row.Target, off.ToString()),
        _ => new(ReviewTopic.Mix, true),
    };

    private static ReviewPoint? Income(CheckupView checkup) => checkup.Checks.FirstOrDefault(c => c.Topic == CheckTopic.Growth) switch
    {
        null or { State: CheckState.Open } or { Reason: CheckReason.Creep } => null,
        { Reason: CheckReason.IncomeBehind } c => new(ReviewTopic.Income, false, c.Value, c.Target),
        var c => new(ReviewTopic.Income, true, c.Value),
    };

    /// <summary>Ob Kinder, Haus oder Beruf dazukamen, weiß die App nicht; fehlende Versicherungen schon.</summary>
    private static ReviewPoint Life(ProtectionView p)
    {
        var missing = p.Covers.Count(c => c is { State: CoverState.Missing, Need: not CoverNeed.Optional });
        return new(ReviewTopic.Life, missing > 0 ? false : null, missing);
    }

    private static WorthChange? Worth(IReadOnlyList<WorthDay> days, WorthDay? now, SavingView? saving, int months)
    {
        if (now is null) return null;
        var from = now.Day.AddMonths(-months);
        var near = days.Where(d => Math.Abs(d.Day.DayNumber - from.DayNumber) <= Slack).ToList();
        if (near.Count == 0) return null;
        var then = near.MinBy(d => Math.Abs(d.Day.DayNumber - from.DayNumber))!;
        // Nur volle Monate sind bekannt; der angebrochene erste und der laufende bleiben außen vor.
        var inside = (saving?.Months ?? []).Where(m => m.Month >= new DateOnly(then.Day.Year, then.Day.Month, 1) && m.Month < new DateOnly(now.Day.Year, now.Day.Month, 1)).ToList();
        return new(then.Day, then.Values.Values.Sum(), now.Values.Values.Sum(), inside.Count >= months ? inside.TakeLast(months).Sum(m => m.Left) : null,
            [.. now.Values.Where(v => v.Value != 0 && then.Values.GetValueOrDefault(v.Key) == 0).Select(v => v.Key).Order()]);
    }

    public static IReadOnlyList<WorthDay> Days(IEnumerable<WealthSnapshot> snapshots) => [.. snapshots.GroupBy(s => s.Day).OrderBy(g => g.Key).Select(g => new WorthDay(g.Key, g.ToDictionary(s => s.Class, s => s.ValueEur)))];
}
