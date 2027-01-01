using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Was Buchungen und Karte des Zielkontos über das Geld sagen, seit es regelmäßig ankommt. Alle Beträge in Euro.</summary>
/// <param name="Until">Bis zu diesem Tag reichen die Buchungen dort.</param>
/// <param name="PaidIn">Bis dahin vom Hauptkonto überwiesen.</param>
/// <param name="Invested">Käufe abzüglich Verkäufe, mit Gebühren.</param>
/// <param name="Spent">Mit der Karte des Kontos ausgegeben, abzüglich Erstattungen.</param>
/// <param name="Back">Wieder abgehoben oder weiter überwiesen.</param>
/// <param name="Left">Rest; negativ, wenn dort auch Geld von früher verwendet wurde.</param>
public sealed record SavingUse(DateOnly Until, decimal PaidIn, decimal Invested, decimal Spent, decimal Back, decimal Left);

/// <summary><see cref="Fixed"/>: immer etwa derselbe Betrag. <see cref="Share"/>: immer etwa derselbe Anteil vom Einkommen. <see cref="Varying"/>: fast jeden Monat, aber jedes Mal anders viel.</summary>
public enum SavingPattern { Fixed, Share, Varying }

/// <summary>Wiederkehrendes Sparen von den Konten des Alltags auf ein anderes eigenes Konto, umgerechnet auf den Monat.</summary>
/// <param name="AccountId">Zielkonto; <c>null</c>, wenn die App es nicht kennt.</param>
/// <param name="Name">Empfänger laut Bank, für ein unbekanntes Konto.</param>
/// <param name="Since">Erster Monat mit diesem Betrag.</param>
/// <param name="PerMonth">Was fest wiederkehrt, ohne <see cref="Extra"/>.</param>
/// <param name="Kept">Was im Schnitt wirklich dort bleibt: Festes und Einzelnes abzüglich <see cref="Returned"/>.</param>
/// <param name="BookedUntil">Bis wann es Buchungen des Zielkontos gibt; <c>null</c> ohne.</param>
/// <param name="Use"><c>null</c>, solange die Buchungen des Ziels fehlen oder zu alt sind.</param>
public sealed record StandingSaving(Guid? AccountId, string? Name, DateOnly Since, decimal PerMonth, decimal Kept, DateOnly? BookedUntil, SavingUse? Use)
{
    public SavingPattern Pattern { get; init; }
    public Rhythm Rhythm { get; init; } = Rhythm.Monthly;
    /// <summary>Betrag je Mal; bei <see cref="SavingPattern.Share"/> der Anteil am Einkommen, bei <see cref="SavingPattern.Varying"/> der Schnitt.</summary>
    public decimal Each { get; init; } = PerMonth;
    /// <summary>Im Schnitt je Monat zusätzlich überwiesen, in wechselnder Höhe.</summary>
    public decimal Extra { get; init; }
    /// <summary>Im Schnitt je Monat dort wieder ausgegeben oder zurückgeholt; 0, solange die Buchungen des Ziels fehlen.</summary>
    public decimal Returned { get; init; }
    /// <summary>Was als Sparziel taugt: das Feste, höchstens aber, was davon bleibt. Einzelnes obendrauf verpflichtet zu nichts.</summary>
    public decimal Goal => Math.Min(PerMonth, Kept);
    /// <summary>Die letzten Überweisungen, neueste zuerst: Aus ihnen ist der Betrag ermittelt.</summary>
    public IReadOnlyList<SavingTransfer> Transfers { get; init; } = [];
}

/// <param name="Regular">Gehört zum festen Betrag.</param>
public sealed record SavingTransfer(DateOnly Day, decimal Amount, bool Regular);

/// <summary>Findet die letzte Höhe, auf der ein monatlicher Betrag geblieben ist, z. B. das Gehalt seit der letzten Erhöhung.</summary>
internal static class Level
{
    private const int Least = 3;

    /// <param name="tolerance">So weit darf ein Monat danebenliegen, als Anteil.</param>
    /// <returns>Erster Monat und übliche Höhe; <c>null</c>, wenn es keine feste Höhe gibt. Ein einzelner Ausreißer, etwa das Weihnachtsgeld, unterbricht sie nicht.</returns>
    public static (int From, decimal Value)? Of(IReadOnlyList<decimal> months, decimal tolerance)
    {
        if (months.Count < Least || MonthBasis.Median(months.TakeLast(Least)) is not (> 0 and var recent)) return null;
        bool Fits(decimal value) => Math.Abs(value - recent) <= tolerance * recent;
        var (from, hits, missed) = (0, 0, 0);
        for (var i = months.Count - 1; i >= 0 && missed < 2; i--)
            if (Fits(months[i])) (from, hits, missed) = (i, hits + 1, 0);
            else missed++;
        return hits < Least ? null : (from, MonthBasis.Median(months.Skip(from).Where(Fits)));
    }

