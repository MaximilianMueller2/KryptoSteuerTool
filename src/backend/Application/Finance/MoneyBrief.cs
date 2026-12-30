using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Application.Finance;

/// <summary>Woraus der Text für die KI entsteht. Enthält noch Namen und genaue Beträge und verlässt die App nie; senden darf sie nur, was <see cref="MoneyBrief.Write"/> daraus macht.</summary>
public sealed record MoneyFacts(SpendingView Spending, BudgetView Plan, IdeasView Ideas, WealthView Wealth, DateOnly Today)
{
    /// <summary>Stufe beim Anlegen, <c>null</c> ohne Angabe, und die Aufteilung dazu.</summary>
    public MixLevel? Level { get; init; }
    public AllocationView? Allocation { get; init; }

    /// <summary>Kurse oder Kontostände werden noch geladen.</summary>
    public bool Refreshing => Plan.Refreshing || Ideas.Refreshing || Wealth.Refreshing;
}

/// <summary>
/// Der einzige Weg, auf dem eigene Finanzdaten an eine KI gehen: gerundete Summen, nur nach Einwilligung.
/// Nie dabei: Namen von Händlern, Konten, Banken und Zielen, einzelne Zahlungen, Verwendungszwecke, Kontonummern, einzelne Coins und Wertpapiere.
/// </summary>
public static partial class MoneyBrief
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    public const int LongestQuestion = 500;
    private const int ShortestQuestion = 5;

    /// <summary>
    /// Kategorien mit eigenem Namen. Was Gesundheit, Glauben (Kirchensteuer) oder die Familie verraten könnte, steht nur zusammengefasst unter „Übriges“, ebenso Unklares.
    /// </summary>
    private static readonly (C Category, string Name)[] Named =
    [
        (C.Housing, "Wohnen und Garten"), (C.Groceries, "Lebensmittel"), (C.EatingOut, "Essen gehen"), (C.Transport, "Auto und Verkehr"), (C.Travel, "Reisen"), (C.Shopping, "Einkaufen"),
        (C.Digital, "Handy, Internet, Apps"), (C.Leisure, "Freizeit"), (C.Insurance, "Versicherungen"), (C.Cash, "Bargeld"),
    ];
    private const string Rest = "Übriges";

    private static readonly (WealthClass Class, string Name)[] Classes =
    [
        (WealthClass.Crypto, "Kryptowerte"), (WealthClass.Securities, "Aktien und Fonds"), (WealthClass.Cash, "Geld auf Konten"), (WealthClass.RealEstate, "Immobilien"), (WealthClass.Metals, "Edelmetalle"),
        (WealthClass.Other, "Sonstiger Besitz"), (WealthClass.Debt, "Schulden"),
    ];

    /// <summary>Wie die Stufen und Klassen auf der Seite heißen.</summary>
    private static readonly Dictionary<MixLevel, string> Levels = new()
    {
        [MixLevel.Savings] = "Nur Tagesgeld", [MixLevel.Cautious] = "Vorsichtig", [MixLevel.Balanced] = "Ausgewogen", [MixLevel.Growth] = "Wachstum", [MixLevel.Bold] = "Offensiv",
    };
    private static readonly Dictionary<MoneyKind, string> Kinds = new()
    {
        [MoneyKind.Cash] = "Tagesgeld", [MoneyKind.Bonds] = "Anleihen", [MoneyKind.Stocks] = "Aktien", [MoneyKind.Gold] = "Gold", [MoneyKind.Crypto] = "Krypto",
    };

    /// <param name="wealth">Auch das Vermögen nach Arten, Stufe und Aufteilung beim Anlegen und Vorschläge zu Depot, Börsen und Steuer; dafür braucht es eine eigene Zustimmung.</param>
    public static string Write(MoneyFacts facts, bool wealth)
    {
        var text = new StringBuilder();
        void Line(string line) => text.Append(line).Append('\n');
        void Head(string head) => text.Append('\n').Append(head).Append('\n');
        var (plan, basis) = (facts.Plan, MonthBasis.Of(facts.Spending));

        Line($"Stand: {Month(facts.Today)}. Alle Beträge in Euro und auf zwei Stellen gerundet, deshalb gehen Summen nicht immer auf. „unbekannt“ heißt: Die App weiß es nicht.");
        Head("Im Monat");
        Line($"- Einkommen: {Money(plan.Income)}{(plan.Income is null ? "" : plan.IncomeStated ? " (eigene Angabe)" : " (gemessen)")}");
        Line($"- Verträge und feste Kosten: {Money(plan.Fixed)}");
        Line($"- Alltag: {Money(plan.Everyday)}");
        Line($"- Zuschlag für Seltenes und Großes: {Money(plan.Rare)}");
        Line($"- Es bleibt frei: {Money(plan.Free)}");
        if (plan.Saving > 0) Line($"- Davon schon regelmäßig angelegt oder umgebucht: {Money(plan.Saving)}");
        Line(basis.Enough ? $"- Grundlage: {plan.Months} volle Monate" : $"- Grundlage: erst {(plan.Months == 1 ? "ein voller Monat" : $"{plan.Months} volle Monate")}, nötig sind {Budgets.LeastMonths}. Deshalb ist vieles unbekannt.");

        if (basis.Enough)
        {
            var last = basis.Whole[^1];
            Head($"Ausgaben je Monat: im Durchschnitt, dahinter im {Month(last.Month)}");
            foreach (var (name, average, now) in Named.Select(n => (n.Name, Average: basis.Whole.Average(m => m.Spent.GetValueOrDefault(n.Category)), Now: last.Spent.GetValueOrDefault(n.Category)))
                         .Append((Name: Rest, Average: basis.Whole.Average(Others), Now: Others(last))).Where(r => r.Average >= 1 || r.Now >= 1).OrderBy(r => r.Name == Rest).ThenByDescending(r => r.Average))
                Line($"- {name}: {Money(Math.Max(0, average))}, {Money(Math.Max(0, now))}");
        }

        var contracts = basis.Shown.Where(r => !r.Ended && r.Amount < 0 && !Categorizer.IsKept(r.Category)).GroupBy(r => NameOf(r.Category)).Select(g => (Name: g.Key, Count: g.Count(), PerYear: -g.Sum(r => r.PerYear))).OrderBy(g => g.Name == Rest).ThenByDescending(g => g.PerYear).ToList();
        if (contracts.Count > 0)
        {
            Head("Regelmäßige Abbuchungen, zusammengefasst");
            foreach (var (name, count, perYear) in contracts) Line($"- {name}: {count}, zusammen {Money(perYear)} im Jahr");
        }

        if (plan.Reserve is { } r)
        {
            Head("Reserve");
            Line($"- Verfügbares Geld ohne das für Ziele: {Money(r.Available)}{(r.Months is { } months ? $", reicht für {months.ToString("0.#", German)} Monate" : "")}");
            Line($"- Gewünscht sind {r.TargetMonths} Monate{(r.Target is null ? "" : $", also {Money(r.Target)}; es fehlen {Money(r.Missing)}")}");
        }

        var goals = plan.Goals.Where(g => !g.Done).ToList();
        if (goals.Count > 0)
        {
            Head("Sparziele, Namen weggelassen");
            foreach (var (g, i) in goals.Select((g, i) => (g, i)))
                Line($"- Ziel {i + 1}: {Money(g.Goal.Target)}, davon da: {Money(g.Saved)}{(g.Goal.By is { } by ? $", bis {Month(by)}" : ", ohne Termin")}{(g.PerMonth is null ? "" : $", nötig im Monat: {Money(g.PerMonth)}")}{g.Fits switch { true => ", passt", false => ", reicht nicht", _ => "" }}{(g.Overdue ? ", Termin vorbei" : "")}");
        }

        var debts = plan.Steps.Where(s => s.Kind == MoneyStepKind.Debt).ToList();
        if (debts.Count > 0)
        {
            Head("Teure Kredite");
            foreach (var (d, i) in debts.Select((d, i) => (d, i))) Line($"- Kredit {i + 1}: noch {Money(d.Missing)}{(d.Rate is { } rate ? $" zu {rate.ToString("0.#", German)} % Zins" : "")}");
        }

        if (plan.Outlook is { Months.Count: > 0 } outlook)
        {
            var (deep, end) = (outlook.Months.MinBy(m => m.Expected)!, outlook.Months[^1]);
            Head("Guthaben in den nächsten zwölf Monaten, Schätzung der App");
            Line($"- Heute: {Money(outlook.Cash)}");
            Line($"- Tiefster Stand: {Money(deep.Expected)} Ende {Month(deep.Day)}, bei schlechtem Verlauf {Money(deep.Low)}");
            Line($"- Am Ende: {Money(end.Expected)}, in acht von zehn Fällen zwischen {Money(end.Low)} und {Money(end.High)}");
        }

        var ideas = facts.Ideas.Open.GroupBy(i => i.Kind).OrderBy(g => g.Key).Select(g => Idea(g.Key, [.. g], wealth)).OfType<string>().ToList();
        if (ideas.Count > 0)
        {
            Head("Was der App auffällt");
            ideas.ForEach(i => Line("- " + i));
        }

        if (wealth)
        {
            Head("Vermögen nach Arten");
            foreach (var (kind, name) in Classes) if (facts.Wealth.Groups.FirstOrDefault(g => g.Class == kind) is { Positions.Count: > 0 } group) Line($"- {name}: {Money(group.WithoutValue.Count == group.Positions.Count ? null : group.ValueEur)}{(group.WithoutValue.Count > 0 ? ", nicht alles davon hat einen bekannten Wert" : "")}");
            if (facts.Level is { } level)
            {
                Head($"Anlegen, gewählte Stufe „{Levels[level]}“{(facts.Allocation is null ? "" : ": Anteil heute, dahinter Ziel, ohne die Reserve")}");
                foreach (var row in facts.Allocation?.Rows ?? []) Line($"- {Kinds[row.Kind]}: {Percent(row.Share)}, {Percent(row.Target)}");
                if (facts.Allocation is { } a) Line($"- Im Monat dafür übrig: {Money(a.PerMonth)}");
            }
        }

        return text.ToString();
    }

    private static decimal Others(SpendingMonth month) => month.Spent.Where(s => Named.All(n => n.Category != s.Key)).Sum(s => s.Value);

    private static string NameOf(C category) => Named.FirstOrDefault(n => n.Category == category).Name ?? Rest;

    private static string? Idea(IdeaKind kind, IReadOnlyList<Idea> all, bool wealth)
    {
        var amount = Money(all.Sum(i => i.Amount));
        return kind switch
        {
            IdeaKind.Subscription => $"Abos, auf die man verzichten könnte: {all.Count}, zusammen {amount} im Jahr",
            IdeaKind.Compare => $"Verträge, bei denen sich ein Vergleich lohnen kann: {all.Count}, zusammen {amount} im Jahr",
            IdeaKind.BankFees => $"Gebühren der Bank: {amount} im Jahr",
            IdeaKind.TradingFees when wealth => $"Handelsgebühren an Börsen: {amount} im letzten Jahr",
            IdeaKind.Funding when wealth => $"Finanzierungskosten für gehebelte Geschäfte: {amount} im letzten Jahr",
            IdeaKind.TaxAllowance when wealth => $"Einbehaltene Steuer auf Kapitalerträge, für die ein Freistellungsauftrag fehlen könnte: {amount}",
            IdeaKind.LossSale when wealth => $"Steuerpflichtiger Gewinn aus privaten Verkäufen in diesem Jahr: {amount}, Verluste ließen sich dagegen rechnen",
            IdeaKind.FreeLimit when wealth => $"Von der Freigrenze für private Verkäufe sind in diesem Jahr noch frei: {amount}",
            _ => null,
        };
    }

    private static string Percent(decimal share) => $"{Math.Round(share * 100, MidpointRounding.AwayFromZero):0} %";

    private static string Month(DateOnly day) => day.ToString("MMMM yyyy", German);

    private static string Money(decimal? value) => value is not { } v ? "unbekannt" : Math.Abs(v) < 5 ? "0 €" : Rounded(v).ToString("N0", German) + " €";

    /// <summary>Zwei Stellen genau, mindestens auf zehn Euro: aus 2.345 wird 2.300.</summary>
    public static decimal Rounded(decimal value)
    {
        var step = 10m;
        while (Math.Abs(value) >= step * 100) step *= 10;
        return Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
    }

    /// <summary>Kennzeichen des angezeigten Textes. Gesendet wird nur, wenn es noch zu dem passt, was die App jetzt senden würde.</summary>
    public static string Mark(params string[] sent) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', sent))));

    /// <returns>Was gegen die Frage spricht, sonst <c>null</c>. Hält auf, was nie in eine Frage gehört.</returns>
    public static string? Reject(string? question)
    {
        if (question?.Trim() is not { Length: >= ShortestQuestion } text) return "Bitte stelle eine Frage.";
        if (text.Length > LongestQuestion) return $"Die Frage darf höchstens {LongestQuestion} Zeichen lang sein.";
        if (Iban().IsMatch(text) || LongNumber().IsMatch(text)) return "In der Frage steht eine Konto- oder Kartennummer. Bitte nimm sie heraus.";
        if (Secret().IsMatch(text)) return "In der Frage steht ein geheimer Schlüssel. Gib ihn niemandem, auch keiner KI.";
        return Mail().IsMatch(text) ? "In der Frage steht eine E-Mail-Adresse. Bitte nimm sie heraus." : null;
    }

    [GeneratedRegex(@"\b[A-Z]{2}\d{2}(?:[ ]?[A-Z0-9]{4}){2,7}(?:[ ]?[A-Z0-9]{1,4})?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Iban();

    [GeneratedRegex(@"(?<!\d)(?:\d[ \-]?){12,18}\d(?!\d)")]
    private static partial Regex LongNumber();

    [GeneratedRegex(@"\b(?:0x)?[0-9a-f]{64}\b|\bsk-ant-|\bAIza[\w-]{20}|\bxprv", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Secret();

    [GeneratedRegex(@"[^\s@]+@[^\s@]+\.[a-z]{2,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Mail();
}
