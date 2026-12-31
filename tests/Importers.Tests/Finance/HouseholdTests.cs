using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Zwei Jahre im Leben von dreißig erfundenen Haushalten: Findet die App genau die Verträge, und stimmt die Vorausschau?</summary>
public class HouseholdTests
{
    private static readonly DateOnly First = new(2024, 12, 1), Today = new(2026, 12, 31);
    private const string Till = "2026-01-01T12:00 Debitk.1 2029-12";

    private static readonly (string Name, double PerMonth, double Mean)[] Shops =
    [
        ("LIDL DIENSTL//Musterstadt/DE", 5, 32), ("REWE Markt 12//Musterstadt/DE", 3, 24), ("EKZ Muster//Musterstadt/DE", 3, 28), ("B.ckerei Muster//Musterdorf/DE", 4, 6), ("Freie Tankstelle Muster//Musterstadt/DE", 2, 55), ("MT Muster//Musterstadt/DE", 1, 48),
        ("Pizzeria Beispiel//Musterstadt/DE", 1.5, 29), ("DM FIL 12//Musterstadt/DE", 1, 18), ("OBI 12//Musterstadt/DE", 0.4, 45), ("Kino Muster//Musterstadt/DE", 0.3, 24), ("Muster Handel//Musterstadt/DE", 0.5, 33),
    ];

    private static readonly (string Name, string Purpose, decimal Amount, int Months, int Start)[] Contracts =
    [
        ("Hausverwaltung Muster", "Miete", 780m, 1, 2), ("Stadtwerke Musterstadt", "Abschlag Strom", 64m, 1, 4), ("Telekom Deutschland GmbH", "Vertragskonto 1", 39.95m, 1, 9), ("NETFLIX.COM", "Abo", 13.99m, 1, 14), ("Fitnessstudio Muster GmbH", "Mitgliedsbeitrag", 29.90m, 1, 1),
        ("Rundfunk ARD, ZDF, DRadio", "Rundfunkbeitrag", 55.08m, 3, 15), ("Beispiel Versicherung AG", "Kfz-Beitrag", 520m, 12, 3), ("Sportverein Muster e.V.", "Jahresbeitrag", 96m, 12, 20), ("Finanzamt Musterstadt", "Kfz-Steuer", 118m, 12, 11),
    ];

    private static List<Payment> Household(int seed, out int contracts)
    {
        var random = new Random(seed);
        var (giro, list) = (Guid.NewGuid(), new List<Payment>());
        void Pay(string name, decimal amount, DateOnly day, string? purpose) { if (day <= Today) list.Add(new($"p{list.Count}", giro, day, amount) { Merchant = name, Purpose = purpose }); }
        var chosen = Contracts.Where((_, i) => i == 0 || random.Next(4) > 0).ToList();
        contracts = chosen.Count;
        for (var m = 0; m < 25; m++)
        {
            var month = First.AddMonths(m);
            Pay("Beispiel GmbH", 2_600m, month.AddDays(random.Next(3)), "Gehalt");
            foreach (var c in chosen.Where(c => (m + c.Start) % c.Months == 0)) Pay(c.Name, -c.Amount, month.AddDays(c.Start + random.Next(2)), c.Purpose);
            foreach (var (name, often, mean) in Shops)
                for (var n = 0; n < (int)often + (random.NextDouble() < often % 1 ? 1 : 0); n++)
                    // Jeder dritte Einkauf hat einen glatten Betrag: So trifft man zufällig zweimal denselben.
                    Pay(name, -(random.Next(3) == 0 ? Math.Round((decimal)(mean * (0.6 + random.NextDouble())) / 5) * 5 : Math.Round((decimal)(mean * (0.4 + 1.2 * random.NextDouble())), 2)), month.AddDays(random.Next(28)), Till);
            if (m % 12 == 7) Pay("Hotel Beispiel//Musterstrand/DE", -640m, month.AddDays(12), Till);
        }

        return [.. list.Where(p => p.Amount != 0)];
    }

    [Fact]
    public void Dreissig_Haushalte()
    {
        var (truth, right, wrong, hits, checks, off, months) = (0, 0, 0, 0, 0, 0m, 0);
        for (var seed = 1; seed <= 30; seed++)
        {
            var payments = Household(seed, out var contracts);
            var view = Spending.Build(payments, CategoryRules.Empty, Today, First, 0, Today)!;
            var found = view.Regular.Where(r => r.Amount < 0).ToList();
            truth += contracts;
            right += found.Count(f => Contracts.Any(c => c.Amount == -f.Amount));
            wrong += found.Count(f => Contracts.All(c => c.Amount != -f.Amount));
            var forecast = Budgets.Build(view, FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Today)!.Forecast!;
            (checks, hits) = (checks + forecast.Checks!.Count, hits + forecast.Checks.Hits);
            // Ausgaben, die im Schnitt wirklich anfallen, gegen das vorausgesagte Jahr.
            var actual = -payments.Where(p => p.Amount < 0 && p.Day >= new DateOnly(2026, 1, 1)).Sum(p => p.Amount);
            (off, months) = (off + Math.Abs(forecast.Months.Sum(m => m.Spent) - actual) / actual, months + 1);
        }

        var result = $"Verträge {right} von {truth}, falsche {wrong}, Vorausschau in der Spanne {hits} von {checks}, Jahresausgaben daneben {off / months:P1}";
        (right, wrong).Should().Be((truth, 0), result);
        ((double)hits / checks).Should().BeInRange(0.75, 0.95, result);
        (off / months).Should().BeLessThan(0.05m, result);
    }
}