    /// <summary>Kommt ein monatlicher Betrag einmal vor dem Monatsersten und einmal danach, hätte ein Monat zwei und der nächste keinen. Dann rückt einer hinüber.</summary>
    public static List<decimal> Evened(IEnumerable<decimal> months, decimal? usual)
    {
        var values = months.ToList();
        if (usual is not { } typical) return values;
        for (var i = 0; i < values.Count; i++)
            foreach (var next in new[] { i - 1, i + 1 })
                if (values[i] < 0.5m * typical && next >= 0 && next < values.Count && values[next] >= 1.5m * typical)
                {
                    var moved = typical - values[i];
                    values[i] += moved;
                    values[next] -= moved;
                }
        return values;
    }
}

/// <summary>Erkennt feste Überweisungen ans eigene Depot oder Sparkonto und verfolgt, was dort aus dem Geld wurde. Reine Funktion, nur Anzeige.</summary>
public static class StandingSavings
{
    /// <summary>So weit darf ein Monat vom üblichen Betrag abweichen.</summary>
    private const decimal Tolerance = 0.1m;
    /// <summary>Reichen die Buchungen des Ziels kürzer, sagen sie über das Geld noch nichts.</summary>
    private const int LeastDays = 25;
    private const decimal DaysPerMonth = 365.25m / 12;
    /// <summary>Darunter ist es Rundung, kein Sparen.</summary>
    private const decimal Least = 5m;
    /// <summary>Ohne festen Betrag braucht es mehr Monate, bis es eine Gewohnheit ist.</summary>
    private const int LeastShares = 4, VaryingMonths = 12;
    /// <summary>Ein Dauerauftrag ist auf den Cent gleich; so viel Spielraum bleibt für Rundung.</summary>
    private const decimal Exact = 0.01m;
    private const int MostTransfers = 12;

    /// <returns>Größter Betrag zuerst.</returns>
    public static IReadOnlyList<StandingSaving> Of(SpendingView view, CashFlowInput input)
    {
        if (view.Main is not { } main) return [];
        var bank = view.Known.Where(k => main.Everyday.Contains(k.Payment.AccountId)).ToList();
        if (bank.Count == 0) return [];
        // Das Hauptkonto ist oft weiter bekannt als die Karte des Brokers; für die Überweisungen zählt nur die Bank.
        var (first, last) = (bank.Min(k => k.Payment.Day), bank.Max(k => k.Payment.Day));
        var months = view.Months.Where(m => m.Month > new DateOnly(first.Year, first.Month, 1) && m.Month.AddMonths(1).AddDays(-1) <= (last > view.KnownUntil ? last : view.KnownUntil)).Select(m => m.Month).ToList();
        return [.. bank.Where(k => k is { Category: C.Saving, Payment.Amount: < 0 }).GroupBy(k => k.Payment.Move?.Other is { } other ? other.ToString() : Merchants.ShopOf(k.Payment)?.Key ?? "")
            .Select(g => Habit([.. g.Select(k => k.Payment)], months, view, input)).OfType<StandingSaving>().OrderByDescending(s => s.PerMonth)];
    }

    private static StandingSaving? Habit(List<Payment> paid, List<DateOnly> months, SpendingView view, CashFlowInput input)
    {
        var found = Orders(paid, months, view.KnownUntil);
        if (found is null && Single(paid, months, view.KnownUntil) is { } whole) found = new(whole, []);
        if (found is null && (ShareOf(SumsOf(paid, months), months, view) ?? Varying(SumsOf(paid, months), months)) is { } loose) found = new(loose, []);
        if (found is null) return null;
        var (habit, extras) = found;
        var (account, since, perMonth) = (paid[0].Move?.Other, habit.Since, habit.PerMonth);
        var bank = account is { } target && input.Banks.Contains(target);
        var booked = account is { } id ? bank ? view.KnownUntil : BookedUntil(id, input) : null;
        var use = booked is { } until && until.DayNumber - since.DayNumber >= LeastDays ? UseOf(account!.Value, paid, since, until, view, input) : null;
        var returned = 0m;
        if (use is not null)
        {
            // Ein Haushaltskonto, von dem bezahlt wird, ist kein Sparen.
            if (bank && use.Spent > use.PaidIn / 2) return null;
            // Zurück aufs Hauptkonto zählt; eine Abhebung auf ein weiteres Sparkonto bleibt gespart.
            var back = view.Known.Where(k => k.Category == C.Saving && k.Payment.Amount > 0 && k.Payment.Move?.Other == account && k.Payment.Day >= since && k.Payment.Day <= use.Until).Sum(k => k.Payment.Amount);
            returned = (Math.Max(0m, use.Spent) + back) * DaysPerMonth / (use.Until.DayNumber - since.DayNumber + 1);
        }

        var span = months.Count(m => m >= since);
        var extra = span == 0 ? 0m : -extras.Where(p => First(p.Day) is var m && m >= since && months.Contains(m)).Sum(p => p.Amount) / span;
        return new(account, account is null ? Merchants.ShopOf(paid[0])?.Name : null, since, perMonth, Math.Max(0m, perMonth + extra - returned), booked, use)
        {
            Pattern = habit.Pattern, Rhythm = habit.Rhythm, Each = habit.Each, Extra = extra, Returned = returned,
            Transfers = [.. paid.OrderByDescending(p => p.Day).ThenBy(p => p.Amount).Take(MostTransfers).Select(p => new SavingTransfer(p.Day, -p.Amount, habit.Pattern == SavingPattern.Fixed && !extras.Contains(p)))],
        };
    }

