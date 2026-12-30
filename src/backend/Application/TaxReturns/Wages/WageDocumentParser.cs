using System.Globalization;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>
/// Liest Gehaltsabrechnungen und Lohnsteuerbescheinigungen aus dem Text einer PDF. Reine Funktion: Was nicht sicher erkannt wird, fehlt im Ergebnis
/// oder wird zum Prüfen vorgemerkt, geraten wird nichts. Aufbau und geprüfte Vorlagen: docs/08-steuererklaerung.md.
/// </summary>
public static partial class WageDocumentParser
{
    [GeneratedRegex(@"\b(\d{2}[ ]?\d{3}[ ]?\d{3}[ ]?\d{3})\b")]
    private static partial Regex TaxIdPattern();

    [GeneratedRegex(@"(steuer-?\s?id|identifikationsnummer|idnr|id-nr)", RegexOptions.IgnoreCase)]
    private static partial Regex TaxIdLabel();

    /// <param name="scanned">Aus einem Foto oder Scan gelesen. Dann gilt jeder Beleg als ungeprüft, und Angaben zur Person bleiben bis auf die Steuer-ID (mit Prüfziffer) außen vor.</param>
    public static WageReading Read(IReadOnlyList<PdfPageText> pages, bool scanned = false)
    {
        var entries = new List<WageEntry>();
        var person = new WagePerson();
        List<PdfWord> open = [];
        (int Year, int Month)? openPeriod = null;

        void Flush()
        {
            if (openPeriod is { } p && PayslipParser.Read(new PageLayout(open), p.Year, p.Month) is { } slip) entries.Add(slip);
            open = [];
            openPeriod = null;
        }

        foreach (var page in pages)
        {
            var layout = new PageLayout(page.Words);
            person = Merge(person, Person(layout));
            if (CertificateParser.IsCertificate(layout))
            {
                Flush();
                if (CertificateParser.Read(layout, scanned) is { } certificate) entries.Add(certificate);
                continue;
            }

            // Folgeseiten nennen oft denselben oder gar keinen Monat und gehören zur Abrechnung davor.
            var period = PayPeriod.Find(layout);
            // DATEV druckt jedes Blatt als vollständiges Formular, auch Korrekturen für denselben Monat.
            if (period is not null && (period != openPeriod || PayslipParser.IsDatev(layout))) Flush();
            openPeriod = period ?? openPeriod;
            var offset = open.Count == 0 ? 0 : open.Max(w => w.Y) + 40;
            open.AddRange(page.Words.Select(w => w with { Y = w.Y + offset }));
        }

        Flush();
        // Mehrere Blätter für denselben Monat: Es zählt das letzte mit Beträgen (Folgeblatt oder Korrektur).
        var kept = entries.GroupBy(e => (e.Kind, e.Year, e.FromMonth, e.ToMonth, e.EmployeeNumber))
            .SelectMany(g => g.Key.Kind == WageDocumentKind.Certificate ? g.ToList() : [g.LastOrDefault(e => e.Figures.GetValueOrDefault(WageField.GrossWage) != 0m) ?? g.Last()]);
        if (scanned) return new WageReading(kept.Select(e => e with { Scanned = true, NeedsReview = true, Notes = [WageFields.Scanned, .. e.Notes] }).ToList(), new WagePerson(person.TaxId));
        return new WageReading(kept.ToList(), person);
    }

    private static WagePerson Merge(WagePerson a, WagePerson b) => new(a.TaxId ?? b.TaxId, a.BirthDate ?? b.BirthDate, a.Religion ?? b.Religion);

