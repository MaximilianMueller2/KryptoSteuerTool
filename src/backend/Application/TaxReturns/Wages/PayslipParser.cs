using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>
/// Liest eine Monatsabrechnung. Zwei Wege: das DATEV-Formular (Beträge ohne Komma, Jahreswerte im Block „Verdienstbescheinigung“) und ein allgemeiner,
/// der Bezeichnung und Betrag in einer Zeile oder untereinander sucht. Gegenprobe: Gesamtbrutto abzüglich der Abzüge muss das Netto ergeben.
/// </summary>
internal static partial class PayslipParser
{
    [GeneratedRegex(@"[^\p{L}]")]
    private static partial Regex NonLetters();

    public static bool IsDatev(PageLayout page) =>
        page.Text.Contains("Brutto/Netto-Bezüge", StringComparison.OrdinalIgnoreCase) && page.Text.Contains("Verdienstbescheinigung", StringComparison.OrdinalIgnoreCase);

    public static WageEntry? Read(PageLayout page, int year, int month)
    {
        var found = IsDatev(page) ? Datev(page) : General(page);
        if (!found.Month.ContainsKey(WageField.GrossWage) && !found.Month.ContainsKey(WageField.WageTax)) return null;

        var entry = EntryDate(page);
        var notes = new List<string>(found.Notes);
        // Jahreswerte nur, wenn sie zum Monat passen: nie kleiner und außer beim Einstieg nicht gleich hoch.
        var yearFigures = found.Year.Count == 0 ? null : found.Year;
        if (yearFigures is not null && yearFigures.TryGetValue(WageField.GrossWage, out var total) && found.Month.TryGetValue(WageField.GrossWage, out var current))
        {
            var first = month == 1 || (entry is { } d && d.Year == year && d.Month == month);
            if (total < current || (total == current && !first)) yearFigures = null;
        }

        var missing = WageFields.Core.Where(f => !found.Month.ContainsKey(f) && yearFigures?.ContainsKey(f) != true).ToList();
        if (missing.Count > 0) notes.Add($"{WageFields.NotRecognised}{string.Join(", ", missing.Select(WageFields.Label))}.");

        var review = Implausible(found.Month) || (yearFigures is not null && Implausible(yearFigures));
        if (found is { TotalGross: { } gross, Net: { } net } && missing.Count == 0 && WageFields.Deductions.All(found.Month.ContainsKey))
            review |= Math.Abs(gross - WageFields.Deductions.Sum(f => found.Month[f]) - net) > 0.05m;
        if (review) notes.Add(WageFields.Mismatch);

        return new WageEntry
        {
            Kind = WageDocumentKind.Payslip, Year = year, FromMonth = month, ToMonth = month, Figures = found.Month, YearFigures = yearFigures,
            EmployeeNumber = EmployeeNumber(page), EntryDate = entry, Notes = notes, NeedsReview = review,
        };
    }

    private sealed class Found
    {
        public Dictionary<WageField, decimal> Month { get; } = [];
        public Dictionary<WageField, decimal> Year { get; } = [];
        public decimal? TotalGross { get; set; }
        public decimal? Net { get; set; }
        public List<string> Notes { get; } = [];
    }

    /// <summary>Fängt Lesefehler wie verrutschte Kommas ab: Kein Abzug ist so hoch wie der Lohn, keine Versicherung kostet Beschäftigte mehr als ein Achtel des Lohns.</summary>
    private static bool Implausible(IReadOnlyDictionary<WageField, decimal> f)
    {
        if (!f.TryGetValue(WageField.GrossWage, out var gross) || gross <= 0m) return false;
        decimal V(WageField x) => f.GetValueOrDefault(x);
        return V(WageField.WageTax) > gross * 0.5m || V(WageField.WageSoli) > V(WageField.WageTax) * 0.056m + 0.02m || V(WageField.WageChurchTax) > V(WageField.WageTax) * 0.1m + 0.02m
            // Bei Entgeltumwandlung ist das Steuerbrutto kleiner als das Brutto der Sozialversicherung.
            || new[] { WageField.PensionEmployee, WageField.HealthEmployee, WageField.CareEmployee, WageField.UnemploymentEmployee }.Any(x => V(x) > gross * 0.15m && V(x) > 50m);
    }

