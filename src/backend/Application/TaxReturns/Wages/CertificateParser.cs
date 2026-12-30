using System.Globalization;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>
/// Liest den Ausdruck der elektronischen Lohnsteuerbescheinigung. Die Nummern 1 bis 34 sind amtlich festgelegt (§ 41b EStG); ein Betrag zählt nur,
/// wenn neben der Nummer auch die passende Bezeichnung steht. Betrag und Cent stehen in zwei Spalten („EUR“ und „Ct“).
/// </summary>
internal static partial class CertificateParser
{
    private sealed record Item(WageField? Field, string Keyword, string Name);

    private static readonly Dictionary<int, Item> Items = new()
    {
        [3] = new(WageField.GrossWage, "Bruttoarbeitslohn", ""),
        [4] = new(WageField.WageTax, "Lohnsteuer", ""),
        [5] = new(WageField.WageSoli, "Solidarit", ""),
        [6] = new(WageField.WageChurchTax, "Kirchensteuer", ""),
        [7] = new(null, "Kirchensteuer", "Kirchensteuer des Ehegatten"),
        [8] = new(null, "Versorgungsbez", "Versorgungsbezüge"),
        [9] = new(null, "mehrere", "Versorgungsbezüge für mehrere Jahre"),
        [10] = new(null, "mehrere", "Arbeitslohn für mehrere Jahre oder Abfindung"),
        [15] = new(WageField.WageReplacement, "Kurzarbeitergeld|Progressionsvorbehalt", ""),
        [16] = new(null, "Steuerfreier", "steuerfreier Arbeitslohn aus dem Ausland"),
        [17] = new(WageField.CommuteTaxFree, "Entfernungspauschale", ""),
        [18] = new(WageField.CommuteFlatTaxed, "15", ""),
        [20] = new(null, "Verpflegung", "steuerfreie Verpflegungszuschüsse"),
        [21] = new(null, "Haushaltsf", "Arbeitgeberleistungen bei doppelter Haushaltsführung"),
        [25] = new(WageField.HealthEmployee, "Krankenversicherung", ""),
        [26] = new(WageField.CareEmployee, "Pflegeversicherung", ""),
        [27] = new(WageField.UnemploymentEmployee, "Arbeitslosenversicherung", ""),
        [28] = new(null, "privat", "private Kranken- und Pflegeversicherung"),
    };

    /// <summary>Nummern mit Unterpunkten a), b) und c).</summary>
    private static readonly Dictionary<int, (string Keyword, WageField? A, WageField? B, WageField? C, string NameB)> Split = new()
    {
        [22] = ("Arbeitgeber", WageField.PensionEmployer, null, null, "Arbeitgeberbeitrag zum Versorgungswerk"),
        [23] = ("Arbeitnehmer", WageField.PensionEmployee, null, null, "Beitrag zum Versorgungswerk"),
        [24] = ("Arbeitgeberzusch", WageField.HealthSubsidy, null, WageField.CareSubsidy, "Zuschuss zur privaten Krankenversicherung"),
    };

