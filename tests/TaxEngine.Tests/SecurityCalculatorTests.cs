using KryptoSteuer.TaxEngine.Securities;

namespace KryptoSteuer.TaxEngine.Tests;

/// <summary>Aktien, Fonds und andere Wertpapiere im Privatvermögen (§ 20 EStG, InvStG). Alle Papiere und Beträge sind erfunden.</summary>
public class SecurityCalculatorTests
{
    private static readonly Guid Depot = new("00000000-0000-0000-0000-0000000000d1"), Second = new("00000000-0000-0000-0000-0000000000d2");
    private static readonly Guid Share = new("00000000-0000-0000-0000-0000000000a1"), Other = new("00000000-0000-0000-0000-0000000000a2");
    private static readonly Guid Fund = new("00000000-0000-0000-0000-0000000000f1"), Gold = new("00000000-0000-0000-0000-0000000000c1"), Warrant = new("00000000-0000-0000-0000-0000000000c2");

    private static readonly Dictionary<Guid, SecurityKind> Kinds = new()
    {
        [Share] = SecurityKind.Stock, [Other] = SecurityKind.Stock, [Fund] = SecurityKind.EquityFund, [Gold] = SecurityKind.DeliveryNote, [Warrant] = SecurityKind.Derivative,
    };

    private static DateTimeOffset T(string day) => DateTimeOffset.Parse(day.Contains('T') ? day : day + "T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

    private static SecurityBooking B(string day, SecurityMove move, Guid? asset, decimal quantity, decimal amount, decimal fee = 0m, Guid? account = null) =>
        new(Guid.NewGuid(), account ?? Depot, T(day), move) { AssetId = asset, Quantity = quantity, AmountEur = amount, FeeEur = fee };

    private static SecurityResult Run(int through, params SecurityBooking[] bookings) => SecurityCalculator.Calculate(new SecurityInput(bookings, Kinds, through));

    private static SecurityYear Year(SecurityResult r, int year, Guid? account = null) => r.Years.Single(y => y.Year == year && y.AccountId == (account ?? Depot));

    [Fact]
    public void Gewinn_ist_Erloes_minus_Verkaufsgebuehr_minus_Kaufpreis_mit_Kaufgebuehr()
    {
        var r = Run(2025, B("2025-01-10", SecurityMove.Buy, Share, 10, 1000, 1), B("2025-06-10", SecurityMove.Sell, Share, 10, 1200, 2));

        r.Disposals.Should().ContainSingle().Which.Should().BeEquivalentTo(new { ProceedsEur = 1200m, FeeEur = 2m, CostEur = 1001m, GainEur = 197m, TaxYear = 2025, Gap = (SecurityGap?)null });
        Year(r, 2025).Should().BeEquivalentTo(new { StockGains = 197m, StockLosses = 0m, Income = 197m, StockGainsWithin = 197m });
    }

    [Fact]
    public void Es_gibt_keine_Haltefrist_auch_nach_Jahren_ist_der_Gewinn_steuerpflichtig()
    {
        var r = Run(2025, B("2021-01-10", SecurityMove.Buy, Share, 1, 100), B("2025-06-10", SecurityMove.Sell, Share, 1, 150));
        Year(r, 2025).Income.Should().Be(50);
    }

    [Fact]
    public void Zuerst_gekauft_gilt_als_zuerst_verkauft_und_zwar_je_Depot()
    {
        var r = Run(2025,
            B("2024-01-10", SecurityMove.Buy, Share, 5, 500), B("2024-02-10", SecurityMove.Buy, Share, 5, 1000), B("2023-01-10", SecurityMove.Buy, Share, 5, 50, account: Second),
            B("2025-06-10", SecurityMove.Sell, Share, 6, 1200));

        r.Disposals.Select(d => (d.Quantity, d.CostEur, d.GainEur)).Should().Equal((5m, 500m, 500m), (1m, 200m, 0m));
        r.Holdings.Single(h => h.AccountId == Second).Quantity.Should().Be(5, "das andere Depot bleibt unberührt");
    }

    [Fact]
    public void Aufgeteilte_Gebuehren_und_Erloese_ergeben_zusammen_genau_den_gebuchten_Betrag()
    {
        var r = Run(2025, B("2024-01-10", SecurityMove.Buy, Share, 1, 100), B("2024-02-10", SecurityMove.Buy, Share, 1, 100), B("2024-03-10", SecurityMove.Buy, Share, 1, 100),
            B("2025-06-10", SecurityMove.Sell, Share, 3, 100, 1));
        r.Disposals.Sum(d => d.ProceedsEur).Should().Be(100);
        r.Disposals.Sum(d => d.FeeEur).Should().Be(1);
    }

    [Fact]
    public void Verkauf_nach_Mitternacht_deutscher_Zeit_zaehlt_ins_neue_Jahr()
    {
        var r = Run(2026, B("2025-01-10", SecurityMove.Buy, Share, 1, 100), B("2025-12-31T23:30:00Z", SecurityMove.Sell, Share, 1, 150));
        r.Disposals.Single().TaxYear.Should().Be(2026);
    }

    [Fact]
    public void Fehlt_der_Kauf_bleibt_der_Gewinn_unbekannt_und_zaehlt_nie_als_volle_Einnahme()
    {
        var r = Run(2025, B("2025-01-10", SecurityMove.Buy, Share, 1, 100), B("2025-06-10", SecurityMove.Sell, Share, 3, 600));

        var missing = r.Disposals.Single(d => d.Gap == SecurityGap.MissingPurchase);
        missing.Should().BeEquivalentTo(new { Quantity = 2m, ProceedsEur = 400m, CostEur = (decimal?)null, GainEur = (decimal?)null });
        Year(r, 2025).Should().BeEquivalentTo(new { Income = 100m, Unknown = 1 });
    }

    [Fact]
    public void Aktienverluste_mindern_nur_Aktiengewinne_und_wandern_ins_naechste_Jahr()
    {
        var r = Run(2026,
            B("2025-01-10", SecurityMove.Buy, Share, 2, 1000), B("2025-02-10", SecurityMove.Sell, Share, 1, 200), B("2025-03-10", SecurityMove.Distribution, Other, 0, 100),
            B("2026-02-10", SecurityMove.Sell, Share, 1, 1000));

        Year(r, 2025).Should().BeEquivalentTo(new { Income = 100m, StockLossOut = 300m, StockGainsWithin = 0m }, "die Dividende bleibt trotz Aktienverlust steuerpflichtig");
        Year(r, 2026).Should().BeEquivalentTo(new { StockLossIn = 300m, Income = 200m, StockGainsWithin = 200m, StockLossOut = 0m });
    }

    [Fact]
    public void Andere_Verluste_mindern_auch_Aktiengewinne()
    {
        var r = Run(2025,
            B("2025-01-10", SecurityMove.Buy, Share, 1, 100), B("2025-02-10", SecurityMove.Sell, Share, 1, 400),
            B("2025-01-10", SecurityMove.Buy, Warrant, 1, 500), B("2025-02-10", SecurityMove.Sell, Warrant, 1, 0));

        Year(r, 2025).Should().BeEquivalentTo(new { StockGains = 300m, OtherLosses = 500m, Income = 0m, OtherLossOut = 200m, StockLossOut = 0m, StockGainsWithin = 0m });
    }

    [Fact]
    public void Wertlos_ausgebuchte_Aktien_sind_ein_Aktienverlust()
    {
        var r = Run(2026, B("2025-01-10", SecurityMove.Buy, Share, 1, 100), B("2026-02-10", SecurityMove.Sell, Share, 1, 0));
        Year(r, 2026).StockLossOut.Should().Be(100);
    }

    [Theory]
    [InlineData(SecurityKind.EquityFund, 700)]
    [InlineData(SecurityKind.MixedFund, 850)]
    [InlineData(SecurityKind.PropertyFund, 400)]
    [InlineData(SecurityKind.ForeignPropertyFund, 200)]
    [InlineData(SecurityKind.OtherFund, 1000)]
    public void Bei_Fonds_bleibt_je_nach_Art_ein_Teil_steuerfrei(SecurityKind kind, int taxable)
    {
        var kinds = new Dictionary<Guid, SecurityKind> { [Fund] = kind };
        var r = SecurityCalculator.Calculate(new SecurityInput(
            [B("2025-01-10", SecurityMove.Buy, Fund, 1, 1000), B("2025-05-10", SecurityMove.Distribution, Fund, 0, 200), B("2025-06-10", SecurityMove.Sell, Fund, 1, 1800)], kinds, 2025));

        Year(r, 2025).Income.Should().Be(taxable);
        Year(r, 2025).Funds.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Kind = kind, Distributions = 200m, Gains = 800m, Losses = 0m });
        r.Disposals.Single().GainEur.Should().Be(800, "die Einzelaufstellung nennt den Betrag vor der Teilfreistellung, so wie die Anlage KAP-INV");
    }

    [Fact]
    public void Auch_ein_Fondsverlust_zaehlt_nur_zum_steuerpflichtigen_Teil_und_ist_kein_Aktienverlust()
    {
        var r = Run(2025, B("2025-01-10", SecurityMove.Buy, Fund, 1, 1000), B("2025-06-10", SecurityMove.Sell, Fund, 1, 900));
        Year(r, 2025).Should().BeEquivalentTo(new { Income = 0m, OtherLossOut = 70m, StockLossOut = 0m });
    }

    // ---- Vorabpauschale (§ 18 InvStG) ----

    private static SecurityResult WithPrices(int through, FundPrice[] prices, params SecurityBooking[] bookings) =>
        SecurityCalculator.Calculate(new SecurityInput(bookings, Kinds, through) { FundPrices = prices.ToDictionary(p => (p.AssetId, p.Year)) });

    [Fact]
    public void Vorabpauschale_fliesst_im_Folgejahr_zu_und_mindert_spaeter_den_Gewinn_in_voller_Hoehe()
    {
        // Basiszins 2025: 2,53 %. 100 € × 70 % × 2,53 % = 1,771 € je Anteil.
        var r = WithPrices(2026, [new(Fund, 2025, 100, 120)], B("2024-05-10", SecurityMove.Buy, Fund, 10, 900), B("2026-06-10", SecurityMove.Sell, Fund, 10, 1300));

        Year(r, 2025).Funds.Should().BeEmpty();
        Year(r, 2026).Funds.Single().Should().BeEquivalentTo(new { Advance = 17.71m, Gains = 382.29m });
        Year(r, 2026).Income.Should().Be(0.7m * 400m);
        r.Disposals.Single().AdvanceEur.Should().Be(17.71m);
    }

    [Fact]
    public void Im_Kaufjahr_zaehlt_ein_Zwoelftel_weniger_fuer_jeden_vollen_Monat_vor_dem_Kauf()
    {
        var r = WithPrices(2026, [new(Fund, 2025, 100, 120)], B("2025-04-20", SecurityMove.Buy, Fund, 12, 1300));
        r.Incomes.Single(i => i.Type == SecurityIncomeType.Advance).AmountEur.Should().Be(12 * 1.771m * 9 / 12);
    }

    [Fact]
    public void Vorabpauschale_ist_hoechstens_die_Wertsteigerung_und_nie_negativ()
    {
        WithPrices(2026, [new(Fund, 2025, 100, 101)], B("2024-05-10", SecurityMove.Buy, Fund, 1, 90)).Incomes.Single().AmountEur.Should().Be(1);
        WithPrices(2026, [new(Fund, 2025, 100, 80)], B("2024-05-10", SecurityMove.Buy, Fund, 1, 90)).Incomes.Should().BeEmpty();
    }

    [Fact]
    public void Ausschuettungen_des_Jahres_mindern_die_Vorabpauschale()
    {
        var r = WithPrices(2026, [new(Fund, 2025, 100, 120)], B("2024-05-10", SecurityMove.Buy, Fund, 10, 900), B("2025-06-10", SecurityMove.Distribution, Fund, 0, 10));
        r.Incomes.Single(i => i.Type == SecurityIncomeType.Advance).AmountEur.Should().Be(7.71m);
    }

    [Fact]
    public void Bei_negativem_Basiszins_gibt_es_keine_Vorabpauschale_und_keine_Rueckfrage()
    {
        var r = Run(2023, B("2021-05-10", SecurityMove.Buy, Fund, 10, 900));
        r.MissingPrices.Should().BeEmpty();
        r.Incomes.Should().BeEmpty();
    }

    [Fact]
    public void Ohne_Fondspreise_nennt_das_Ergebnis_die_fehlenden_Jahre_statt_0_anzunehmen()
    {
        var r = Run(2026, B("2024-05-10", SecurityMove.Buy, Fund, 10, 900), B("2026-06-10", SecurityMove.Sell, Fund, 10, 1300));
        r.MissingPrices.Select(m => (m.AssetId, m.Year, m.Quantity)).Should().Equal((Fund, 2024, 10m), (Fund, 2025, 10m));
        r.Disposals.Single().AdvanceMissing.Should().BeTrue();
    }

    [Fact]
    public void Fonds_aus_der_Zeit_vor_2018_werden_nicht_geraten()
    {
        var r = Run(2025, B("2017-05-10", SecurityMove.Buy, Fund, 1, 50), B("2025-06-10", SecurityMove.Sell, Fund, 1, 100));
        r.Disposals.Single().Should().BeEquivalentTo(new { Gap = SecurityGap.FundBefore2018, GainEur = (decimal?)null });
    }

    // ---- Kapitalmaßnahmen ----

    [Fact]
    public void Ein_Aktiensplit_aendert_die_Stueckzahl_aber_weder_Kaufpreis_noch_Kauftag()
    {
        var r = Run(2025, B("2024-01-10", SecurityMove.Buy, Share, 2, 1000), B("2024-06-10", SecurityMove.Split, Share, 18, 0), B("2025-06-10", SecurityMove.Sell, Share, 10, 700));
        r.Disposals.Single().Should().BeEquivalentTo(new { CostEur = 500m, GainEur = 200m, AcquiredOn = new DateOnly(2024, 1, 10) });
        r.Holdings.Single().Quantity.Should().Be(10);
    }

    [Fact]
    public void Ein_Umtausch_nimmt_Kaufpreis_und_Kauftag_mit()
    {
        var swap = B("2024-06-10", SecurityMove.Exchange, Share, 4, 0) with { ToAssetId = Other, ToQuantity = 1 };
        var r = Run(2025, B("2024-01-10", SecurityMove.Buy, Share, 4, 1000), swap, B("2025-06-10", SecurityMove.Sell, Other, 1, 1500));

        r.Disposals.Single().Should().BeEquivalentTo(new { AssetId = Other, CostEur = 1000m, GainEur = 500m, AcquiredOn = new DateOnly(2024, 1, 10) });
        r.Holdings.Should().BeEmpty();
    }

    [Fact]
    public void Eine_Zuteilung_ohne_Kaufpreis_kostet_0_und_ist_selbst_kein_Ertrag()
    {
        var r = Run(2025, B("2024-06-10", SecurityMove.Buy, Other, 3, 0), B("2025-06-10", SecurityMove.Sell, Other, 3, 90));
        Year(r, 2024).Income.Should().Be(0);
        r.Disposals.Single().GainEur.Should().Be(90);
    }

    [Fact]
    public void Umtausch_ohne_bekannten_Kauf_bleibt_unbekannt()
    {
        var swap = B("2024-06-10", SecurityMove.Exchange, Share, 4, 0) with { ToAssetId = Other, ToQuantity = 2 };
        var r = Run(2025, B("2024-01-10", SecurityMove.Buy, Share, 2, 500), swap, B("2025-06-10", SecurityMove.Sell, Other, 2, 1000));
        r.Disposals.Select(d => (d.Quantity, d.CostEur)).Should().BeEquivalentTo([(1m, (decimal?)500m), (1m, null)]);
    }

    [Fact]
    public void Ein_Umzug_in_ein_anderes_Depot_ist_kein_Verkauf()
    {
        var move = B("2024-06-10", SecurityMove.Exchange, Share, 4, 0) with { ToAccountId = Second, ToQuantity = 4 };
        var r = Run(2025, B("2024-01-10", SecurityMove.Buy, Share, 4, 1000), move, B("2025-06-10", SecurityMove.Sell, Share, 4, 1500, account: Second));
        r.Disposals.Should().ContainSingle().Which.Should().BeEquivalentTo(new { AccountId = Second, CostEur = 1000m, GainEur = 500m, AcquiredOn = new DateOnly(2024, 1, 10) });
        Year(r, 2025, Second).Income.Should().Be(500);
    }

    [Fact]
    public void Ein_Abgang_ohne_Verkauf_mindert_nur_den_Bestand()
    {
        var r = Run(2025, B("2024-01-10", SecurityMove.Buy, Share, 4, 1000), B("2025-01-10", SecurityMove.Remove, Share, 1, 0));
        r.Disposals.Should().BeEmpty();
        r.Holdings.Single().Should().BeEquivalentTo(new { Quantity = 3m, CostEur = 750m });
    }

    [Fact]
    public void Die_Vorabpauschale_laut_Broker_geht_vor_und_verteilt_sich_nach_Haltezeit()
    {
        var r = SecurityCalculator.Calculate(new SecurityInput(
            [B("2024-05-10", SecurityMove.Buy, Fund, 1, 100), B("2025-07-10", SecurityMove.Buy, Fund, 2, 200), B("2026-02-10", SecurityMove.Sell, Fund, 1, 150)], Kinds, 2026)
        { StatedAdvances = new Dictionary<(Guid, Guid, int), decimal> { [(Depot, Fund, 2024)] = 0m, [(Depot, Fund, 2025)] = 10m } });
        r.MissingPrices.Should().BeEmpty();
        r.Disposals.Single().AdvanceEur.Should().Be(5, "ein ganzes Jahr und zwei halbe teilen sich 10 €");
    }

    // ---- Sonderfälle ----

    [Fact]
    public void Gold_mit_Lieferanspruch_ist_nach_einem_Jahr_steuerfrei_und_zaehlt_nie_als_Kapitalertrag()
    {
        var r = Run(2025, B("2024-01-10", SecurityMove.Buy, Gold, 1, 100), B("2025-01-05", SecurityMove.Buy, Gold, 1, 200), B("2025-06-10", SecurityMove.Sell, Gold, 2, 600));

        r.Disposals.Select(d => (d.GainEur, d.TaxFree)).Should().Equal((200m, true), (100m, false));
        Year(r, 2025).Should().BeEquivalentTo(new { Income = 0m, PrivateSales = 100m });
    }

    [Fact]
    public void Aktien_aus_der_Zeit_vor_2009_sind_steuerfrei()
    {
        var r = Run(2025, B("2008-05-10", SecurityMove.Buy, Share, 1, 10), B("2025-06-10", SecurityMove.Sell, Share, 1, 100));
        r.Disposals.Single().TaxFree.Should().BeTrue();
        Year(r, 2025).Income.Should().Be(0);
    }

    [Fact]
    public void Zinsen_und_einbehaltene_Steuer_stehen_je_Konto_und_Jahr()
    {
        var r = Run(2025, B("2025-03-01", SecurityMove.Interest, null, 0, 40), B("2025-03-01", SecurityMove.TaxWithheld, null, 0, 10.55m), B("2025-04-01", SecurityMove.TaxRefunded, null, 0, 3m));
        Year(r, 2025).Should().BeEquivalentTo(new { Interest = 40m, Income = 40m, TaxWithheld = 10.55m, TaxRefunded = 3m });
    }

    [Fact]
    public void Spaetere_Buchungen_aendern_ein_frueheres_Jahr_nicht()
    {
        SecurityBooking[] bookings = [B("2024-01-10", SecurityMove.Buy, Share, 2, 100), B("2024-06-10", SecurityMove.Sell, Share, 1, 80), B("2025-06-10", SecurityMove.Sell, Share, 1, 10)];
        Year(Run(2025, bookings), 2024).Should().BeEquivalentTo(Year(Run(2024, bookings[..2]), 2024));
    }

    [Fact]
    public void Zufaellige_Folgen_verlieren_weder_Stuecke_noch_Kaufpreis()
    {
        var random = new Random(20);
        for (var round = 0; round < 200; round++)
        {
            var bookings = new List<SecurityBooking>();
            decimal bought = 0, sold = 0, paid = 0;
            for (var i = 0; i < 30; i++)
            {
                var day = new DateTime(2022, 1, 3).AddDays(i * 40).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                var held = bought - sold;
                if (held > 0 && random.Next(2) == 0)
                {
                    var q = Math.Round(held * random.Next(1, 100) / 100m, 6);
                    if (q == 0) continue;
                    bookings.Add(B(day, SecurityMove.Sell, Share, q, random.Next(1, 900)));
                    sold += q;
                }
                else
                {
                    decimal q = random.Next(1, 5000) / 1000m, a = random.Next(1, 90000) / 100m;
                    bookings.Add(B(day, SecurityMove.Buy, Share, q, a));
                    (bought, paid) = (bought + q, paid + a);
                }
            }

            var r = Run(2026, [.. bookings]);
            r.Disposals.Should().OnlyContain(d => d.Gap == null);
            (r.Disposals.Sum(d => d.Quantity) + r.Holdings.Sum(h => h.Quantity)).Should().Be(bought);
            (r.Disposals.Sum(d => d.CostEur!.Value) + r.Holdings.Sum(h => h.CostEur!.Value)).Should().BeApproximately(paid, 0.0000001m);
        }
    }
}
