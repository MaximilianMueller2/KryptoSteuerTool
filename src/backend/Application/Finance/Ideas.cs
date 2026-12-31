using System.Text.RegularExpressions;
using KryptoSteuer.Application.Wealth;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// <see cref="Subscription"/>: Abo, auf das man verzichten könnte. <see cref="Compare"/>: Vertrag, bei dem sich ein Vergleich lohnt.
/// <see cref="LossSale"/> und <see cref="FreeLimit"/> entstehen nicht mehr, weil Verkäufe wegen der Steuer eine Sache für die Steuerberatung sind; die Namen bleiben für früher Angenommenes lesbar. <see cref="Habit"/>: laufende Kosten, am Laden erkannt. <see cref="OwnHabit"/>: vom Nutzer angegeben.
/// <see cref="Rise"/>: Eine Kategorie kostet deutlich mehr als davor. <see cref="Cheaper"/>: In den eigenen günstigen Monaten ging es mit weniger.
/// </summary>
public enum IdeaKind { Subscription, Compare, BankFees, TradingFees, Funding, TaxAllowance, LossSale, FreeLimit, Habit, OwnHabit, Rise, Cheaper }

/// <summary>Vorschlag mit gemessenen Beträgen in Euro.</summary>
/// <param name="Amount">Worum es geht: Kosten im Jahr oder einbehaltene Steuer.</param>
/// <param name="Gain">So viel ist höchstens im Jahr zu holen; <c>null</c>, wenn es niemand vorab wissen kann.</param>
public sealed record Idea(string Id, IdeaKind Kind, string? Name, decimal Amount, decimal? Gain)
{
    public int? Year { get; init; }
    /// <summary>Konto, um das es geht.</summary>
    public Guid? AccountId { get; init; }
    /// <summary>Aus wie vielen einzelnen Gebühren sich der Betrag zusammensetzt.</summary>
    public int? Count { get; init; }
    /// <summary>Kategorie, um die es geht.</summary>
    public C? Category { get; init; }
    /// <summary>Welche Läden und Tage dahinterstecken; <c>null</c> bei eigenen Angaben und Steuern.</summary>
    public IdeaProof? Proof { get; init; }
}

/// <summary>Vorschlag, den der Nutzer umsetzt.</summary>
/// <param name="PerYear">Kosten im Jahr zu diesem Zeitpunkt.</param>
/// <param name="Gain">Was damals höchstens im Jahr zu holen war; <c>null</c> in älteren Ständen oder wenn es niemand wissen konnte.</param>
public sealed record AcceptedIdea(IdeaKind Kind, string? Name, DateOnly On, decimal PerYear, decimal? Gain = null);

/// <summary><see cref="Done"/>: lässt sich nicht nachmessen.</summary>
public enum IdeaOutcome { Unknown, TooEarly, Unchanged, Saved, Done }

/// <param name="Saved">Seitdem tatsächlich weniger bezahlt.</param>
public sealed record AcceptedState(string Id, IdeaKind Kind, string? Name, DateOnly On, decimal PerYear, IdeaOutcome Outcome, decimal? Saved)
{
    public C? Category { get; init; }
    /// <summary>Höchstens so viel im Jahr, wie bei der Zusage zu holen war.</summary>
    public decimal? Gain { get; init; }
}

/// <param name="Hidden">Dauerhaft ausgeblendet, soweit es noch zutrifft.</param>
public sealed record IdeasView(IReadOnlyList<Idea> Open, IReadOnlyList<AcceptedState> Accepted, IReadOnlyList<Idea> Hidden)
{
    /// <summary>Kurse oder Kontostände werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
}

public sealed record IdeaInput(DateOnly Today)
{
    public SpendingView? Spending { get; init; }
    public IReadOnlyList<AccountCost> Costs { get; init; } = [];
    public IReadOnlyDictionary<Guid, string> Accounts { get; init; } = new Dictionary<Guid, string>();
    /// <summary>Letzte bekannte Buchung je Konto; bis dahin lässt sich vergleichen.</summary>
    public IReadOnlyDictionary<Guid, DateOnly> KnownUntil { get; init; } = new Dictionary<Guid, DateOnly>();
    public IReadOnlyList<OwnHabit> Habits { get; init; } = [];
    public IReadOnlyCollection<string> Dismissed { get; init; } = [];
    public IReadOnlyDictionary<string, AcceptedIdea> Accepted { get; init; } = new Dictionary<string, AcceptedIdea>();
}

