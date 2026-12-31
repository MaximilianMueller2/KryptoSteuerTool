using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Wie gut die vereinbarte Sparrate gehalten ist, vom Schlechtesten zum Besten.</summary>
public enum SavingLevel { Missed, Under, Close, Kept }

/// <param name="Income">Einkommen, das dem Monat zugerechnet wird; ein paar Tage früher oder später überwiesenes Gehalt ist ausgeglichen.</param>
/// <param name="Left">Nicht ausgegeben, ob schon zur Seite gelegt oder noch auf dem Konto.</param>
/// <param name="Rate">Anteil am Einkommen, 0,2 = 20 %; <c>null</c> ohne Einkommen.</param>
/// <param name="Target">Vereinbart, in Euro; <c>null</c> ohne Vereinbarung.</param>
public sealed record SavingMonth(DateOnly Month, decimal Income, decimal Spent, decimal Left, decimal? Rate, decimal? Target, SavingLevel? Level);

/// <summary>Der laufende Monat bis zum Ende gedacht.</summary>
/// <param name="Until">Bis dahin sind alle Zahlungen bekannt.</param>
/// <param name="Spent">Schon ausgegeben.</param>
/// <param name="Due">Verträge, die noch abgebucht werden.</param>
/// <param name="Everyday">Üblicher Alltag für die restlichen Tage.</param>
/// <param name="End">Voraussichtlich am Monatsende; geschätzt.</param>
/// <param name="Room">So viel darf es ohne die Verträge noch sein, damit die Vereinbarung hält; negativ heißt schon darüber.</param>
/// <param name="DaysLeft">Tage bis zum Monatsende, heute mitgezählt.</param>
/// <param name="SpentUntil">Davon bis <paramref name="Until"/>; nur das lässt sich mit <paramref name="Before"/> vergleichen.</param>
/// <param name="Before">Bis zum selben Tag im Monat davor ausgegeben; <c>null</c>, wenn er nicht ganz bekannt ist.</param>
public sealed record SavingNow(DateOnly Until, decimal Spent, decimal Due, decimal Everyday, SavingMonth End, decimal? Room, int DaysLeft, decimal SpentUntil, decimal? Before);

/// <summary>Übliches Einkommen und übliche Ausgaben im letzten halben Jahr und im halben Jahr davor.</summary>
public sealed record SavingDrift(decimal IncomeBefore, decimal IncomeNow, decimal SpentBefore, decimal SpentNow);

/// <param name="Percent">Vereinbart als Anteil in Prozent.</param>
/// <param name="Eur">Vereinbart als Betrag im Monat; höchstens eins von beiden ist gesetzt.</param>
/// <param name="Income">Übliches oder angegebenes Einkommen.</param>
/// <param name="Usual">Was in den letzten bis zu zwölf vollen Monaten im Schnitt übrig blieb, als Anteil.</param>
/// <param name="Limit">So viel darf ein üblicher Monat kosten, damit die Vereinbarung hält.</param>
/// <param name="Months">Alle vollen Monate mit Bankumsätzen.</param>
/// <param name="Now"><c>null</c>, solange Einkommen oder Kosten nicht bekannt sind.</param>
/// <param name="Fixed">Verträge und feste Kosten im Monat.</param>
/// <param name="Drift"><c>null</c> unter zwölf vollen Monaten.</param>
/// <param name="SavesAfter">Übliche Zahl der Tage vom Gehalt bis zum ersten Sparen; <c>null</c>, wenn es dafür zu wenige Monate gibt.</param>
public sealed record SavingView(decimal? Percent, decimal? Eur, decimal? Income, decimal? Usual, decimal? Limit, IReadOnlyList<SavingMonth> Months, SavingNow? Now, decimal? Fixed, SavingDrift? Drift, int? SavesAfter)
{
    /// <summary>Feste Überweisungen vom Hauptkonto auf andere eigene Konten; größter Betrag zuerst.</summary>
    public IReadOnlyList<StandingSaving> Standing { get; init; } = [];
    /// <summary><see cref="Eur"/> stammt nicht vom Nutzer, sondern aus <see cref="Standing"/>: was er von selbst regelmäßig zurücklegt.</summary>
    public bool Automatic { get; init; }
    /// <summary>Der Nutzer will kein Ziel.</summary>
    public bool Off { get; init; }
}

/// <summary>
/// Vergleicht, was übrig bleibt, mit der vereinbarten Sparrate. Gezählt wird Einkommen minus Ausgaben: Was zur Seite gelegt und mit der Karte des Brokers wieder ausgegeben wird, ist nicht gespart.
/// Reine Funktion; die Grenzen der Stufen sind gesetzt.
/// </summary>
public static class SavingRate
{
    /// <summary>Ab diesem Teil der Vereinbarung gilt die Stufe. Ein paar Euro daneben sind noch gehalten.</summary>
    private const decimal KeptFrom = 0.98m, CloseFrom = 0.75m, UnderFrom = 0.25m;
    private const int DriftMonths = 6;

    public static SavingLevel LevelOf(decimal left, decimal target) => left >= KeptFrom * target ? SavingLevel.Kept : left >= CloseFrom * target ? SavingLevel.Close : left >= UnderFrom * target ? SavingLevel.Under : SavingLevel.Missed;

