namespace KryptoSteuer.Application.Finance;

/// <summary>Zahlung mit Zuordnung, wie die Oberfläche sie zeigt.</summary>
/// <param name="Merchant">Händler oder Gegenüber; <c>null</c>, wenn die Quelle ihn nicht nennt.</param>
/// <param name="Alike">Zahlungen beim selben Laden; für sie gilt eine Regel mit.</param>
/// <param name="Shop">Laden über alle Filialen; danach fasst die Oberfläche zusammen.</param>
public sealed record PaymentView(string Id, Guid AccountId, DateOnly Day, decimal Amount, string? Merchant, string? Purpose, PaymentCategory Category, CategoryBasis Basis, int Alike, Shop? Shop);

/// <summary>Ausgaben eines Monats je Kategorie; positiv heißt ausgegeben, Erstattungen sind schon abgezogen.</summary>
public sealed record SpendingMonth(DateOnly Month, IReadOnlyDictionary<PaymentCategory, decimal> Spent, decimal Income);

/// <param name="Months">Alle Monate von der ersten Zahlung bis heute, auch leere.</param>
/// <param name="KnownUntil">Bis zu diesem Tag kennt die App alle Zahlungen ihrer Quellen; danach fehlen womöglich welche.</param>
/// <param name="BankSince">Erster Umsatz eines verbundenen Bankkontos; ohne ihn sind es nur Kartenzahlungen.</param>
/// <param name="WithoutValue">Umsätze in fremder Währung; sie zählen nicht mit.</param>
public sealed record SpendingView(IReadOnlyList<SpendingMonth> Months, IReadOnlyList<PaymentView> Payments, DateOnly KnownUntil, DateOnly? BankSince, int WithoutValue)
{
    /// <summary>Was regelmäßig abgebucht wird oder eingeht, auch Beendetes.</summary>
    public IReadOnlyList<RegularPayment> Regular { get; init; } = [];
    public IReadOnlyList<DoublePayment> Doubles { get; init; } = [];
    /// <summary>Kennungen (<c>regular:…</c>, <c>raised:…</c>, <c>double:…</c>), die der Nutzer ausgeblendet hat.</summary>
    public IReadOnlyCollection<string> Dismissed { get; init; } = [];
    /// <summary>Dieselben Zahlungen für weitere Rechnungen.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<(Payment Payment, PaymentCategory Category, CategoryBasis Basis)> Known { get; init; } = [];
}

/// <summary>Stellt Ausgaben je Monat und Kategorie zusammen. Reine Funktion, nur Anzeige: geht nie in Steuer oder Report ein, an eine KI nur über <see cref="MoneyBrief"/> nach Einwilligung.</summary>
public static class Spending
{
    public static SpendingView? Build(IReadOnlyList<Payment> payments, CategoryRules rules, DateOnly knownUntil, DateOnly? bankSince, int withoutValue, DateOnly today)
    {
        var known = Categorizer.All([.. payments.Where(p => p.Day <= today)], rules);
        return known.Count == 0 ? null : Of(known, knownUntil, bankSince, withoutValue, today) with { Doubles = Recurring.Doubles(known, today) };
    }

    internal static SpendingView Of(IReadOnlyList<(Payment Payment, PaymentCategory Category, CategoryBasis Basis)> known, DateOnly knownUntil, DateOnly? bankSince, int withoutValue, DateOnly today)
    {
        var shops = known.Select(k => Merchants.ShopOf(k.Payment)).ToList();
        var alike = shops.OfType<Shop>().GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.Count());
        var byMonth = known.ToLookup(k => First(k.Payment.Day));
        var months = new List<SpendingMonth>();
        for (var month = First(known.Min(k => k.Payment.Day)); month <= today; month = month.AddMonths(1))
            months.Add(new(month,
                byMonth[month].Where(k => Categorizer.IsSpending(k.Category)).GroupBy(k => k.Category).ToDictionary(g => g.Key, g => -g.Sum(k => k.Payment.Amount)),
                byMonth[month].Where(k => k.Category == PaymentCategory.Income).Sum(k => k.Payment.Amount)));
        return new(months, [.. known.Select((k, i) => new PaymentView(k.Payment.Id, k.Payment.AccountId, k.Payment.Day, k.Payment.Amount, Merchants.NameOf(k.Payment), k.Payment.Purpose, k.Category, k.Basis,
            shops[i] is { } shop ? alike[shop.Key] : 1, shops[i]))], knownUntil, bankSince, withoutValue) { Regular = Recurring.Find(known, knownUntil), Known = known };
    }

    private static DateOnly First(DateOnly day) => new(day.Year, day.Month, 1);
}
