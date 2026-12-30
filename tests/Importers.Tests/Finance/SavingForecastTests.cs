using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Sparrate der nächsten zwölf Monate aus dem eigenen bisherigen Verhalten; alle Daten sind erfunden.</summary>
public class SavingForecastTests
{
    private static readonly Guid Giro = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 11), Known = new(2026, 12, 10);
    private int _ids;

    private Payment Paid(string name, decimal amount, DateOnly day, string? purpose = null) => new($"p{_ids++}", Giro, day, amount) { Merchant = name, Purpose = purpose };

    /// <summary>2.000 € Gehalt, 800 € Miete und Einkäufe; <paramref name="shopping"/> bekommt den Abstand zum laufenden Dezember in Monaten.</summary>
    private List<Payment> Household(int months, Func<int, decimal>? shopping = null) =>
    [
        .. Enumerable.Range(0, months).SelectMany(ago =>
        {
            var month = new DateOnly(2026, 12, 1).AddMonths(-ago);
            return new[] { Paid("Beispiel GmbH", 2_000m, month.AddDays(1), "Gehalt"), Paid("Hausverwaltung", -800m, month.AddDays(2)), Paid("REWE", -(shopping?.Invoke(ago) ?? 600m), month.AddDays(ago % 2 == 0 ? 8 : 14)) };
        }),
    ];

    private static SavingForecast? Forecast(IReadOnlyList<Payment> payments, FinancePlan? plan = null) =>
        Budgets.Build(Spending.Build(payments, CategoryRules.Empty, Known, payments.Min(p => p.Day), 0, Today)!, plan ?? FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Today)!.Forecast;

    [Fact]
    public void Gleiche_Monate_ergeben_dieselbe_Sparrate_auch_ohne_bekanntes_Guthaben()
    {
        var f = Forecast(Household(9))!;
        f.Months.Should().HaveCount(12);
        (f.Months[0].Month, f.Months[^1].Month).Should().Be((new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 1)));
        f.Months.Should().OnlyContain(m => m.Income == 2_000m && Math.Round(m.Spent, 2) == 1_400m && Math.Round(m.Left, 2) == 600m);
        f.Months[0].High.Should().Be(f.Months[0].Low);
        f.Basis.Should().Be(7);
    }

    [Fact]
    public void Ein_jaehrlicher_Beitrag_steht_in_seinem_Monat()
    {
        var f = Forecast([.. Household(27), .. new[] { 2025, 2026 }.Select(y => Paid("Beispiel Versicherung AG", -600m, new(y, 3, 15), "Jahresbeitrag"))])!;
        f.Months.Single(m => m.Month.Month == 3).Due.Should().Be(1_400m);
        f.Months.Where(m => m.Month.Month != 3).Should().OnlyContain(m => m.Due == 800m);
        var march = f.Months.Single(m => m.Month.Month == 3);
        march.Left.Should().BeLessThan(f.Months[0].Left - 500m);
    }

    [Fact]
    public void Schwanken_die_Monate_gibt_es_eine_Spanne_und_sie_wird_nachgerechnet()
    {
        var f = Forecast(Household(20, ago => 600m + 150m * ((ago * 7) % 5 - 2)))!;
        f.Months.Should().OnlyContain(m => m.Low < m.Left && m.Left < m.High);
        f.Checks!.Count.Should().BeInRange(10, 14);
        ((double)f.Checks.Hits / f.Checks.Count).Should().BeGreaterThan(0.6);
    }

    [Fact]
    public void Die_Pruefung_kennt_nur_was_damals_bekannt_war()
    {
        // Seit fünf Monaten kostet der Alltag doppelt so viel. Das konnte die Rechnung vorher nicht wissen.
        var f = Forecast(Household(15, ago => ago <= 5 ? 1_200m : 600m))!;
        f.Checks!.Hits.Should().BeLessThan(f.Checks.Count);
    }

    [Fact]
    public void Eigenes_Einkommen_geht_vor_und_zu_wenige_Monate_ergeben_keine_Prognose()
    {
        Forecast(Household(9), FinancePlan.Empty with { Income = 2_500m })!.Months[0].Income.Should().Be(2_500m);
        Forecast(Household(3)).Should().BeNull();
    }
}