    private static WagePerson Person(PageLayout page)
    {
        string? taxId = null;
        if (TaxIdLabel().IsMatch(page.Text))
        {
            var ids = page.Text.Split('\n').SelectMany(l => TaxIdPattern().Matches(l)).Select(m => m.Value.Replace(" ", "", StringComparison.Ordinal))
                .Where(TaxIdentifiers.IsTaxId).Distinct().ToList();
            if (ids.Count == 1) taxId = ids[0];
        }

        DateOnly? birth = null;
        if (page.Find(t => t.StartsWith("Geburtsdatum", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Geb.-Dat", StringComparison.OrdinalIgnoreCase)) is { } label)
        {
            var beside = page.Rows.First(r => r.Contains(label)).FirstOrDefault(w => w.X0 > label.X1 && w.X0 - label.X1 < 90 && Date(w.Text) is not null);
            birth = Date((beside ?? page.Below(label, accept: w => Date(w.Text) is not null))?.Text);
        }

        var religion = page.Find(t => t == "Konfession") is { } k
            ? page.Below(k)?.Text.ToLowerInvariant() switch { "rk" => "RK", "ev" => "EV", "ak" => "AK", "--" or "vd" => "VD", _ => null }
            : null;
        return new WagePerson(taxId, birth, religion);
    }

    /// <summary>„17.05.1990“ oder „170590“ (DATEV).</summary>
    internal static DateOnly? Date(string? text)
    {
        if (DateOnly.TryParseExact(text, ["dd.MM.yyyy", "d.M.yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        // Zweistellige Jahre: ab 30 gehören sie ins 20. Jahrhundert.
        if (text is { Length: 6 } && text.All(char.IsAsciiDigit) && int.Parse(text[4..], CultureInfo.InvariantCulture) is var yy
            && DateOnly.TryParseExact(text[..4] + (yy >= 30 ? "19" : "20") + text[4..], "ddMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return date;
        return null;
    }
}

/// <summary>Der Monat, für den eine Abrechnung gilt.</summary>
internal static partial class PayPeriod
{
    private const string Names = "Januar|Jänner|Februar|März|Maerz|April|Mai|Juni|Juli|August|September|Oktober|November|Dezember";

    [GeneratedRegex(@"\b01\.(\d{2})\.(?:(20\d{2}))?\s*(?:-|–|bis)\s*(\d{2})\.(\d{2})\.(20\d{2})\b")]
    private static partial Regex Range();

    [GeneratedRegex(@"(?:für|fuer|monat|zeitraum|periode)[^\n\d]{0,25}?\b(" + Names + @")\s*(20\d{2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex LabelledName();

    [GeneratedRegex(@"\b(" + Names + @")\s*(20\d{2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnyName();

    [GeneratedRegex(@"(?:für|fuer|monat|zeitraum|periode)[^\n\d]{0,25}?\b(0[1-9]|1[0-2])\s?[./]\s?(20\d{2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex LabelledNumber();

    public static (int Year, int Month)? Find(PageLayout page)
    {
        var text = page.Text;
        if (LabelledName().Match(text) is { Success: true } a) return (Int(a.Groups[2]), Month(a.Groups[1].Value));
        if (LabelledNumber().Match(text) is { Success: true } b) return (Int(b.Groups[2]), Int(b.Groups[1]));
        // Ganzer Monat als Zeitraum, z. B. 01.09.2025 - 30.09.2025; Jahreszeiträume zählen nicht.
        foreach (Match r in Range().Matches(text))
            if (r.Groups[1].Value == r.Groups[4].Value && Int(r.Groups[1]) is >= 1 and <= 12) return (Int(r.Groups[5]), Int(r.Groups[1]));
        return AnyName().Match(text) is { Success: true } c ? (Int(c.Groups[2]), Month(c.Groups[1].Value)) : null;
    }

    private static int Int(Group g) => int.Parse(g.Value, CultureInfo.InvariantCulture);

    private static int Month(string name) => name.ToLowerInvariant()[..3] switch
    {
        "jan" or "jän" => 1, "feb" => 2, "mär" or "mae" => 3, "apr" => 4, "mai" => 5, "jun" => 6, "jul" => 7, "aug" => 8, "sep" => 9, "okt" => 10, "nov" => 11, _ => 12,
    };
}
