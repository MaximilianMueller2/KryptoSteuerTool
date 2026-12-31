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

/// <summary>Jeden Monat etwa derselbe Betrag vom Hauptkonto auf ein anderes eigenes Konto.</summary>
/// <param name="AccountId">Zielkonto; <c>null</c>, wenn die App es nicht kennt.</param>
/// <param name="Name">Empfänger laut Bank, für ein unbekanntes Konto.</param>
/// <param name="Since">Erster Monat mit diesem Betrag.</param>
/// <param name="Kept">Davon im Schnitt nicht wieder ausgegeben oder zurückgeholt; ohne Buchungen des Ziels gleich <paramref name="PerMonth"/>.</param>
/// <param name="BookedUntil">Bis wann es Buchungen des Zielkontos gibt; <c>null</c> ohne.</param>
/// <param name="Use"><c>null</c>, solange die Buchungen des Ziels fehlen oder zu alt sind.</param>
public sealed record StandingSaving(Guid? AccountId, string? Name, DateOnly Since, decimal PerMonth, decimal Kept, DateOnly? BookedUntil, SavingUse? Use);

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
    private const decimal Least = 10m;

    /// <returns>Größter Betrag zuerst.</returns>
    public static IReadOnlyList<StandingSaving> Of(SpendingView view, CashFlowInput input)
    {
        if (view.Main is not { } main) return [];
        var bank = view.Known.Where(k => k.Payment.AccountId == main.AccountId).ToList();
        if (bank.Count == 0) return [];
        // Das Hauptkonto ist oft weiter bekannt als die Karte des Brokers; für die Überweisungen zählt nur die Bank.
        var last = bank.Max(k => k.Payment.Day);
        var months = view.Months.Where(m => m.Month > new DateOnly(bank.Min(k => k.Payment.Day).Year, bank.Min(k => k.Payment.Day).Month, 1) && m.Month.AddMonths(1).AddDays(-1) <= (last > view.KnownUntil ? last : view.KnownUntil)).Select(m => m.Month).ToList();
        return [.. bank.Where(k => k is { Category: C.Saving, Payment.Amount: < 0 }).GroupBy(k => k.Payment.Move?.Other is { } other ? other.ToString() : Merchants.ShopOf(k.Payment)?.Key ?? "")
            .Select(g => Habit([.. g.Select(k => k.Payment)], months, view, input)).OfType<StandingSaving>().OrderByDescending(s => s.PerMonth)];
    }

    private static StandingSaving? Habit(List<Payment> paid, List<DateOnly> months, SpendingView view, CashFlowInput input)
    {
        var byMonth = paid.GroupBy(p => new DateOnly(p.Day.Year, p.Day.Month, 1)).ToDictionary(g => g.Key, g => -g.Sum(p => p.Amount));
        var sums = months.Select(m => byMonth.GetValueOrDefault(m)).ToList();
        if (sums.All(s => s == 0m) || Level.Of(Level.Evened(sums, MonthBasis.Median(sums.Where(s => s > 0m))), Tolerance) is not { } level || level.Value < Least) return null;
        var (account, since) = (paid[0].Move?.Other, months[level.From]);
        var bank = account is { } target && input.Banks.Contains(target);
        var booked = account is { } id ? bank ? view.KnownUntil : BookedUntil(id, input) : null;
        var use = booked is { } until && until.DayNumber - since.DayNumber >= LeastDays ? UseOf(account!.Value, paid, since, until, view, input) : null;
        var kept = level.Value;
        if (use is not null)
        {
            // Ein Haushaltskonto, von dem bezahlt wird, ist kein Sparen.
            if (bank && use.Spent > use.PaidIn / 2) return null;
            // Zurück aufs Hauptkonto zählt; eine Abhebung auf ein weiteres Sparkonto bleibt gespart.
            var returned = view.Known.Where(k => k.Category == C.Saving && k.Payment.Amount > 0 && k.Payment.Move?.Other == account && k.Payment.Day >= since && k.Payment.Day <= use.Until).Sum(k => k.Payment.Amount);
            kept = Math.Max(0m, kept - (Math.Max(0m, use.Spent) + returned) * DaysPerMonth / (use.Until.DayNumber - since.DayNumber + 1));
        }

        return new(account, account is null ? Merchants.ShopOf(paid[0])?.Name : null, since, level.Value, kept, booked, use);
    }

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