    [GeneratedRegex(@"^(\d{1,2})([a-c])?\.$")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"Lohnsteuerbescheinigung\D{0,40}?(20\d{2})", RegexOptions.IgnoreCase)]
    private static partial Regex YearPattern();

    [GeneratedRegex(@"(\d{2})\.(\d{2})\.(?:20\d{2})?\s*(?:-|–|bis)\s*(\d{2})\.(\d{2})\.?(?:20\d{2})?")]
    private static partial Regex PeriodPattern();

    public static bool IsCertificate(PageLayout page) =>
        page.Text.Contains("Lohnsteuerbescheinigung", StringComparison.OrdinalIgnoreCase) && page.Text.Contains("Bruttoarbeitslohn", StringComparison.OrdinalIgnoreCase)
        && page.Text.Contains("Bescheinigungszeitraum", StringComparison.OrdinalIgnoreCase);

    /// <summary>Woran eine Zeile auch ohne ihre Nummer zu erkennen ist; einzelne Ziffern am Rand übersieht die Texterkennung öfter.</summary>
    private static readonly (int Number, string Label)[] Lines =
    [
        (3, "Bruttoarbeitslohn"), (4, "EinbehalteneLohnsteuer"), (5, "Solidaritätszuschlag"), (6, "KirchensteuerdesArbeitnehmers"), (7, "KirchensteuerdesEhegatten"),
        (8, "enthalteneVersorgungsbez"), (10, "Arbeitslohnfürmehrere"), (15, "Kurzarbeitergeld"), (17, "Entfernungspauschale"), (18, "Pauschalmit15"), (20, "Verpflegungszusch"),
        (22, "Arbeitgeberanteil"), (23, "Arbeitnehmeranteil"), (24, "Arbeitgeberzusch"), (25, "zurgesetzlichenKrankenversicherung"), (26, "zursozialenPflegeversicherung"),
        (27, "Arbeitslosenversicherung"), (28, "privatenKrankenundPflege"),
    ];

    /// <summary>Ergänzt fehlende Nummern links neben ihrer Bezeichnung, jede höchstens einmal und nur in der Reihenfolge des Vordrucks.</summary>
    private static PageLayout WithNumbers(PageLayout page)
    {
        var found = page.Rows.SelectMany(r => r).Select(w => (Word: w, Match: NumberPattern().Match(w.Text))).Where(n => n.Match.Success)
            .Select(n => (n.Word, Number: int.Parse(n.Match.Groups[1].Value, CultureInfo.InvariantCulture))).Where(n => n.Number is >= 3 and <= 34).ToList();
        if (found.Count == 0) return page;
        var left = found.Select(n => n.Word.X0).MaxBy(x => found.Where(n => Math.Abs(n.Word.X0 - x) < 7).Select(n => n.Number).Distinct().Count());
        var known = found.Where(n => Math.Abs(n.Word.X0 - left) < 7).Select(n => n.Number).ToHashSet();
        var added = new List<PdfWord>();
        var from = 0;
        foreach (var (number, label) in Lines)
        {
            var at = page.Rows.ToList().FindIndex(from, r => string.Concat(r.Where(w => w.X0 > left - 1).Select(w => w.Text)).Replace("-", "", StringComparison.Ordinal).Contains(label, StringComparison.OrdinalIgnoreCase));
            if (at < 0) continue;
            from = at;
            if (!known.Contains(number)) added.Add(new PdfWord($"{number}.", left, left + 6, page.Rows[at].Where(w => w.X0 > left - 1).Min(w => w.Y)));
        }

        return added.Count == 0 ? page : new PageLayout(page.Rows.SelectMany(r => r).Concat(added));
    }

    /// <param name="scanned">Aus einem Bild gelesen: Nummern können fehlen, und ein Betrag ohne Cent gilt als nicht gelesen.</param>
    public static WageEntry? Read(PageLayout page, bool scanned = false)
    {
        if (scanned) page = WithNumbers(page);
        if (YearPattern().Match(page.Text) is not { Success: true } y) return null;
        var year = int.Parse(y.Groups[1].Value, CultureInfo.InvariantCulture);
        var words = page.Rows.SelectMany(r => r).ToList();

        // Die Nummern stehen untereinander in einer Spalte; Verweise im Text („von 3.“) liegen weiter rechts.
        var numbers = words.Select(w => (Word: w, Match: NumberPattern().Match(w.Text))).Where(n => n.Match.Success)
            .Select(n => (n.Word, Number: int.Parse(n.Match.Groups[1].Value, CultureInfo.InvariantCulture), Sub: n.Match.Groups[2].Value)).Where(n => n.Number is >= 1 and <= 34).ToList();
        if (numbers.Count == 0) return null;
        var left = numbers.Select(n => n.Word.X0).MaxBy(x => numbers.Where(n => Math.Abs(n.Word.X0 - x) < 7).Select(n => n.Number).Distinct().Count());
        var anchors = numbers.Where(n => Math.Abs(n.Word.X0 - left) < 7).OrderBy(n => n.Word.Y).ToList();

        var euro = words.Where(w => w.Text is "EUR" && w.X0 > left && words.Any(c => c.Text is "Ct" or "Cent" && Math.Abs(c.Y - w.Y) <= (scanned ? 8 : 3.5))).Select(w => (double?)w.X0).FirstOrDefault();
        var cent = words.Where(w => w.Text is "Ct" or "Cent" && w.X0 > left).Select(w => (double?)w.X0).FirstOrDefault();

        var figures = new Dictionary<WageField, decimal>();
        var notes = new List<string>();
        var seen = new HashSet<WageField>();
        for (var i = 0; i < anchors.Count; i++)
        {
            var (anchor, number, sub) = anchors[i];
            var end = i + 1 < anchors.Count ? anchors[i + 1].Word.Y - 3 : anchor.Y + 45;
            var region = page.Rows.Select(r => (IReadOnlyList<PdfWord>)r.Where(w => w.X0 >= left - 1 && w.Y >= anchor.Y - 3 && w.Y < end && w != anchor).ToList()).Where(r => r.Count > 0).ToList();
            var text = string.Concat(region.SelectMany(r => r).Select(w => w.Text)).Replace("-", "", StringComparison.Ordinal);
            bool Says(string keyword) => keyword.Split('|').Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase));

            if (sub == "" && Items.TryGetValue(number, out var item) && Says(item.Keyword))
            {
                var (amount, readable) = Amount(region, euro, cent, scanned);
                if (item.Field is { } field)
                {
                    seen.Add(field);
                    // Ein leeres Feld heißt auf der Bescheinigung „nichts“, beim Bruttolohn dagegen „nicht gelesen“.
                    if (readable && (amount is not null || field != WageField.GrossWage)) figures.TryAdd(field, amount ?? 0m);
                }
                else if (amount is > 0m) notes.Add(NotTaken(number.ToString(CultureInfo.InvariantCulture), item.Name, amount.Value));
            }
            else if (Split.TryGetValue(number, out var parts) && (sub != "" || Says(parts.Keyword)))
            {
                foreach (var (letter, rows) in sub != "" ? [(sub[0], region)] : Subitems(region))
                {
                    var (amount, readable) = Amount(rows, euro, cent, scanned);
                    var target = letter switch { 'a' => parts.A, 'b' => parts.B, _ => parts.C };
                    if (target is { } field)
                    {
                        seen.Add(field);
                        if (readable) figures.TryAdd(field, amount ?? 0m);
                    }
                    else if (letter == 'b' && amount is > 0m) notes.Add(NotTaken($"{number} b", parts.NameB, amount.Value));
                }
            }
        }

        // Auf einem Bild fehlt manchmal nur der Bruttolohn; der Rest erspart trotzdem das Abtippen.
        if (!figures.ContainsKey(WageField.GrossWage) && (!scanned || !figures.Values.Any(v => v > 0m))) return null;
        var missing = Enum.GetValues<WageField>().Where(f => !figures.ContainsKey(f) && (scanned || WageFields.Core.Contains(f) || seen.Contains(f))).ToList();
        if (missing.Count > 0) notes.Add($"{WageFields.NotRecognised}{string.Join(", ", missing.Select(WageFields.Label))}.");

        var (from, to, known) = Period(page);
        if (!known) notes.Add("Den Bescheinigungszeitraum konnte die App nicht lesen und nimmt das ganze Jahr an.");
        var tax = figures.GetValueOrDefault(WageField.WageTax);
        var review = !known || tax > figures.GetValueOrDefault(WageField.GrossWage) * 0.5m || figures.GetValueOrDefault(WageField.WageSoli) > (tax * 0.056m) + 0.02m
            || figures.GetValueOrDefault(WageField.WageChurchTax) > (tax * 0.1m) + 0.02m;
        return new WageEntry
        {
            Kind = WageDocumentKind.Certificate, Year = year, FromMonth = from, ToMonth = to, Figures = figures, EmployeeNumber = EmployeeNumber(page), Notes = notes, NeedsReview = review,
        };
    }

    private static string NotTaken(string number, string name, decimal amount) =>
        $"Nr. {number}, {name}: {amount.ToString("N2", CultureInfo.GetCultureInfo("de-DE"))} €. Das rechnet die App nicht mit; in Mein ELSTER bitte prüfen.";

    private static (int From, int To, bool Known) Period(PageLayout page)
    {
        var rows = page.Rows.ToList();
        var at = rows.FindIndex(r => r.Any(w => w.Text.StartsWith("Bescheinigungszeitraum", StringComparison.OrdinalIgnoreCase)));
        // Der Zeitraum steht in derselben oder einer der nächsten Zeilen.
        var text = string.Join(' ', rows.Skip(at).Take(3).SelectMany(r => r).Select(w => w.Text));
        if (PeriodPattern().Match(text) is not { Success: true } m) return (1, 12, false);
        var from = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        var to = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
        return from is >= 1 and <= 12 && to is >= 1 and <= 12 && from <= to ? (from, to, true) : (1, 12, false);
    }

    private static string? EmployeeNumber(PageLayout page)
    {
        if (page.Find(t => t.StartsWith("Personalnummer", StringComparison.OrdinalIgnoreCase)) is not { } label) return null;
        return page.Rows.First(r => r.Contains(label)).FirstOrDefault(w => w.X0 >= label.X1 && w.X0 - label.X1 < 60 && w.Text.Any(char.IsAsciiDigit))?.Text;
    }

    private static IEnumerable<(char Letter, List<IReadOnlyList<PdfWord>> Rows)> Subitems(IReadOnlyList<IReadOnlyList<PdfWord>> region)
    {
        var current = ' ';
        List<IReadOnlyList<PdfWord>> rows = [];
        foreach (var row in region)
        {
            if (row.FirstOrDefault(w => w.Text is "a)" or "b)" or "c)") is { } marker)
            {
                if (current != ' ') yield return (current, rows);
                current = marker.Text[0];
                rows = [];
            }

            rows.Add(row);
        }

        if (current != ' ') yield return (current, rows);
    }

    /// <summary>Betrag eines Feldes. Ein leeres oder gestrichenes Feld ergibt <c>null</c>; <c>Readable</c> ist falsch, wenn Ziffern dastehen, die keinen Betrag ergeben.</summary>
    private static (decimal? Value, bool Readable) Amount(IReadOnlyList<IReadOnlyList<PdfWord>> rows, double? euro, double? cent, bool needsCents)
    {
        var readable = true;
        // Auf Bildern liegen Euro und Cent eines Feldes manchmal in zwei Zeilen.
        if (needsCents && rows.Count > 1) rows = [rows.SelectMany(r => r).OrderBy(w => w.X0).ToList()];
        foreach (var row in rows)
        {
            if (row.LastOrDefault(w => PayAmount.Parse(w.Text) is not null) is { } whole) return (PayAmount.Parse(whole.Text), true);
            var tokens = euro is { } x ? row.Where(w => w.X1 >= x - 2 && w.Text.All(c => char.IsAsciiDigit(c) || c == '.') && w.Text.Any(char.IsAsciiDigit)).ToList() : [];
            if (tokens.Count == 0) continue;

            // Letzte Zahl in der Cent-Spalte, davor die Euro, höchstens in Dreiergruppen getrennt.
            var cents = cent is { } c0 && tokens[^1].X1 >= c0 - 2 ? tokens[^1].Text : null;
            var euros = string.Join('.', tokens.SkipLast(cents is null ? 0 : 1).Select(t => t.Text));
            if ((cents is { Length: 2 } || (cents is null && !needsCents)) && Euros().IsMatch(euros))
                return (decimal.Parse(euros.Replace(".", "", StringComparison.Ordinal), CultureInfo.InvariantCulture) + (decimal.Parse(cents ?? "0", CultureInfo.InvariantCulture) / 100m), true);
            readable = false;
        }

        return (null, readable);
    }

    [GeneratedRegex(@"^(\d{1,9}|\d{1,3}(\.\d{3})+)$")]
    private static partial Regex Euros();
}
