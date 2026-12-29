using System.Text.RegularExpressions;
using KryptoSteuer.Application.Wealth;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>
/// <see cref="Subscription"/>: Abo, auf das man verzichten könnte. <see cref="Compare"/>: Vertrag, bei dem sich ein Vergleich lohnt. <see cref="LossSale"/>: Verluste gegen einen steuerpflichtigen Gewinn.
/// <see cref="FreeLimit"/>: Gewinne, die noch unter die Freigrenze passen.
/// </summary>
public enum IdeaKind { Subscription, Compare, BankFees, TradingFees, Funding, TaxAllowance, LossSale, FreeLimit }

/// <summary>Vorschlag mit gemessenen Beträgen in Euro.</summary>
/// <param name="Amount">Worum es geht: Kosten im Jahr, einbehaltene Steuer, Gewinn oder verbleibende Freigrenze.</param>
/// <param name="Gain">So viel ist höchstens im Jahr zu holen; <c>null</c>, wenn es niemand vorab wissen kann.</param>
public sealed record Idea(string Id, IdeaKind Kind, string? Name, decimal Amount, decimal? Gain)
{
    /// <summary>Bei der Steuer: der Teil, der sich mit dem Bestand gerade nutzen ließe.</summary>
    public decimal? Part { get; init; }
    public int? Year { get; init; }
    /// <summary>Konto, um das es geht.</summary>
    public Guid? AccountId { get; init; }
    /// <summary>Aus wie vielen einzelnen Gebühren sich der Betrag zusammensetzt.</summary>
    public int? Count { get; init; }
    /// <summary>Es gibt ungeklärte Buchungen, der Betrag kann sich ändern.</summary>
    public bool Uncertain { get; init; }
}

/// <summary>Vorschlag, den der Nutzer umsetzt.</summary>
/// <param name="PerYear">Kosten im Jahr zu diesem Zeitpunkt.</param>
public sealed record AcceptedIdea(IdeaKind Kind, string? Name, DateOnly On, decimal PerYear);

/// <summary><see cref="Done"/>: lässt sich nicht nachmessen.</summary>
public enum IdeaOutcome { Unknown, TooEarly, Unchanged, Saved, Done }

/// <param name="Saved">Seitdem tatsächlich weniger bezahlt.</param>
public sealed record AcceptedState(string Id, IdeaKind Kind, string? Name, DateOnly On, decimal PerYear, IdeaOutcome Outcome, decimal? Saved);

/// <param name="Hidden">Dauerhaft ausgeblendet, soweit es noch zutrifft.</param>
public sealed record IdeasView(IReadOnlyList<Idea> Open, IReadOnlyList<AcceptedState> Accepted, IReadOnlyList<Idea> Hidden)
{
    /// <summary>Kurse oder Kontostände werden noch geladen; gleich noch einmal fragen.</summary>
    public bool Refreshing { get; init; }
}

/// <summary>Offener Bestand eines Kaufs, in der Reihenfolge, in der er verkauft würde.</summary>
/// <param name="Value">Wert heute; <c>null</c> ohne Kurs.</param>
public sealed record OpenLot(Guid AccountId, Guid AssetId, DateOnly TaxFreeFrom, decimal Cost, decimal? Value);

public sealed record IdeaInput(DateOnly Today)
{
    public SpendingView? Spending { get; init; }
    public IReadOnlyList<AccountCost> Costs { get; init; } = [];
    public IReadOnlyDictionary<Guid, string> Accounts { get; init; } = new Dictionary<Guid, string>();
    /// <summary>Letzte bekannte Buchung je Konto; bis dahin lässt sich vergleichen.</summary>
    public IReadOnlyDictionary<Guid, DateOnly> KnownUntil { get; init; } = new Dictionary<Guid, DateOnly>();
    /// <summary>Gewinn aus privaten Verkäufen in diesem Jahr (§ 23 EStG) und seine Freigrenze.</summary>
    public decimal PrivateGain { get; init; }
    public decimal PrivateLimit { get; init; }
    public IReadOnlyList<OpenLot> Lots { get; init; } = [];
    public bool OpenPoints { get; init; }
    public IReadOnlyCollection<string> Dismissed { get; init; } = [];
    public IReadOnlyDictionary<string, AcceptedIdea> Accepted { get; init; } = new Dictionary<string, AcceptedIdea>();
}

