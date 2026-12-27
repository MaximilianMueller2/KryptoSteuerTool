using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Importers.Wages;
using static KryptoSteuer.Importers.Tests.TaxReturns.Wages.WagePdf;

namespace KryptoSteuer.Importers.Tests.TaxReturns.Wages;

public sealed class WageParserTests
{
    private const string TaxId = "86095742719";

    [Fact]
    public void Datev_liest_Monat_und_Jahreswerte_trotz_fehlender_Kommas()
    {
        var reading = Read(Datev("März 2025", Usual, Usual.Times(3), taxId: TaxId));

        var slip = reading.Entries.Should().ContainSingle().Subject;
        slip.Should().BeEquivalentTo(new { Kind = WageDocumentKind.Payslip, Year = 2025, FromMonth = 3, ToMonth = 3, EmployeeNumber = "00999", EntryDate = new DateOnly(2020, 1, 1), NeedsReview = false });
        slip.Notes.Should().BeEmpty();
        slip.Figures.Should().BeEquivalentTo(new Dictionary<WageField, decimal>
        {
            [WageField.GrossWage] = 3000m, [WageField.WageTax] = 160m, [WageField.WageSoli] = 0m, [WageField.WageChurchTax] = 12.80m,
            [WageField.PensionEmployee] = 279m, [WageField.HealthEmployee] = 232.50m, [WageField.CareEmployee] = 53.25m, [WageField.UnemploymentEmployee] = 36m,
        });
        slip.YearFigures![WageField.GrossWage].Should().Be(9000m);
        slip.YearFigures[WageField.WageChurchTax].Should().Be(38.40m);
        slip.YearFigures[WageField.CareEmployee].Should().Be(159.75m);
        reading.Person.Should().Be(new WagePerson(TaxId, new DateOnly(1990, 5, 17), "RK"));
    }

    [Fact]
    public void Passt_das_Netto_nicht_wird_die_Abrechnung_zum_Pruefen_vorgemerkt()
    {
        var slip = Read(Datev("Januar 2025", Usual, Usual, net: 2100m)).Entries.Single();
        slip.NeedsReview.Should().BeTrue();
        slip.Notes.Should().Contain(n => n.Contains("Netto passen nicht"));
    }

    [Fact]
    public void Block_ohne_Jahreswerte_gilt_nicht_als_Jahressumme()
    {
        // Seit 2020 beschäftigt und im März steht dort nur der Monat: Das können keine Jahreswerte sein.
        Read(Datev("März 2025", Usual, Usual)).Entries.Single().YearFigures.Should().BeNull();
        // Beim Einstieg im März stimmen Monat und Jahr überein.
        Read(Datev("März 2025", Usual, Usual, entry: "010325")).Entries.Single().YearFigures.Should().NotBeNull();
    }

    [Fact]
    public void Spalten_Monat_und_Jahressumme_werden_getrennt()
    {
        var slip = Read(Columns()).Entries.Single();
        (slip.Year, slip.FromMonth, slip.EmployeeNumber, slip.NeedsReview).Should().Be((2024, 9, "123456", false));
        slip.Notes.Should().BeEmpty();
        slip.Figures.Should().BeEquivalentTo(new Dictionary<WageField, decimal>
        {
            [WageField.GrossWage] = 5170.43m, [WageField.WageTax] = 887.25m, [WageField.WageSoli] = 0m, [WageField.WageChurchTax] = 0m,
            [WageField.PensionEmployee] = 494.72m, [WageField.HealthEmployee] = 418.66m, [WageField.CareEmployee] = 75.04m, [WageField.UnemploymentEmployee] = 69.15m,
        });
        slip.YearFigures![WageField.GrossWage].Should().Be(45610.65m);
        slip.YearFigures[WageField.HealthEmployee].Should().Be(3591.68m);
    }

    [Fact]
    public void Falsch_gelesener_Betrag_faellt_ueber_das_Netto_auf() =>
        Read(Columns(health: 418.99m)).Entries.Single().NeedsReview.Should().BeTrue();

