using System.Text;
using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Tausend erfundene Haushalte, vom Studenten bis zum Paar mit drei Konten: Findet die App bei jedem von selbst heraus, was gilt?</summary>
public class PopulationTests
{
    private const int Count = 1_000;

    private sealed record Found(Household Truth, bool Main, decimal? Income, decimal Saved, int Contracts, int Wrong, int Checks, int Hits, decimal Spent, bool Goal, int Reserve, bool Moves);

    private static Found Look(int seed)
    {
        var h = Population.Of(seed);
        var view = Spending.Build(h.Payments, CategoryRules.Empty, Population.Known, Population.First, 0, Population.Today)!;
        var plan = Budgets.Build(view, FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Population.Today)!;
        var standing = StandingSavings.Of(view, h.Input);
        var saving = SavingRate.Of(view, FinancePlan.Empty, Population.Today, standing)!;
        var contracts = view.Regular.Where(r => r.Amount < 0 && !r.Ended).Select(r => -r.Amount).ToList();
        return new(h, view.Main!.AccountId == h.Main, plan.Income, standing.Sum(s => s.PerMonth), h.Contracts.Count(contracts.Contains), contracts.Count(c => !h.Contracts.Contains(c)),
            plan.Forecast?.Checks?.Count ?? 0, plan.Forecast?.Checks?.Hits ?? 0, plan.Forecast?.Months.Average(m => m.Spent) ?? 0m,
            saving.Automatic == standing.Sum(s => s.Kept) >= 1m && saving.Eur == (saving.Automatic ? Math.Round(standing.Sum(s => s.Kept)) : null), plan.ReserveMonths,
            // Geld aufs gemeinsame Haushaltskonto ist nicht gespart.
            view.Months.All(m => m.Saved == -h.Payments.Where(p => p.Own && !h.Everyday.Contains(p.Move!.Other!.Value) && h.Everyday.Contains(p.AccountId) && (p.Day.Year, p.Day.Month) == (m.Month.Year, m.Month.Month)).Sum(p => p.Amount)));
    }

    private static bool Near(decimal? value, decimal truth, decimal share) => value is { } v && Math.Abs(v - truth) <= share * truth;

    [Fact]
    public void Tausend_Haushalte()
    {
        var found = Enumerable.Range(1, Count).AsParallel().WithDegreeOfParallelism(4).Select(Look).ToList();
        var text = new StringBuilder("\n");
        void Line(string name, IReadOnlyCollection<Found> of) => text.AppendLine($"{name,-17}{of.Count,5}: Hauptkonto {Share(of, f => f.Main)}, Einkommen {Share(of, Earns)}, Sparen {Share(of, Saves)}, Verträge {of.Sum(f => f.Contracts)} von {of.Sum(f => f.Truth.Contracts.Count)}, falsche {of.Sum(f => f.Wrong)}, Spanne {of.Sum(f => f.Hits) / (double)of.Sum(f => f.Checks):P0}, Ausgaben daneben {of.Average(f => Math.Abs(f.Spent / f.Truth.SpentPerMonth - 1)):P1}, Reserve {of.Average(f => f.Reserve):F1}");
        foreach (var g in found.GroupBy(f => f.Truth.Earning).OrderBy(g => g.Key)) Line(g.Key.ToString(), [.. g]);
        foreach (var g in found.GroupBy(f => f.Truth.Habit).OrderBy(g => g.Key)) Line(g.Key.ToString(), [.. g]);
        Line("Alle", found);

        var result = text.ToString();
        found.Should().OnlyContain(f => f.Main && f.Goal && f.Moves && f.Wrong == 0, result);
        // Für jede Art von Einkommen und jede Art zu sparen, nicht nur im Schnitt über alle.
        found.GroupBy(f => f.Truth.Earning).Should().OnlyContain(g => g.Count(Earns) >= 0.9 * g.Count(), result);
        found.GroupBy(f => f.Truth.Habit).Should().OnlyContain(g => g.Count(Saves) >= 0.8 * g.Count(), result);
        ((double)found.Count(Saves) / Count).Should().BeGreaterThan(0.97, result);
        // Was im ganzen Zeitraum nur einmal fällig war, kann niemand als Vertrag erkennen.
        ((double)found.Sum(f => f.Contracts) / found.Sum(f => f.Truth.Contracts.Count)).Should().BeGreaterThan(0.94, result);
        ((double)found.Sum(f => f.Hits) / found.Sum(f => f.Checks)).Should().BeInRange(0.75, 0.95, result);
    }

    private static bool Earns(Found f) => Near(f.Income, f.Truth.Income, 0.1m);
    private static bool Saves(Found f) => f.Truth.Saved == 0m ? f.Saved == 0m : Near(f.Saved, f.Truth.Saved, 0.15m);
    private static string Share(IReadOnlyCollection<Found> of, Func<Found, bool> fits) => $"{of.Count(fits) / (double)of.Count:P0}";
}