    private static string Letters(string text) => NonLetters().Replace(text, "").ToLowerInvariant();

    private static string? EmployeeNumber(PageLayout page)
    {
        if (page.Find(t => Letters(t) is "personalnr" or "personalnummer" or "persnr" or "persnummer" or "personalnrn") is not { } label) return null;
        static bool Number(PdfWord w) => w.Text.Any(char.IsAsciiDigit) && w.Text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '/');
        var beside = page.Rows.First(r => r.Contains(label)).FirstOrDefault(w => w.X0 >= label.X1 && w.X0 - label.X1 < 60);
        return (beside is not null && Number(beside) ? beside : page.Below(label, accept: Number))?.Text;
    }

    private static DateOnly? EntryDate(PageLayout page) =>
        page.Find(t => t is "Eintritt" or "Eintritt:" or "Eintrittsdatum" or "Eintrittsdatum:") is not { } label ? null
            : WageDocumentParser.Date((page.Rows.First(r => r.Contains(label)).FirstOrDefault(w => w.X0 > label.X1 && w.X0 - label.X1 < 90 && WageDocumentParser.Date(w.Text) is not null)
                ?? page.Below(label, accept: w => WageDocumentParser.Date(w.Text) is not null))?.Text);

    // ---- DATEV ----

    private static readonly Dictionary<string, WageField> DatevLabels = new()
    {
        ["steuerbrutto"] = WageField.GrossWage, ["lohnsteuer"] = WageField.WageTax, ["kirchensteuer"] = WageField.WageChurchTax, ["solidaritätszuschlag"] = WageField.WageSoli,
        ["kvbeitrag"] = WageField.HealthEmployee, ["rvbeitrag"] = WageField.PensionEmployee, ["avbeitrag"] = WageField.UnemploymentEmployee, ["pvbeitrag"] = WageField.CareEmployee,
    };

    private static Found Datev(PageLayout page)
    {
        var found = new Found();
        var title = page.Find(t => t.StartsWith("Verdienstbescheinigung", StringComparison.OrdinalIgnoreCase))!;
        var bank = page.Rows.SelectMany(r => r).Where(w => w.Text == "Bank" && w.Y > title.Y).Select(w => w.Y).DefaultIfEmpty(title.Y + 180).Min();

        // Monatswerte: Überschriften rechtsbündig über den Beträgen, je Kennzeichen (L, S, E, N …) eine Zeile.
        for (var i = 0; i < page.Rows.Count; i++)
        {
            var header = page.Rows[i];
            if (header[0].Y >= title.Y - 4) break;
            var columns = header.Where(w => DatevLabels.ContainsKey(Letters(w.Text))).Select(w => (Field: DatevLabels[Letters(w.Text)], w.X1)).ToList();
            if (columns.Count < 3) continue;
            foreach (var c in columns) found.Month.TryAdd(c.Field, 0m);
            for (var r = i + 1; r < page.Rows.Count; r++)
            {
                var row = page.Rows[r];
                if (row[0].Y >= title.Y - 4 || row.Any(w => w.Text.StartsWith("Steuer-Brutto", StringComparison.Ordinal) || w.Text.StartsWith("KV-Brutto", StringComparison.Ordinal))) break;
                var code = row[0].Text;
                // Pauschal versteuerte und steuerfreie Bezüge gehören nicht in die Steuererklärung.
                if (code is "P" or "F") continue;
                if (code is "A" or "M" && !found.Notes.Any(n => n.StartsWith("Abfindung", StringComparison.Ordinal)))
                    found.Notes.Add("Abfindung oder Lohn für mehrere Jahre: Die ermäßigte Besteuerung rechnet die App nicht, der Betrag steht im Bruttolohn.");
                foreach (var w in row)
                {
                    if (PayAmount.Parse(w.Text, impliedCents: true) is not { } value) continue;
                    var column = columns.MinBy(c => Math.Abs(c.X1 - w.X1));
                    if (Math.Abs(column.X1 - w.X1) <= 8) found.Month[column.Field] += value;
                }
            }
        }

        // Jahreswerte: Bezeichnung links, Betrag rechts daneben, zwei Spaltenpaare.
        var right = page.Rows.SelectMany(r => r).Where(w => w.Text.StartsWith("Netto-Bezüge", StringComparison.OrdinalIgnoreCase) && Math.Abs(w.Y - title.Y) < 4).Select(w => w.X0).DefaultIfEmpty(title.X0 + 240).First();
        foreach (var row in page.Rows.Where(r => r[0].Y > title.Y + 4 && r[0].Y < bank))
        {
            WageField? field = null;
            foreach (var w in row.Where(w => w.X1 < right))
            {
                if (PayAmount.Parse(w.Text, impliedCents: true) is { } value)
                {
                    if (field is { } f) found.Year[f] = value;
                    field = null;
                }
                else
                {
                    field = DatevLabels.TryGetValue(Letters(w.Text), out var hit) ? hit : null;
                    if (field is { } f) found.Year.TryAdd(f, 0m);
                }
            }
        }

        decimal? Beneath(string label) => page.Rows.SelectMany(r => r).Where(w => w.Text == label).OrderByDescending(w => w.X1).FirstOrDefault() is { } l
            ? PayAmount.Parse(page.Below(l, accept: w => PayAmount.Parse(w.Text) is not null)?.Text ?? "") : null;
        found.TotalGross = Beneath("Gesamt-Brutto");
        found.Net = Beneath("Netto-Verdienst");
        return found;
    }

    // ---- Alle anderen ----

    private const string Part = "(lfd|laufend|laufenderbezug|lfdbezug|lfdbezüge|einmal|einm|einmalig|einmalbezug|einmalzahlung|sonst|sonstig|sonstige|sonstbezug|sonstigerbezug|sonstigebezüge|ez|eb|sb|nachverrechnung|nachberechnung|nv|nb)?";
    private const string Own = "(beitrag|an|anteil|ananteil|anbeitrag|arbeitnehmer|arbeitnehmeranteil|arbeitnehmerbeitrag|beitragan|beitragarbeitnehmer|gesetzlich|gesetzl|ges)?";

    private static readonly (Regex Pattern, WageField Field)[] Labels =
    [
        (new($"^(lfd|laufendes)?(steuerbrutto|steuerpflbrutto|steuerpflichtigesbrutto|steuerpflichtigerlohn|steuerpflichtigerarbeitslohn|bruttosteuerpflichtig|lohnsteuerbrutto|lstbrutto|stbrutto|stpflbrutto){Part}$"), WageField.GrossWage),
        (new($"^(lohnsteuer|lst){Part}$"), WageField.WageTax),
        (new($"^(solidaritätszuschlag|solidaritätszuschl|solidaritätsz|solizuschlag|solz|soli){Part}$"), WageField.WageSoli),
        (new($"^(kirchensteuer|kirchenst|kist)(rk|ev|an|römkath|römischkatholisch|evang|evangelisch)?{Part}$"), WageField.WageChurchTax),
        (new($"^(rentenversicherung|rentenvers|rentenv|rvbeitrag|rv){Own}{Part}$"), WageField.PensionEmployee),
        (new($"^(krankenversicherung|krankenvers|krankenv|kvbeitrag|kvzusatzbeitrag|zusatzbeitragkv|krankenversicherungzusatzbeitrag|kv){Own}{Part}$"), WageField.HealthEmployee),
        (new($"^(pflegeversicherung|pflegevers|pflegev|pvbeitrag|pvzuschlag|zuschlagpv|pvzuschlagkinderlose|beitragszuschlagpv|pflegeversicherungzuschlag|pv){Own}{Part}$"), WageField.CareEmployee),
        (new($"^(arbeitslosenversicherung|arbeitslosenvers|arbeitslosenv|avbeitrag|alv|av){Own}{Part}$"), WageField.UnemploymentEmployee),
    ];

    private static readonly Regex TotalGross = new("^(gesamtbrutto|bruttobezügegesamt|gesamtbruttoentgelt|summebrutto|bruttogesamt|bruttoentgelt)$");
    private static readonly Regex Net = new("^(gesetzlichesnetto|gesetznetto|nettoentgelt|nettoverdienst|gesamtnetto|netto|nettolohn|nettogehalt)$");
    private static readonly Regex YearColumn = new("^(jahressum|jahressumme|jahressummen|jahreswert|jahreswerte|jahr|jahrgesamt|kumuliert|kum|kumulierung|aufgelaufen|ytd|jahresbetrag)$");
    private static readonly Regex EmployerColumn = new("^(arbeitgeber|agbeitrag|aganteil|ag|arbeitgeberanteil|arbeitgeberbeitrag|aganteile)$");

    private static Found General(PageLayout page)
    {
        var found = new Found();
        var words = page.Rows.SelectMany(r => r).ToList();
        double[] Column(Regex name) => [.. words.Where(w => name.IsMatch(Letters(w.Text))).Where(h => words.Count(w => w.Y > h.Y + 4 && Math.Abs(w.X1 - h.X1) < 16 && PayAmount.Parse(w.Text) is not null) >= 3).Select(h => h.X1)];
        var yearColumns = Column(YearColumn);
        var employerColumns = Column(EmployerColumn);
        static bool At(double[] columns, PdfWord w) => columns.Any(c => Math.Abs(c - w.X1) < 16);

        var month = new Dictionary<WageField, Dictionary<string, decimal>>();
        var year = new Dictionary<WageField, Dictionary<string, decimal>>();
        var unclear = new HashSet<WageField>();

        void Take(string label, IReadOnlyList<PdfWord> amounts, IReadOnlyList<double> rates)
        {
            var own = amounts.Where(a => !At(employerColumns, a)).ToList();
            var monthly = own.Where(a => !At(yearColumns, a)).Select(a => PayAmount.Parse(a.Text)!.Value).ToList();
            var yearly = own.Where(a => At(yearColumns, a)).Select(a => PayAmount.Parse(a.Text)!.Value).ToList();
            // „3.000,00  9,30  279,00“: Bemessung, Satz und Beitrag nebeneinander. Nur nehmen, wenn die Rechnung aufgeht.
            decimal? value = monthly.Count switch
            {
                1 => monthly[0],
                2 when rates.Count == 1 && Math.Abs((monthly[0] * (decimal)rates[0] / 100m) - Math.Abs(monthly[1])) <= 0.02m => monthly[1],
                3 when Math.Abs((monthly[0] * monthly[1] / 100m) - Math.Abs(monthly[2])) <= 0.02m => monthly[2],
                > 1 when monthly.Distinct().Count() == 1 => monthly[0],
                _ => null,
            };

            if (TotalGross.IsMatch(label)) { found.TotalGross ??= value; return; }
            if (Net.IsMatch(label)) { found.Net ??= value; return; }
            foreach (var (pattern, field) in Labels)
            {
                if (!pattern.IsMatch(label)) continue;
                if (monthly.Count > 0) Store(month, field, label, value);
                if (yearly.Count > 0) Store(year, field, label, yearly.Count == 1 ? yearly[0] : null);
                return;
            }
        }

        // Gleiche Bezeichnung zweimal (Detail und Zusammenfassung) zählt einmal; „laufend“ und „einmalig“ werden addiert.
        void Store(Dictionary<WageField, Dictionary<string, decimal>> target, WageField field, string label, decimal? value)
        {
            var parts = target.TryGetValue(field, out var known) ? known : target[field] = [];
            if (value is null || (parts.TryGetValue(label, out var before) && Math.Abs(before) != Math.Abs(value.Value))) unclear.Add(field);
            else parts[label] = value.Value;
        }

        foreach (var row in page.Rows)
        {
            var label = new List<PdfWord>();
            var amounts = new List<PdfWord>();
            var rates = new List<double>();
            void Emit()
            {
                if (label.Count > 0)
                {
                    var name = Letters(string.Concat(label.Select(w => w.Text)));
                    if (amounts.Count > 0) Take(name, amounts, rates);
                    else if (IsKnown(name) && Under(label) is { } under) Take(name, [under], []);
                }

                label = [];
                amounts = [];
                rates = [];
            }

            for (var i = 0; i < row.Count; i++)
            {
                var w = row[i];
                if (PayAmount.Parse(w.Text) is not null)
                {
                    if (i + 1 < row.Count && row[i + 1].Text == "%") { rates.Add((double)PayAmount.Parse(w.Text)!.Value); i++; continue; }
                    // „887,25 -“: Minuszeichen als eigenes Wort.
                    amounts.Add(w);
                    continue;
                }

                if (w.Text.EndsWith('%') && PayAmount.Parse(w.Text.TrimEnd('%')) is { } rate) { rates.Add((double)rate); continue; }
                if (w.Text is "-" or "−" or "–" or "€" or "EUR" or "%" or ":") continue;
                // Neue Bezeichnung nach einem Betrag oder nach einer deutlichen Lücke.
                if (amounts.Count > 0 || (label.Count > 0 && w.X0 - label[^1].X1 > 14)) Emit();
                // Lohnarten beginnen oft mit einem Schlüssel wie „/5R6“ oder „9325“.
                if (label.Count == 0 && w.Text.Any(char.IsAsciiDigit)) continue;
                label.Add(w);
            }

            Emit();
        }

        bool IsKnown(string name) => TotalGross.IsMatch(name) || Net.IsMatch(name) || Labels.Any(l => l.Pattern.IsMatch(name));
        PdfWord? Under(IReadOnlyList<PdfWord> label) =>
            page.Below(new PdfWord("", label[0].X0, label[^1].X1, label[0].Y), 30, w => PayAmount.Parse(w.Text) is not null && (Math.Abs(w.X1 - label[^1].X1) < 14 || Math.Abs(w.X0 - label[0].X0) < 6));

        // Abzüge stehen je nach Programm mit oder ohne Minus; die Mehrheit zeigt, was üblich ist, das andere Vorzeichen ist eine Erstattung.
        var signs = WageFields.Deductions.Where(month.ContainsKey).SelectMany(f => month[f].Values).ToList();
        var flip = signs.Count(v => v < 0m) > signs.Count(v => v > 0m) ? -1m : 1m;
        foreach (var (source, target) in new[] { (month, found.Month), (year, found.Year) })
            foreach (var (field, parts) in source)
                if (!unclear.Contains(field)) target[field] = field == WageField.GrossWage ? parts.Values.Sum() : parts.Values.Sum() * flip;

        // Soli und Kirchensteuer fehlen auf der Abrechnung, wenn nichts einbehalten wird; der Beleg muss jeden Abzug nennen (§ 1 Abs. 2 EBV).
        // Kommt das Wort doch vor, ohne dass ein Betrag erkannt wurde, gilt die 0 nur, wenn Brutto minus Abzüge damit genau aufgeht.
        var balances = found is { TotalGross: { } gross, Net: { } net } && Math.Abs(gross - WageFields.Deductions.Sum(f => found.Month.GetValueOrDefault(f)) - net) <= 0.05m;
        foreach (var (field, names) in new[] { (WageField.WageSoli, new[] { "soli", "solz" }), (WageField.WageChurchTax, ["kirchenst", "kist"]) })
        {
            if (unclear.Contains(field) || (!balances && words.Any(w => names.Any(n => Letters(w.Text).StartsWith(n, StringComparison.Ordinal))))) continue;
            if (found.Month.ContainsKey(WageField.WageTax)) found.Month.TryAdd(field, 0m);
            if (found.Year.ContainsKey(WageField.WageTax)) found.Year.TryAdd(field, 0m);
        }

        return found;
    }
}