    [Fact]
    public void Bezeichnung_Satz_und_Beitrag_nebeneinander_und_Einmalzahlung()
    {
        var slip = Read(p =>
        {
            p.Left(40, 40, "Entgeltabrechnung November 2025");
            p.Left(40, 80, "Gesamtbrutto"); p.Right(500, 80, "6.000,00");
            p.Left(40, 100, "Steuerbrutto laufend"); p.Right(500, 100, "3.000,00");
            p.Left(40, 115, "Steuerbrutto einmalig"); p.Right(500, 115, "3.000,00");
            p.Left(40, 130, "Lohnsteuer laufend"); p.Right(500, 130, "400,00");
            p.Left(40, 145, "Lohnsteuer einmalig"); p.Right(500, 145, "800,00");
            p.Left(40, 160, "Krankenversicherung"); p.Right(300, 160, "5.512,50"); p.Right(400, 160, "8,55"); p.Right(500, 160, "471,32");
            p.Left(40, 175, "Rentenversicherung"); p.Right(300, 175, "6.000,00"); p.Right(400, 175, "9,30"); p.Left(403, 175, "%"); p.Right(500, 175, "558,00");
            p.Left(40, 190, "Arbeitslosenversicherung"); p.Right(500, 190, "78,00");
            p.Left(40, 205, "Pflegeversicherung"); p.Right(500, 205, "99,23");
            p.Left(40, 220, "PV-Zuschlag"); p.Right(500, 220, "33,08");
            p.Left(40, 240, "Gesetzliches Netto"); p.Right(500, 240, "3.560,37");
        }).Entries.Single();

        slip.Figures[WageField.GrossWage].Should().Be(6000m);
        slip.Figures[WageField.WageTax].Should().Be(1200m);
        slip.Figures[WageField.HealthEmployee].Should().Be(471.32m);
        slip.Figures[WageField.PensionEmployee].Should().Be(558m);
        slip.Figures[WageField.CareEmployee].Should().Be(132.31m);
        slip.NeedsReview.Should().BeFalse();
    }

    [Fact]
    public void Mehrdeutige_Betraege_werden_nicht_geraten()
    {
        var slip = Read(p =>
        {
            p.Left(40, 40, "Lohnabrechnung für Mai 2025");
            p.Left(40, 100, "Steuerbrutto"); p.Right(500, 100, "3.000,00");
            p.Left(40, 115, "Lohnsteuer"); p.Right(400, 115, "160,00"); p.Right(500, 115, "800,00");
        }).Entries.Single();
        slip.Figures.Should().NotContainKey(WageField.WageTax);
        slip.Notes.Should().ContainSingle(n => n.StartsWith("Nicht erkannt: Lohnsteuer") && n.Contains("Rentenversicherung"));
    }

    [Fact]
    public void Unbekannte_Schreibweise_der_Kirchensteuer_wird_nicht_zu_null()
    {
        var slip = Read(p =>
        {
            p.Left(40, 40, "Lohnabrechnung für Mai 2025");
            p.Left(40, 100, "Steuerbrutto"); p.Right(500, 100, "3.000,00");
            p.Left(40, 115, "Lohnsteuer"); p.Right(500, 115, "160,00");
            p.Left(40, 130, "Kirchensteuer altkath. Bayern"); p.Right(500, 130, "12,80");
        }).Entries.Single();
        slip.Figures.Should().NotContainKey(WageField.WageChurchTax).And.ContainKey(WageField.WageSoli);
        slip.Notes.Should().ContainSingle(n => n.Contains("Kirchensteuer"));
    }

