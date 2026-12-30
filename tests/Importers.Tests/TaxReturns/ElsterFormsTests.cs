using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.TaxEngine.IncomeTax;
using KryptoSteuer.TaxEngine.Securities;

namespace KryptoSteuer.Importers.Tests.TaxReturns;

/// <summary>Welche Zeile welchen Wert bekommt. Zeilennummern aus den amtlichen Vordrucken 2025 (formulare-bfinv.de).</summary>
public sealed class ElsterFormsTests
{
    private static readonly ProfileData Person = new()
    {
        FirstName = "Alex", LastName = "Muster", BirthDate = new DateOnly(1990, 5, 17), TaxId = "86095742719", TaxNumber = "123/456/78901", TaxOffice = "Musterstadt",
        Street = "Musterweg", HouseNumber = "1", PostalCode = "12345", City = "Musterstadt", State = "BY", Religion = "VD", MaritalStatus = "single",
        Iban = "DE89370400440532013000", Occupation = "Technik",
    };

    private static DisposalRow Sale(string asset, decimal proceeds, decimal cost, decimal fee = 0m) =>
        new(asset, "Börse", 1m, new DateOnly(2025, 1, 10), new DateOnly(2025, 3, 5), 54, cost, proceeds, fee, proceeds - cost - fee, true, "", "", "x");

    private static IReadOnlyList<ElsterForm> Build(CryptoFacts facts, ReturnInputs? inputs = null, int year = 2025, IncomeTaxEstimate? estimate = null, params ReturnArea[] areas) =>
        ElsterForms.Build(year, Person, areas.Length == 0 ? Enum.GetValues<ReturnArea>().ToHashSet() : [.. areas], inputs ?? new ReturnInputs(), facts, estimate);

    private static string? Value(IReadOnlyList<ElsterForm> forms, string form, string line) =>
        forms.FirstOrDefault(f => f.Name == form)?.Lines.FirstOrDefault(l => l.Line == line)?.Copy;

    private static CryptoFacts WithForeign(ForeignCapital foreign) => new() { Securities = new(foreign, ["Depot B"], 0m, [], 0m, 0, 0, false) };

    [Fact]
    public void Depot_ohne_Steuerabzug_fuellt_KAP_und_KAP_INV_je_Fondsart()
    {
        var foreign = new ForeignCapital(120m, 300m, 50m, 30m, [new(SecurityKind.EquityFund, 10m, 5m, 200m, 20m), new(SecurityKind.OtherFund, 7m, 0m, 0m, 9m)]);
        var f = Build(WithForeign(foreign));
        new[] { "19", "20", "22", "23" }.Select(l => Value(f, "Anlage KAP", l)).Should().Equal("370", "300", "30", "50");
        new[] { "4", "8", "9", "14", "26" }.Select(l => Value(f, "Anlage KAP-INV", l)).Should().Equal("10", "7", "5", "180", "-9");
        ReturnEstimate.Input(2025, Person, Enum.GetValues<ReturnArea>().ToHashSet(), new(), WithForeign(foreign)).Capital.ForeignFunds.Should().Be((195m * 0.7m) - 2m);
    }

    [Fact]
    public void Eigene_Eintragungen_zum_Auslandsdepot_gehen_vor()
    {
        var f = Build(WithForeign(new(120m, 300m, 0m, 0m, [])), new ReturnInputs { ForeignIncome = 40m, ForeignFundGains = -15m });
        Value(f, "Anlage KAP", "19").Should().Be("40");
        Value(f, "Anlage KAP", "20").Should().BeNull();
        Value(f, "Anlage KAP-INV", "14").Should().Be("-15");
    }

