namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>Stand eines Monats: durch Lohnsteuerbescheinigung, eigene Abrechnung oder Jahreswerte belegt, ohne Job, noch nicht vorbei oder fehlend.</summary>
public enum WageMonthState { Certificate, Payslip, Included, NoJob, Later, Missing }

public sealed record WageMonth(int Month, WageMonthState State);

/// <summary>Was die Belege eines Jahres zusammen ergeben.</summary>
/// <param name="Values">Summen je Feld. Ein Feld fehlt, wenn es auf einem der verwendeten Belege nicht erkannt wurde.</param>
/// <param name="Source">Woraus die Summen stammen, für die Anzeige am Feld.</param>
/// <param name="Used">Belege, die in die Summen eingehen; die übrigen sind durch andere abgedeckt.</param>
/// <param name="ParallelJobs">Mehrere Arbeitgeber zur selben Zeit: Die Abgabe ist Pflicht (§ 46 Abs. 2 Nr. 2 EStG).</param>
public sealed record WageSummary(
    IReadOnlyList<WageMonth> Months, IReadOnlyList<int> Missing, IReadOnlyDictionary<WageField, decimal> Values, IReadOnlyList<WageField> Unrecognised,
    string? Source, bool ParallelJobs, IReadOnlyList<string> Notes, IReadOnlyList<WageEntry> Used);

/// <summary>
/// Führt Lohnsteuerbescheinigungen und Abrechnungen eines Jahres zusammen. Die Bescheinigung geht vor; sonst zählen die Jahreswerte der neuesten
/// Abrechnung je Arbeitgeber und dazu die Monate danach einzeln. Kein Monat wird doppelt gezählt, keiner stillschweigend mit 0 ergänzt.
/// </summary>
public static class WageYear
{
    private sealed record Part(WageEntry Entry, IReadOnlyDictionary<WageField, decimal> Figures, string Source);

    /// <param name="entries">Belege in der Reihenfolge des Hochladens; bei doppelten zählt der letzte.</param>
    public static WageSummary Build(int year, IEnumerable<WageEntry> entries, IReadOnlyCollection<int> monthsWithoutJob, DateOnly today)
    {
        var all = entries.Where(e => e.Year == year).ToList();
        var notes = new List<string>();
        var parts = new List<Part>();
        var state = new Dictionary<int, WageMonthState>();

        // Dieselbe Bescheinigung zweimal: Die letzte ersetzt die frühere (Korrektur), außer die Personalnummern zeigen zwei Arbeitgeber.
        var certificates = new List<WageEntry>();
        foreach (var c in all.Where(e => e.Kind == WageDocumentKind.Certificate))
        {
            var replaced = certificates.FindIndex(o => o.FromMonth == c.FromMonth && o.ToMonth == c.ToMonth && !Different(o, c));
            if (replaced >= 0)
            {
                if (!Same(certificates[replaced].Figures, c.Figures))
                    notes.Add($"Zwei Lohnsteuerbescheinigungen für {Span(c)} mit verschiedenen Beträgen: Es zählt die zuletzt hochgeladene. Hattest du zwei Jobs, trage die Summen selbst ein.");
                certificates[replaced] = c;
            }
            else
            {
                certificates.Add(c);
            }
        }

        foreach (var c in certificates)
        {
            parts.Add(new Part(c, c.Figures, "Lohnsteuerbescheinigung"));
            for (var m = c.FromMonth; m <= c.ToMonth; m++) state[m] = WageMonthState.Certificate;
        }

        var parallel = certificates.SelectMany((a, i) => certificates.Skip(i + 1).Select(b => a.FromMonth <= b.ToMonth && b.FromMonth <= a.ToMonth)).Any(x => x);

        foreach (var group in Employers(all.Where(e => e.Kind == WageDocumentKind.Payslip)))
        {
            // Je Monat zählt die zuletzt hochgeladene Abrechnung.
            var slips = group.GroupBy(e => e.FromMonth).Select(g => g.Last()).OrderBy(e => e.FromMonth).ToList();
            bool Certified(int m) => state.GetValueOrDefault(m, WageMonthState.Missing) == WageMonthState.Certificate;

            // Eine andere Personalnummer kann ein zweiter Job oder nur eine andere Schreibweise sein: nicht mitzählen, sondern sagen.
            if (slips.Any(s => Certified(s.FromMonth)) && certificates.All(c => Different(c, slips[0])))
                notes.Add("Eine Abrechnung hat eine andere Personalnummer als die Lohnsteuerbescheinigung. Für denselben Zeitraum zählt nur die Bescheinigung. Hattest du zwei Jobs, lade auch die zweite Bescheinigung hoch.");
            var open = slips.Where(s => !Certified(s.FromMonth)).ToList();
            if (open.Count == 0) continue;
            var latest = open.LastOrDefault(s => s.YearFigures is not null);
            if (latest is not null)
            {
                parts.Add(new Part(latest, latest.YearFigures!, $"Abrechnung {MonthName(latest.FromMonth)} (Jahreswerte)"));
                var start = latest.EntryDate is { } d && d.Year == year ? d.Month : 1;
                for (var m = start; m <= latest.FromMonth; m++) Mark(m, slips.Any(s => s.FromMonth == m) ? WageMonthState.Payslip : WageMonthState.Included);
            }

            foreach (var s in open.Where(s => latest is null || s.FromMonth > latest.FromMonth))
            {
                parts.Add(new Part(s, s.Figures, $"Abrechnung {MonthName(s.FromMonth)}"));
                Mark(s.FromMonth, WageMonthState.Payslip);
            }

            void Mark(int m, WageMonthState to)
            {
                // Ohne Eintrittsdatum reichen die Jahreswerte rechnerisch bis Januar; zwei Jobs zeigt erst eine Abrechnung im selben Monat.
                if (!state.TryAdd(m, to)) parallel |= to == WageMonthState.Payslip && state[m] == WageMonthState.Payslip;
            }
        }

        foreach (var m in monthsWithoutJob) state.TryAdd(m, WageMonthState.NoJob);
        var firstOpen = year < today.Year ? 13 : year > today.Year ? 1 : today.Month;
        var months = Enumerable.Range(1, 12).Select(m => new WageMonth(m, state.GetValueOrDefault(m, m >= firstOpen ? WageMonthState.Later : WageMonthState.Missing))).ToList();

        var values = new Dictionary<WageField, decimal>();
        var unrecognised = new List<WageField>();
        foreach (var field in parts.Count == 0 ? [] : Enum.GetValues<WageField>())
        {
            var known = parts.Where(p => p.Figures.ContainsKey(field)).ToList();
            var complete = known.Count == parts.Count;
            if (complete || (known.Count > 0 && !WageFields.Core.Contains(field) && field != WageField.PensionEmployer)) values[field] = known.Sum(p => p.Figures[field]);
            else if (WageFields.Core.Contains(field)) unrecognised.Add(field);
        }

        if (parallel) notes.Add("Du hattest zwei Jobs zur selben Zeit. Lohn mit Steuerklasse 6 gehört in der Anlage N in die zweite Spalte.");
        var sources = parts.Select(p => p.Source).Distinct().ToList();
        return new WageSummary(months, months.Where(m => m.State == WageMonthState.Missing).Select(m => m.Month).ToList(), values, unrecognised,
            sources.Count switch { 0 => null, 1 when parts.Count == 1 => sources[0], 1 => $"{parts.Count} Lohnsteuerbescheinigungen", 2 => string.Join(" und ", sources), _ => $"{parts.Count} Belege" },
            parallel, notes, parts.Select(p => p.Entry).ToList());
    }

