using KryptoSteuer.Application.Banking;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Finance;

/// <summary>Feste Überweisung ans eigene Depot, was dort daraus wurde, und das Einkommen seit der letzten Erhöhung; alle Daten sind erfunden.</summary>
public class StandingSavingTests
{
    private static readonly Guid Giro = Guid.NewGuid(), Depot = Guid.NewGuid();
    private static readonly Asset Eur = new() { Symbol = "EUR", Class = AssetClass.Fiat }, Fund = new() { Symbol = "MUSTERFONDS", Class = AssetClass.Etf };
    private static readonly DateOnly Today = new(2026, 12, 11), Known = new(2026, 12, 10);
    private int _ids;

    private Payment Paid(string name, decimal amount, DateOnly day, string? purpose = null) => new($"p{_ids++}", Giro, day, amount) { Merchant = name, Purpose = purpose };
    private Payment ToDepot(decimal amount, DateOnly day) => Paid("Kim Muster", -amount, day) with { Move = new(Depot, day, OwnMoveBasis.Iban, false) };

    /// <summary>Gehalt, Miete und Einkäufe für neun Monate; Januar bis November 2026 zählt als <c>ago</c> 11 bis 1.</summary>
    private List<Payment> Household(Func<int, decimal> pay, int months = 10) =>
    [
        .. Enumerable.Range(0, months).Select(ago => (ago, Month: new DateOnly(2026, 12, 1).AddMonths(-ago))).SelectMany(m => new[]
        {
            Paid("Beispiel GmbH", pay(m.ago), m.Month.AddDays(1), "Gehalt"), Paid("Hausverwaltung", -700m, m.Month.AddDays(2)), Paid("REWE", -500m, m.Month.AddDays(m.ago % 2 == 0 ? 8 : 14)),
        }),
    ];

    private static SpendingView View(IReadOnlyList<Payment> payments) => Spending.Build(payments, CategoryRules.Empty, Known, payments.Min(p => p.Day), 0, Today)!;
    private static CashFlowInput Input(params Transaction[] transactions) => new(transactions, new Dictionary<Guid, Asset> { [Eur.Id] = Eur, [Fund.Id] = Fund }, Today) { Banks = new HashSet<Guid> { Giro } };

    private static Transaction Booked(TransactionType type, DateOnly day, decimal eurOut, decimal fund = 0m) => new()
    {
        Type = type, TimestampUtc = new(day.ToDateTime(new(12, 0)), TimeSpan.Zero), AccountId = Depot, Source = "test",
        Legs = [new() { AssetId = Eur.Id, Amount = Math.Abs(eurOut), Direction = eurOut > 0 ? LegDirection.Out : LegDirection.In }, .. fund == 0m ? [] : new[] { new TransactionLeg { AssetId = Fund.Id, Amount = fund, Direction = eurOut > 0 ? LegDirection.In : LegDirection.Out } }],
    };

    [Fact]
    public void Nach_der_Gehaltserhoehung_zaehlen_nur_die_Monate_danach()
    {
        var plan = Budgets.Build(View(Household(ago => ago <= 3 ? 2_500m : 2_000m)), FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Today)!;
        (plan.Income, plan.Free).Should().Be((2_500m, 1_300m));
    }

    [Fact]
    public void Weihnachtsgeld_und_ein_verschobenes_Gehalt_aendern_nichts_schwankender_Lohn_gilt_mit_seinem_Schnitt()
    {
        decimal? Income(Func<int, decimal> pay) => Budgets.Build(View(Household(pay)), FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Today)!.Income;
        Income(ago => ago == 1 ? 3_900m : 2_000m).Should().Be(2_000m);
        Income(ago => ago == 2 ? 4_000m : ago == 1 ? 0m : 2_000m).Should().Be(2_000m);
        Income(ago => 1_800m + 100m * (ago % 5)).Should().Be(2_000m);
    }