/// <summary>Findet, was Geld bringt, allein aus eigenen Zahlen. Fremde Preise kennt die App nicht und nennt deshalb keine. Reine Funktion; die Grenzen sind gesetzt.</summary>
public static partial class Ideas
{
    private const decimal LeastSubscription = 24m, LeastCompare = 60m, LeastBankFees = 12m, LeastTradingFees = 50m, LeastFunding = 20m, LeastTax = 10m, LeastLoss = 50m;
    /// <summary>Sparer-Pauschbetrag 1.000 € (§ 20 Abs. 9 EStG) mal Abgeltungsteuer mit Soli, 26,375 %.</summary>
    private const decimal MostTaxBack = 263.75m;
    /// <summary>Vorher ist ein Vergleich von Gebühren Zufall.</summary>
    private const int LeastDays = 90;

    public static IdeasView Find(IdeaInput input)
    {
        var all = Contracts(input).Concat(BankFees(input)).Concat(AccountFees(input)).Concat(Taxes(input)).Concat(PrivateSales(input)).Where(i => !input.Accepted.ContainsKey(i.Id))
            // Was nur noch bis zum 31.12. geht, steht im letzten Quartal oben.
            .OrderByDescending(i => EndsSoon(i, input.Today)).ThenByDescending(i => i.Gain ?? 0m).ThenByDescending(i => i.Part ?? i.Amount).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
        return new([.. all.Where(i => !input.Dismissed.Contains(i.Id))], [.. input.Accepted.Select(a => StateOf(input, a.Key, a.Value)).OrderByDescending(a => a.On).ThenBy(a => a.Id, StringComparer.Ordinal)], [.. all.Where(i => input.Dismissed.Contains(i.Id))]);
    }

    /// <summary>Geht nur noch bis zum 31.12.</summary>
    public static bool EndsSoon(Idea idea, DateOnly today) => today.Month >= 10 && idea.Kind is (IdeaKind.LossSale or IdeaKind.FreeLimit);

    public static AcceptedIdea Accept(Idea idea, DateOnly today) => new(idea.Kind, idea.Name, today, idea.Amount);

    private const string ContractPrefix = "idea:contract:", BankFeesId = "idea:bank-fees", FeesPrefix = "idea:fees:", FundingPrefix = "idea:funding:";