    private sealed record Habitual(Found Found, IReadOnlyList<Payment> Extras);

    private static List<decimal> SumsOf(IEnumerable<Payment> paid, List<DateOnly> months)
    {
        var byMonth = paid.GroupBy(p => First(p.Day)).ToDictionary(g => g.Key, g => -g.Sum(p => p.Amount));
        return [.. months.Select(m => byMonth.GetValueOrDefault(m))];
    }

    private static Found? Single(List<Payment> paid, List<DateOnly> months, DateOnly knownUntil) => InBeat(paid, knownUntil, true) ?? Monthly(SumsOf(paid, months), months) ?? InBeat(paid, knownUntil, false);

    /// <summary>Überweisungen, die mit genau demselben Betrag wiederkehren. Was in anderer Höhe dazukommt, macht sie nicht größer, sondern steht für sich.</summary>
    /// <returns><c>null</c>, wenn das Feste nicht den größeren Teil ausmacht: Dann ist ein gleicher Betrag eher Zufall.</returns>
    private static Habitual? Orders(List<Payment> paid, List<DateOnly> months, DateOnly knownUntil)
    {
        var (rest, orders, first) = (paid, new List<Found>(), new List<Payment>());
        foreach (var amount in paid.GroupBy(p => -p.Amount).OrderByDescending(g => g.Key * g.Count()).ThenByDescending(g => g.Key).Select(g => g.Key))
        {
            var same = rest.Where(p => Math.Abs(-p.Amount - amount) <= Exact * amount).ToList();
            // Ein zweiter Auftrag braucht einen Beleg mehr: Zweimal derselbe Betrag kommt auch zufällig vor.
            if (same.Count < (orders.Count == 0 ? 2 : 3) || Single(same, months, knownUntil) is not { } order) continue;
            orders.Add(order);
            if (orders.Count == 1) first = same;
            rest = [.. rest.Except(same)];
        }

        if (orders.Count == 0) return null;
        // Kommt wiederholt etwas anderes statt des Festen, ist es kein Dauerauftrag, sondern etwa ein Anteil von jedem Lohn.
        var (kept, others) = (SumsOf(first, months), SumsOf(paid.Except(first), months));
        if (orders[0].Rhythm == Rhythm.Monthly && months.Where((m, i) => m >= orders[0].Since && kept[i] == 0m && others[i] >= orders[0].Each / 2).Count() > 1) return null;
        // Mehrere Aufträge gelten zusammen erst, seit es alle gibt.
        var since = orders.Max(o => o.Since);
        decimal Sum(IEnumerable<Payment> of) => -of.Where(p => p.Day >= since).Sum(p => p.Amount);
        if (Sum(rest) > Sum(paid) / 2) return null;
        var largest = orders.MaxBy(o => o.PerMonth)!;
        return new(orders.Count == 1 ? largest : new(SavingPattern.Fixed, Rhythm.Monthly, orders.Sum(o => o.PerMonth), orders.Sum(o => o.PerMonth), since), rest);
    }

    private sealed record Found(SavingPattern Pattern, Rhythm Rhythm, decimal Each, decimal PerMonth, DateOnly Since);

    private static Found? Monthly(List<decimal> sums, List<DateOnly> months) =>
        sums.Any(s => s > 0m) && Level.Of(Level.Evened(sums, MonthBasis.Median(sums.Where(s => s > 0m))), Tolerance) is { } level && level.Value >= Least ? new(SavingPattern.Fixed, Rhythm.Monthly, level.Value, level.Value, months[level.From]) : null;

