using KryptoSteuer.Application.TaxReturns.Wages;

namespace KryptoSteuer.Importers.Tests.TaxReturns.Wages;

public sealed class WageYearTests
{
    private static readonly DateOnly Later = new(2026, 3, 1);

    private static Dictionary<WageField, decimal> All(decimal gross) => WageFields.Core.ToDictionary(f => f, f => f == WageField.GrossWage ? gross : gross / 100m);

    private static WageEntry Slip(int month, decimal gross = 1000m, decimal? year = null, string? number = "1", DateOnly? entry = null) => new()
    {
        Kind = WageDocumentKind.Payslip, Year = 2025, FromMonth = month, ToMonth = month, Figures = All(gross), YearFigures = year is { } y ? All(y) : null, EmployeeNumber = number, EntryDate = entry,
    };

    private static WageEntry Certificate(int from, int to, decimal gross, string? number = "1") =>
        new() { Kind = WageDocumentKind.Certificate, Year = 2025, FromMonth = from, ToMonth = to, Figures = All(gross), EmployeeNumber = number };

    private static WageSummary Build(params WageEntry[] entries) => WageYear.Build(2025, entries, [], Later);

    [Fact]
    public void Ohne_Belege_fehlen_alle_Monate_und_es_gibt_keine_Werte()
    {
        var s = Build();
        s.Missing.Should().HaveCount(12);
        s.Values.Should().BeEmpty();
        s.Source.Should().BeNull();
    }

    [Fact]
    public void Einzelne_Abrechnungen_werden_addiert_und_Luecken_genannt()
    {
        var s = Build(Slip(1), Slip(2), Slip(4, 1500m));
        s.Values[WageField.GrossWage].Should().Be(3500m);
        s.Missing.Should().Equal(3, 5, 6, 7, 8, 9, 10, 11, 12);
        s.Source.Should().Be("3 Belege");
    }

    [Fact]
    public void Jahreswerte_der_neuesten_Abrechnung_decken_die_Monate_davor_ab()
    {
        var s = Build(Slip(1, year: 1000m), Slip(10, year: 12_500m), Slip(11), Slip(3, year: 3000m));
        s.Values[WageField.GrossWage].Should().Be(13_500m);
        s.Missing.Should().Equal(12);
        s.Months.Where(m => m.State == WageMonthState.Payslip).Select(m => m.Month).Should().Equal(1, 3, 10, 11);
        s.Months.Count(m => m.State == WageMonthState.Included).Should().Be(7);
    }

    [Fact]
    public void Bei_Einstieg_im_Jahr_bleiben_die_Monate_davor_offen()
    {
        var s = Build(Slip(12, year: 9000m, entry: new DateOnly(2025, 4, 1)));
        s.Missing.Should().Equal(1, 2, 3);
        WageYear.Build(2025, [Slip(12, year: 9000m, entry: new DateOnly(2025, 4, 1))], [1, 2, 3], Later).Missing.Should().BeEmpty();
    }

    [Fact]
    public void Die_Lohnsteuerbescheinigung_geht_vor_und_nichts_zaehlt_doppelt()
    {
        var s = Build(Slip(11, year: 11_000m), Certificate(1, 12, 13_000m), Slip(12, year: 12_999m));
        s.Values[WageField.GrossWage].Should().Be(13_000m);
        s.Used.Should().ContainSingle().Which.Kind.Should().Be(WageDocumentKind.Certificate);
        s.Source.Should().Be("Lohnsteuerbescheinigung");
        s.Missing.Should().BeEmpty();
    }

    [Fact]
    public void Jobwechsel_Bescheinigung_und_Abrechnungen_des_neuen_Arbeitgebers()
    {
        var s = Build(Certificate(1, 6, 6000m), Slip(12, 2000m, 12_000m, "2", new DateOnly(2025, 7, 1)));
        s.Values[WageField.GrossWage].Should().Be(18_000m);
        s.Missing.Should().BeEmpty();
        s.ParallelJobs.Should().BeFalse();
        s.Source.Should().Be("Lohnsteuerbescheinigung und Abrechnung Dezember (Jahreswerte)");
    }

    [Fact]
    public void Korrigierte_Bescheinigung_ersetzt_die_erste_mit_Hinweis()
    {
        var s = Build(Certificate(1, 12, 13_000m), Certificate(1, 12, 13_100m));
        s.Values[WageField.GrossWage].Should().Be(13_100m);
        s.Notes.Should().ContainSingle(n => n.Contains("zuletzt hochgeladene"));
    }

    [Fact]
    public void Zwei_Jobs_gleichzeitig_werden_addiert()
    {
        var s = Build(Certificate(1, 12, 13_000m, "1"), Certificate(1, 12, 2_000m, "77"));
        s.Values[WageField.GrossWage].Should().Be(15_000m);
        s.ParallelJobs.Should().BeTrue();

        Build(Slip(1, year: 1000m), Slip(1, 300m, 300m, "2")).ParallelJobs.Should().BeTrue();
    }

    [Fact]
    public void Andere_Personalnummer_neben_einer_Bescheinigung_zaehlt_nicht_mit_sondern_wird_gemeldet()
    {
        var s = Build(Certificate(1, 12, 13_000m, "12/999"), Slip(12, year: 13_000m, number: "999"));
        s.Values[WageField.GrossWage].Should().Be(13_000m);
        s.Notes.Should().ContainSingle(n => n.Contains("andere Personalnummer"));
    }

    [Fact]
    public void Fehlt_ein_Feld_auf_einem_Beleg_gibt_es_keine_Summe()
    {
        var gap = Slip(2) with { Figures = All(1000m).Where(f => f.Key != WageField.CareEmployee).ToDictionary() };
        var s = Build(Slip(1), gap);
        s.Values.Should().NotContainKey(WageField.CareEmployee);
        s.Unrecognised.Should().Equal(WageField.CareEmployee);
        s.Values[WageField.GrossWage].Should().Be(2000m);
    }

    [Fact]
    public void Im_laufenden_Jahr_fehlen_nur_vergangene_Monate()
    {
        var s = WageYear.Build(2025, [Slip(1)], [], new DateOnly(2025, 4, 10));
        s.Missing.Should().Equal(2, 3);
        s.Months.Count(m => m.State == WageMonthState.Later).Should().Be(9);
    }

    [Fact]
    public void Monatsliste_liest_sich_natuerlich()
    {
        WageYear.MonthList([1, 2, 3, 5]).Should().Be("Januar bis März und Mai");
        WageYear.MonthList([7]).Should().Be("Juli");
        WageYear.MonthList([7, 8, 11, 12]).Should().Be("Juli, August, November und Dezember");
    }
}
