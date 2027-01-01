using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

public enum Rhythm { Weekly, Monthly, Quarterly, HalfYearly, Yearly, TwoWeekly, FourWeekly, TwoMonthly }

/// <summary>Neuer Betrag seit <paramref name="Since"/>; Beträge positiv.</summary>
public sealed record PriceStep(decimal From, decimal To, DateOnly Since);

/// <summary>Zahlung, die in festem Abstand wiederkommt.</summary>
/// <param name="Id">Bleibt gleich, solange der Händler gleich heißt; daran hängen Entscheidungen des Nutzers.</param>
/// <param name="Amount">Euro je Mal, negativ heißt bezahlt. Schwankt der Betrag, die Mitte der letzten zwölf.</param>
/// <param name="Fixed">Immer derselbe Betrag, bis auf Preisänderungen.</param>
/// <param name="Next">Voraussichtlich das nächste Mal; bei <paramref name="Ended"/> der Tag, an dem es ausblieb.</param>
/// <param name="Ended">Kommt nicht mehr.</param>
public sealed record RegularPayment(string Id, string Merchant, C Category, Rhythm Rhythm, decimal Amount, bool Fixed, int Count, DateOnly First, DateOnly Last, DateOnly Next, bool Ended, PriceStep? Step)
{
    public decimal PerYear => Amount * Recurring.TimesPerYear(Rhythm);

    /// <summary>So viele Raten fehlen noch, bis geliehenes Geld zurückgezahlt ist; <c>null</c>, wenn kein Ende bekannt ist.</summary>
    public int? Left { get; init; }

    /// <summary>Die Zahlungen selbst, damit sie an anderer Stelle nicht doppelt zählen.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> PaymentIds { get; init; } = [];
}

/// <summary>Zwei gleiche Zahlungen kurz nacheinander.</summary>
public sealed record DoublePayment(string Id, string Merchant, decimal Amount, DateOnly First, DateOnly Second);

/// <summary>Erkennt Wiederkehrendes zuerst daran, wer das Geld bekommt (<see cref="Contracts"/>), dann an Abstand und Betrag. Reine Funktion; die Grenzen sind gesetzt, nicht gelernt.</summary>
public static class Recurring
{
    /// <param name="Days">Üblicher Abstand.</param>
    /// <param name="Slack">So viele Tage darf er abweichen; Wochenenden und Feiertage verschieben Buchungen.</param>
    /// <param name="Least">So oft muss es vorkommen.</param>
    private sealed record Beat(Rhythm Rhythm, int Days, int Slack, int Least);

    private static readonly Beat[] Beats = [new(Rhythm.Weekly, 7, 2, 6), new(Rhythm.TwoWeekly, 14, 2, 5), new(Rhythm.FourWeekly, 28, 1, 5), new(Rhythm.Monthly, 30, 5, 3), new(Rhythm.TwoMonthly, 61, 6, 3), new(Rhythm.Quarterly, 91, 8, 3), new(Rhythm.HalfYearly, 182, 10, 3), new(Rhythm.Yearly, 365, 12, 2)];

    /// <summary>Seltener ist nichts regelmäßig.</summary>
    private static readonly int LeastTimes = Beats.Min(b => b.Least);

    /// <summary>Beträge gelten als gleich, wenn sie höchstens so weit auseinanderliegen.</summary>
    private const decimal Same = 0.01m;
    /// <summary>Größter Sprung, der noch als Preisänderung desselben Vertrags gilt.</summary>
    private const decimal LargestStep = 0.5m;
    /// <summary>Schwankende Beträge (Strom, Handy) dürfen so weit von ihrer Mitte weg sein. Sonst sähe jeder monatliche Einkauf aus wie ein Vertrag.</summary>
    private const decimal Sway = 0.35m;
    private const int LeastVarying = 5, SlackVarying = 3;
    /// <summary>So oft muss es sein, wenn der Empfänger nicht nach Vertrag aussieht.</summary>
    private const int LeastPlain = 4;
    private const int MostLoose = 2;

    public static int TimesPerYear(Rhythm rhythm) => rhythm switch { Rhythm.Weekly => 52, Rhythm.Monthly => 12, Rhythm.Quarterly => 4, Rhythm.HalfYearly => 2, Rhythm.TwoWeekly => 26, Rhythm.FourWeekly => 13, Rhythm.TwoMonthly => 6, _ => 1 };

    /// <summary>In manche Monate fallen davon mehr als in andere, etwa fünf statt vier Wochenlöhne.</summary>
    public static bool IsUneven(Rhythm rhythm) => rhythm is Rhythm.Weekly or Rhythm.TwoWeekly or Rhythm.FourWeekly;