/// <summary>Findet, was Geld bringt, allein aus eigenen Zahlen. Fremde Preise kennt die App nicht und nennt deshalb keine. Reine Funktion; die Grenzen sind gesetzt.</summary>
public static partial class Ideas
{
    private const decimal LeastSubscription = 24m, LeastCompare = 60m, LeastBankFees = 12m, LeastTradingFees = 50m, LeastFunding = 20m, LeastTax = 10m;
    /// <summary>Sparer-Pauschbetrag 1.000 € (§ 20 Abs. 9 EStG) mal Abgeltungsteuer mit Soli, 26,375 %.</summary>
    private const decimal MostTaxBack = 263.75m;
    /// <summary>Vorher ist ein Vergleich von Gebühren Zufall.</summary>
    private const int LeastDays = 90;
    /// <summary>Gewohnheiten im Jahr, Kategorien im Monat; darunter lohnt es das Nachdenken nicht. Alle Beträge gelten beim Bezugswert von <see cref="Yardstick"/>.</summary>
    private const decimal LeastHabit = 120m, LeastRise = 30m, LeastCheaper = 20m;
    /// <summary>„Zuletzt“ sind drei Monate, verglichen wird mit mindestens sechs.</summary>
    private const int RecentMonths = 3, LeastCompared = 6;

    private static Yardstick Of(IdeaInput input) => input.Spending?.Yardstick ?? new(1m);

    public static IdeasView Find(IdeaInput input)
    {
        var steered = Steered(input);
        var all = Contracts(input).Concat(OfHabits(input, steered)).Concat(OfCategories(input, steered)).Concat(BankFees(input)).Concat(AccountFees(input)).Concat(Taxes(input)).Where(i => !input.Accepted.ContainsKey(i.Id))
            .OrderByDescending(i => i.Gain ?? 0m).ThenByDescending(i => i.Amount).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
        return new([.. all.Where(i => !input.Dismissed.Contains(i.Id))], [.. input.Accepted.Select(a => StateOf(input, steered, a.Key, a.Value)).OrderByDescending(a => a.On).ThenBy(a => a.Id, StringComparer.Ordinal)], [.. all.Where(i => input.Dismissed.Contains(i.Id))]);
    }

    public static AcceptedIdea Accept(Idea idea, DateOnly today) => new(idea.Kind, idea.Name, today, idea.Amount, idea.Gain);

    private const string ContractPrefix = "idea:contract:", BankFeesId = "idea:bank-fees", FeesPrefix = "idea:fees:", FundingPrefix = "idea:funding:", HabitPrefix = "idea:habit:", OwnPrefix = "idea:own:", CategoryPrefix = "idea:category:";

    /// <summary>Ausgaben ohne Verträge und Bankgebühren; jede gehört zu höchstens einer Gewohnheit, sonst zu ihrer Kategorie. So zählt kein Euro in zwei Vorschlägen.</summary>
    private static List<(Payment Payment, C Category, HabitTopic? Habit)> Steered(IdeaInput input)
    {
        if (input.Spending is not { } view) return [];
        var contracts = view.Regular.Where(r => r.Amount < 0 && !view.Dismissed.Contains($"regular:{r.Id}")).SelectMany(r => r.PaymentIds.Select(id => (Id: id, Sub: IsSubscription(r)))).DistinctBy(c => c.Id).ToDictionary(c => c.Id, c => c.Sub);
        var fees = FeesOfBank(input).Select(p => p.Id).ToHashSet();
        return [.. view.Known.Where(k => Categorizer.IsSpending(k.Category) && !fees.Contains(k.Payment.Id)).Select(k => (k.Payment, k.Category, k.Basis, Habit: Habits.Of(k.Payment)))
            // Auf eine Vermutung baut kein Vorschlag.
            .Where(k => k.Habit is not null || k.Basis != CategoryBasis.Likely).Select(k => (k.Payment, k.Category, k.Habit))
            // Die wöchentliche Stange Zigaretten sieht aus wie ein Vertrag, ist aber keiner. Abos haben ihren eigenen Vorschlag.
            .Where(k => !contracts.TryGetValue(k.Payment.Id, out var subscription) || (k.Habit is not null && !subscription))];
    }

    /// <summary>Volle Monate, höchstens zwölf; ohne Bank zählen die Monate der Karte.</summary>
    private static List<DateOnly> MonthsOf(SpendingView view) => [.. view.Months.Skip(1).Where(m => (view.BankSince is null || MonthBasis.Counts(view, m.Month)) && m.Month.AddMonths(1).AddDays(-1) <= view.KnownUntil).Select(m => m.Month).TakeLast(12)];

