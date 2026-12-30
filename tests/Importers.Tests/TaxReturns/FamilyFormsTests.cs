using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.Importers.Tests.TaxReturns;

/// <summary>Kinder, Rente, Versicherungen, Behinderung und Pflege: Zeilen der Vordrucke 2025 und was in die Rechnung geht. Alle Angaben sind erfunden.</summary>
public sealed class FamilyFormsTests
{
    private static readonly IReadOnlySet<ReturnArea> All = Enum.GetValues<ReturnArea>().ToHashSet();

    private static ElsterForms.Filer Filer(string name, ReturnInputs i) => new(name, new ProfileData { FirstName = name }, All, i, new CryptoFacts());

    private static IReadOnlyList<ElsterForm> Build(params ElsterForms.Filer[] filers) => ElsterForms.Build(2025, filers, null);

    private static string? Value(IReadOnlyList<ElsterForm> forms, string form, string line, string label = "") =>
        forms.FirstOrDefault(f => f.Name == form)?.Lines.FirstOrDefault(l => l.Line == line && l.Label.Contains(label, StringComparison.Ordinal))?.Copy;

    private static ReturnChild Child(string name, int year, OtherParent other = OtherParent.Elsewhere) => new() { Name = name, BirthDate = new DateOnly(year, 5, 4), TaxId = "86095742719", OtherParent = other };

    [Theory]
    [InlineData("2025-08-20", null, 5)]  // ab dem Monat der Geburt
    [InlineData("2026-01-01", null, 0)]
    [InlineData("2007-05-04", null, 5)]  // 18 im Mai: Mai zählt noch
    [InlineData("2007-05-01", null, 4)]  // vollendet am 30. April
    [InlineData("2007-05-04", 4, 9)]
    [InlineData("2003-05-04", 12, 12)]
    [InlineData("2000-05-04", 12, 5)]    // 25 im Mai
    [InlineData("1999-05-04", 12, 0)]
    public void Monate_mit_Anspruch(string born, int? training, int expected) =>
        new ReturnChild { BirthDate = DateOnly.Parse(born, System.Globalization.CultureInfo.InvariantCulture), TrainingMonths = training }.Months(2025).Should().Be(expected);

    [Fact]
    public void Gemeinsame_Kinder_zaehlen_zusammen_ganz_und_einzeln_je_zur_Haelfte()
    {
        ReturnChild[] mine = [Child("Mia", 2018, OtherParent.Spouse) with { Childcare = 1_000m }, Child("Ben", 2015)];
        ReturnChild[] theirs = [Child("mia ", 2018, OtherParent.Spouse) with { Childcare = 1_000m }, Child("Lea", 2014)];

        ReturnEstimate.Children(2025, true, mine, theirs).Select(c => (c.Born.Year, c.Parts, c.Childcare)).Should().Equal((2018, 2, 1_000m), (2015, 1, 0m), (2014, 1, 0m));
        ReturnEstimate.Children(2025, false, mine, []).Select(c => c.Parts).Should().Equal(1, 1);
        // Die andere Person bekommt für das gemeinsame Kind ihre Hälfte, aber nicht die Kosten, die sie nicht getragen hat.
        ReturnEstimate.Children(2025, false, [], mine).Select(c => (c.Born.Year, c.Parts, c.Childcare)).Should().Equal((2018, 1, 0m));
        ReturnEstimate.Children(2025, false, [Child("Ida", 2018, OtherParent.None)]).Single().Parts.Should().Be(2);
        ReturnEstimate.Children(2025, false, [Child("Tom", 2010) with { Childcare = 900m }]).Single().Childcare.Should().Be(0m, "mit 15 zählt keine Betreuung mehr");
    }

    [Fact]
    public void Jedes_Kind_hat_einen_eigenen_Vordruck()
    {
        var child = Child("Mia", 2018, OtherParent.Spouse) with { Childcare = 1_200.20m, SchoolFees = 800m };
        var alone = Build(Filer("Kim", new ReturnInputs { Children = [child with { OtherParent = OtherParent.Elsewhere }], SingleParent = true }));
        const string Mia = "Anlage Kind · Mia";
        Value(alone, Mia, "4").Should().Be("86095742719");
        Value(alone, Mia, "6", "Kindergeld").Should().Be("1530");
        Value(alone, Mia, "11").Should().NotBeNull();
        Value(alone, Mia, "45").Should().NotBeNull();
        Value(alone, Mia, "56").Should().Be("800");
        Value(alone, Mia, "67").Should().Be("1201");

        var joint = Build(Filer("Kim", new ReturnInputs { Children = [child], SingleParent = true }), Filer("Alex", new ReturnInputs { Children = [child, Child("Ben", 2015)] }));
        joint.Select(f => f.Name).Where(n => n.StartsWith("Anlage Kind", StringComparison.Ordinal)).Should().Equal(Mia, "Anlage Kind · Ben");
        Value(joint, Mia, "6", "Kindergeld").Should().Be("3060");
        Value(joint, Mia, "11").Should().BeNull();
        Value(joint, Mia, "45").Should().BeNull();
    }

