using KryptoSteuer.Application.Wealth;

namespace KryptoSteuer.Application.Finance;

/// <summary>Zahlung mit Zuordnung, wie die Oberfläche sie zeigt.</summary>
/// <param name="Merchant">Händler oder Gegenüber; <c>null</c>, wenn die Quelle ihn nicht nennt.</param>
/// <param name="Alike">Zahlungen beim selben Laden; für sie gilt eine Regel mit.</param>
/// <param name="Shop">Laden über alle Filialen; danach fasst die Oberfläche zusammen.</param>
public sealed record PaymentView(string Id, Guid AccountId, DateOnly Day, decimal Amount, string? Merchant, string? Purpose, PaymentCategory Category, CategoryBasis Basis, int Alike, Shop? Shop)
{
    /// <summary>Eigener Name statt der Schreibweise der Bank.</summary>
    public bool Named { get; init; }
    /// <summary>Eigene Überweisung: wohin oder woher und woran erkannt.</summary>
    public OwnMove? Move { get; init; }
    /// <summary>An einen Menschen: Jede Zahlung kann etwas anderes sein und wird einzeln zugeordnet.</summary>
    public bool Private { get; init; }
    /// <summary>Mindestens drei Mal derselbe Betrag an denselben Menschen; dafür genügt eine Antwort.</summary>
    public bool Series { get; init; }
}

/// <summary>Ausgaben eines Monats je Kategorie; positiv heißt ausgegeben, Erstattungen sind schon abgezogen.</summary>
public sealed record SpendingMonth(DateOnly Month, IReadOnlyDictionary<PaymentCategory, decimal> Spent, decimal Income)
{
    /// <summary>Vom Hauptkonto zur Seite gelegt oder angelegt, abzüglich Zurückgeholtem.</summary>
    public decimal Saved { get; init; }
}

/// <param name="AccountId">Bankkonto, auf dem das Einkommen ankommt.</param>
/// <param name="Chosen">Vom Nutzer festgelegt, sonst von der App erkannt.</param>
/// <param name="Banks">Alle Bankkonten mit Umsätzen.</param>
public sealed record MainAccount(Guid AccountId, bool Chosen, IReadOnlyList<Guid> Banks)
{
    private static readonly string[] Wages = ["GEHALT", "LOHN", "BEZUEGE", "BESOLDUNG", "RENTE", "PENSION", "SALARY", "ENTGELT", "WAGES", "PAYROLL"];

    /// <summary>Konten, von denen gelebt wird: das Hauptkonto, weitere mit Gehalt und gemeinsame Haushaltskonten. Geld zwischen ihnen ist nicht gespart.</summary>
    public IReadOnlyCollection<Guid> Everyday { get; init; } = [AccountId];

    /// <summary>Ohne eigene Wahl das Konto, auf dem im letzten Jahr am meisten Gehalt einging, sonst das mit den meisten regelmäßigen Eingängen, gleich in welcher Sprache.</summary>
    public static MainAccount? Of(IReadOnlyList<Payment> payments, Guid? chosen, DateOnly today)
    {
        var banks = payments.Where(p => !p.Card).GroupBy(p => p.AccountId).ToList();
        if (banks.Count == 0) return null;
        var ids = banks.Select(b => b.Key).Order().ToList();
        if (chosen is { } own && ids.Contains(own)) return new(own, true, ids);
        var since = today.AddYears(-1);
        var likely = banks.Select(b => (b.Key, In: b.Where(p => p.Amount > 0 && !p.Own && p.Day >= since).ToList()))
            .OrderByDescending(b => b.In.Where(IsWage).Sum(p => p.Amount)).ThenByDescending(b => b.In.GroupBy(Merchants.KeyOf).Where(g => MonthsIn(g) >= LeastMonths).Sum(g => g.Sum(p => p.Amount))).ThenByDescending(b => b.In.Sum(p => p.Amount)).ThenBy(b => b.Key).First();
        return new(likely.Key, false, ids);
    }

    private const int LeastMonths = 3;
    private static readonly string[] Interest = ["ZINSEN", "ZINS", "HABENZINSEN", "ZINSGUTSCHRIFT", "INTEREST"];