    [Fact]
    public void Eine_Datei_mit_mehreren_Monaten_und_Folgeseiten()
    {
        var reading = Read(Datev("Januar 2025", Usual, Usual), Datev("Februar 2025", Usual, Usual.Times(2)), p => p.Left(40, 60, "Hinweise zur Abrechnung, Blatt 2"), Datev("Februar 2025", Usual, Usual.Times(2)));
        reading.Entries.Select(e => e.FromMonth).Should().Equal(1, 2);
        reading.Entries.Should().OnlyContain(e => !e.NeedsReview);
    }

    [Fact]
    public void Bei_mehreren_Blaettern_fuer_einen_Monat_zaehlt_das_letzte_mit_Betraegen()
    {
        var empty = Usual.Times(0);
        var corrected = Usual with { Gross = 3100m };
        var reading = Read(Datev("Januar 2025", Usual, Usual), Datev("Januar 2025", corrected, corrected), Datev("Januar 2025", empty, empty));
        reading.Entries.Should().ContainSingle().Which.Figures[WageField.GrossWage].Should().Be(3100m);
    }

    [Fact]
    public void Lohnsteuerbescheinigung_nach_amtlichen_Nummern()
    {
        var amounts = new Dictionary<string, decimal>(FullYear) { ["20"] = 84m };
        var reading = Read(Certificate(2025, "01.01.-31.12.", amounts, TaxId));

        var c = reading.Entries.Should().ContainSingle().Subject;
        (c.Kind, c.Year, c.FromMonth, c.ToMonth, c.NeedsReview, c.EmployeeNumber).Should().Be((WageDocumentKind.Certificate, 2025, 1, 12, false, "999"));
        c.Figures.Should().BeEquivalentTo(new Dictionary<WageField, decimal>
        {
            [WageField.GrossWage] = 42000.55m, [WageField.WageTax] = 5210.12m, [WageField.WageSoli] = 0m, [WageField.WageChurchTax] = 416.80m,
            [WageField.WageReplacement] = 0m, [WageField.CommuteTaxFree] = 120m, [WageField.CommuteFlatTaxed] = 0m,
            [WageField.PensionEmployer] = 3906.05m, [WageField.PensionEmployee] = 3906.05m, [WageField.HealthSubsidy] = 0m, [WageField.CareSubsidy] = 0m,
            [WageField.HealthEmployee] = 3444m, [WageField.CareEmployee] = 966m, [WageField.UnemploymentEmployee] = 546m,
        });
        // Was die App nicht verrechnet, verschwindet nicht.
        c.Notes.Should().ContainSingle(n => n.Contains("Nr. 20") && n.Contains("84,00"));
        reading.Person.TaxId.Should().Be(TaxId);
        reading.Person.BirthDate.Should().Be(new DateOnly(1990, 5, 17));
    }

    [Fact]
    public void Bescheinigung_fuer_ein_halbes_Jahr()
    {
        var c = Read(Certificate(2025, "01.04.2025 - 30.09.2025", FullYear)).Entries.Single();
        (c.FromMonth, c.ToMonth).Should().Be((4, 9));
    }

    [Fact]
    public void Unleserlicher_Betrag_auf_der_Bescheinigung_wird_nicht_zu_null()
    {
        var c = Read(p =>
        {
            Certificate(2025, "01.01.-31.12.", FullYear.Where(f => f.Key != "25").ToDictionary())(p);
            p.Right(520, 454, "34 44"); p.Left(537, 454, "0");
        }).Entries.Single();
        c.Figures.Should().NotContainKey(WageField.HealthEmployee);
        c.Notes.Should().ContainSingle(n => n == "Nicht erkannt: Krankenversicherung.");
    }

    [Fact]
    public void Andere_PDFs_ergeben_keinen_Beleg()
    {
        Read(p => p.Left(40, 40, "Rechnung für März 2025 über 119,00 EUR")).Entries.Should().BeEmpty();
        Read(_ => { }).Entries.Should().BeEmpty();
        var act = () => new PdfPigTextReader().Read("kein PDF"u8.ToArray(), null);
        act.Should().Throw<PdfUnreadableException>().Which.PasswordNeeded.Should().BeFalse();
    }
}