    [Fact]
    public void Volljaehriges_Kind_in_Ausbildung_mit_eigener_Wohnung()
    {
        var f = Build(Filer("Kim", new ReturnInputs { Children = [Child("Tom", 2004) with { TrainingMonths = 9, AwayMonths = 6, DisabilityGrade = 80 }] }));
        Value(f, "Anlage Kind · Tom", "16").Should().Be("9 Monate");
        Value(f, "Anlage Kind · Tom", "52").Should().Be("6 Monate");
        Value(f, "Anlage Kind · Tom", "59").Should().Be("80");
        Value(f, "Anlage Kind · Tom", "64").Should().Be("1");
    }

    [Fact]
    public void Lohnersatz_Rente_und_Versicherungen_stehen_in_ihren_Zeilen()
    {
        var kim = new ReturnInputs { TransferPayments = 3_600m, SavingsBonus = true, LiabilityInsurance = 150m, DisabilityInsurance = 400m, HealthExtra = 90m, BasicPension = 1_200m, HomeStudy = 1_260m, TravelCosts = 200m };
        var alex = new ReturnInputs { PensionGross = 18_000m, PensionIncrease = 1_500m, PensionStartYear = 2019, HealthSelf = 1_400m, CareSelf = 600m, HealthSelfSubsidy = 0m, LiabilityInsurance = 50m };
        var f = Build(Filer("Kim", kim), Filer("Alex", alex));

        Value(f, "Hauptvordruck ESt 1 A", "34", "Kim").Should().Be("1");
        Value(f, "Hauptvordruck ESt 1 A", "35", "Kim").Should().Be("3600");
        new[] { "4", "5", "6" }.Select(l => Value(f, "Anlage R · Alex", l)).Should().Equal("18000", "1500", "2019");
        f.Should().NotContain(x => x.Name == "Anlage R · Kim");
        const string Provisions = "Anlage Vorsorgeaufwand";
        new[] { "8", "22" }.Select(l => Value(f, Provisions, l, "Kim")).Should().Equal("1200", "90");
        new[] { "16", "18" }.Select(l => Value(f, Provisions, l, "Alex")).Should().Equal("1400", "600");
        new[] { "45", "46" }.Select(l => Value(f, Provisions, l)).Should().Equal("400", "200");
        Value(f, "Anlage N · Kim", "57").Should().Be("1260");
        Value(f, "Anlage N · Kim", "69").Should().Be("200");
    }

    [Fact]
    public void Behinderung_und_Pflege_stehen_je_Person_andere_Kosten_als_Summe()
    {
        var f = Build(
            Filer("Kim", new ReturnInputs { DisabilityGrade = 50, CareGrade = 4, FuneralCosts = 2_000m }),
            Filer("Alex", new ReturnInputs { DisabilityGrade = 100, DisabilityMark = DisabilityMark.Helpless, CareCosts = 700m, OtherBurdens = 300m }));
        const string Form = "Anlage Außergewöhnliche Belastungen";
        new[] { "4", "7", "9", "22", "27", "33", "37" }.Select(l => Value(f, Form, l)).Should().Equal("50", "100", "1", "1", "700", "2000", "300");
        Value(f, Form, "15").Should().StartWith("4");
        Value(f, Form, "21").Should().BeNull();
    }

    [Fact]
    public void Angaben_gehen_in_die_Rechnung_ein()
    {
        var i = new ReturnInputs
        {
            WageReplacement = 100m, TransferPayments = 900m, PensionGross = 10_000m, PensionStartYear = 2015, HealthSelf = 800m, CareSelf = 300m, HealthSelfSubsidy = 200m, PrivateHealth = 50m, PrivateSubsidy = 90m,
            LiabilityInsurance = 60m, HealthExtra = 40m, CareCosts = 500m, OtherBurdens = 100m, MedicalCosts = 200m, MedicalReimbursed = 300m, SingleParent = true, Children = [Child("Mia", 2025)],
        };
        var t = ReturnEstimate.Input(2025, new ProfileData { MaritalStatus = "single" }, All, i, new CryptoFacts());
        t.WageReplacement.Should().Be(1_000m);
        (t.Pension, t.PensionStartYear).Should().Be((10_000m, 2015));
        t.HealthSelf.Should().Be(900m, "ein zu hoher Zuschuss zur privaten Versicherung mindert nicht die andere");
        t.OtherInsurance.Should().Be(100m);
        t.MedicalCosts.Should().Be(600m);
        t.SingleParentMonths.Should().Be(8);
        ReturnEstimate.Input(2025, new ProfileData { MaritalStatus = "married" }, All, i, new CryptoFacts()).SingleParentMonths.Should().Be(0);
        ReturnEstimate.Input(2025, new ProfileData(), All, i with { PensionStartYear = null }, new CryptoFacts()).Pension.Should().Be(0m, "ohne Beginn ist der steuerpflichtige Anteil unbekannt");
    }
}