    private static int MonthsIn(IEnumerable<Payment> payments) => payments.Select(p => (p.Day.Year, p.Day.Month)).Distinct().Count();

    /// <summary>Ergänzt die Konten, von denen gelebt wird, erkannt an Gehalt oder laufenden Ausgaben. Ein Sparkonto, von dem einmal ein Auto bezahlt wird, bleibt ein Sparkonto.</summary>
    internal MainAccount WithEveryday(IReadOnlyList<(Payment Payment, PaymentCategory Category, CategoryBasis Basis)> known) => this with
    {
        Everyday = [.. Banks.Where(id =>
        {
            if (id == AccountId) return true;
            var all = known.Where(k => k.Payment.AccountId == id).ToList();
            var received = all.Where(k => k.Payment is { Amount: > 0, Own: false } && !Has(k.Payment, Interest)).Select(k => k.Payment).ToList();
            var (moved, spent) = (all.Where(k => k.Payment is { Amount: > 0, Own: true }).Sum(k => k.Payment.Amount), all.Where(k => k.Payment.Amount < 0 && Categorizer.IsSpending(k.Category)).Select(k => k.Payment).ToList());
            if (MonthsIn(received) >= LeastMonths && (received.Any(IsWage) || received.Sum(p => p.Amount) > moved)) return true;
            return MonthsIn(spent) >= 2 && 2 * MonthsIn(spent) >= MonthsIn(all.Select(k => k.Payment)) && -2 * spent.Sum(p => p.Amount) > moved + received.Sum(p => p.Amount);
        })],
    };

    /// <summary>Verlässt die Konten, von denen gelebt wird, oder kommt von einem Sparkonto oder Depot dorthin zurück.</summary>
    internal bool Saves(Payment p) => p.Move is { } move && Everyday.Contains(p.AccountId) && !(move.Other is { } other && Everyday.Contains(other));

    internal static bool IsWage(Payment p) => Has(p, Wages);

    private static bool Has(Payment p, string[] words) => Finance.Merchants.Plain($"{p.Merchant} {p.Purpose}").Split(' ').Any(words.Contains);
}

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
    /// <summary>Von hier wird gespart; <c>null</c> ohne Bankumsätze.</summary>
    public MainAccount? Main { get; init; }
    /// <summary>Vereinbarte Sparrate und was daraus wurde; <c>null</c> ohne Bankumsätze.</summary>
    public SavingView? Saving { get; init; }
    /// <summary>Was für diesen Haushalt viel Geld ist.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Yardstick Yardstick => Yardstick.Of(Months);
    /// <summary>Dieselben Zahlungen für weitere Rechnungen.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<(Payment Payment, PaymentCategory Category, CategoryBasis Basis)> Known { get; init; } = [];
    /// <summary><see cref="Known"/> je Empfänger, für die Nachrechnung früherer Monate.</summary>
    internal IReadOnlyList<Recurring.Payee> Payees { get; init; } = [];
}

/// <summary>Stellt Ausgaben je Monat und Kategorie zusammen. Reine Funktion, nur Anzeige: geht nie in Steuer oder Report ein, an eine KI nur über <see cref="MoneyBrief"/> nach Einwilligung.</summary>
public static class Spending
{
    public static SpendingView? Build(IReadOnlyList<Payment> payments, CategoryRules rules, DateOnly knownUntil, DateOnly? bankSince, int withoutValue, DateOnly today, Guid? mainAccount = null)
    {
        var main = MainAccount.Of(payments, mainAccount, today);
        var known = Categorizer.All([.. payments.Where(p => p.Day <= today)], rules);
        if ((main = main?.WithEveryday(known)) is not null) known = [.. known.Select(k => k is { Category: PaymentCategory.Moved, Basis: CategoryBasis.Name } && main.Saves(k.Payment) ? (k.Payment, PaymentCategory.Saving, k.Basis) : k)];
        if (known.Count == 0) return null;
        var (people, yardstick) = (new People(known), YardstickOf(known, today));
        known = Guesses.Fill(Lending.Apply(known, people, yardstick), people, yardstick, today);
        var view = Of(known, people, knownUntil, bankSince, withoutValue, today);
        return Named(view with { Doubles = Recurring.Doubles(known, today, view.Yardstick), Main = main }, rules.Names ?? new Dictionary<string, string>());
    }