    public static string MonthName(int month) => System.Globalization.CultureInfo.GetCultureInfo("de-DE").DateTimeFormat.GetMonthName(month);

    /// <summary>„Januar bis März und Mai“.</summary>
    public static string MonthList(IReadOnlyList<int> months)
    {
        var spans = new List<(int From, int To)>();
        foreach (var m in months.Order())
        {
            if (spans.Count > 0 && spans[^1].To == m - 1) spans[^1] = (spans[^1].From, m);
            else spans.Add((m, m));
        }

        var names = spans.SelectMany(s => s.To - s.From >= 2 ? [$"{MonthName(s.From)} bis {MonthName(s.To)}"] : s.From == s.To ? new[] { MonthName(s.From) } : [MonthName(s.From), MonthName(s.To)]).ToList();
        return names.Count < 2 ? string.Concat(names) : $"{string.Join(", ", names.SkipLast(1))} und {names[^1]}";
    }

    private static string Span(WageEntry e) => e is { FromMonth: 1, ToMonth: 12 } ? "das ganze Jahr" : e.FromMonth == e.ToMonth ? MonthName(e.FromMonth) : $"{MonthName(e.FromMonth)} bis {MonthName(e.ToMonth)}";

    private static bool Different(WageEntry a, WageEntry b) => a.EmployeeNumber is not null && b.EmployeeNumber is not null && Number(a) != Number(b);

    /// <summary>Führende Nullen sind je nach Beleg dabei oder nicht.</summary>
    private static string? Number(WageEntry e) => e.EmployeeNumber?.TrimStart('0');

    /// <summary>Abrechnungen je Arbeitgeber. Ohne Personalnummer gehören sie zum einzigen bekannten Arbeitgeber.</summary>
    private static IEnumerable<IGrouping<string, WageEntry>> Employers(IEnumerable<WageEntry> slips)
    {
        var list = slips.ToList();
        var numbers = list.Select(Number).Where(n => n is not null).Distinct().ToList();
        return list.GroupBy(s => Number(s) ?? (numbers.Count == 1 ? numbers[0]! : ""));
    }

    private static bool Same(IReadOnlyDictionary<WageField, decimal> a, IReadOnlyDictionary<WageField, decimal> b) =>
        a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out var v) && v == x.Value);
}