    [Fact]
    public void Dieselbe_Ueberweisung_jeden_Monat_ist_eine_feste_Gewohnheit_seit_ihrem_Beginn()
    {
        var payments = Household(ago => 2_500m);
        // Vorher kleinere Beträge, seit August 600 €, im Oktober einmal mehr; im November kam sie am Monatsletzten davor.
        payments.AddRange([ToDepot(200m, new(2026, 5, 5)), ToDepot(200m, new(2026, 6, 5)), ToDepot(200m, new(2026, 7, 5)), ToDepot(600m, new(2026, 8, 5)), ToDepot(590m, new(2026, 9, 5)), ToDepot(900m, new(2026, 10, 5)), ToDepot(600m, new(2026, 11, 5))]);
        var standing = StandingSavings.Of(View(payments), Input()).Should().ContainSingle().Subject;
        (standing.AccountId, standing.Since, standing.PerMonth, standing.Kept, standing.Use, standing.BookedUntil).Should().Be((Depot, new DateOnly(2026, 8, 1), 600m, 600m, null, null));
    }

    [Fact]
    public void Einzelne_und_beendete_Ueberweisungen_sind_keine_Gewohnheit()
    {
        StandingSavings.Of(View([.. Household(ago => 2_500m), ToDepot(600m, new(2026, 8, 5)), ToDepot(100m, new(2026, 10, 5))]), Input()).Should().BeEmpty();
        StandingSavings.Of(View([.. Household(ago => 2_500m), ToDepot(600m, new(2026, 4, 5)), ToDepot(600m, new(2026, 5, 5)), ToDepot(600m, new(2026, 6, 5)), ToDepot(600m, new(2026, 7, 5))]), Input()).Should().BeEmpty();
        StandingSavings.Of(View(Household(ago => 2_500m)), Input()).Should().BeEmpty();
    }

    [Fact]
    public void Die_Buchungen_des_Depots_sagen_was_aus_dem_Geld_wurde()
    {
        var payments = Household(ago => 2_500m);
        payments.AddRange([.. Enumerable.Range(6, 6).Select(m => ToDepot(500m, new(2026, m, 3)))]);
        payments.AddRange([new("karte1", Depot, new(2026, 7, 9), -200m) { Merchant = "IKEA", Card = true }, new("karte2", Depot, new(2026, 5, 9), -80m) { Merchant = "IKEA", Card = true }]);
        var input = Input(Booked(TransactionType.Buy, new(2026, 5, 20), 999m, 9m), Booked(TransactionType.Buy, new(2026, 6, 20), 1_501m, 15m), Booked(TransactionType.Sell, new(2026, 7, 1), -301m, 3m), Booked(TransactionType.Withdrawal, new(2026, 8, 2), 100m), Booked(TransactionType.Deposit, new(2026, 8, 31), -500m));
        var use = StandingSavings.Of(View(payments), input).Single().Use!;
        // Bis zum 31.8. sind drei Überweisungen angekommen; die Zeit davor zählt nicht.
        use.Should().Be(new SavingUse(new(2026, 8, 31), 1_500m, 1_200m, 200m, 100m, 0m));
        StandingSavings.Of(View(payments), input).Single().Kept.Should().BeApproximately(500m - 200m / 3m, 1.5m);
    }

    [Fact]
    public void Ein_Haushaltskonto_ist_kein_Sparen_ein_Tagesgeld_schon()
    {
        var other = Guid.NewGuid();
        List<Payment> With(params Payment[] there) => [.. Household(ago => 2_500m), .. Enumerable.Range(6, 6).Select(m => Paid("Kim Muster", -500m, new(2026, m, 3)) with { Move = new(other, new(2026, m, 3), OwnMoveBasis.Iban, false) }), .. there];
        var input = Input() with { Banks = new HashSet<Guid> { Giro, other } };
        StandingSavings.Of(View(With([.. Enumerable.Range(6, 6).Select(m => new Payment($"h{m}", other, new(2026, m, 9), -450m) { Merchant = "REWE" })])), input).Should().BeEmpty();
        StandingSavings.Of(View(With()), input).Single().Use.Should().Be(new SavingUse(Known, 3_000m, 0m, 0m, 0m, 3_000m));
    }

    [Fact]
    public void Alte_Buchungen_des_Depots_sagen_nichts_und_heissen_auch_so()
    {
        var payments = Household(ago => 2_500m);
        payments.AddRange([.. Enumerable.Range(6, 6).Select(m => ToDepot(500m, new(2026, m, 3)))]);
        var standing = StandingSavings.Of(View(payments), Input(Booked(TransactionType.Buy, new(2026, 3, 20), 50m, 1m))).Single();
        (standing.Use, standing.BookedUntil).Should().Be((null, new DateOnly(2026, 3, 20)));
    }

