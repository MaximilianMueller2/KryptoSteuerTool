namespace KryptoSteuer.Application.Finance;

/// <summary>Ein Monat zum Vergleichen.</summary>
/// <param name="Marked">Beim Anstieg die letzten drei Monate, sonst die eigenen günstigen.</param>
public sealed record ProofMonth(DateOnly Month, decimal Spent, bool Marked);

/// <param name="Amount">Bezahlt in Euro; Erstattungen sind negativ.</param>
public sealed record ProofPayment(DateOnly Day, decimal Amount);

/// <summary>Laden, der hinter einem Vorschlag steckt.</summary>
/// <param name="Name"><c>null</c>, wenn die Bank keinen Namen nennt.</param>
/// <param name="Now">Im Monat, gemittelt über die Monate, um die es geht.</param>
/// <param name="Before">Dasselbe in der Zeit, mit der verglichen wird; <c>null</c>, wo es nichts zu vergleichen gibt.</param>
/// <param name="Count">Alle Zahlungen dieser Monate.</param>
/// <param name="Payments">Die neuesten davon.</param>
public sealed record ProofShop(string? Name, decimal Now, decimal? Before, int Count, IReadOnlyList<ProofPayment> Payments);

/// <summary>Woran ein Vorschlag liegt: welche Monate, welche Läden, welche Tage. Alles gemessen.</summary>
/// <param name="More">Weitere Läden, die weniger ausmachen.</param>
public sealed record IdeaProof(IReadOnlyList<ProofMonth> Months, IReadOnlyList<ProofShop> Shops, int More);

/// <summary>Stellt zusammen, was hinter einem Vorschlag steckt. Reine Funktion.</summary>
internal static class IdeaProofs
{
    private const int MostShops = 4, MostPayments = 6;
    /// <summary>Darunter erklärt ein Laden den Unterschied nicht.</summary>
    private const decimal LeastMore = 1m;

    private static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>Vergleicht zwei Gruppen von Monaten: Wo kam mehr zusammen?</summary>
    /// <param name="marked">Die hervorgehobenen Monate.</param>
    /// <param name="high">Diese hervorgehobenen Monate sind die teuren; sonst sind es die günstigen, und gezeigt wird, was in den übrigen dazukam.</param>
    public static IdeaProof Compare(SpendingView view, IReadOnlyList<Payment> payments, IReadOnlyList<DateOnly> months, IReadOnlySet<DateOnly> marked, bool high)
    {
        var inside = payments.Where(p => months.Contains(MonthOf(p.Day))).ToList();
        var (dear, cheap) = (months.Count(m => marked.Contains(m) == high), months.Count(m => marked.Contains(m) != high));
        var shops = ByShop(view, inside).Select(g =>
        {
            var now = g.Payments.Where(p => marked.Contains(MonthOf(p.Day)) == high).ToList();
            return Shop(g.Name, now, -now.Sum(p => p.Amount) / dear, -(g.Payments.Sum(p => p.Amount) - now.Sum(p => p.Amount)) / cheap);
        }).Where(s => s.Now - s.Before >= LeastMore).OrderByDescending(s => s.Now - s.Before).ThenBy(s => s.Name, StringComparer.Ordinal).ToList();
        return new(MonthsOf(inside, months, marked), [.. shops.Take(MostShops)], Math.Max(0, shops.Count - MostShops));
    }

    /// <summary>Was über die Monate zusammenkam, ohne Vergleich.</summary>
    public static IdeaProof Total(SpendingView view, IReadOnlyList<Payment> payments, IReadOnlyList<DateOnly> months)
    {
        var shops = ByShop(view, payments).Select(g => Shop(g.Name, g.Payments, -g.Payments.Sum(p => p.Amount) / months.Count, null)).OrderByDescending(s => s.Now).ThenBy(s => s.Name, StringComparer.Ordinal).ToList();
        return new(MonthsOf(payments, months, new HashSet<DateOnly>()), [.. shops.Take(MostShops)], Math.Max(0, shops.Count - MostShops));
    }

    /// <summary>Gebühren eines Kontos: je Monat und die Tage mit den höchsten.</summary>
    public static IdeaProof OfCosts(string? name, IReadOnlyList<Wealth.AccountCost> costs, DateOnly today)
    {
        var months = Enumerable.Range(0, 12).Select(i => MonthOf(today).AddMonths(i - 11)).ToList();
        var spent = costs.ToLookup(c => MonthOf(c.Day), c => c.Eur);
        var days = costs.GroupBy(c => c.Day).Select(d => new ProofPayment(d.Key, d.Sum(c => c.Eur))).OrderByDescending(d => d.Amount).ThenByDescending(d => d.Day).Take(MostPayments);
        return new([.. months.Select(m => new ProofMonth(m, spent[m].Sum(), false))], [new(name, costs.Sum(c => c.Eur) / 12m, null, costs.Count, [.. days])], 0);
    }

    private static IReadOnlyList<ProofMonth> MonthsOf(IEnumerable<Payment> payments, IReadOnlyList<DateOnly> months, IReadOnlySet<DateOnly> marked)
    {
        var spent = payments.ToLookup(p => MonthOf(p.Day), p => -p.Amount);
        return [.. months.Select(m => new ProofMonth(m, spent[m].Sum(), marked.Contains(m)))];
    }

    private static ProofShop Shop(string? name, IReadOnlyCollection<Payment> payments, decimal now, decimal? before) =>
        new(name, now, before, payments.Count, [.. payments.OrderByDescending(p => p.Day).ThenBy(p => p.Amount).Take(MostPayments).Select(p => new ProofPayment(p.Day, -p.Amount))]);

    /// <summary>Unter dem Namen, den der Nutzer dem Laden gegeben hat. Zahlungen ohne Namen stehen zusammen.</summary>
    private static IEnumerable<(string? Name, List<Payment> Payments)> ByShop(SpendingView view, IReadOnlyCollection<Payment> payments)
    {
        var ids = payments.Select(p => p.Id).ToHashSet();
        var shown = view.Payments.Where(p => ids.Contains(p.Id)).ToDictionary(p => p.Id);
        return payments.GroupBy(p => shown.GetValueOrDefault(p.Id)?.Shop?.Key ?? "").Select(g => (Name: g.Key.Length == 0 ? null : shown[g.First().Id].Shop!.Name, Payments: g.ToList()));
    }
}
