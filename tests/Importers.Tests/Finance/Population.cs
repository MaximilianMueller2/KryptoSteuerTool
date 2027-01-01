using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

public enum Earning { Employee, Couple, SeparateAccounts, Pension, Weekly, Fortnightly, SelfEmployed, Student, Shifts, Seasonal }

public enum Habit { None, Monthly, TwoTargets, Quarterly, Weekly, Share, Varying, Yearly, Raised, Stopped, Once, WithExtras }

/// <summary>Was in einem erfundenen Haushalt wirklich gilt. Die App erfährt nur die Zahlungen.</summary>
/// <param name="Income">Übliches Einkommen im Monat seit der letzten Änderung, ohne Sonderzahlungen.</param>
/// <param name="Saved">Im Monat zurückgelegt, solange die Gewohnheit besteht; 0 ohne.</param>
/// <param name="Contracts">Beträge aller laufenden Verträge.</param>
public sealed record Household(int Seed, Earning Earning, Habit Habit, IReadOnlyList<Payment> Payments, CashFlowInput Input, Guid Main, decimal Income, decimal Saved, IReadOnlyList<decimal> Contracts, decimal SpentPerMonth)
{
    /// <summary>Konten, von denen gelebt wird.</summary>
    public IReadOnlySet<Guid> Everyday { get; init; } = new HashSet<Guid>();
}