    [Fact]
    public void Die_Kosten_nennen_Reisen_und_Grosses_einzeln_und_ergeben_zusammen_dasselbe()
    {
        var payments = Household(ago => 2_500m);
        payments.AddRange([Paid("Hotel Beispiel", -400m, new(2026, 6, 10)), Paid("Hotel Muster", -200m, new(2026, 6, 14)), Paid("Hotel Beispiel", -300m, new(2026, 9, 20)), Paid("IKEA", -800m, new(2026, 8, 20)), Paid("IKEA", -40m, new(2026, 8, 21))]);
        var plan = Budgets.Build(View(payments), FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Today)!;
        var m = plan.Makeup!;
        (m.Months, m.Trips, m.LargeCount, m.Travel * m.Months).Should().Be((8, 2, 1 + 0, 900m));
        (m.Large * m.Months).Should().Be(800m);
        (m.Fixed + m.Everyday + m.Travel + m.Large).Should().BeApproximately(plan.Costs!.Value, 0.01m);
    }

    private StandingSaving? Only(params Payment[] payments) => StandingSavings.Of(View([.. Household(ago => 2_500m), .. payments]), Input()).SingleOrDefault();

    [Fact]
    public void Auch_woechentlich_vierteljaehrlich_und_unregelmaessig_ist_eine_Gewohnheit()
    {
        var weekly = Only([.. Enumerable.Range(0, 20).Select(i => ToDepot(50m, new DateOnly(2026, 12, 7).AddDays(-7 * i)))])!;
        (weekly.Rhythm, weekly.Each, Math.Round(weekly.PerMonth, 2)).Should().Be((Rhythm.Weekly, 50m, 216.67m));
        var quarterly = Only(ToDepot(600m, new(2026, 5, 4)), ToDepot(600m, new(2026, 8, 4)), ToDepot(600m, new(2026, 11, 4)))!;
        (quarterly.Rhythm, quarterly.Each, quarterly.PerMonth).Should().Be((Rhythm.Quarterly, 600m, 200m));
        decimal[] amounts = [100m, 400m, 0m, 250m, 90m, 330m, 180m];
        var varying = Only([.. amounts.Select((a, i) => (a, i)).Where(x => x.a > 0m).Select(x => ToDepot(x.a, new(2026, 5 + x.i, 9)))])!;
        (varying.Pattern, Math.Round(varying.PerMonth, 2)).Should().Be((SavingPattern.Varying, 192.86m));
    }

    [Fact]
    public void Einzelnes_obendrauf_macht_den_Dauerauftrag_nicht_groesser()
    {
        // Jeden Monat 800 €, dazu mal 30 €, mal 70 €: Die Summen lägen in der Mitte bei 845 €, fest sind trotzdem 800 €.
        decimal[] extra = [45m, 30m, 70m, 0m, 45m, 60m];
        var standing = Only([.. extra.Select((_, i) => ToDepot(800m, new(2026, 6 + i, 2))), .. extra.Select((e, i) => (e, i)).Where(x => x.e > 0m).Select(x => ToDepot(x.e, new(2026, 6 + x.i, 17)))])!;
        (standing.PerMonth, standing.Each, standing.Pattern, standing.Rhythm, standing.Since).Should().Be((800m, 800m, SavingPattern.Fixed, Rhythm.Monthly, new DateOnly(2026, 6, 1)));
        (Math.Round(standing.Extra, 2), Math.Round(standing.Kept, 2), standing.Goal).Should().Be((41.67m, 841.67m, 800m));
        standing.Transfers.Take(3).Select(t => (t.Day, t.Amount, t.Regular)).Should().Equal((new(2026, 11, 17), 60m, false), (new(2026, 11, 2), 800m, true), (new(2026, 10, 17), 45m, false));
    }

