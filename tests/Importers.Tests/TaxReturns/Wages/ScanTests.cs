using System.Globalization;
using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Importers.Scans;
using static KryptoSteuer.Importers.Tests.TaxReturns.Wages.WagePdf;

namespace KryptoSteuer.Importers.Tests.TaxReturns.Wages;

/// <summary>Fotos und Scans: dieselben erfundenen Belege wie bei den PDF, aber nur als Bild. Braucht tesseract und pdftoppm (docs/07-betrieb.md).</summary>
public sealed class ScanTests
{
    [Fact]
    public void Gedrehte_Seite_und_schiefe_Zeilen_werden_gerade()
    {
        // Seite 1000 x 700 quer aufgenommen, Text läuft von unten nach oben.
        var page = HocrPage.Read(Hocr("0 0 1000 700", ("textangle 90; x_size 20", [("Lohnsteuer", "100 500 120 600"), ("160,00", "100 100 120 180")]))).Single();
        page.Words.Select(w => w.Text).Should().Equal("Lohnsteuer", "160,00");
        page.Words[0].X0.Should().BeApproximately(100 * 0.842, 0.01);
        page.Words[1].X1.Should().BeApproximately(600 * 0.842, 0.01);

        var tilted = HocrPage.Read(Hocr("0 0 595 842",
            ("bbox 50 90 490 120; baseline 0.05 -20; x_size 10", [("Netto", "50 90 90 100"), ("1.000", "450 110 490 120")]), ("bbox 50 190 490 220; baseline 0.05 -20; x_size 10", [("Brutto", "50 190 90 200"), ("2.000", "450 210 490 220")]))).Single();
        tilted.Words[0].Y.Should().BeApproximately(tilted.Words[1].Y, 0.01);
        (tilted.Words[2].Y - tilted.Words[0].Y).Should().BeApproximately(100, 0.01);
    }

    [Theory]
    [InlineData("Ifd.", "lfd.")]
    [InlineData("_Bruttoarbeitsiohn", "Bruttoarbeitslohn")]
    [InlineData("4A.", "4.")]
    [InlineData("15,", "15.")]
    [InlineData("1.28O,00", "1.28O,00")]
    [InlineData("|", "")]
    public void Nur_Bezeichnungen_werden_berichtigt(string read, string expected) => ScanText.Tidy(read).Should().Be(expected);

    [Fact]
    public async Task Eingescannte_Abrechnungen_ergeben_dieselben_Betraege_wie_die_PDF()
    {
        foreach (var draw in new[] { Datev("März 2025", Usual, Usual.Times(3)), Columns(), Certificate(2025, "01.01. - 31.12.", FullYear) })
        {
            var expected = Read(draw).Entries.Single();
            var image = await Picture(Build(draw));
            var entry = ScanReading.Read(await new TesseractReader().ReadImageAsync(image, CancellationToken.None)).Entries.Should().ContainSingle().Subject;
            // Kein Betrag darf falsch sein. Die kleine Schrift der Bescheinigung verschluckt manchmal ein leeres Feld; dann steht es als „nicht erkannt“ da.
            entry.Figures.Should().BeSubsetOf(expected.Figures).And.ContainKeys(WageFields.Core);
            entry.Should().BeEquivalentTo(new { expected.Kind, expected.Year, expected.FromMonth, expected.ToMonth, expected.EmployeeNumber, Scanned = true, NeedsReview = true });
            entry.Notes.Should().Contain(WageFields.Scanned);
            entry.Notes.Any(n => n.StartsWith(WageFields.NotRecognised)).Should().Be(entry.Figures.Count < expected.Figures.Count);
        }
    }

