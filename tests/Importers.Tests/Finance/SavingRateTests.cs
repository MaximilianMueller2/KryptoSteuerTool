using KryptoSteuer.Application.Finance;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Vereinbarte Sparrate und was daraus wurde; alle Daten sind erfunden.</summary>
public class SavingRateTests
{
    private static readonly Guid Giro = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 11), Known = new(2026, 12, 10);
    private int _ids;

    private Payment Paid(string name, decimal amount, DateOnly day, string? purpose = null) => new($"p{_ids++}", Giro, day, amount) { Merchant = name, Purpose = purpose };

    /// <summary>2.000 € Gehalt am 2., 800 € Miete am 3. und Einkäufe am 9.; <paramref name="ago"/> 0 ist der laufende Dezember.</summary>
    private List<Payment> Household(int months, Func<int, decimal>? shopping = null, Func<int, IEnumerable<Payment>>? pay = null) =>
    [
        .. Enumerable.Range(0, months).SelectMany(ago =>
        {
            var month = new DateOnly(2026, 12, 1).AddMonths(-ago);
            return (pay?.Invoke(ago) ?? [Paid("Beispiel GmbH", 2_000m, month.AddDays(1), "Gehalt")]).Append(Paid("Hausverwaltung", -800m, month.AddDays(2))).Append(Paid("REWE", -(shopping?.Invoke(ago) ?? 600m), month.AddDays(ago % 2 == 0 ? 8 : 14)));
        }),
    ];

    private static SavingView Saving(IReadOnlyList<Payment> payments, FinancePlan? plan = null, DateOnly? known = null) =>
        SavingRate.Of(Spending.Build(payments, CategoryRules.Empty, known ?? Known, payments.Min(p => p.Day), 0, Today)!, plan ?? FinancePlan.Empty with { SavingPercent = 30m }, Today)!;

    [Theory]
    [InlineData(400, SavingLevel.Kept)]
    [InlineData(395, SavingLevel.Kept)]
    [InlineData(330, SavingLevel.Close)]
    [InlineData(120, SavingLevel.Under)]
    [InlineData(90, SavingLevel.Missed)]
    [InlineData(-50, SavingLevel.Missed)]
    public void Stufen_nach_dem_Teil_der_Vereinbarung(int left, SavingLevel level) => SavingRate.LevelOf(left, 400m).Should().Be(level);

    [Fact]
    public void Jeder_volle_Monat_wird_an_der_Vereinbarung_gemessen()
    {
        var s = Saving(Household(6, ago => ago == 2 ? 1_100m : 600m));
        s.Months.Select(m => (m.Month.Month, m.Left, m.Rate, m.Target, m.Level)).Should().Equal(
            (8, 600m, 0.3m, 600m, SavingLevel.Kept), (9, 600m, 0.3m, 600m, SavingLevel.Kept), (10, 100m, 0.05m, 600m, SavingLevel.Missed), (11, 600m, 0.3m, 600m, SavingLevel.Kept));
        (s.Income, s.Limit, s.Usual, s.Fixed).Should().Be((2_000m, 1_400m, 1_900m / 8_000m, 800m));
    }

    [Fact]
    public void Ein_Betrag_gilt_unabhaengig_vom_Einkommen_und_ohne_Vereinbarung_gibt_es_kein_Urteil()
    {
        var eur = Saving(Household(6), FinancePlan.Empty with { SavingEur = 700m });
        (eur.Limit, eur.Months[^1].Target, eur.Months[^1].Level).Should().Be((1_300m, 700m, SavingLevel.Close));
        var none = Saving(Household(6), FinancePlan.Empty);
        (none.Limit, none.Usual, none.Months[^1].Level, none.Now!.Room, none.Now.End.Level).Should().Be((null, 0.3m, null, null, null));
    }

    [Fact]
    public void Ausgegebenes_vom_Broker_gilt_nicht_als_gespart()
    {
        var broker = Guid.NewGuid();
        var s = Saving([.. Household(6), Paid("Trade Republic", -500m, new(2026, 11, 4)), new("karte", broker, new(2026, 11, 20), -300m) { Merchant = "IKEA", Card = true }]);
        s.Months[^1].Left.Should().Be(300m);
    }

    [Fact]
    public void Ein_paar_Tage_zu_frueh_ueberwiesenes_Gehalt_zaehlt_im_richtigen_Monat()
    {
        // Das Gehalt für Oktober kam schon am 30. September.
        var s = Saving(Household(6, pay: ago => ago switch
        {
            2 => [],
            3 => [Paid("Beispiel GmbH", 2_000m, new(2026, 9, 2), "Gehalt"), Paid("Beispiel GmbH", 2_000m, new(2026, 9, 30), "Gehalt")],
            _ => [Paid("Beispiel GmbH", 2_000m, new DateOnly(2026, 12, 2).AddMonths(-ago), "Gehalt")],
        }));
        s.Months.Select(m => m.Income).Should().Equal(2_000m, 2_000m, 2_000m, 2_000m);
        s.Months.Should().OnlyContain(m => m.Level == SavingLevel.Kept);
    }

    [Fact]
    public void Der_laufende_Monat_wird_bis_zum_Ende_gedacht()
    {
        // Miete am 3. und 600 € Einkauf am 9. sind bezahlt, bekannt ist alles bis zum 10.
        var now = Saving(Household(6, ago => ago == 0 ? 150m : 600m)).Now!;
        (now.Until, now.Spent, now.SpentUntil, now.Due, now.DaysLeft).Should().Be((Known, 950m, 950m, 0m, 21));
        now.Everyday.Should().BeApproximately(600m * 21 / 31, 0.01m);
        now.End.Spent.Should().BeApproximately(950m + 600m * 21 / 31, 0.01m);
        now.End.Level.Should().Be(SavingLevel.Kept);
        // 2.000 € minus 600 € Sparrate minus 950 €.
        now.Room.Should().Be(450m);
        // Im November kam der Einkauf erst am 15.
        now.Before.Should().Be(800m);
    }

    [Fact]
    public void Der_Vergleich_mit_dem_Vormonat_zaehlt_nur_Tage_die_ganz_bekannt_sind()
    {
        // Heute ging schon etwas ab, bekannt ist alles aber nur bis gestern.
        var now = Saving([.. Household(6), Paid("Erika Muster", -500m, Today)]).Now!;
        (now.Spent, now.SpentUntil).Should().Be((1_900m, 1_400m));
    }

    [Fact]
    public void Eine_noch_offene_Miete_ist_schon_verplant()
    {
        var payments = Household(6, ago => ago == 0 ? 150m : 600m).Where(p => !(p.Merchant == "Hausverwaltung" && p.Day.Month == 12)).ToList();
        var now = Saving(payments).Now!;
        (now.Spent, now.Due, now.Room).Should().Be((150m, 800m, 450m));
    }

    [Fact]
    public void Ohne_neue_Umsaetze_gilt_der_ganze_Monat_als_offen()
    {
        var now = Saving([.. Household(6).Where(p => p.Day.Month != 12)], known: new(2026, 11, 30)).Now!;
        (now.Until, now.Spent, now.Due, now.Everyday, now.Before).Should().Be((new DateOnly(2026, 11, 30), 0m, 800m, 600m, null));
    }

    [Fact]
    public void Eigenes_Einkommen_geht_vor_und_ohne_Bank_oder_genug_Monate_fehlt_das_Urteil()
    {
        Saving(Household(6), FinancePlan.Empty with { Income = 2_500m, SavingPercent = 20m }).Months[^1].Should().BeEquivalentTo(new { Income = 2_500m, Left = 1_100m, Target = 500m });
        var early = Saving(Household(3));
        (early.Now, early.Usual, early.Drift).Should().Be((null, null, null));
        SavingRate.Of(Spending.Build(Household(6), CategoryRules.Empty, Known, null, 0, Today)!, FinancePlan.Empty, Today).Should().BeNull();
    }

    [Fact]
    public void Steigen_die_Ausgaben_mit_dem_Gehalt_faellt_es_auf()
    {
        var drift = Saving(Household(14, ago => ago <= 6 ? 900m : 600m, ago => [Paid("Beispiel GmbH", ago <= 6 ? 2_400m : 2_000m, new DateOnly(2026, 12, 2).AddMonths(-ago), "Gehalt")])).Drift;
        drift.Should().Be(new SavingDrift(2_000m, 2_400m, 1_400m, 1_700m));
    }

    [Fact]
    public void Misst_wie_lange_nach_dem_Gehalt_gespart_wird()
    {
        Saving([.. Household(6), .. Enumerable.Range(1, 4).Select(ago => Paid("Trade Republic", -300m, new DateOnly(2026, 12, 20).AddMonths(-ago)))]).SavesAfter.Should().Be(18);
        Saving(Household(6)).SavesAfter.Should().BeNull();
    }
}