    /// <summary>Fester Abstand dieser Tage, älteste zuerst.</summary>
    internal static Rhythm? RhythmOf(IReadOnlyList<DateOnly> days) => BeatOf([.. days.Select(d => d.DayNumber)])?.Rhythm;

    /// <summary>Der nächste Termin ist deutlich vorbei.</summary>
    internal static bool IsOver(DateOnly last, Rhythm rhythm, DateOnly knownUntil) => Following(last, rhythm).AddDays(2 * Beats.First(b => b.Rhythm == rhythm).Slack) < knownUntil;

    public static DateOnly Following(DateOnly day, Rhythm rhythm, int times = 1) => rhythm switch
    {
        Rhythm.Weekly => day.AddDays(7 * times), Rhythm.Monthly => day.AddMonths(times), Rhythm.Quarterly => day.AddMonths(3 * times), Rhythm.HalfYearly => day.AddMonths(6 * times), Rhythm.TwoWeekly => day.AddDays(14 * times), Rhythm.FourWeekly => day.AddDays(28 * times), Rhythm.TwoMonthly => day.AddMonths(2 * times), _ => day.AddYears(times),
    };

    /// <summary>Wiederkehrende Ausgaben und Einnahmen, größte im Jahr zuerst.</summary>
    /// <param name="knownUntil">Bis dahin fehlt keine Zahlung. Später Fälliges gilt nicht als ausgeblieben.</param>
    public static IReadOnlyList<RegularPayment> Find(IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> payments, DateOnly knownUntil) => Find(Group(payments), knownUntil, DateOnly.MaxValue);

    /// <summary>Zahlungen eines Empfängers in einer Richtung, älteste zuerst.</summary>
    public sealed record Payee(string Id, List<Entry> Payments)
    {
        /// <summary>Tage der Zahlungen; der Abstand entscheidet meist schon, und ein früherer Stichtag braucht davon nur den Anfang.</summary>
        internal int[] Days { get; } = DaysOf(Payments);

        /// <summary>Stellen der Zahlungen, nach Betrag geordnet.</summary>
        internal int[] ByAmount { get; } = [.. Enumerable.Range(0, Payments.Count).OrderBy(i => Math.Abs(Payments[i].Payment.Amount))];
    }

    /// <param name="Hint">Nur bei Ausgaben beurteilt.</param>
    public readonly record struct Entry(Payment Payment, C Category, ContractHint Hint);

    /// <summary>Was an jedem Stichtag gleich ist: wer das Geld bekam und ob ein Vertrag dahinterstecken kann.</summary>
    public static IReadOnlyList<Payee> Group(IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> payments) =>
        // Umsätze über 0 € (etwa ein Kontoabschluss) sind keine Zahlung.
        // Eine Erstattung ist keine Einnahme, auch wenn sie sich wiederholt.
        [.. payments.Where(p => p.Payment.Amount != 0 && !p.Payment.Own && Merchants.KeyOf(p.Payment) is not null && (p.Payment.Amount < 0 || p.Category is C.Income or C.Moved or C.Saving))
            .Select(p => new Entry(p.Payment, p.Category, p.Payment.Amount > 0 ? ContractHint.Likely : Contracts.Of(p.Payment, p.Category, p.Basis))).Where(e => e.Hint != ContractHint.Never)
            .GroupBy(e => (Key: Merchants.KeyOf(e.Payment)!, In: e.Payment.Amount > 0)).Select(g => new Payee(g.Key.Key + (g.Key.In ? "|+" : ""), [.. g.OrderBy(e => e.Payment.Day)]))];

    /// <param name="last">Spätere Zahlungen zählen nicht mit; so entsteht der Stand eines früheren Tages.</param>
    public static IReadOnlyList<RegularPayment> Find(IReadOnlyList<Payee> payees, DateOnly knownUntil, DateOnly last)
    {
        var result = new List<RegularPayment>();
        foreach (var payee in payees)
        {
            var (id, all) = payee;
            var count = all.Count;
            while (count > 0 && payee.Days[count - 1] > last.DayNumber) count--;
            if (count < LeastTimes) continue;
            if (BeatOf(payee.Days.AsSpan(0, count)) is not null && Describe(id, count == all.Count ? all : all.GetRange(0, count), knownUntil) is { } whole)
            {
                result.Add(whole);
                continue;
            }

            // Mehrere Verträge beim selben Anbieter unterscheiden sich im Betrag.
            var found = Split(payee, count).Where(c => c.Count >= LeastTimes).Select(c => Describe($"{id}|{Math.Round(Math.Abs(c[0].Payment.Amount))}", c, knownUntil)).OfType<RegularPayment>().Where(r => r.Fixed).DistinctBy(r => r.Id).ToList();
            // Wer dort oft einkauft, zahlt irgendwann zufällig zweimal dasselbe im Abstand eines Jahres.
            var loose = count - found.Sum(r => r.Count);
            result.AddRange(found.Where(r => r.Count > 2 || loose <= MostLoose));
        }

        return [.. result.OrderByDescending(r => Math.Abs(r.PerYear)).ThenBy(r => r.Id, StringComparer.Ordinal)];
    }