    [Fact]
    public void Betrag_ohne_Cent_gilt_auf_einem_Bild_als_nicht_gelesen()
    {
        var page = new KryptoSteuer.Importers.Wages.PdfPigTextReader().Read(Build(Certificate(2025, "01.01. - 31.12.", FullYear)), null)[0];
        // Die Cent der Lohnsteuer (12) fehlen im Bild.
        var entry = WageDocumentParser.Read([new PdfPageText(page.Words.Where(w => w.Text != "12").ToList())], scanned: true).Entries.Single();
        entry.Figures.Should().NotContainKey(WageField.WageTax).And.ContainKey(WageField.GrossWage);
        entry.Notes.Should().ContainSingle(n => n.StartsWith("Nicht erkannt: Lohnsteuer"));
    }

    [Fact]
    public void Fehlende_Nummern_der_Bescheinigung_ergeben_sich_aus_der_Bezeichnung()
    {
        var page = new KryptoSteuer.Importers.Wages.PdfPigTextReader().Read(Build(Certificate(2025, "01.01. - 31.12.", FullYear)), null)[0];
        var entry = WageDocumentParser.Read([new PdfPageText(page.Words.Where(w => !(w.X0 < 302 && w.Text is "3." or "4." or "6." or "25.")).ToList())], scanned: true).Entries.Single();
        entry.Figures[WageField.GrossWage].Should().Be(42000.55m);
        entry.Figures[WageField.WageTax].Should().Be(5210.12m);
        entry.Figures[WageField.HealthEmployee].Should().Be(3444m);
    }

    [Fact]
    public void Zwei_Lesungen_ergaenzen_sich_und_Widersprueche_gelten_als_nicht_erkannt()
    {
        IReadOnlyList<PdfPageText> Pages(Pay pay, params string[] lost) =>
            new KryptoSteuer.Importers.Wages.PdfPigTextReader().Read(Build(Datev("Januar 2025", pay, pay)), null).Select(p => new PdfPageText(p.Words.Where(w => !lost.Contains(w.Text)).ToList())).ToList();

        // Eine Lesung übersieht die Überschrift der Pflegeversicherung.
        var filled = ScanReading.Read([Pages(Usual, "PV-Beitrag"), Pages(Usual)]).Entries.Single();
        filled.Figures[WageField.CareEmployee].Should().Be(53.25m);
        filled.Notes.Should().Equal(WageFields.Scanned);

        // Eine Lesung hält die 6 in 160,00 für eine 8.
        var unclear = ScanReading.Read([Pages(Usual), Pages(Usual with { Tax = 180m })]).Entries.Single();
        unclear.Figures.Should().NotContainKey(WageField.WageTax).And.ContainKey(WageField.GrossWage);
        unclear.YearFigures.Should().BeNull();
        unclear.Notes.Should().ContainSingle(n => n.StartsWith("Nicht erkannt: Lohnsteuer"));
    }

    [Fact]
    public async Task Pdf_aus_Bildern_wird_Seite_fuer_Seite_gelesen()
    {
        var pdf = Build(Datev("Januar 2025", Usual, Usual), Datev("Februar 2025", Usual, Usual.Times(2)));
        var pages = await new TesseractReader().ReadPdfAsync(pdf, 2, CancellationToken.None);
        ScanReading.Read(pages).Entries.Select(e => e.FromMonth).Should().Equal(1, 2);
    }

    [Fact]
    public async Task Unlesbares_Bild_wird_gemeldet()
    {
        var act = () => new TesseractReader().ReadImageAsync([0xFF, 0xD8, 0xFF, 0x00, 0x01], CancellationToken.None);
        (await act.Should().ThrowAsync<ScanException>()).Which.Missing.Should().BeFalse();
    }

    private static string Hocr(string page, params (string Title, (string Text, string Box)[] Words)[] lines) => string.Create(CultureInfo.InvariantCulture,
        $"<html><body><div class='ocr_page' title='bbox {page}'>{string.Concat(lines.Select(l => $"<span class='ocr_line' title='{l.Title}'>{string.Concat(l.Words.Select(w => $"<span class='ocrx_word' title='bbox {w.Box}; x_wconf 95'>{w.Text}</span>"))}</span>"))}</div></body></html>");
}