    [Fact]
    public void Zwei_Dauerauftraege_zaehlen_zusammen_und_was_zurueckgeht_nimmt_zuerst_das_Einzelne_weg()
    {
        var both = Only([.. Enumerable.Range(6, 6).SelectMany(m => new[] { ToDepot(300m, new(2026, m, 2)), ToDepot(50m, new(2026, m, 15)) })])!;
        (both.PerMonth, both.Extra, both.Pattern).Should().Be((350m, 0m, SavingPattern.Fixed));
        // Alle drei Monate fest, dazwischen kleine Beträge.
        var quarterly = Only(ToDepot(600m, new(2026, 5, 4)), ToDepot(40m, new(2026, 6, 20)), ToDepot(600m, new(2026, 8, 4)), ToDepot(25m, new(2026, 9, 9)), ToDepot(600m, new(2026, 11, 4)))!;
        (quarterly.Rhythm, quarterly.Each, quarterly.PerMonth).Should().Be((Rhythm.Quarterly, 600m, 200m));

        var payments = Household(ago => 2_500m);
        payments.AddRange([.. Enumerable.Range(6, 6).SelectMany(m => new[] { ToDepot(500m, new(2026, m, 3)), ToDepot(40m + m, new(2026, m, 20)) })]);
        payments.Add(new("karte", Depot, new(2026, 7, 9), -60m) { Merchant = "IKEA", Card = true });
        var standing = StandingSavings.Of(View(payments), Input(Booked(TransactionType.Buy, new(2026, 11, 29), 300m, 1m))).Single();
        (standing.PerMonth, standing.Goal).Should().Be((500m, 500m));
        standing.Returned.Should().BeApproximately(10m, 0.3m);
        standing.Kept.Should().BeApproximately(standing.PerMonth + standing.Extra - standing.Returned, 0.01m);
    }

    [Fact]
    public void Wer_einen_Anteil_seines_schwankenden_Einkommens_spart_bekommt_den_Anteil_genannt()
    {
        decimal Pay(int ago) => 1_500m + 400m * (ago * 3 % 7);
        var payments = Household(Pay);
        payments.AddRange([.. Enumerable.Range(1, 8).Select(ago => ToDepot(Pay(ago) * 0.1m, new DateOnly(2026, 12, 20).AddMonths(-ago)))]);
        var share = StandingSavings.Of(View(payments), Input()).Single();
        (share.Pattern, share.Each).Should().Be((SavingPattern.Share, 0.1m));
    }

    [Fact]
    public void Ohne_eigene_Angabe_ist_die_Gewohnheit_das_Ziel()
    {
        var payments = Household(ago => 2_500m);
        payments.AddRange([.. Enumerable.Range(6, 6).Select(m => ToDepot(500m, new(2026, m, 3)))]);
        var view = View(payments);
        var standing = StandingSavings.Of(view, Input());
        var own = SavingRate.Of(view, FinancePlan.Empty, Today, standing)!;
        (own.Automatic, own.Eur, own.Limit).Should().Be((true, 500m, 2_000m));
        // Vor der ersten Überweisung gab es noch kein Ziel.
        own.Months.Where(m => m.Target is null).Select(m => m.Month.Month).Should().Equal(4, 5);
        SavingRate.Of(view, FinancePlan.Empty with { SavingPercent = 10m }, Today, standing)!.Should().BeEquivalentTo(new { Automatic = false, Percent = 10m, Eur = (decimal?)null });
        SavingRate.Of(view, FinancePlan.Empty with { SavingOff = true }, Today, standing)!.Should().BeEquivalentTo(new { Automatic = false, Off = true, Eur = (decimal?)null });
    }

    [Fact]
    public void Lohn_vom_eigenen_Supermarkt_ist_keine_Erstattung()
    {
        var view = View([.. Household(ago => 0.01m), .. Enumerable.Range(3, 9).Select(m => Paid("REWE", 1_900m, new(2026, m, 28), "Verdienst"))]);
        Budgets.Build(view, FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Today)!.Income.Should().BeApproximately(1_900m, 1m);
    }

    [Fact]
    public void Was_gross_ist_haengt_vom_eigenen_Einkommen_ab()
    {
        decimal From(decimal income) => Budgets.Build(View(Household(ago => income)), FinancePlan.Empty, new Holdings(null, new Dictionary<Guid, AccountMoney>()), Today)!.Makeup!.LargeFrom;
        (From(2_500m), From(900m), From(8_000m)).Should().Be((200m, 70m, 640m));
    }
}