    [Fact]
    public void Paar_fuellt_manche_Vordrucke_gemeinsam_und_andere_je_Person_aus()
    {
        var all = Enum.GetValues<ReturnArea>().ToHashSet();
        var kim = new ElsterForms.Filer("Kim", Person with { FirstName = "Kim", MarriedSince = new DateOnly(2020, 5, 2) }, all,
            new ReturnInputs { GrossWage = 40_000m, PensionEmployee = 3_000m, CraftsmenLabour = 500m, DomesticIncome = 100m },
            new CryptoFacts { Disposals = [Sale("BTC", 5000m, 3000m)], LossCarryIn = 50m });
        var alex = new ElsterForms.Filer("Alex", Person, all,
            new ReturnInputs { GrossWage = 30_000m, PensionEmployee = 2_000m, CraftsmenLabour = 300m, Donations = 80m },
            new CryptoFacts { Disposals = [Sale("ETH", 2000m, 900m), Sale("SOL", 700m, 500m)] });
        var f = ElsterForms.Build(2025, [kim, alex], null);

        Value(f, "Hauptvordruck ESt 1 A", "10").Should().Be("Kim");
        Value(f, "Hauptvordruck ESt 1 A", "18").Should().Be("02.05.2020");
        Value(f, "Hauptvordruck ESt 1 A", "22").Should().Be("Alex");
        Value(f, "Anlage N · Kim", "5").Should().Be("40000");
        Value(f, "Anlage N · Alex", "5").Should().Be("30000");
        f.Single(x => x.Name == "Anlage Vorsorgeaufwand").Lines.Where(l => l.Line == "4").Select(l => (l.Label, l.Copy))
            .Should().Equal(("Kim: Rentenversicherung, Arbeitnehmeranteil", "3000"), ("Alex: Rentenversicherung, Arbeitnehmeranteil", "2000"));
        // Ein Verkauf steht einzeln, die der zweiten Person als Summe in ihrer Spalte.
        f.Single(x => x.Name == "Anlage SO").Lines.Where(l => l.Line is "48" or "58" or "59").Select(l => l.Copy).Should().Equal("5000", "2000", "1300");
        f.Should().ContainSingle(x => x.Name == "Anlage KAP · Kim").And.NotContain(x => x.Name == "Anlage KAP · Alex");
        Value(f, "Anlage Haushaltsnahe Aufwendungen", "6").Should().Be("800");
        Value(f, "Anlage Sonderausgaben", "5").Should().Be("80");
        f.Single(x => x.Name == "Anlage Sonstiges").Lines.Should().ContainSingle().Which.Label.Should().StartWith("Kim:");
    }

    [Fact]
    public void Hauptvordruck_kommt_aus_dem_Profil()
    {
        var f = Build(new CryptoFacts());
        Value(f, "Hauptvordruck ESt 1 A", "8").Should().Be("86095742719");
        Value(f, "Hauptvordruck ESt 1 A", "9").Should().Be("Muster");
        Value(f, "Hauptvordruck ESt 1 A", "30").Should().Be("DE89370400440532013000");
    }

    [Fact]
    public void Verkaeufe_ueber_der_Freigrenze_erster_einzeln_Rest_als_Summe()
    {
        var f = Build(new CryptoFacts { Disposals = [Sale("BTC", 5000.90m, 3000.10m, 10.20m), Sale("ETH", 900m, 1000m), Sale("SOL", 300.50m, 100m)] });
        Value(f, "Anlage SO", "45").Should().Be("1");
        Value(f, "Anlage SO", "46").Should().Be("BTC");
        Value(f, "Anlage SO", "47").Should().Be("10.01.2025 / 05.03.2025");
        // Rundung zugunsten: Erlös ab, Kosten auf
        Value(f, "Anlage SO", "48").Should().Be("5000");
        Value(f, "Anlage SO", "49").Should().Be("3001");
        Value(f, "Anlage SO", "50").Should().Be("11");
        Value(f, "Anlage SO", "51").Should().Be("1988");
        Value(f, "Anlage SO", "58").Should().Be("1988");
        Value(f, "Anlage SO", "59").Should().Be("100");   // −100 + 200,50, abgerundet
    }

    [Fact]
    public void Werte_der_Lohnbelege_landen_in_ihren_Zeilen()
    {
        var f = Build(new CryptoFacts(), new ReturnInputs
        {
            GrossWage = 42000m, PensionEmployee = 3906m, PensionEmployer = 3700m, WageReplacement = 812.90m, CommuteKilometres = 40, CommuteDays = 220, CommuteByCar = true,
            CommuteTaxFree = 120m, CommuteFlatTaxed = 60m, HealthSubsidy = 4500m, CareSubsidy = 900m,
        });
        Value(f, "Anlage N", "20").Should().Be("812");
        f.Single(x => x.Name == "Anlage N").Lines.Where(l => l.Line == "51").Select(l => l.Copy).Should().Equal("120", "60");
        Value(f, "Anlage Vorsorgeaufwand", "9").Should().Be("3700");
        Value(f, "Anlage Vorsorgeaufwand", "34").Should().Be("4500");
        Value(f, "Anlage Vorsorgeaufwand", "36").Should().Be("900");
    }