/// <summary>Erfindet beliebig viele, sehr verschiedene Haushalte. Derselbe Startwert ergibt immer denselben.</summary>
public static class Population
{
    public static readonly DateOnly First = new(2025, 6, 1), Today = new(2026, 12, 31), Known = new(2026, 12, 30);
    private const int Months = 19;
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat };

    /// <summary>Betrag im Verhältnis zum Einkommen, Abstand in Monaten; 0 heißt alle 28 Tage.</summary>
    private static readonly (string Name, string Purpose, double Share, double Floor, int Every)[] Possible =
    [
        ("Hausverwaltung Muster", "Miete", 0.3, 250, 1), ("Stadtwerke Musterstadt", "Abschlag Strom", 0.02, 30, 1), ("Beispiel Mobile GmbH", "Tarif Mobilfunk", 0.004, 7, 1), ("Prepaid Beispiel", "Mobilfunk Paket", 0.003, 8, 0),
        ("NETFLIX.COM", "Abo", 0.003, 5, 1), ("Fitnessstudio Muster GmbH", "Mitgliedsbeitrag", 0.01, 15, 1), ("Wasserwerk Musterstadt", "Abschlag Wasser", 0.015, 24, 2), ("Rundfunk ARD, ZDF, DRadio", "Rundfunkbeitrag", 0, 55.08, 3),
        ("Beispiel Versicherung AG", "Kfz-Beitrag", 0.15, 180, 12), ("Muster Lebensversicherung", "Versicherungsbeitrag", 0.05, 60, 6), ("Sportverein Muster e.V.", "Jahresbeitrag", 0.02, 48, 12), ("Musterbank Kredit", "Darlehen Rate", 0.08, 60, 1),
    ];

    private static readonly (string Name, double PerMonth, double Mean)[] Shops =
    [
        ("LIDL DIENSTL//Musterstadt/DE", 5, 32), ("REWE Markt 12//Musterstadt/DE", 3, 24), ("EKZ Muster//Musterstadt/DE", 3, 28), ("Tankstelle Muster//Musterstadt/DE", 2, 50), ("Pizzeria Beispiel//Musterstadt/DE", 1.5, 29),
        ("DM FIL 12//Musterstadt/DE", 1, 18), ("OBI 12//Musterstadt/DE", 0.4, 45), ("Kino Muster//Musterstadt/DE", 0.3, 24), ("Muster Handel//Musterstadt/DE", 0.5, 33),
    ];
    private const string Till = "2026-01-01T12:00 Debitk.1 2029-12";

    public static Household Of(int seed)
    {
        var r = new Random(seed);
        var (earning, habit) = ((Earning)(seed % 10), (Habit)r.Next(12));
        var (main, second, common, aim, other) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (list, bookings) = (new List<Payment>(), new List<Transaction>());
        bool Counts(DateOnly day) => day >= First && day <= Known;
        void Pay(Guid from, string name, decimal amount, DateOnly day, string? purpose) { if (amount != 0 && Counts(day)) list.Add(new($"p{list.Count}", from, day, amount) { Merchant = name, Purpose = purpose }); }
        void Move(Guid from, Guid to, bool bank, decimal amount, DateOnly day)
        {
            if (!Counts(day)) return;
            list.Add(new($"p{list.Count}", from, day, -amount) { Merchant = "Kim Muster", Purpose = "Übertrag", Move = new(to, day, OwnMoveBasis.Iban, false) });
            if (bank) list.Add(new($"p{list.Count}", to, day, amount) { Merchant = "Kim Muster", Purpose = "Übertrag", Move = new(from, day, OwnMoveBasis.Iban, false) });
            else bookings.Add(new() { Type = TransactionType.Deposit, TimestampUtc = new(day.ToDateTime(new(12, 0)), TimeSpan.Zero), AccountId = to, Source = "test", Legs = [new() { AssetId = Eur.Id, Amount = amount, Direction = LegDirection.In }] });
        }
        static decimal Round(double v) => Math.Round((decimal)v, 2);
        DateOnly Month(int m) => First.AddMonths(m);

        // Einkommen: von 600 € bis über 10.000 €.
        var level = Math.Clamp(2_500 * Math.Exp(0.6 * Normal(r)), 600, 14_000);
        if (earning == Earning.Student) level = 600 + 500 * r.NextDouble();
        var income = 0m;
        var payday = r.Next(4) switch { 0 => -3, 1 => 0, 2 => 14, _ => 26 };
        void Wage(Guid to, string name, string purpose, decimal amount, int m, int? on = null) => Pay(to, name, amount, Month(m).AddDays((on ?? payday) + r.Next(3)), purpose);
        void Salary(Guid to, string name, double net, bool changes)
        {
            var (from, factor) = (changes && r.Next(3) == 0 ? Months - 4 - r.Next(8) : -1, 0.8 + 0.5 * r.NextDouble());
            var bonus = r.Next(3) == 0;
            for (var m = 0; m <= Months; m++)
            {
                Wage(to, name, "Gehalt", Round(net * (m >= from && from >= 0 ? factor : 1)), m);
                if (bonus && m % 12 == 5) Pay(to, name, Round(net * 0.7), Month(m).AddDays(20), "Sonderzahlung");
            }
            income += Round(net * (from >= 0 ? factor : 1));
        }

        switch (earning)
        {
            case Earning.Employee: Salary(main, "Beispiel GmbH", level, true); break;
            case Earning.Couple: Salary(main, "Beispiel GmbH", level * 0.6, true); Salary(main, "Muster AG", level * 0.4, false); for (var m = 0; m < Months; m++) Pay(main, "Familienkasse", 259m, Month(m).AddDays(9), "Kindergeld"); income += 259m; break;
            case Earning.SeparateAccounts:
                Salary(main, "Beispiel GmbH", level * 0.6, false); Salary(second, "Muster AG", level * 0.4, false);
                break;
            case Earning.Pension: for (var m = 0; m <= Months; m++) { Pay(main, "Renten Service", Round(level * 0.75), Month(m).AddDays(-1), "Rente"); Pay(main, "Muster Pensionskasse", Round(level * 0.25), Month(m), "Betriebsrente"); } income = Round(level * 0.75) + Round(level * 0.25); break;
            case Earning.Weekly: for (var d = First; d <= Known; d = d.AddDays(7)) Pay(main, "Sample Ltd", Round(level / 4.348), d, "Wages"); income = Round(level); break;
            case Earning.Fortnightly: for (var d = First.AddDays(4); d <= Known; d = d.AddDays(14)) Pay(main, "Sample Inc", Round(level / 2.174), d, "Payroll"); income = Round(level); break;
            case Earning.SelfEmployed: for (var m = 0; m < Months; m++) for (var n = r.Next(5); n > 0; n--) Pay(main, $"Kunde {(char)('A' + r.Next(8))} GmbH", Round(level / 2 * (0.4 + 1.2 * r.NextDouble())), Month(m).AddDays(r.Next(28)), "Rechnung"); break;
            case Earning.Student: for (var m = 0; m < Months; m++) { Pay(main, "Eva Muster", 400m, Month(m).AddDays(1), "Unterhalt"); Pay(main, "Café Beispiel", Round((level - 400) * (0.7 + 0.6 * r.NextDouble())), Month(m).AddDays(12), "Lohn"); } income = Round(level); break;
            case Earning.Shifts: for (var m = 0; m <= Months; m++) Wage(main, "Klinikum Muster", "Bezüge", Round(level * (0.85 + 0.3 * r.NextDouble())), m); income = Round(level); break;
            case Earning.Seasonal: for (var m = 0; m <= Months; m++) if ((m + 5) % 12 is >= 3 and <= 9) Wage(main, "Hotel Beispiel", "Lohn", Round(level), m, 27); else Pay(main, "Agentur Muster", Round(level * 0.6), Month(m).AddDays(28), "Leistung"); break;
        }
        // Schwankendes Einkommen: Es gilt, was in den letzten zwölf Monaten im Schnitt wirklich ankam.
        if (income == 0m) income = list.Where(p => p.Amount > 0 && p.Day >= Month(Months - 13) && p.Day < Month(Months - 1)).Sum(p => p.Amount) / 12m;
        var pocket = (double)income;

        // Bei getrennten Konten läuft der Alltag über ein gemeinsames.
        var daily = earning == Earning.SeparateAccounts ? common : main;
        if (daily == common) for (var m = 0; m < Months; m++) { Move(main, common, true, Round(pocket * 0.45), Month(m).AddDays(2)); Move(second, common, true, Round(pocket * 0.3), Month(m).AddDays(3)); }

        var chosen = Possible.Where((_, i) => i == 0 || r.Next(2) == 0).ToList();
        var spentBefore = list.Count;
        foreach (var c in chosen)
        {
            var (amount, start, day) = (Round(Math.Max(c.Floor, c.Share * pocket)), r.Next(12), r.Next(1, 26));
            if (c.Every == 0) for (var d = First.AddDays(day); d <= Known; d = d.AddDays(28)) Pay(daily, c.Name, -amount, d, c.Purpose);
            else for (var m = 0; m < Months; m++) if ((m + start) % c.Every == 0) Pay(daily, c.Name, -amount, Month(m).AddDays(day + r.Next(2)), c.Purpose);
        }
        var scale = Math.Pow(pocket / 2_500, 0.7) * 0.8;
        for (var m = 0; m < Months; m++)
        {
            foreach (var (name, often, mean) in Shops)
                for (var n = 0; n < (int)often + (r.NextDouble() < often % 1 ? 1 : 0); n++) Pay(daily, name, -Round(mean * scale * (0.4 + 1.2 * r.NextDouble())), Month(m).AddDays(r.Next(28)), Till);
            if (m % 12 == 2) Pay(daily, "Hotel Beispiel//Musterstrand/DE", -Round(pocket * 0.35), Month(m).AddDays(12), Till);
        }

        // Sparen: wohin, wie oft und wie viel.
        var bank = r.Next(2) == 0;
        var (rate, saved) = (0.05 + 0.15 * r.NextDouble(), 0m);
        var step = Math.Max(10m, Math.Round((decimal)(pocket * rate) / 10) * 10);
        switch (habit)
        {
            case Habit.Monthly: for (var m = 0; m < Months; m++) Move(main, aim, bank, step, Month(m).AddDays(3 + r.Next(2))); saved = step; break;
            case Habit.TwoTargets: for (var m = 0; m < Months; m++) { Move(main, aim, bank, step, Month(m).AddDays(3)); Move(main, other, false, step * 2, Month(m).AddDays(5)); } saved = step * 3; break;
            case Habit.Quarterly: for (var m = 0; m < Months; m += 3) Move(main, aim, bank, step * 3, Month(m).AddDays(4)); saved = step; break;
            case Habit.Weekly: for (var d = First.AddDays(3); d <= Known; d = d.AddDays(7)) Move(main, aim, bank, Math.Round(step / 4), d); saved = Math.Round(step / 4) * 52 / 12; break;
            case Habit.Share: for (var m = 0; m < Months; m++) if (list.Where(p => p.AccountId == main && p.Amount > 0 && !p.Own && p.Day >= Month(m) && p.Day < Month(m + 1)).Sum(p => p.Amount) is > 0 and var got) Move(main, aim, bank, Math.Round(got * (decimal)rate), Month(m + 1).AddDays(-1)); saved = -1; break;
            case Habit.Varying: for (var m = 0; m < Months; m++) if (r.Next(8) > 0) Move(main, aim, bank, Math.Round(step * (decimal)(0.4 + 1.2 * r.NextDouble())), Month(m).AddDays(r.Next(27))); saved = -1; break;
            case Habit.Yearly: Move(main, aim, bank, step * 12, new(2025, 12, 10)); Move(main, aim, bank, step * 12, new(2026, 12, 10)); saved = step; break;
            case Habit.Raised: for (var m = 0; m < Months; m++) Move(main, aim, bank, m >= Months - 5 ? step * 2 : step, Month(m).AddDays(3)); saved = step * 2; break;
            case Habit.Stopped: for (var m = 0; m < Months - 6; m++) Move(main, aim, bank, step, Month(m).AddDays(3)); break;
            // Ein Dauerauftrag und dazu, was am Monatsende noch übrig ist.
            case Habit.WithExtras: for (var m = 0; m < Months; m++) { Move(main, aim, bank, step, Month(m).AddDays(3)); if (r.Next(5) > 0) Move(main, aim, bank, Math.Round(step * (decimal)(0.02 + 0.2 * r.NextDouble()), 2), Month(m).AddDays(16 + r.Next(10))); } saved = step; break;
            case Habit.Once: Move(main, aim, bank, step * 5, Month(11).AddDays(8)); break;
        }
        // Ohne festen Betrag gilt der Schnitt des letzten Jahres.
        if (saved < 0) saved = -list.Where(p => p.Move?.Other == aim && p.Amount < 0 && p.Day >= Month(Months - 13) && p.Day < Month(Months - 1)).Sum(p => p.Amount) / 12m;

        var spent = -list.Where(p => p.Amount < 0 && !p.Own && p.Day >= Month(Months - 13) && p.Day < Month(Months - 1)).Sum(p => p.Amount) / 12m;
        var banks = new HashSet<Guid> { main };
        if (earning == Earning.SeparateAccounts) banks.UnionWith([second, common]);
        if (bank) banks.Add(aim);
        return new(seed, earning, habit, [.. list.OrderByDescending(p => p.Day).ThenBy(p => p.Id, StringComparer.Ordinal)], new(bookings, new Dictionary<Guid, Asset> { [Eur.Id] = Eur }, Today) { Banks = banks },
            main, income, saved, [.. chosen.Select(c => Round(Math.Max(c.Floor, c.Share * pocket)))], spent)
        {
            Everyday = earning == Earning.SeparateAccounts ? new HashSet<Guid> { main, second, common } : new HashSet<Guid> { main },
        };
    }

    private static double Normal(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
}