    /// <summary>Jede Woche, alle drei Monate oder einmal im Jahr. Es gilt der letzte Betrag, sobald er sich einmal wiederholt hat.</summary>
    /// <param name="uneven">Zuerst Abstände, bei denen in manche Monate mehr fallen: Monatssummen allein nennten dort zu wenig.</param>
    private static Found? InBeat(List<Payment> paid, DateOnly knownUntil, bool uneven)
    {
        var days = paid.GroupBy(p => p.Day).Select(g => (Day: g.Key, Eur: -g.Sum(p => p.Amount))).OrderBy(d => d.Day).ToList();
        // Nur was seit der letzten Änderung des Betrags gilt.
        var from = days.Count - 1;
        while (from > 0 && Math.Abs(days[from - 1].Eur - days[^1].Eur) <= Tolerance * days[^1].Eur) from--;
        if (days.Count - from < 2 || Recurring.RhythmOf([.. days.Select(d => d.Day)]) is not { } rhythm || rhythm == Rhythm.Monthly || Recurring.IsUneven(rhythm) != uneven || Recurring.IsOver(days[^1].Day, rhythm, knownUntil)) return null;
        var each = MonthBasis.Median(days.Skip(from).Select(d => d.Eur));
        var perMonth = each * Recurring.TimesPerYear(rhythm) / 12m;
        return perMonth < Least ? null : new(SavingPattern.Fixed, rhythm, each, perMonth, First(days[from].Day));
    }

    /// <summary>Wer immer den gleichen Teil seines schwankenden Einkommens zurücklegt.</summary>
    private static Found? ShareOf(List<decimal> sums, List<DateOnly> months, SpendingView view)
    {
        var income = view.Months.ToDictionary(m => m.Month, m => m.Income);
        var earned = months.Select((m, i) => (Month: m, Saved: sums[i], Income: income.GetValueOrDefault(m))).Where(m => m.Income > 0m || m.Saved > 0m).ToList();
        if (earned.Count < LeastShares || Level.Of([.. earned.Select(m => m.Income > 0m ? m.Saved / m.Income : 0m)], Tolerance) is not { } share || earned.Count - share.From < LeastShares) return null;
        var perMonth = share.Value * MonthBasis.Of(view).Income;
        return perMonth >= Least ? new(SavingPattern.Share, Rhythm.Monthly, share.Value, perMonth.Value, earned[share.From].Month) : null;
    }

    /// <summary>In mindestens zwei von drei Monaten etwas, auch zuletzt: Dann zählt der Schnitt samt den leeren Monaten.</summary>
    private static Found? Varying(List<decimal> sums, List<DateOnly> months)
    {
        var from = Math.Max(sums.FindIndex(s => s > 0m), sums.Count - VaryingMonths);
        if (from < 0) return null;
        var window = sums.Skip(from).ToList();
        if (window.Count < LeastShares || 3 * window.Count(s => s > 0m) < 2 * window.Count || window.TakeLast(3).Count(s => s > 0m) < 2) return null;
        var perMonth = window.Average();
        return perMonth < Least ? null : new(SavingPattern.Varying, Rhythm.Monthly, perMonth, perMonth, months[from]);
    }

    private static DateOnly First(DateOnly day) => new(day.Year, day.Month, 1);

    private static DateOnly? BookedUntil(Guid account, CashFlowInput input)
    {
        var days = input.Transactions.Where(t => t.AccountId == account).Select(t => t.TimestampUtc).Concat(input.Cards.Where(c => c.AccountId == account).Select(c => c.AtUtc)).ToList();
        return days.Count == 0 ? null : BerlinTime.DateOf(days.Max());
    }

    private static SavingUse UseOf(Guid account, List<Payment> paid, DateOnly since, DateOnly until, SpendingView view, CashFlowInput input)
    {
        var (invested, back) = (0m, 0m);
        foreach (var t in input.Transactions.Where(t => t.AccountId == account && t.Status != TransactionStatus.Ignored))
        {
            if (BerlinTime.DateOf(t.TimestampUtc) is var day && (day < since || day > until)) continue;
            var eur = t.Legs.Where(l => input.Assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Fiat, Symbol: "EUR" }).Sum(l => l.Direction == LegDirection.Out ? l.Amount : -l.Amount);
            if (t.Type is TransactionType.Buy or TransactionType.Sell or TransactionType.Trade) invested += eur;
            else if (t.Type == TransactionType.Withdrawal) back += eur;
        }

        // Bei einer zweiten Bank gibt es keine Buchungen, dort zählt, was wieder weggeht.
        if (input.Banks.Contains(account)) back = -view.Known.Where(k => k.Payment.AccountId == account && k.Payment.Amount < 0 && Categorizer.IsKept(k.Category) && k.Payment.Day >= since && k.Payment.Day <= until).Sum(k => k.Payment.Amount);
        var spent = -view.Known.Where(k => k.Payment.AccountId == account && Categorizer.IsSpending(k.Category) && k.Payment.Day >= since && k.Payment.Day <= until).Sum(k => k.Payment.Amount);
        var paidIn = -paid.Where(p => p.Day >= since && p.Day <= until).Sum(p => p.Amount);
        return new(until, paidIn, invested, spent, back, paidIn - invested - spent - back);
    }
}