    [Fact]
    public void Unter_der_Freigrenze_ist_nichts_einzutragen_Verluste_immer()
    {
        var below = Build(new CryptoFacts { Disposals = [Sale("BTC", 1500m, 1000m)], Section23BelowLimit = true, Section22Income = 100m, Section22BelowLimit = true });
        below.Should().NotContain(x => x.Name == "Anlage SO");

        var loss = Build(new CryptoFacts { Disposals = [Sale("BTC", 1000m, 1500.50m)], Section23BelowLimit = true });
        Value(loss, "Anlage SO", "58").Should().Be("-501");
    }

    [Fact]
    public void Staking_ueber_256_Euro()
    {
        var f = Build(new CryptoFacts { Section22Income = 400.90m, Section22Expenses = 20.10m });
        Value(f, "Anlage SO", "14").Should().Be("1");
        Value(f, "Anlage SO", "15").Should().Be("400");
        Value(f, "Anlage SO", "18").Should().Be("400");
        Value(f, "Anlage SO", "19").Should().Be("21");
        Value(f, "Anlage SO", "20").Should().Be("379");
    }

    [Fact]
    public void Futures_stehen_netto_in_Zeile_19_und_Verluste_zusaetzlich_in_Zeile_22()
    {
        var f = Build(new CryptoFacts { FuturesNet = -1500.40m, FuturesLosses = 4000.20m },
            new ReturnInputs { ForeignIncome = 100m, ForeignStockGains = 300m, ForeignStockLosses = 50m });
        Value(f, "Anlage KAP", "19").Should().Be("-1151");   // −1.500,40 + 100 + 300 − 50
        Value(f, "Anlage KAP", "20").Should().Be("300");
        Value(f, "Anlage KAP", "22").Should().Be("4001");
        Value(f, "Anlage KAP", "23").Should().Be("50");
    }

    [Fact]
    public void Steuerbescheinigung_und_Guenstigerpruefung()
    {
        var inputs = new ReturnInputs { DomesticIncome = 3000m, AllowanceUsed = 1000m, AllowanceUsedElsewhere = 0m, WithheldTax = 500.12m, WithheldSoli = 27.5m };
        var f = Build(new CryptoFacts(), inputs);
        Value(f, "Anlage KAP", "4").Should().BeNull();
        Value(f, "Anlage KAP", "5").Should().Be("1");
        Value(f, "Anlage KAP", "7").Should().Be("3000");
        Value(f, "Anlage KAP", "16").Should().Be("1000");
        Value(f, "Anlage KAP", "37").Should().Be("500,12");

        var estimate = IncomeTaxEstimator.Estimate(new IncomeTaxInput { Year = 2025, Capital = new CapitalInput { DomesticIncome = 3000m, WithheldTax = 500m } })!;
        Value(Build(new CryptoFacts(), inputs, estimate: estimate), "Anlage KAP", "4").Should().Be("1");
    }

    [Fact]
    public void Fonds_im_Ausland_stehen_in_der_Anlage_KAP_INV()
    {
        var f = Build(new CryptoFacts(), new ReturnInputs { ForeignFundDistributions = 80m, ForeignFundGains = -200m });
        Value(f, "Anlage KAP-INV", "4").Should().Be("80");
        Value(f, "Anlage KAP-INV", "14").Should().Be("-200");
        f.Should().NotContain(x => x.Name == "Anlage KAP");
    }

    [Fact]
    public void Werbungskosten_nur_wenn_sie_den_Pauschbetrag_uebersteigen()
    {
        var wage = new ReturnInputs { GrossWage = 40000m, WageTax = 4300.55m, WorkEquipment = 300m };
        Value(Build(new CryptoFacts(), wage), "Anlage N", "6").Should().Be("4300,55");
        Value(Build(new CryptoFacts(), wage), "Anlage N", "54").Should().BeNull();
        Value(Build(new CryptoFacts(), wage with { CommuteKilometres = 30, CommuteDays = 200 }), "Anlage N", "54").Should().Be("300");
        // Amtlicher Vordruck 2025: Tage in Zeile 29, Kilometer in 30, davon Pkw in 31 oder andere Verkehrsmittel in 33, Sonstiges ab 62.
        var trip = Build(new CryptoFacts(), wage with { CommuteKilometres = 30, CommuteDays = 200, OtherWorkExpenses = 45 });
        new[] { "29", "30", "31", "33", "62" }.Select(l => Value(trip, "Anlage N", l)).Should().Equal("200", "30", "30", null, "45");
        Value(Build(new CryptoFacts(), wage with { CommuteKilometres = 30, CommuteDays = 200, CommuteByCar = false }), "Anlage N", "33").Should().Be("30");
    }

