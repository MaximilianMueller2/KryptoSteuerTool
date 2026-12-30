using System.Diagnostics;
using System.Globalization;
using System.Text;
using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Importers.Wages;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace KryptoSteuer.Importers.Tests.TaxReturns.Wages;

/// <summary>
/// Erfundene Lohnbelege als echte PDFs. Aufbau und Beschriftung folgen veröffentlichten Mustern (DATEV-Probeabrechnung, Entgeltnachweis einer Behörde)
/// und dem amtlichen Vordruck der Lohnsteuerbescheinigung.
/// </summary>
internal static class WagePdf
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Eine Seite in Helvetica. Der Schreiber von PdfPig kennt keine Umlaute, deshalb entsteht die Datei hier von Hand.</summary>
    internal sealed class Sheet
    {
        private static readonly PdfDocumentBuilder Document = new();
        private static readonly PdfPageBuilder Ruler = Document.AddPage(PageSize.A4);
        private static readonly PdfDocumentBuilder.AddedFont Font = Document.AddStandard14Font(Standard14Font.Helvetica);
        private readonly StringBuilder _content = new();

        public string Content => _content.ToString();

        public void Left(double x, double y, string text, double size = 8)
        {
            var escaped = text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);
            _content.Append(CultureInfo.InvariantCulture, $"BT /F1 {size} Tf {x:0.##} {842 - y:0.##} Td ({escaped}) Tj ET\n");
        }

        public void Right(double x, double y, string text, double size = 8)
        {
            // Umlaute sind in Helvetica so breit wie ihre Grundbuchstaben.
            var plain = text.Replace('ä', 'a').Replace('ö', 'o').Replace('ü', 'u');
            Left(x - Ruler.MeasureText(plain, size, new PdfPoint(0, 0), Font)[^1].EndBaseLine.X, y, text, size);
        }
    }

    public static byte[] Build(params Action<Sheet>[] pages)
    {
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Count {pages.Length} /Kids [{string.Join(' ', pages.Select((_, i) => $"{4 + (i * 2)} 0 R"))}] >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        };
        foreach (var draw in pages)
        {
            var sheet = new Sheet();
            draw(sheet);
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {objects.Count + 2} 0 R >>");
            objects.Add($"<< /Length {sheet.Content.Length} >>\nstream\n{sheet.Content}\nendstream");
        }

        var file = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(file.Length);
            file.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var start = file.Length;
        file.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) file.Append(CultureInfo.InvariantCulture, $"{o:0000000000} 00000 n \n");
        file.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(file.ToString());
    }

    /// <summary>Die erste Seite als Bild, wie eingescannt.</summary>
    public static async Task<byte[]> Picture(byte[] pdf)
    {
        using var process = Process.Start(new ProcessStartInfo("pdftoppm", ["-r", "250", "-gray", "-png", "-singlefile", "-"]) { RedirectStandardInput = true, RedirectStandardOutput = true })!;
        using var output = new MemoryStream();
        var reading = process.StandardOutput.BaseStream.CopyToAsync(output);
        await process.StandardInput.BaseStream.WriteAsync(pdf);
        process.StandardInput.Close();
        await reading;
        await process.WaitForExitAsync();
        return output.ToArray();
    }

    public static WageReading Read(params Action<Sheet>[] pages) => WageDocumentParser.Read(new PdfPigTextReader().Read(Build(pages), null));

    /// <summary>DATEV druckt Beträge im Formular ohne Komma.</summary>
    private static string Raw(decimal v)
    {
        var text = v.ToString("N2", De);
        return text.Replace(",", "", StringComparison.Ordinal);
    }

    public sealed record Pay(decimal Gross, decimal Tax, decimal Church, decimal Health, decimal Pension, decimal Unemployment, decimal Care)
    {
        public decimal Net => Gross - Tax - Church - Health - Pension - Unemployment - Care;
        public Pay Times(int n) => new(Gross * n, Tax * n, Church * n, Health * n, Pension * n, Unemployment * n, Care * n);
    }

    public static readonly Pay Usual = new(3000m, 160m, 12.80m, 232.50m, 279m, 36m, 53.25m);

    public static Action<Sheet> Datev(string month, Pay pay, Pay year, string number = "00999", string entry = "010120", string? taxId = null, decimal? net = null) => p =>
    {
        p.Left(40, 59, "Abrechnung der Brutto/Netto-Bezüge", 10);
        p.Left(211, 60.7, $"für {month}");
        p.Left(433, 60.7, "18.02.2020");
        p.Left(40, 70.6, "Personal-Nr.", 6); p.Left(78, 70.6, "Geburtsdatum", 6); p.Left(177, 70.6, "Konfession", 6); p.Left(211, 70.6, "Freibetrag jährl.", 6);
        p.Left(40, 83.5, number); p.Left(78, 83.5, "170590"); p.Left(177, 83.5, "rk");
        p.Left(308, 116.2, "Eintritt", 6); p.Left(307, 129.1, entry);
        p.Left(308, 138.2, "Steuer-ID", 6);
        if (taxId is not null) p.Left(307, 150, taxId);
        p.Left(40, 298.6, "Lohnart", 6); p.Right(530, 298.6, "Betrag", 6);
        p.Left(51, 311.5, "100 Gehalt"); p.Right(529, 311.5, pay.Gross.ToString("N2", De));
        p.Right(530, 458.2, "Gesamt-Brutto", 6); p.Right(529, 471.1, pay.Gross.ToString("N2", De));
        p.Left(40, 481, "St", 6); p.Left(45, 479, "4", 4);
        p.Right(119, 481, "Steuer-Brutto", 6); p.Right(193, 481, "Lohnsteuer", 6); p.Right(262, 481, "Kirchensteuer", 6); p.Right(330, 481, "Solidaritätszuschlag", 6);
        p.Left(40, 494, "L"); p.Right(119, 494, Raw(pay.Gross)); p.Right(193, 494, Raw(pay.Tax));
        if (pay.Church > 0) p.Right(262, 494, Raw(pay.Church));
        p.Left(40, 526.6, "SV", 6); p.Right(97, 526.6, "KV-Brutto", 6); p.Right(148, 526.6, "RV-Brutto", 6);
        p.Right(302, 526.6, "KV-Beitrag", 6); p.Right(353, 526.6, "RV-Beitrag", 6); p.Right(399, 526.6, "AV-Beitrag", 6); p.Right(450, 526.6, "PV-Beitrag", 6);
        p.Left(40, 539.5, "L"); p.Right(96, 539.5, Raw(pay.Gross)); p.Right(148, 539.5, Raw(pay.Gross));
        p.Right(301, 539.5, Raw(pay.Health)); p.Right(353, 539.5, Raw(pay.Pension)); p.Right(398, 539.5, Raw(pay.Unemployment)); p.Left(404, 539.5, "Z"); p.Right(450, 539.5, Raw(pay.Care));
        p.Right(530, 572.2, "Netto-Verdienst", 6); p.Right(529, 585.1, (net ?? pay.Net).ToString("N2", De));
        p.Left(40, 583.4, "Verdienstbescheinigung", 6); p.Left(279, 583.4, "Netto-Bezüge/Netto-Abzüge", 6);
        void Row(double y, string a, decimal? va, string b, decimal? vb)
        {
            p.Left(40, y, a, 6); p.Left(161, y, b, 6);
            if (va is not null and not 0m) p.Right(153, y + 0.7, Raw(va.Value));
            if (vb is not null and not 0m) p.Right(262, y + 0.7, Raw(vb.Value));
        }

        Row(595.7, "Gesamt-Brutto", year.Gross, "SV-Brutto", year.Gross);
        Row(607, "Steuer-Brutto", year.Gross, "KV-Beitrag", year.Health);
        Row(618.5, "Lohnsteuer", year.Tax, "RV-Beitrag", year.Pension);
        Row(629.8, "Kirchensteuer", year.Church, "AV-Beitrag", year.Unemployment);
        Row(641.3, "Solidaritätszuschlag", null, "PV-Beitrag", year.Care);
        Row(652.6, "Steuerfreie Bezüge", 28.27m, "VWL gesamt", 40m);
        p.Left(40, 732.5, "Bank", 6); p.Right(325, 731.8, "SV-AG-Anteil", 6); p.Right(324, 744.7, "59325");
    };

    /// <summary>Spalten „Monat“ und „Jahressum.“, Abzüge mit nachgestelltem Minus, kein Soli und keine Kirchensteuer aufgeführt.</summary>
    public static Action<Sheet> Columns(string period = "für 09/2024 in 09/2024", decimal health = 418.66m) => p =>
    {
        p.Left(65, 25, "ENTGELTNACHWEIS", 12);
        p.Left(65, 40, period);
        p.Left(140, 130, "Personalnummer 123456");
        p.Left(63, 410, "Entgeltbestandteile"); p.Left(415, 410, "Satz"); p.Right(514, 410, "Zusatz"); p.Right(582, 410, "Monat"); p.Right(670, 410, "Jahressum.");
        p.Left(65, 430, "Aktuelle Abrechnungsperiode Monat 09/2024");
        p.Left(65, 448, "6000 Grundentgelt"); p.Left(258, 448, "LSG"); p.Right(582, 448, "5.018,11");
        p.Left(65, 535, "/5R6 AVmG Kürzung lfd. SV-frei"); p.Right(510, 535, "70,00"); p.Left(513, 535, "-");
        p.Left(65, 578, "Gesamtbrutto"); p.Right(582, 578, "5.448,73");
        void Row(double y, string label, string month, string year, bool minus)
        {
            p.Left(93, y, label);
            p.Right(minus ? 582 : 510, y, month); p.Right(663, y, year);
            if (!minus) return;
            p.Left(585, y, "-"); p.Left(666, y, "-");
        }

        Row(594, "Steuerbrutto lfd.", "5.170,43", "45.610,65", false);
        Row(604, "Pausch.StB §40b AG", "195,78", "1.727,40", false);
        Row(615, "KV/PV-Brutto", "5.175,00", "45.906,32", false);
        Row(692, "Lohnsteuer lfd.", "887,25", "7.765,75", true);
        Row(703, "Krankenversicherung", health.ToString("N2", De), "3.591,68", true);
        Row(714, "Rentenversicherung", "494,72", "4.363,40", true);
        Row(725, "Arbeitslosenvers.", "69,15", "609,91", true);
        Row(736, "Pflegeversicherung", "75,04", "665,66", true);
        p.Left(65, 751, "Gesetzliches Netto"); p.Right(582, 751, "3.503,91");
    };

    /// <summary>Lohnsteuerbescheinigung mit den Spalten „EUR“ und „Ct“; rechte Seitenhälfte wie auf dem Vordruck.</summary>
    public static Action<Sheet> Certificate(int year, string period, Dictionary<string, decimal> amounts, string? taxId = null, string number = "999") => p =>
    {
        p.Left(40, 40, $"Ausdruck der elektronischen Lohnsteuerbescheinigung für {year}", 11);
        p.Left(40, 60, "Nachstehende Daten wurden maschinell an die Finanzverwaltung übertragen.");
        p.Left(40, 120, "Personalnummer:"); p.Left(120, 120, number);
        p.Left(40, 132, "Geburtsdatum:"); p.Left(120, 132, "17.05.1990");
        p.Left(40, 144, "Identifikationsnummer:"); if (taxId is not null) p.Left(130, 144, taxId);
        p.Left(300, 90, "1."); p.Left(315, 90, "Bescheinigungszeitraum"); p.Left(480, 90, period);
        p.Left(300, 104, "2."); p.Left(315, 104, "Zeiträume ohne Anspruch auf Arbeitslohn");
        p.Left(490, 118, "EUR"); p.Left(535, 118, "Ct");
        var y = 130d;
        void Line(string key, string label, string? sub = null)
        {
            if (sub is null or "a)") p.Left(300, y, key + ".");
            if (sub is null) { p.Left(315, y, label, 6); }
            else { p.Left(315, y, sub, 6); p.Left(330, y, label, 6); }
            if (amounts.TryGetValue(key + (sub is null ? "" : sub[..1]), out var v))
            {
                var euros = decimal.Truncate(v);
                p.Right(520, y, euros.ToString("N0", De));
                p.Left(537, y, ((v - euros) * 100m).ToString("00", CultureInfo.InvariantCulture));
            }

            y += 18;
        }

        Line("3", "Bruttoarbeitslohn einschl. Sachbezüge");
        Line("4", "Einbehaltene Lohnsteuer von 3.");
        Line("5", "Einbehaltener Solidaritätszuschlag von 3.");
        Line("6", "Einbehaltene Kirchensteuer des Arbeitnehmers von 3.");
        Line("7", "Einbehaltene Kirchensteuer des Ehegatten/Lebenspartners von 3.");
        Line("8", "In 3. enthaltene Versorgungsbezüge");
        Line("10", "Arbeitslohn für mehrere Kalenderjahre und Entschädigungen");
        Line("15", "(Saison-)Kurzarbeitergeld, Zuschuss zum Mutterschaftsgeld");
        Line("17", "Steuerfrei, auf die Entfernungspauschale anzurechnen");
        Line("18", "Pauschal mit 15 % besteuerte Arbeitgeberleistungen für Fahrten");
        Line("20", "Steuerfreie Verpflegungszuschüsse bei Auswärtstätigkeit");
        Line("22", "Arbeitgeberanteil zur gesetzlichen Rentenversicherung", "a)");
        Line("22", "an berufsständische Versorgungseinrichtungen", "b)");
        Line("23", "Arbeitnehmeranteil zur gesetzlichen Rentenversicherung", "a)");
        Line("23", "an berufsständische Versorgungseinrichtungen", "b)");
        Line("24", "Arbeitgeberzuschüsse zur gesetzlichen Krankenversicherung", "a)");
        Line("24", "zur privaten Krankenversicherung", "b)");
        Line("24", "zur gesetzlichen Pflegeversicherung", "c)");
        Line("25", "Arbeitnehmerbeiträge zur gesetzlichen Krankenversicherung");
        Line("26", "Arbeitnehmerbeiträge zur sozialen Pflegeversicherung");
        Line("27", "Arbeitnehmerbeiträge zur Arbeitslosenversicherung");
        Line("28", "Beiträge zur privaten Kranken- und Pflege-Pflichtversicherung");
        Line("34", "Freibetrag DBA Türkei");
    };

    public static readonly Dictionary<string, decimal> FullYear = new()
    {
        ["3"] = 42000.55m, ["4"] = 5210.12m, ["6"] = 416.80m, ["17"] = 120m, ["22a"] = 3906.05m, ["23a"] = 3906.05m, ["25"] = 3444m, ["26"] = 966m, ["27"] = 546m,
    };
}