    /// <summary>Trennt nach gleichen Beträgen und hängt einen neuen Betrag an, der genau dort weitergeht, wo der alte aufhört.</summary>
    /// <param name="count">So viele Zahlungen gab es bis zum Stichtag.</param>
    private static List<List<Entry>> Split(Payee payee, int count)
    {
        // Gleiche Beträge liegen in dieser Reihenfolge nebeneinander.
        int[] order = [.. payee.ByAmount.Where(i => i < count)];
        var groups = new List<Range>();
        for (int from = 0, to = 1; to <= count; to++)
            if (to == count || !IsSame(payee.Payments[order[to - 1]].Payment.Amount, payee.Payments[order[to]].Payment.Amount))
            {
                groups.Add(from..to);
                from = to;
            }

        // Ohne eine Gruppe mit festem Abstand gibt es keinen Vertrag, und so ist es bei fast jedem Laden.
        if (!groups.Any(HasBeat)) return [];
        List<List<Entry>> clusters = [.. groups.Select(g => order[g].Select(i => payee.Payments[i]).ToList())];
        clusters = [.. clusters.Select(c => c.Count == 1 ? c : c.OrderBy(p => p.Payment.Day).ToList()).OrderBy(c => c[0].Payment.Day)];
        for (var i = 0; i < clusters.Count; i++)
            while (clusters[i].Count >= LeastTimes && BeatOf(DaysOf(clusters[i])) is { } beat && clusters.Skip(i + 1).FirstOrDefault(n => Fits(n[0].Payment.Day.DayNumber - clusters[i][^1].Payment.Day.DayNumber, beat, beat.Slack)
                && Math.Abs(n[0].Payment.Amount / clusters[i][^1].Payment.Amount - 1) <= LargestStep) is { } next)
            {
                clusters[i].AddRange(next);
                clusters.Remove(next);
            }
        return clusters;

        bool HasBeat(Range group)
        {
            int[] days = [.. order[group].Select(i => payee.Days[i])];
            Array.Sort(days);
            return days.Length >= LeastTimes && BeatOf(days) is not null;
        }
    }

    private static RegularPayment? Describe(string id, List<Entry> list, DateOnly knownUntil)
    {
        var days = DaysOf(list);
        if (BeatOf(days) is not { } beat) return null;
        var hint = list.Max(e => e.Hint);
        var amounts = list.Select(p => Math.Abs(p.Payment.Amount)).ToList();
        var (isFixed, step) = Steps(list, amounts);
        var typical = isFixed ? amounts[^1] : Median(amounts.TakeLast(12));
        if (!isFixed && (list.Count < LeastVarying || amounts.TakeLast(12).Any(a => Math.Abs(a / typical - 1) > Sway) || !AllFit(days, beat, Math.Min(beat.Slack, SlackVarying)))) return null;
        if (hint == ContractHint.Unlikely && (!isFixed || step is not null || list.Count < LeastPlain)) return null;
        if (hint == ContractHint.Open && (beat.Rhythm is Rhythm.Weekly or Rhythm.TwoWeekly && !isFixed || beat.Rhythm == Rhythm.Yearly && list.Count < 3)) return null;
        // Zweimal ein ähnlicher Betrag im Abstand eines Jahres wäre Zufall, zweimal derselbe selten.
        if (beat.Rhythm == Rhythm.Yearly && list.Count < 3 && !IsSame(amounts[0], amounts[^1])) return null;
        var (first, last) = (list[0].Payment, list[^1].Payment);
        var next = Following(last.Day, beat.Rhythm);
        return new(id, Merchants.ShopOf(last)?.Name ?? Merchants.NameOf(last)!, list[^1].Category, beat.Rhythm, Math.Sign(last.Amount) * typical, isFixed, list.Count, first.Day, last.Day, next, IsOver(last.Day, beat.Rhythm, knownUntil), step) { PaymentIds = [.. list.Select(p => p.Payment.Id)] };
    }

