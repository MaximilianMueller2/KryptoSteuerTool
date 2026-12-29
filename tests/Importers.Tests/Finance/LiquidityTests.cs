using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Guthaben der nächsten zwölf Monate; alle Daten sind erfunden.</summary>
public class LiquidityTests
{
    private static readonly Guid Giro = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 31);
    private int _ids;

    private Payment Paid(string name, decimal amount, DateOnly day) => new($"p{_ids++}", Giro, day, amount) { Merchant = name };

    private List<Payment> Household(int months, Func<int, decimal>? shopping = null) =>
    [
        .. Enumerable.Range(0, months).SelectMany(i =>
        {
            var month = new DateOnly(2026, 12, 1).AddMonths(-i);
            return new[] { Paid("Beispiel GmbH", 2_600m, month.AddDays(1)), Paid("Hausverwaltung", -850m, month.AddDays(2)), Paid("REWE", -(shopping?.Invoke(i) ?? 200m), month.AddDays(i % 2 == 0 ? 7 : 19)) };
        }),
    ];

    private static LiquidityView? Look(IReadOnlyList<Payment> payments, decimal? cash = 5_000m, FinancePlan? plan = null, DateOnly? today = null, params string[] dismissed)
    {
        var day = today ?? Today;
        var view = Spending.Build(payments, CategoryRules.Empty, day, payments.Min(p => p.Day), 0, day)! with { Dismissed = dismissed };
        return Budgets.Build(view, plan ?? FinancePlan.Empty, new(cash, new Dictionary<Guid, AccountMoney>()), day)!.Outlook;
    }

    [Fact]
    public void Zwoelf_Monate_nach_dem_laufenden_ohne_Schwankung_ohne_Spanne()
    {
        var look = Look(Household(14))!;
        look.Months.Should().HaveCount(13);
        look.Months[0].Should().Be(new LiquidityMonth(new(2026, 12, 31), 5_000m, 5_000m, 5_000m, 0m));
        var next = look.Months[1];
        (next.Day, next.Expected, next.Low, next.High, next.Due).Should().Be((new DateOnly(2027, 1, 31), 6_550m, 6_550m, 6_550m, 850m));
        look.Months[12].Expected.Should().Be(5_000m + 12 * 1_550m);
    }

    [Fact]
    public void Jaehrliches_faellt_in_seinen_Monat_statt_verteilt()
    {
        var look = Look([.. Household(16), Paid("Kfz-Versicherung", -480m, new(2025, 11, 3)), Paid("Kfz-Versicherung", -480m, new(2026, 11, 3))])!;
        var changes = look.Months.Zip(look.Months.Skip(1), (a, b) => b.Expected - a.Expected).ToList();
        changes[10].Should().Be(1_070m);
        changes.Where((_, i) => i != 10).Should().OnlyContain(c => c == 1_550m);
        look.Months[11].Due.Should().Be(1_330m);
    }

    [Fact]
    public void Regelmaessig_Angelegtes_verlaesst_das_Guthaben()
    {
        var look = Look([.. Household(14), .. Enumerable.Range(0, 7).Select(i => Paid("Scalable Capital", -300m, new DateOnly(2026, 6, 20).AddMonths(i)))])!;
        (look.Months[1].Expected - look.Months[0].Expected).Should().Be(1_250m);
    }

    [Fact]
    public void Der_laufende_Monat_zaehlt_nur_mit_dem_Rest()
    {
        // Am 16. fehlen noch 15 von 31 Tagen Alltag; Gehalt und Miete sind schon durch.
        var payments = Household(14).Where(p => p.Day <= new DateOnly(2026, 12, 16)).ToList();
        var look = Look(payments, today: new(2026, 12, 16))!;
        look.Months[0].Expected.Should().BeApproximately(5_000m - 200m * 15 / 31, 0.01m);
    }

    [Fact]
    public void Faelliges_ohne_Buchung_geht_noch_ab()
    {
        // Die Miete kam bisher am 3.; am 4. ist sie wegen eines Wochenendes noch nicht gebucht, das Geld liegt also noch da.
        var payments = Household(14).Where(p => p.Day < new DateOnly(2026, 12, 3)).ToList();
        var look = Look(payments, today: new(2026, 12, 4))!;
        look.Months[0].Due.Should().Be(850m);
        look.Months[0].Expected.Should().BeApproximately(5_000m - 850m - 200m * 27 / 31, 0.01m);
        look.Months[1].Due.Should().Be(850m);
    }

    [Fact]
    public void Spanne_waechst_mit_der_Schwankung_und_der_Zeit()
    {
        var look = Look(Household(14, i => i % 2 == 0 ? 100m : 300m))!;
        var widths = look.Months.Select(m => m.High - m.Low).ToList();
        widths.Should().BeInAscendingOrder();
        // Zwölf Monate mit Standardabweichung rund 104 €: 1,363 · 104,45 · √(1 + 1/12) nach einem Monat, beidseitig.
        widths[1].Should().BeApproximately(2 * 1.363m * 104.45m * 1.0408m, 1m);
        look.Months.Should().OnlyContain(m => m.High - m.Expected == m.Expected - m.Low);
    }

    [Fact]
    public void Eigenes_Einkommen_schwankt_nicht() =>
        Look(Household(14), plan: new(3_000m, 3, []))!.Months[1].Expected.Should().Be(5_000m + 1_950m);

    [Fact]
    public void Fruehere_Prognosen_werden_nachgerechnet_mit_dem_was_damals_bekannt_war()
    {
        var steady = Look(Household(20))!.Checks!;
        (steady.Count, steady.Hits).Should().Be((steady.Count, steady.Count));
        steady.Count.Should().BeGreaterThan(5);
        // Der Alltag verdreifacht sich mittendrin: Das konnte damals niemand wissen.
        var jump = Look(Household(20, i => i < 8 ? 900m : 200m + i % 2 * 20m))!.Checks!;
        jump.Hits.Should().BeLessThan(jump.Count);
    }

    [Fact]
    public void Die_Spanne_trifft_bei_vielen_Haushalten_etwa_acht_von_zehn_Mal()
    {
        var random = new Random(7);
        var (count, hits) = (0, 0);
        for (var run = 0; run < 150; run++)
        {
            var months = random.Next(8, 22);
            var spent = Enumerable.Range(0, months).Select(_ => (decimal)(250 + 300 * random.NextDouble() + (random.Next(6) == 0 ? 400 : 0))).ToList();
            if (Look(Household(months, i => Math.Round(spent[i], 2)))!.Checks is not { } checks) continue;
            (count, hits) = (count + checks.Count, hits + checks.Hits);
        }

        ((double)hits / count).Should().BeInRange(0.72, 0.9);
    }

    [Fact]
    public void Ohne_Guthaben_oder_mit_zu_wenigen_Monaten_keine_Prognose()
    {
        Look(Household(14), cash: null).Should().BeNull();
        Look(Household(3)).Should().BeNull();
        Look([.. Household(14).Where(p => p.Amount < 0)]).Should().BeNull();
        Look(Household(5))!.Checks.Should().BeNull();
    }
}