    [Fact]
    public void Nur_gewaehlte_Bereiche_erscheinen()
    {
        var facts = new CryptoFacts { FuturesNet = 5000m, Disposals = [Sale("BTC", 5000m, 1000m)] };
        var f = Build(facts, areas: ReturnArea.CryptoSpot);
        f.Select(x => x.Name).Should().Equal("Hauptvordruck ESt 1 A", "Anlage SO");
    }

    [Fact]
    public void Ohne_abgeglichenen_Vordruck_keine_Zeilennummern()
    {
        var f = Build(new CryptoFacts { FuturesNet = 5000m }, year: 2026);
        f.SelectMany(x => x.Lines).Should().OnlyContain(l => l.Line == null);
        ElsterForms.LinesVerified(2025).Should().BeTrue();
        ElsterForms.LinesVerified(2026).Should().BeFalse();
    }

    [Fact]
    public void Andere_private_Verkaeufe_stehen_auch_ohne_Coins_in_der_Anlage_SO()
    {
        var gold = Build(new CryptoFacts { OtherPrivateSales = 1500.90m });
        gold.Single(f => f.Name == "Anlage SO").Lines.Select(l => (l.Line, l.Copy)).Should().Equal(("59", "1500"));
        gold.Single(f => f.Name == "Anlage SO").Lines[0].Hint.Should().Contain("eigenen Aufstellung");

        var both = Build(new CryptoFacts { Disposals = [Sale("BTC", 5000m, 3000m)], OtherPrivateSales = 700m });
        Value(both, "Anlage SO", "58").Should().Be("2000");
        Value(both, "Anlage SO", "59").Should().Be("700");
        Build(new CryptoFacts { OtherPrivateSales = 300m, Section23BelowLimit = true }).Should().NotContain(f => f.Name == "Anlage SO", "unter der Freigrenze entfällt die Eintragung");
    }

    private static ReturnBenefit Limit(CryptoFacts facts, ReturnInputs inputs)
    {
        var areas = new HashSet<ReturnArea> { ReturnArea.CryptoSpot };
        return ReturnEstimate.Benefits(ReturnEstimate.Input(2025, Person, areas, inputs, facts), null, areas, inputs, facts).Single(b => b.LegalBasis == "§ 23 Abs. 3 Satz 5 EStG");
    }

    [Fact]
    public void Freigrenze_nennt_was_mitzaehlt_und_was_noch_offen_ist()
    {
        var facts = new CryptoFacts { Disposals = [Sale("BTC", 1500m, 1300m)], Section23BelowLimit = true, Basis = new(1000m, 3, [], [], false) };
        var sure = Limit(facts, new ReturnInputs { Answers = new Dictionary<string, string> { ["othersales"] = Answer.No } });
        sure.Title.Should().Be("Krypto-Gewinn bleibt steuerfrei");
        sure.Text.Should().Be("200,00 € von weniger als 1.000 €. Gezählt sind 3 Konten in der App. Aktien, Fonds und Futures nutzen diese Grenze nicht.");
        sure.Question.Should().BeNull();

        var asked = Limit(facts, new ReturnInputs());
        asked.Title.Should().Be("Krypto-Gewinn liegt bisher unter der Freigrenze");
        asked.Text.Should().EndWith("Offen ist, ob du außerhalb der App etwas verkauft hast, zum Beispiel Gold.");
        asked.Question.Should().Be("othersales");

        var parts = Limit(facts with { OtherPrivateSales = 450m, Basis = new(1000m, 1, ["Börse A"], ["Wallet B"], false) }, new ReturnInputs { OtherPrivateSales = 300m });
        parts.Title.Should().Be("Gewinn aus privaten Verkäufen liegt bisher unter der Freigrenze");
        parts.Text.Should().StartWith("650,00 € von weniger als 1.000 €: Coins 200,00 €, Gold-Papiere und Ähnliches aus deinen Depots 150,00 €, deine Angabe zu anderen Verkäufen 300,00 €. Gezählt ist 1 Konto")
            .And.Contain("Es fehlen noch Buchungen von Börse A.").And.Contain("Ohne Buchungen: Wallet B.");
    }
}
