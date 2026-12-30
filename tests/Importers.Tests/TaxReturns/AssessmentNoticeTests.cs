using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.TaxEngine.IncomeTax;

namespace KryptoSteuer.Importers.Tests.TaxReturns;

/// <summary>Steuerbescheid: wann er als bekannt gegeben gilt, bis wann ein Einspruch möglich ist und worin er abweicht. Beträge sind erfunden.</summary>
public sealed class AssessmentNoticeTests
{
    [Theory]
    // Mittwoch + 4 = Sonntag, gilt am Montag; der Monat endet an einem Samstag und läuft bis Montag.
    [InlineData("2026-04-08", "2026-04-13", "2026-05-13")]
    [InlineData("2026-06-03", "2026-06-08", "2026-07-08")]
    // Bis Ende 2024 waren es drei Tage.
    [InlineData("2024-09-02", "2024-09-05", "2024-10-07")]
    // Der 31. hat im Februar keinen Partner: Die Frist endet am Monatsletzten, hier ein Samstag.
    [InlineData("2026-01-26", "2026-01-30", "2026-03-02")]
    public void Bekanntgabe_und_Einspruchsfrist(string issued, string received, string until)
    {
        var period = AssessmentNotices.Objection(DateOnly.Parse(issued));
        period.Received.Should().Be(DateOnly.Parse(received));
        period.Until.Should().Be(DateOnly.Parse(until));
    }

    private static readonly SubmittedFigures Own = new(41_200m, 8_100m, 0m, 648m, 512.40m);

    [Fact]
    public void Vergleich_nennt_je_Zeile_den_Unterschied()
    {
        var notice = new AssessmentNotice { IssuedOn = new(2026, 6, 3), TaxableIncome = 41_600m, IncomeTax = 8_230m, Solidarity = 0m, ChurchTax = 658.40m, Result = 372m };
        var view = AssessmentNotices.Compare(notice, Own, new DateOnly(2026, 6, 20));
        view.Rows.Select(r => (r.Label, r.Difference)).Should().Equal(
            ("Zu versteuerndes Einkommen", 400m), ("Einkommensteuer", 130m), ("Solidaritätszuschlag", 0m), ("Kirchensteuer", 10.40m), ("Erstattung", -140.40m));
        view.Matches.Should().BeFalse();
        view.Objection!.Passed.Should().BeFalse();
    }

    [Fact]
    public void Kleine_Rundungen_gelten_als_gleich_und_Fehlendes_bleibt_offen()
    {
        var view = AssessmentNotices.Compare(new AssessmentNotice { IncomeTax = 8_100m, Result = 513m }, Own, new DateOnly(2026, 6, 20));
        view.Matches.Should().BeTrue();
        view.Objection.Should().BeNull("ohne Datum gibt es keine Frist");
        view.Rows.Should().HaveCount(2, "was nicht eingetragen ist, wird nicht verglichen und zählt nie als 0");
    }

    [Fact]
    public void Nachzahlung_und_abgelaufene_Frist()
    {
        var view = AssessmentNotices.Compare(new AssessmentNotice { IssuedOn = new(2026, 6, 3), Result = -90m }, Own with { Refund = -120m }, new DateOnly(2026, 7, 9));
        view.Rows.Single().Label.Should().Be("Nachzahlung");
        view.Rows.Single().Difference.Should().Be(30m);
        view.Objection!.Passed.Should().BeTrue();
    }

    [Fact]
    public void Ohne_eigene_Rechnung_gibt_es_keinen_Vergleich()
    {
        var view = AssessmentNotices.Compare(new AssessmentNotice { Result = 100m }, null, new DateOnly(2026, 7, 9));
        view.Rows.Single().Own.Should().BeNull();
        view.Matches.Should().BeNull();
    }

    [Fact]
    public void Eigene_Zahlen_entsprechen_den_Zeilen_des_Bescheids()
    {
        var e = IncomeTaxEstimator.Estimate(new IncomeTaxInput
        {
            Year = 2025, GrossWage = 90_000m, WageTax = 20_000m, Children = [new ChildInput { Born = new(2018, 3, 1), Months = 12, Parts = 2 }],
            Capital = new CapitalInput { ForeignIncome = 5_000m },
        })!;
        var own = SubmittedFigures.From(e);
        own.IncomeTax.Should().Be(e.IncomeTax + e.CapitalTax);
        own.TaxableIncome.Should().Be(e.TaxableIncome - e.ChildAllowances);
        own.Refund.Should().Be(e.Refund);
    }

    [Fact]
    public void Aus_dem_Vorjahr_kommt_nur_was_bleibt()
    {
        var last = new ReturnInputs
        {
            GrossWage = 50_000m, Donations = 80m, CommuteKilometres = 18, CommuteDays = 200, CommuteByCar = false, OtherIncomeKinds = [OtherIncomeKind.Pension], PensionStartYear = 2020, PensionGross = 9_000m,
            Children = [new ReturnChild { Name = "Mia", BirthDate = new(2015, 1, 1), TaxId = "86095742719", OtherParent = OtherParent.Elsewhere, Childcare = 900m, TrainingMonths = 3, DisabilityGrade = 50 },
                new ReturnChild { Name = "Ben", BirthDate = new(1998, 1, 1) }],
            DisabilityGrade = 30, SingleParent = true,
        };
        var next = LastYear.Carry(last, 2025);
        next.GrossWage.Should().BeNull();
        next.Donations.Should().BeNull();
        next.CommuteDays.Should().BeNull();
        next.PensionGross.Should().BeNull();
        (next.CommuteKilometres, next.CommuteByCar, next.PensionStartYear, next.DisabilityGrade, next.SingleParent).Should().Be((18, false, 2020, 30, true));
        var child = next.Children.Should().ContainSingle("Ben ist über 25").Subject;
        (child.Name, child.TaxId, child.DisabilityGrade, child.Childcare, child.TrainingMonths).Should().Be(("Mia", "86095742719", 50, null, null));
        next.Answers!.Keys.Should().BeEquivalentTo("income", "children", "singleparent", "commute", "pension", "disability");
        next.Answers.Values.Should().OnlyContain(a => a == Answer.Carried);
    }

    [Fact]
    public void Ohne_bleibende_Angaben_wird_nichts_vorgemerkt() => LastYear.Carry(new ReturnInputs { GrossWage = 10m }, 2025).Answers.Should().BeNull();
}
