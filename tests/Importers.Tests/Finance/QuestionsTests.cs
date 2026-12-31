using System.Text;
using KryptoSteuer.Application.Finance;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>
/// Dieselben tausend Haushalte, dazu der Alltag, den keine Marke verrät: Zahlungen an Freunde, PayPal ohne Laden, unbekannte Kassen und bei jedem vierten geliehenes Geld.
/// Gemessen wird, wie oft die App noch fragt und ob sie Geliehenes erkennt (#175).
/// </summary>
public class QuestionsTests
{
    private const int Count = 1_000;
    private static readonly string[] Friends = ["Anna Beispiel", "Kim Muster", "Toni Musterfrau"];
    private static readonly string[] Notes = ["Pizza", "Danke", "", "Kino", "Urlaub", "Geburtstag Oma", "wie besprochen", "Spritgeld", "Netflix Anteil", "Einkauf"];
    private static readonly string[] Tills = ["MB 4711//Musterstadt/DE", "Nordlicht Handels GmbH//Musterstadt/DE", "Fantasia//Musterdorf/DE", "Beispiel und Partner//Musterstadt/DE"];

    private sealed record Seen(int Extra, int Before, int Unsure, int Asked, decimal Share, bool Lends, bool Lent, bool Clean, bool Income);

    private static Seen Look(int seed)
    {
        var h = Population.Of(seed);
        var (r, list, size) = (new Random(seed * 7), new List<Payment>(), (double)h.Income / 2500);
        void Add(DateOnly day, double amount, string name, string purpose) => list.Add(new($"neu{list.Count}", h.Main, day, Math.Round((decimal)amount, 2)) { Merchant = name, Purpose = purpose.Length > 0 ? purpose : null });
        for (var day = Population.First; day <= Population.Known; day = day.AddDays(1))
        {
            if (r.NextDouble() < 0.08) Add(day, -(4 + 60 * r.NextDouble() * r.NextDouble()) * size, Friends[r.Next(Friends.Length)], Notes[r.Next(Notes.Length)]);
            if (r.NextDouble() < 0.05) Add(day, -(8 + 120 * r.NextDouble() * r.NextDouble()) * size, "PayPal Europe S.a.r.l. et Cie S.C.A", "1234/PP.8901.PP/. , Ihr Einkauf bei");
            if (r.NextDouble() < 0.12) Add(day, -(3 + 60 * r.NextDouble() * r.NextDouble()) * size, Tills[r.Next(Tills.Length)], $"{day:yyyy-MM-dd}T{r.Next(9, 20):00}:14 Debitk.2 2029-12");
            // Selten etwas Großes, das wirklich niemand herauslesen kann.
            if (r.NextDouble() < 0.004) Add(day, -(300 + 500 * r.NextDouble()) * size, Friends[r.Next(Friends.Length)], "wie besprochen");
        }

        var lends = seed % 4 == 0;
        var from = new DateOnly(2026, 6, 14);
        if (lends)
        {
            Add(from, 3000 * size, "Robin Beispielmann", "");
            for (var i = 1; i <= 4; i++) Add(from.AddMonths(i), -520 * size, "Robin Beispielmann", "");
        }

        List<Payment> all = [.. h.Payments, .. list];
        var before = Categorizer.All(all, CategoryRules.Empty).Count(k => k.Category == C.Unknown && k.Payment.Amount < 0);
        var view = Spending.Build(all, CategoryRules.Empty, Population.Known, Population.First, 0, Population.Today)!;
        var plain = Spending.Build(h.Payments, CategoryRules.Empty, Population.Known, Population.First, 0, Population.Today)!;
        var unclear = Hints.Of(view, null, new IdeasView([], [], []), Population.Today).Unclear;
        var spent = view.Payments.Where(p => p.Amount < 0 && Categorizer.IsSpending(p.Category)).ToList();
        return new(list.Count, before, spent.Count(p => p.Basis == CategoryBasis.Likely), unclear?.Count ?? 0, spent.Where(p => p.Category == C.Unknown).Sum(p => p.Amount) / spent.Sum(p => p.Amount),
            lends, view.Payments.Count(p => p.Category is C.Borrowed or C.Repayment) == 5, !view.Payments.Any(p => p.Category is C.Borrowed or C.Repayment),
            view.Months.Sum(m => m.Income) == plain.Months.Sum(m => m.Income));
    }

    [Fact]
    public void Gefragt_wird_nur_im_Notfall()
    {
        var seen = Enumerable.Range(1, Count).AsParallel().WithDegreeOfParallelism(4).Select(Look).ToList();
        var (lending, others) = (seen.Where(s => s.Lends).ToList(), seen.Where(s => !s.Lends).ToList());
        var text = new StringBuilder("\n").AppendLine($"Zahlungen ohne sicheren Namen je Haushalt {seen.Average(s => s.Before):F0}, selbst eingeschätzt {seen.Average(s => s.Unsure):F0}, Fragen {seen.Average(s => s.Asked):F1} (höchstens {seen.Max(s => s.Asked)}), offen {seen.Average(s => s.Share):P1} der Ausgaben")
            .AppendLine($"Geliehenes erkannt {lending.Count(s => s.Lent)} von {lending.Count}, fälschlich {others.Count(s => !s.Clean)} von {others.Count}, Einkommen unverändert {seen.Count(s => s.Income)}").ToString();
        seen.Average(s => s.Asked).Should().BeLessThan(3, text);
        seen.Max(s => s.Asked).Should().BeLessThan(12, text);
        ((double)seen.Sum(s => s.Asked) / seen.Sum(s => s.Before)).Should().BeLessThan(0.05, text);
        ((double)lending.Count(s => s.Lent) / lending.Count).Should().BeGreaterThan(0.95, text);
        others.Should().OnlyContain(s => s.Clean, text);
        seen.Should().OnlyContain(s => s.Income, text);
    }
}
