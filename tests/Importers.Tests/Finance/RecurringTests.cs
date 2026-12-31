using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Wealth;
using C = KryptoSteuer.Application.Finance.PaymentCategory;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Wiederkehrende Zahlungen; alle Daten sind erfunden.</summary>
public class RecurringTests
{
    private static readonly Guid Giro = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 29);
    private int _ids;

    private (Payment, C, CategoryBasis) Paid(string name, decimal amount, DateOnly day, C category = C.Digital, bool own = false) => (new Payment($"p{_ids++}", Giro, day, amount) { Merchant = name, Move = own ? new(null, null, OwnMoveBasis.Iban, false) : null }, category, CategoryBasis.Name);

    private List<(Payment, C, CategoryBasis)> Monthly(string name, DateOnly from, params decimal[] amounts) => [.. amounts.Select((a, i) => Paid(name, a, from.AddMonths(i), a > 0 ? C.Income : C.Digital))];

    private static IReadOnlyList<RegularPayment> Find(IEnumerable<(Payment, C, CategoryBasis)> list, DateOnly? until = null) => Recurring.Find([.. list], until ?? Today);

    [Fact]
    public void Abo_mit_festem_Betrag_und_naechstem_Termin()
    {
        var abo = Find(Monthly("Musikdienst", new(2026, 9, 15), -10.99m, -10.99m, -10.99m, -10.99m)).Should().ContainSingle().Subject;
        (abo.Rhythm, abo.Amount, abo.Fixed, abo.Count, abo.Next, abo.Ended, abo.Step).Should().Be((Rhythm.Monthly, -10.99m, true, 4, new DateOnly(2027, 1, 15), false, null));
        abo.PerYear.Should().Be(-131.88m);
    }

    [Theory]
    [InlineData(7, 8, Rhythm.Weekly)]
    [InlineData(31, 3, Rhythm.Monthly)]
    [InlineData(92, 3, Rhythm.Quarterly)]
    [InlineData(183, 3, Rhythm.HalfYearly)]
    [InlineData(365, 2, Rhythm.Yearly)]
    public void Abstand_bestimmt_den_Rhythmus(int days, int count, Rhythm expected) =>
        Find(Enumerable.Range(0, count).Select(i => Paid("Verein", -25m, Today.AddDays(-i * days)))).Should().ContainSingle().Which.Rhythm.Should().Be(expected);

    [Fact]
    public void Preiserhoehung_wird_mit_altem_und_neuem_Betrag_erkannt()
    {
        var abo = Find(Monthly("Filmdienst", new(2026, 6, 3), -9.99m, -9.99m, -9.99m, -9.99m, -9.99m, -9.99m, -12.99m)).Should().ContainSingle().Subject;
        abo.Amount.Should().Be(-12.99m);
        abo.Step.Should().Be(new PriceStep(9.99m, 12.99m, new(2026, 12, 3)));
    }

    [Fact]
    public void Schwankender_Betrag_zaehlt_mit_seiner_Mitte()
    {
        var power = Find(Monthly("Stromwerk", new(2026, 7, 1), -80m, -95m, -70m, -88m, -91m, -84m)).Should().ContainSingle().Subject;
        (power.Fixed, power.Amount, power.Step).Should().Be((false, -86m, null));
    }

    [Fact]
    public void Umsaetze_ueber_null_Euro_zaehlen_nicht()
    {
        // Ein Kontoabschluss ohne Entgelt: Daraus wird weder ein Vertrag noch eine Teilung durch null.
        Find([Paid("Kontoabschluss", 0m, new(2026, 6, 30)), Paid("Kontoabschluss", 0m, new(2026, 9, 30)), Paid("Kontoabschluss", -6.50m, new(2026, 12, 28))]).Should().BeEmpty();
        Find([.. Monthly("Verein", new(2026, 8, 3), -5m, -5m, -5m, -5m, -5m), Paid("Verein", 0m, new(2026, 11, 20))]).Should().ContainSingle().Which.Amount.Should().Be(-5m);
    }

    [Fact]
    public void Einkaeufe_sind_keine_Vertraege()
    {
        // Unregelmäßiger Abstand, und einmal im Monat mit ganz verschiedenen Beträgen.
        int[] days = [2, 5, 9, 20, 33, 34, 50, 61, 75];
        Find(days.Select(d => Paid("Markt", -30m - d, new DateOnly(2026, 9, 1).AddDays(d)))).Should().BeEmpty();
        Find(Monthly("Warenhaus", new(2026, 7, 4), -20m, -140m, -33m, -60m, -210m, -15m)).Should().BeEmpty();
        Find(Monthly("Zweimal", new(2026, 11, 4), -20m, -20m)).Should().BeEmpty();
        Find([Paid("Hotel", -200m, new(2025, 8, 1)), Paid("Hotel", -260m, new(2026, 8, 2))]).Should().BeEmpty();
    }

    [Fact]
    public void Zwei_Vertraege_beim_selben_Anbieter_bleiben_getrennt()
    {
        var list = Monthly("Versicherer", new(2026, 8, 1), -45m, -45m, -45m, -45m, -45m).Concat(Monthly("Versicherer", new(2026, 8, 12), -12m, -12m, -12m, -12m, -14m));
        var found = Find(list);
        found.Select(f => f.Amount).Should().Equal(-45m, -14m);
        found[1].Step.Should().Be(new PriceStep(12m, 14m, new(2026, 12, 12)));
        found.Select(f => f.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Ausgebliebenes_ist_beendet_aber_nur_soweit_die_Daten_reichen()
    {
        var list = Monthly("Fitness", new(2026, 3, 1), -30m, -30m, -30m, -30m);
        Find(list).Single().Ended.Should().BeTrue();
        Find(list, new(2026, 7, 5)).Single().Ended.Should().BeFalse();
    }

    [Fact]
    public void Ein_ausgesetzter_Monat_stoert_nicht()
    {
        var list = Monthly("Kurs", new(2026, 1, 10), -20m, -20m, -20m, -20m, -20m, -20m, -20m, -20m, -20m);
        list.RemoveAt(4);
        Find(list, new(2026, 9, 20)).Should().ContainSingle();
    }

    [Fact]
    public void Gehalt_ist_eine_Einnahme_Erstattung_und_eigene_Umbuchung_zaehlen_nicht()
    {
        var salary = Monthly("Arbeitgeber", new(2026, 8, 28), 2_000m, 2_000m, 2_000m, 2_000m, 2_100m);
        var refund = Enumerable.Range(0, 4).Select(i => Paid("Laden", 10m, new DateOnly(2026, 8, 1).AddMonths(i), C.Shopping));
        var own = Enumerable.Range(0, 4).Select(i => Paid("Ich", -100m, new DateOnly(2026, 8, 1).AddMonths(i), C.Moved, own: true));
        var found = Find(salary.Concat(refund).Concat(own)).Should().ContainSingle().Subject;
        (found.Category, found.Amount).Should().Be((C.Income, 2_100m));
    }

    [Fact]
    public void Doppelzahlung_nur_wenn_ungewoehnlich_und_nicht_erstattet()
    {
        DateOnly Day(int d) => new(2026, 12, d);
        var doubled = new[] { Paid("Moebelhaus", -89m, Day(3)), Paid("MOEBELHAUS 12", -89m, Day(4)) };
        Recurring.Doubles(doubled, Today).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Merchant = "Moebelhaus", Amount = -89m, First = Day(3), Second = Day(4) });
        Recurring.Doubles([.. doubled, Paid("Moebelhaus", 89m, Day(9), C.Shopping)], Today).Should().BeEmpty();
        // Zu klein, zu weit auseinander, Gewohnheit, zu lange her.
        Recurring.Doubles([Paid("Kiosk", -5m, Day(3)), Paid("Kiosk", -5m, Day(3)), Paid("Bahn", -30m, Day(3)), Paid("Bahn", -30m, Day(8))], Today).Should().BeEmpty();
        Recurring.Doubles([Paid("Kino", -24m, Day(3)), Paid("Kino", -24m, Day(4)), Paid("Kino", -24m, Day(20)), Paid("Kino", -24m, Day(21))], Today).Should().BeEmpty();
        Recurring.Doubles([Paid("Laden", -50m, new(2026, 3, 3)), Paid("Laden", -50m, new(2026, 3, 3))], Today).Should().BeEmpty();
    }

    /// <summary>Die Prognose rechnet frühere Monate nach. Was sie dafür vorab zusammenstellt, darf nichts verraten, was damals niemand wusste.</summary>
    [Fact]
    public void Ein_frueherer_Tag_kennt_nur_was_bis_dahin_bezahlt_war()
    {
        (Payment Payment, C Category, CategoryBasis Basis)[] list =
        [
            .. Monthly("Musikdienst", new(2025, 9, 15), [.. Enumerable.Range(0, 15).Select(i => i < 8 ? -10.99m : -12.99m)]), .. Monthly("Werk GmbH", new(2025, 10, 27), [.. Enumerable.Repeat(2000m, 14)]),
            .. Monthly("Versicherer AG", new(2025, 9, 3), [.. Enumerable.Repeat(-31m, 9)]), .. Monthly("Versicherer AG", new(2025, 9, 20), [.. Enumerable.Repeat(-54m, 14)]), .. Enumerable.Range(0, 40).Select(i => Paid("Edeka", -20m - i % 7, new DateOnly(2025, 9, 6).AddDays(7 * i), C.Groceries)),
            Paid("Musikdienst", 10.99m, new(2026, 4, 2), C.Digital),
        ];
        var payees = Recurring.Group(list);
        for (var month = new DateOnly(2025, 12, 1); month < Today; month = month.AddMonths(1))
        {
            var then = month.AddDays(-1);
            Recurring.Find(payees, then, then).Should().BeEquivalentTo(Recurring.Find([.. list.Where(p => p.Payment.Day <= then)], then), o => o.WithStrictOrdering().Including(r => r.Id).Including(r => r.Amount).Including(r => r.Count).Including(r => r.Next).Including(r => r.Ended).Including(r => r.Step).Including(r => r.PaymentIds));
        }
    }

    [Fact]
    public void Eine_Kopie_mit_anderem_Haendler_behaelt_nicht_dessen_Namen()
    {
        var payment = new Payment("p", Giro, Today, -5m) { Merchant = "REWE Markt 12" };
        Merchants.KeyOf(payment).Should().Be("REWE MARKT");
        var other = payment with { Merchant = "Lidl 7" };
        (Merchants.KeyOf(other), Merchants.ShopOf(other)!.Name).Should().Be(("LIDL", "Lidl"));
        (payment == payment with { }, payment == new Payment("p", Giro, Today, -5m) { Merchant = "REWE Markt 12" }).Should().Be((true, true));
        Merchants.NameOf(payment with { Merchant = "PayPal Europe", Purpose = "Ihr Einkauf bei Probeladen, 1" }).Should().Be("Probeladen");
    }
}
