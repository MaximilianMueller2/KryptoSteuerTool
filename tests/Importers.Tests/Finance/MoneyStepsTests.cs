using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Wohin das freie Geld der Reihe nach geht; alle Daten sind erfunden.</summary>
public class MoneyStepsTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);
    private static readonly DateOnly Dec = new(2026, 12, 1);

    private static ReserveState Reserve(decimal available, decimal target) => new(available, 0m, available, 1m, 3, target, Math.Max(0m, target - available));
    private static SavingsGoal Goal(string name, decimal target, DateOnly? by = null) => new(Guid.NewGuid(), name, target, by, 0m, Today, null);
    private static List<(MoneyStepKind, string?, decimal, DateOnly?, DateOnly?)> Short(IReadOnlyList<MoneyStep> steps) => [.. steps.Select(s => (s.Kind, s.Name, s.PerMonth, s.From, s.DoneFrom))];

    [Fact]
    public void Polster_Schulden_Termine_Reserve_Ziele_dann_langfristig()
    {
        var steps = MoneySteps.Build(1_000m, 1_000m, Reserve(500m, 3_000m), [new("Ratenkauf", 700m, 0m, 0m), new("Dispo", 800m, 12m, 0m)], [(Goal("Rad", 1_000m), 1_000m), (Goal("Reise", 1_200m, new(2027, 6, 1)), 1_200m)], Today);
        Short(steps).Should().Equal(
            // Erst ein Monat als Polster, dann der teure Kredit; der zinslose Ratenkauf bleibt draußen.
            (MoneyStepKind.Cushion, null, 500m, Dec, Dec.AddMonths(1)),
            (MoneyStepKind.Debt, "Dispo", 500m, Dec, Dec.AddMonths(2)),
            // Ab Januar noch fünf Monate bis Juni; im ersten bleibt nur, was der Kredit übrig lässt.
            (MoneyStepKind.DatedGoal, "Reise", 240m, Dec.AddMonths(1), Dec.AddMonths(6)),
            (MoneyStepKind.Reserve, null, 448.92m, Dec.AddMonths(1), Dec.AddMonths(5)),
            (MoneyStepKind.Goal, "Rad", 728.92m, Dec.AddMonths(4), Dec.AddMonths(6)),
            (MoneyStepKind.Invest, null, 488.92m, Dec.AddMonths(5), null));
        steps[1].Missing.Should().Be(800m);
    }

    [Fact]
    public void Ist_alles_da_geht_das_freie_Geld_sofort_in_den_langfristigen_Teil()
    {
        var steps = MoneySteps.Build(400m, 1_000m, Reserve(3_500m, 3_000m), [], [], Today);
        Short(steps).Should().Equal((MoneyStepKind.Cushion, null, 0m, null, null), (MoneyStepKind.Reserve, null, 0m, null, null), (MoneyStepKind.Invest, null, 400m, Dec, null));
        steps.Select(s => s.Missing).Should().Equal(0m, 0m, null);
    }

    [Fact]
    public void Zu_wenig_fuer_den_Termin_wird_gesagt()
    {
        var steps = MoneySteps.Build(100m, 1_000m, null, [], [(Goal("Auto", 1_000m, new(2027, 3, 1)), 1_000m)], Today);
        // Ohne bekanntes Guthaben gibt es keine Aussage zur Reserve.
        steps.Select(s => (s.Kind, s.Late)).Should().Equal((MoneyStepKind.DatedGoal, true), (MoneyStepKind.Invest, false));
        steps[0].DoneFrom.Should().Be(Dec.AddMonths(10));
    }

    [Fact]
    public void Eine_kleine_Wunschreserve_braucht_keinen_zweiten_Schritt()
    {
        MoneySteps.Build(100m, 1_000m, Reserve(200m, 1_000m), [], [], Today).Select(s => s.Kind).Should().Equal(MoneyStepKind.Cushion, MoneyStepKind.Invest);
        MoneySteps.Build(100m, 1_000m, Reserve(200m, 0m), [], [], Today).Select(s => s.Kind).Should().Equal(MoneyStepKind.Invest);
    }

    [Fact]
    public void Ohne_freies_Geld_keine_Schritte() => MoneySteps.Build(0m, 1_000m, Reserve(0m, 3_000m), [], [], Today).Should().BeEmpty();
}