    /// <summary>Setzt eigene Namen ein. Erst hier: An der Schreibweise der Bank hängen Kennungen.</summary>
    private static SpendingView Named(SpendingView view, IReadOnlyDictionary<string, string> names)
    {
        if (names.Count == 0) return view;
        var own = new Dictionary<string, string>();
        var payments = view.Payments.Select(p =>
        {
            // Eine einzelne Zahlung steht für sich, auch wenn der Laden dahinter viele hat.
            var shop = names.TryGetValue(p.Id, out var one) ? new Shop($"payment:{p.Id}", one) : p.Shop is { } s && names.TryGetValue(s.Key, out var all) ? s with { Name = all } : null;
            if (shop is null) return p;
            own[p.Id] = shop.Name;
            return p with { Shop = shop, Named = true };
        }).ToList();
        string NameOf(IEnumerable<string> ids, string bank) => ids.Select(own.GetValueOrDefault).FirstOrDefault(n => n is not null) ?? bank;
        return view with
        {
            Payments = payments, Regular = [.. view.Regular.Select(r => r with { Merchant = NameOf(r.PaymentIds, r.Merchant) })], Doubles = [.. view.Doubles.Select(d => d with { Merchant = NameOf(d.Id.Split('+'), d.Merchant) })],
        };
    }

    /// <summary>Vorab nur aus den Einnahmen: Die Einschätzung braucht den Maßstab, bevor alles zugeordnet ist.</summary>
    private static Yardstick YardstickOf(IReadOnlyList<(Payment Payment, PaymentCategory Category, CategoryBasis Basis)> known, DateOnly today)
    {
        var income = known.Where(k => k.Category == PaymentCategory.Income).GroupBy(k => First(k.Payment.Day)).ToDictionary(g => g.Key, g => g.Sum(k => k.Payment.Amount));
        var months = new List<decimal>();
        for (var month = First(known.Min(k => k.Payment.Day)); month <= today; month = month.AddMonths(1)) months.Add(income.GetValueOrDefault(month));
        return Yardstick.Of(months);
    }

    private static SpendingView Of(IReadOnlyList<(Payment Payment, PaymentCategory Category, CategoryBasis Basis)> known, People people, DateOnly knownUntil, DateOnly? bankSince, int withoutValue, DateOnly today)
    {
        var payees = Recurring.Group(known);
        var shops = known.Select(k => Merchants.ShopOf(k.Payment)).ToList();
        var alike = shops.OfType<Shop>().GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.Count());
        var byMonth = known.ToLookup(k => First(k.Payment.Day));
        var months = new List<SpendingMonth>();
        for (var month = First(known.Min(k => k.Payment.Day)); month <= today; month = month.AddMonths(1))
            months.Add(new(month,
                byMonth[month].Where(k => Categorizer.IsSpending(k.Category)).GroupBy(k => k.Category).ToDictionary(g => g.Key, g => -g.Sum(k => k.Payment.Amount)),
                byMonth[month].Where(k => k.Category == PaymentCategory.Income).Sum(k => k.Payment.Amount)) { Saved = -byMonth[month].Where(k => k.Category == PaymentCategory.Saving).Sum(k => k.Payment.Amount) });
        return new(months, [.. known.Select((k, i) => new PaymentView(k.Payment.Id, k.Payment.AccountId, k.Payment.Day, k.Payment.Amount, Merchants.NameOf(k.Payment), k.Payment.Purpose, k.Category, k.Basis,
            shops[i] is { } shop ? alike[shop.Key] : 1, shops[i]) { Move = k.Payment.Move, Private = people.Has(k.Payment), Series = people.InSeries(k.Payment) })], knownUntil, bankSince, withoutValue) { Regular = Lending.Bounded(Recurring.Find(payees, knownUntil, DateOnly.MaxValue), known, DateOnly.MaxValue), Known = known, Payees = payees };
    }

    private static DateOnly First(DateOnly day) => new(day.Year, day.Month, 1);
}