    private static IEnumerable<Idea> OfHabits(IdeaInput input, List<(Payment Payment, C Category, HabitTopic? Habit)> steered)
    {
        foreach (var own in input.Habits) yield return new($"{OwnPrefix}{own.Id:N}", IdeaKind.OwnHabit, own.Name, own.PerMonth * 12m, own.PerMonth * 12m);
        if (input.Spending is not { } view || MonthsOf(view) is not { Count: >= Budgets.LeastMonths } months) yield break;
        var (from, to) = (months[0], months[^1].AddMonths(1));
        foreach (var topic in steered.Where(s => s.Habit is not null && s.Payment.Day >= from && s.Payment.Day < to).GroupBy(s => s.Habit!))
        {
            var (year, count) = (-topic.Sum(t => t.Payment.Amount) * 12m / months.Count, topic.Count(t => t.Payment.Amount < 0));
            // Ein einzelner Besuch ist keine Gewohnheit.
            if (year >= view.Yardstick.Of(LeastHabit) && topic.Where(t => t.Payment.Amount < 0).Select(t => (t.Payment.Day.Year, t.Payment.Day.Month)).Distinct().Count() * 2 >= months.Count)
                yield return new(HabitPrefix + topic.Key.Key, IdeaKind.Habit, topic.Key.Name, year, year) { Count = (int)Math.Round(count / (decimal)months.Count, MidpointRounding.AwayFromZero), Proof = IdeaProofs.Total(view, [.. topic.Select(t => t.Payment)], months) };
        }
    }

    private static IEnumerable<Idea> OfCategories(IdeaInput input, List<(Payment Payment, C Category, HabitTopic? Habit)> steered)
    {
        if (input.Spending is not { } view || MonthsOf(view) is not { Count: >= LeastCompared } months) yield break;
        var spent = steered.Where(s => s.Habit is null).ToLookup(s => (s.Category, new DateOnly(s.Payment.Day.Year, s.Payment.Day.Month, 1)), s => -s.Payment.Amount);
        IdeaProof Proof(C category, IEnumerable<DateOnly> marked, bool high) => IdeaProofs.Compare(view, [.. steered.Where(s => s.Habit is null && s.Category == category).Select(s => s.Payment)], months, marked.ToHashSet(), high);
        foreach (var category in Habits.Steerable)
        {
            var values = months.Select(m => spent[(category, m)].Sum()).ToList();
            var (before, recent) = (MonthBasis.Median(values.SkipLast(RecentMonths)), MonthBasis.Median(values.TakeLast(RecentMonths)));
            if (values.Count >= LeastCompared + RecentMonths && recent - before >= view.Yardstick.Of(LeastRise) && recent >= before * 1.2m)
            {
                yield return new(CategoryPrefix + category, IdeaKind.Rise, null, recent * 12m, (recent - before) * 12m) { Category = category, Proof = Proof(category, months.TakeLast(RecentMonths), high: true) };
                continue;
            }

            var (usual, cheap) = (MonthBasis.Median(values), values.Order().ElementAt(values.Count / 4));
            if (cheap > 0 && usual - cheap >= view.Yardstick.Of(LeastCheaper) && usual >= cheap * 1.15m) yield return new(CategoryPrefix + category, IdeaKind.Cheaper, null, usual * 12m, (usual - cheap) * 12m) { Category = category, Proof = Proof(category, months.Where((_, i) => values[i] <= cheap), high: false) };
        }
    }