    private static IEnumerable<Idea> Contracts(IdeaInput input)
    {
        if (input.Spending is not { } view) yield break;
        foreach (var r in view.Regular.Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category) && !view.Dismissed.Contains($"regular:{r.Id}")))
        {
            var cost = -r.PerYear;
            // Im ersten Jahr läuft oft noch die Mindestlaufzeit.
            if (r.Category == C.Insurance || Comparable().IsMatch(Merchants.Plain(r.Merchant)))
            {
                if (cost >= LeastCompare && r.First <= input.Today.AddYears(-1)) yield return new(ContractPrefix + r.Id, IdeaKind.Compare, r.Merchant, cost, null);
            }
            else if (r.Fixed && r.Category is C.Digital or C.Leisure or C.Shopping && cost >= LeastSubscription) yield return new(ContractPrefix + r.Id, IdeaKind.Subscription, r.Merchant, cost, cost);
        }
    }

    private static IEnumerable<Payment> FeesOfBank(IdeaInput input) => (input.Spending?.Known ?? []).Select(k => k.Payment).Where(p => p is { Amount: < 0, Own: false, Card: false } && Fee().IsMatch(Merchants.Plain($"{p.Merchant} {p.Purpose}")));

    private static IEnumerable<Idea> BankFees(IdeaInput input)
    {
        var sum = -FeesOfBank(input).Where(p => p.Day > input.Today.AddYears(-1)).Sum(p => p.Amount);
        if (sum >= LeastBankFees) yield return new(BankFeesId, IdeaKind.BankFees, null, sum, sum);
    }

    private static IEnumerable<Idea> AccountFees(IdeaInput input)
    {
        foreach (var account in input.Costs.Where(c => c.Day > input.Today.AddYears(-1) && c.Day <= input.Today).GroupBy(c => c.AccountId))
        {
            var (fees, funding) = (account.Where(c => c.Kind == CostKind.Fee).Sum(c => c.Eur), account.Where(c => c.Kind == CostKind.Funding).Sum(c => c.Eur));
            if (fees >= LeastTradingFees) yield return new($"{FeesPrefix}{account.Key:N}", IdeaKind.TradingFees, input.Accounts.GetValueOrDefault(account.Key), fees, null) { AccountId = account.Key, Count = account.Count(c => c.Kind == CostKind.Fee) };
            if (funding >= LeastFunding) yield return new($"{FundingPrefix}{account.Key:N}", IdeaKind.Funding, input.Accounts.GetValueOrDefault(account.Key), funding, null) { AccountId = account.Key };
        }
    }

    private static IEnumerable<Idea> Taxes(IdeaInput input)
    {
        // Bis Ende Juli läuft die Frist für die Erklärung des Vorjahres.
        for (var year = input.Today.Month <= 7 ? input.Today.Year - 1 : input.Today.Year; year <= input.Today.Year; year++)
        {
            var paid = input.Costs.Where(c => c.Kind == CostKind.Tax && c.Day.Year == year).GroupBy(c => c.AccountId).Select(g => (Account: g.Key, Eur: g.Sum(c => c.Eur))).Where(a => a.Eur > 0).ToList();
            var sum = paid.Sum(a => a.Eur);
            if (sum >= LeastTax) yield return new($"idea:tax:{year}", IdeaKind.TaxAllowance, string.Join(", ", paid.Select(a => input.Accounts.GetValueOrDefault(a.Account)).OfType<string>().Order(StringComparer.CurrentCulture)), sum, Math.Min(sum, MostTaxBack)) { Year = year };
        }
    }

    private static IEnumerable<Idea> PrivateSales(IdeaInput input)
    {
        if (input.PrivateLimit <= 0) yield break;
        var year = input.Today.Year;
        if (input.PrivateGain >= input.PrivateLimit)
        {
            var loss = Math.Min(-input.Lots.GroupBy(l => (l.AccountId, l.AssetId)).Sum(g => Reach(g, input.Today, -1)), input.PrivateGain);
            if (loss >= LeastLoss) yield return new($"idea:loss:{year}", IdeaKind.LossSale, null, input.PrivateGain, null) { Part = loss, Year = year, Uncertain = input.OpenPoints };
        }
        else if (input.Today.Month >= 10)
        {
            // Die Freigrenze gilt nur, solange der Gewinn darunter bleibt.
            var room = input.PrivateLimit - input.PrivateGain - 0.01m;
            var gain = Math.Min(room, input.Lots.GroupBy(l => (l.AccountId, l.AssetId)).Sum(g => Reach(g, input.Today, 1)));
            if (gain >= LeastLoss) yield return new($"idea:limit:{year}", IdeaKind.FreeLimit, null, room, null) { Part = gain, Year = year, Uncertain = input.OpenPoints };
        }
    }

    /// <summary>Größter Gewinn (<paramref name="sign"/> 1) oder Verlust (−1), der sich mit einem Coin auf einem Konto erreichen lässt: Verkauft wird immer das Älteste zuerst. Fehlt ein Kurs, zählt der Coin nicht.</summary>
    private static decimal Reach(IEnumerable<OpenLot> lots, DateOnly today, int sign)
    {
        var (sum, best) = (0m, 0m);
        foreach (var lot in lots)
        {
            if (lot.Value is not { } value) return 0m;
            // Nach der Haltefrist zählen weder Gewinn noch Verlust.
            if (lot.TaxFreeFrom > today) sum += value - lot.Cost;
            if (sign * sum > sign * best) best = sum;
        }

        return best;
    }

    private static AcceptedState StateOf(IdeaInput input, string id, AcceptedIdea idea)
    {
        var (outcome, saved) = idea.Kind switch
        {
            IdeaKind.Subscription or IdeaKind.Compare => OfContract(input, id[ContractPrefix.Length..], idea),
            IdeaKind.BankFees => input.Spending is { } view ? OfRate(idea, view.KnownUntil, -FeesOfBank(input).Where(p => p.Day > idea.On).Sum(p => p.Amount)) : (IdeaOutcome.Unknown, null),
            IdeaKind.TradingFees => OfAccount(input, id[FeesPrefix.Length..], CostKind.Fee, idea),
            IdeaKind.Funding => OfAccount(input, id[FundingPrefix.Length..], CostKind.Funding, idea),
            _ => (IdeaOutcome.Done, (decimal?)null),
        };
        return new(id, idea.Kind, idea.Name, idea.On, idea.PerYear, outcome, saved);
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