    /// <returns><c>null</c> ohne Umsätze einer Bank.</returns>
    /// <param name="standing">Gewohnheiten des Nutzers; ohne eigene Angabe werden sie zum Ziel.</param>
    public static SavingView? Of(SpendingView view, FinancePlan plan, DateOnly today, IReadOnlyList<StandingSaving>? standing = null)
    {
        if (view.BankSince is null) return null;
        standing ??= [];
        var own = plan.SavingPercent is not null || plan.SavingEur is not null;
        // Was mit der Karte des Depots wieder ausgegeben oder zurückgeholt wird, war nie das Ziel.
        decimal? kept = own || plan.SavingOff ? null : Math.Round(standing.Sum(s => s.Kept)) is > 0m and var sum ? sum : null;
        if (kept is not null) plan = plan with { SavingEur = kept };
        decimal? TargetIn(DateOnly month, decimal? income) => kept is null ? TargetOf(plan, income) : standing.Where(s => s.Since <= month).Sum(s => s.Kept) is > 0m and var then ? Math.Round(then) : null;
        var basis = MonthBasis.Of(view);
        var usual = plan.Income ?? basis.Income;
        var incomes = plan.Income is { } stated ? [.. basis.AllWhole.Select(_ => stated)] : Level.Evened(basis.AllWhole.Select(m => m.Income), basis.Income);
        var months = basis.AllWhole.Select((m, i) => MonthOf(TargetIn(m.Month, incomes[i]), m.Month, incomes[i], m.Spent.Values.Sum())).ToList();
        var last = months.TakeLast(basis.Whole.Count).ToList();
        var earned = last.Sum(m => m.Income);
        return new(plan.SavingPercent, plan.SavingEur, usual, basis.Enough && earned > 0 ? last.Sum(m => m.Left) / earned : null, usual - TargetOf(plan, usual), months,
            usual is { } income && basis.Enough ? NowOf(view, plan, basis, income, today) : null, basis.Fixed, DriftOf(months), SavesAfter(view, basis)) { Standing = standing, Automatic = kept is not null, Off = plan.SavingOff };
    }

    private static decimal? TargetOf(FinancePlan plan, decimal? income) => plan.SavingEur ?? income * plan.SavingPercent / 100m;

    private static SavingMonth MonthOf(decimal? target, DateOnly month, decimal income, decimal spent)
    {
        var left = income - spent;
        if (income <= 0) target = null;
        return new(month, income, spent, left, income > 0 ? left / income : null, target, target > 0 ? LevelOf(left, target.Value) : null);
    }

    private static SavingNow NowOf(SpendingView view, FinancePlan plan, MonthBasis basis, decimal usual, DateOnly today)
    {
        var start = new DateOnly(today.Year, today.Month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        // Nach diesem Tag fehlen womöglich Zahlungen; sie gelten als noch nicht ausgegeben.
        var until = view.KnownUntil < start ? start.AddDays(-1) : view.KnownUntil;
        decimal SpentIn(DateOnly from, DateOnly to) => -view.Known.Where(k => Categorizer.IsSpending(k.Category) && k.Payment.Day >= from && k.Payment.Day <= to).Sum(k => k.Payment.Amount);
        var (spent, spentUntil) = (SpentIn(start, today), SpentIn(start, until));
        var due = Liquidity.Due(basis.Shown.Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category)), DateOnly.MinValue, end);
        var everyday = basis.Everyday!.Value * (end.DayNumber - until.DayNumber) / end.Day;
        var income = plan.Income ?? Math.Max(usual, view.Months.LastOrDefault(m => m.Month == start)?.Income ?? 0m);
        var month = MonthOf(TargetOf(plan, income), start, income, Math.Max(spent, spentUntil + due + everyday));
        var before = start.AddMonths(-1);
        return new(until, spent, due, everyday, month, month.Target is { } target ? income - target - spent - due : null, end.DayNumber - today.DayNumber + 1, spentUntil,
            until >= start && view.Months[0].Month <= before && MonthBasis.Counts(view, before) ? SpentIn(before, until == end ? start.AddDays(-1) : Min(before.AddDays(until.Day - 1), start.AddDays(-1))) : null);
    }

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    private static SavingDrift? DriftOf(IReadOnlyList<SavingMonth> months)
    {
        if (months.Count < 2 * DriftMonths) return null;
        var (before, now) = (months.TakeLast(2 * DriftMonths).Take(DriftMonths).ToList(), months.TakeLast(DriftMonths).ToList());
        return new(MonthBasis.Median(before.Select(m => m.Income)), MonthBasis.Median(now.Select(m => m.Income)), MonthBasis.Median(before.Select(m => m.Spent)), MonthBasis.Median(now.Select(m => m.Spent)));
    }

    /// <summary>Von der größten Einnahme eines Monats bis zum ersten Sparen danach.</summary>
    private static int? SavesAfter(SpendingView view, MonthBasis basis)
    {
        var saved = view.Known.Where(k => k.Category == C.Saving && k.Payment.Amount < 0).Select(k => k.Payment.Day).Order().ToList();
        var days = new List<decimal>();
        foreach (var month in basis.Whole)
        {
            var pay = view.Known.Where(k => k.Category == C.Income && k.Payment.Day >= month.Month && k.Payment.Day < month.Month.AddMonths(1)).Select(k => k.Payment).MaxBy(p => p.Amount);
            if (pay is null) continue;
            var next = saved.FirstOrDefault(d => d >= pay.Day);
            if (next != default && next < pay.Day.AddMonths(1)) days.Add(next.DayNumber - pay.Day.DayNumber);
        }
        return days.Count < Budgets.LeastMonths ? null : (int)MonthBasis.Median(days);
    }
}