    /// <summary>Fest ist ein Betrag, der nur selten und dann dauerhaft springt.</summary>
    private static (bool Fixed, PriceStep? Last) Steps(List<Entry> list, List<decimal> amounts)
    {
        var runs = new List<(decimal Amount, int Count, DateOnly Since)>();
        for (var i = 0; i < amounts.Count; i++)
            if (runs.Count > 0 && IsSame(runs[^1].Amount, amounts[i])) runs[^1] = runs[^1] with { Count = runs[^1].Count + 1 };
            else runs.Add((amounts[i], 1, list[i].Payment.Day));
        if (runs.Count == 1) return (true, null);
        // Der neueste Betrag darf erst einmal da sein, jeder frühere muss sich gehalten haben.
        var steady = runs.SkipLast(1).All(r => r.Count >= 2) && runs.Count - 1 <= Math.Max(1, amounts.Count / 6) && runs.Zip(runs.Skip(1)).All(r => Math.Abs(r.Second.Amount / r.First.Amount - 1) <= LargestStep);
        return steady ? (true, new(runs[^2].Amount, runs[^1].Amount, runs[^1].Since)) : (false, null);
    }

    private static int[] DaysOf(List<Entry> list) => [.. list.Select(p => p.Payment.Day.DayNumber)];

    private static Beat? BeatOf(ReadOnlySpan<int> days)
    {
        foreach (var b in Beats)
            if (days.Length >= b.Least && AllFit(days, b, b.Slack)) return b;
        return null;
    }

    /// <summary>Höchstens jeder sechste Abstand darf eine Lücke sein (einmal ausgesetzt).</summary>
    private static bool AllFit(ReadOnlySpan<int> days, Beat beat, int slack)
    {
        var skipped = 0;
        for (var i = 1; i < days.Length; i++)
        {
            var gap = days[i] - days[i - 1];
            if (Fits(gap, beat, slack)) continue;
            if (Math.Abs(gap - 2 * beat.Days) > slack + 2) return false;
            skipped++;
        }

        return skipped <= (days.Length - 1) / 6;
    }

    private static bool Fits(int gap, Beat beat, int slack) => Math.Abs(gap - beat.Days) <= slack;

    private static bool IsSame(decimal a, decimal b) => Math.Abs(Math.Abs(a) - Math.Abs(b)) <= Math.Max(0.02m, Same * Math.Abs(a));

    private static decimal Median(IEnumerable<decimal> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }

    private const decimal LeastDouble = 20m;
    private const int DoubleDays = 2, DoubleSince = 120;

    /// <summary>
    /// Mögliche Doppelzahlungen der letzten vier Monate: derselbe Betrag beim selben Händler binnen zwei Tagen. Kommt das dort öfter vor, ist es Gewohnheit; kam das Geld zurück, ist es erledigt.
    /// </summary>
    public static IReadOnlyList<DoublePayment> Doubles(IReadOnlyList<(Payment Payment, C Category, CategoryBasis Basis)> payments, DateOnly today, Yardstick? yardstick = null)
    {
        var least = (yardstick ?? new(1m)).AtMost(LeastDouble);
        var refunds = payments.Where(p => p.Payment.Amount > 0).ToList();
        return [.. payments.Where(p => p.Payment.Amount <= -least && !p.Payment.Own && Categorizer.IsSpending(p.Category) && p.Category != C.Cash && Merchants.KeyOf(p.Payment) is not null)
            .GroupBy(p => (Key: Merchants.KeyOf(p.Payment)!, p.Payment.Amount, p.Payment.AccountId))
            .Select(g => g.OrderBy(p => p.Payment.Day).ThenBy(p => p.Payment.Id, StringComparer.Ordinal).ToList())
            .Select(g => g.Zip(g.Skip(1)).Where(x => x.Second.Payment.Day.DayNumber - x.First.Payment.Day.DayNumber <= DoubleDays).ToList())
            .Where(pairs => pairs.Count == 1).Select(pairs => (First: pairs[0].First.Payment, Second: pairs[0].Second.Payment))
            .Where(x => x.Second.Day >= today.AddDays(-DoubleSince) && !refunds.Any(r => r.Payment.AccountId == x.First.AccountId && r.Payment.Amount == -x.First.Amount && r.Payment.Day >= x.First.Day && (r.Payment.Merchant is null || Merchants.KeyOf(r.Payment) == Merchants.KeyOf(x.First))))
            .Select(x => new DoublePayment($"{x.First.Id}+{x.Second.Id}", Merchants.ShopOf(x.First)?.Name ?? Merchants.NameOf(x.First)!, x.First.Amount, x.First.Day, x.Second.Day)).OrderByDescending(d => d.Second)];
    }
}