    private static IEnumerable<Idea> Contracts(IdeaInput input)
    {
        if (input.Spending is not { } view) yield break;
        var months = LastYear(input);
        IdeaProof Proof(RegularPayment r)
        {
            var ids = r.PaymentIds.ToHashSet();
            return IdeaProofs.Total(view, [.. view.Known.Select(k => k.Payment).Where(p => p.Day >= months[0] && ids.Contains(p.Id))], months);
        }

        foreach (var r in view.Regular.Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category) && !view.Dismissed.Contains($"regular:{r.Id}")))
        {
            var cost = -r.PerYear;
            // Im ersten Jahr läuft oft noch die Mindestlaufzeit.
            if (r.Category == C.Insurance || Comparable().IsMatch(Merchants.Plain(r.Merchant)))
            {
                if (cost >= view.Yardstick.AtMost(LeastCompare) && r.First <= input.Today.AddYears(-1)) yield return new(ContractPrefix + r.Id, IdeaKind.Compare, r.Merchant, cost, null) { Proof = Proof(r) };
            }
            else if (IsSubscription(r) && cost >= view.Yardstick.AtMost(LeastSubscription)) yield return new(ContractPrefix + r.Id, IdeaKind.Subscription, r.Merchant, cost, cost) { Proof = Proof(r) };
        }
    }

    /// <summary>Der laufende und die elf Monate davor.</summary>
    private static List<DateOnly> LastYear(IdeaInput input) => [.. Enumerable.Range(0, 12).Select(i => new DateOnly(input.Today.Year, input.Today.Month, 1).AddMonths(i - 11))];

    private static bool IsSubscription(RegularPayment r) => r.Fixed && r.Category is C.Digital or C.Leisure or C.Shopping;

    private static IEnumerable<Payment> FeesOfBank(IdeaInput input) => (input.Spending?.Known ?? []).Select(k => k.Payment).Where(p => p is { Amount: < 0, Own: false, Card: false } && Fee().IsMatch(Merchants.Plain($"{p.Merchant} {p.Purpose}")));

    private static IEnumerable<Idea> BankFees(IdeaInput input)
    {
        var paid = FeesOfBank(input).Where(p => p.Day > input.Today.AddYears(-1)).ToList();
        var sum = -paid.Sum(p => p.Amount);
        if (sum >= Of(input).AtMost(LeastBankFees)) yield return new(BankFeesId, IdeaKind.BankFees, null, sum, sum) { Proof = IdeaProofs.Total(input.Spending!, paid, LastYear(input)) };
    }

    private static IEnumerable<Idea> AccountFees(IdeaInput input)
    {
        foreach (var account in input.Costs.Where(c => c.Day > input.Today.AddYears(-1) && c.Day <= input.Today).GroupBy(c => c.AccountId))
        {
            var (fees, funding) = (account.Where(c => c.Kind == CostKind.Fee).Sum(c => c.Eur), account.Where(c => c.Kind == CostKind.Funding).Sum(c => c.Eur));
            IdeaProof Proof(CostKind kind) => IdeaProofs.OfCosts(input.Accounts.GetValueOrDefault(account.Key), [.. account.Where(c => c.Kind == kind)], input.Today);
            if (fees >= Of(input).AtMost(LeastTradingFees)) yield return new($"{FeesPrefix}{account.Key:N}", IdeaKind.TradingFees, input.Accounts.GetValueOrDefault(account.Key), fees, null) { AccountId = account.Key, Count = account.Count(c => c.Kind == CostKind.Fee), Proof = Proof(CostKind.Fee) };
            if (funding >= Of(input).AtMost(LeastFunding)) yield return new($"{FundingPrefix}{account.Key:N}", IdeaKind.Funding, input.Accounts.GetValueOrDefault(account.Key), funding, null) { AccountId = account.Key, Proof = Proof(CostKind.Funding) };
        }
    }

    private static IEnumerable<Idea> Taxes(IdeaInput input)
    {
        // Bis Ende Juli läuft die Frist für die Erklärung des Vorjahres.
        for (var year = input.Today.Month <= 7 ? input.Today.Year - 1 : input.Today.Year; year <= input.Today.Year; year++)
        {
            var paid = input.Costs.Where(c => c.Kind == CostKind.Tax && c.Day.Year == year).GroupBy(c => c.AccountId).Select(g => (Account: g.Key, Eur: g.Sum(c => c.Eur))).Where(a => a.Eur > 0).ToList();
            var sum = paid.Sum(a => a.Eur);
            if (sum >= Of(input).AtMost(LeastTax)) yield return new($"idea:tax:{year}", IdeaKind.TaxAllowance, string.Join(", ", paid.Select(a => input.Accounts.GetValueOrDefault(a.Account)).OfType<string>().Order(StringComparer.CurrentCulture)), sum, Math.Min(sum, MostTaxBack)) { Year = year };
        }
    }

    private static AcceptedState StateOf(IdeaInput input, List<(Payment Payment, C Category, HabitTopic? Habit)> steered, string id, AcceptedIdea idea)
    {
        C? category = id.StartsWith(CategoryPrefix, StringComparison.Ordinal) && Enum.TryParse<C>(id[CategoryPrefix.Length..], out var of) ? of : null;
        (IdeaOutcome, decimal?) OfSteered(Func<(Payment Payment, C Category, HabitTopic? Habit), bool> which) => input.Spending is { } view
            ? OfRate(idea, view.KnownUntil, -steered.Where(s => s.Payment.Day > idea.On && s.Payment.Day <= view.KnownUntil && which(s)).Sum(s => s.Payment.Amount)) : (IdeaOutcome.Unknown, null);
        var (outcome, saved) = idea.Kind switch
        {
            IdeaKind.Subscription or IdeaKind.Compare => OfContract(input, id[ContractPrefix.Length..], idea),
            IdeaKind.BankFees => input.Spending is { } view ? OfRate(idea, view.KnownUntil, -FeesOfBank(input).Where(p => p.Day > idea.On).Sum(p => p.Amount)) : (IdeaOutcome.Unknown, null),
            IdeaKind.TradingFees => OfAccount(input, id[FeesPrefix.Length..], CostKind.Fee, idea),
            IdeaKind.Funding => OfAccount(input, id[FundingPrefix.Length..], CostKind.Funding, idea),
            IdeaKind.Habit => OfSteered(s => s.Habit?.Key == id[HabitPrefix.Length..]),
            IdeaKind.Rise or IdeaKind.Cheaper => OfSteered(s => s.Habit is null && s.Category == category),
            _ => (IdeaOutcome.Done, (decimal?)null),
        };
        return new(id, idea.Kind, idea.Name, idea.On, idea.PerYear, outcome, saved) { Category = category, Gain = idea.Gain };
    }

    private static (IdeaOutcome, decimal?) OfContract(IdeaInput input, string id, AcceptedIdea idea)
    {
        if (input.Spending?.Regular.FirstOrDefault(r => r.Id == id) is not { } contract) return (IdeaOutcome.Unknown, null);
        var before = idea.PerYear / Recurring.TimesPerYear(contract.Rhythm);
        // Billiger geworden: Unterschied je Zahlung. Beendet: dazu jede, die ausblieb.
        var ids = contract.PaymentIds.ToHashSet();
        var saved = input.Spending.Known.Where(k => ids.Contains(k.Payment.Id) && k.Payment.Day > idea.On).Sum(k => before + k.Payment.Amount);
        if (contract.Ended) saved += before * Enumerable.Range(1, 520).Select(i => Recurring.Following(contract.Last, contract.Rhythm, i)).TakeWhile(d => d <= input.Spending.KnownUntil).Count(d => d > idea.On);
        return saved >= 1m || contract.Ended ? (IdeaOutcome.Saved, Math.Max(0m, saved)) : (IdeaOutcome.Unchanged, 0m);
    }

    private static (IdeaOutcome, decimal?) OfAccount(IdeaInput input, string account, CostKind kind, AcceptedIdea idea)
    {
        var id = Guid.Parse(account);
        return input.KnownUntil.TryGetValue(id, out var until) ? OfRate(idea, until, input.Costs.Where(c => c.AccountId == id && c.Kind == kind && c.Day > idea.On && c.Day <= until).Sum(c => c.Eur)) : (IdeaOutcome.Unknown, null);
    }

    /// <summary>Vergleicht mit dem, was im selben Tempo angefallen wäre.</summary>
    private static (IdeaOutcome, decimal?) OfRate(AcceptedIdea idea, DateOnly until, decimal paid)
    {
        var days = until.DayNumber - idea.On.DayNumber;
        if (days < LeastDays) return (IdeaOutcome.TooEarly, null);
        var saved = idea.PerYear * days / 365m - paid;
        return saved >= 1m ? (IdeaOutcome.Saved, saved) : (IdeaOutcome.Unchanged, 0m);
    }

    /// <summary>Strom, Gas, Handy und Internet: austauschbare Verträge.</summary>
    [GeneratedRegex(@"\b(TELEKOM|VODAFONE|O2|TELEFONICA|1UND1|1 1|CONGSTAR|FREENET|DRILLISCH|WINSIM|MOBILFUNK|STADTWERKE|VATTENFALL|EON|E ON|ENBW|LICHTBLICK|OCTOPUS ENERGY|YELLO|STROM|ENERGIE)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Comparable();

    [GeneratedRegex(@"KONTOFUEHRUNG|ENTGELTABRECHNUNG|KONTOENTGELT|KONTOABSCHLUSS|RECHNUNGSABSCHLUSS|ABSCHLUSS PER|SOLLZINS|DISPOZINS|UEBERZIEHUNGSZINS|KARTENGEBUEHR|KARTENENTGELT|KREDITKARTENGEBUEHR", RegexOptions.CultureInvariant)]
    private static partial Regex Fee();
}
