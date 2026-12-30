namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>
/// Belege aus Bildern. Die Texterkennung liest jedes Bild zweimal mit verschiedener Einstellung: Was eine Lesung übersieht, ergänzt die andere; wo sich beide
/// widersprechen, gilt der Betrag als nicht erkannt. Reine Funktion.
/// </summary>
public static class ScanReading
{
    /// <param name="readings">Je Lesung alle Seiten der Datei.</param>
    public static WageReading Read(IReadOnlyList<IReadOnlyList<PdfPageText>> readings) =>
        readings.Select(r => WageDocumentParser.Read(r, scanned: true)).DefaultIfEmpty(new WageReading([], new WagePerson())).Aggregate(Merge);

    private static WageReading Merge(WageReading a, WageReading b)
    {
        var left = b.Entries.ToList();
        var entries = new List<WageEntry>();
        foreach (var e in a.Entries)
        {
            var other = left.FirstOrDefault(o => (o.Kind, o.Year, o.FromMonth) == (e.Kind, e.Year, e.FromMonth));
            if (other is not null) left.Remove(other);
            entries.Add(other is null ? e : Merge(e, other));
        }

        entries.AddRange(left);
        return new WageReading(entries, new WagePerson(a.Person.TaxId is { } x && b.Person.TaxId is { } y && x != y ? null : a.Person.TaxId ?? b.Person.TaxId));
    }

    private static WageEntry Merge(WageEntry a, WageEntry b)
    {
        var figures = Merge(a.Figures, b.Figures, out _);
        IReadOnlyDictionary<WageField, decimal>? year = a.YearFigures ?? b.YearFigures;
        // Jahreswerte decken frühere Monate mit ab; ein Widerspruch macht sie ganz unbrauchbar.
        if (a.YearFigures is { } x && b.YearFigures is { } y) year = Merge(x, y, out var differ) is var both && differ ? null : both;

        var missing = Enum.GetValues<WageField>().Where(f => (a.Kind == WageDocumentKind.Certificate || WageFields.Core.Contains(f)) && !figures.ContainsKey(f) && year?.ContainsKey(f) != true).ToList();
        var notes = new List<string> { WageFields.Scanned };
        notes.AddRange(a.Notes.Concat(b.Notes).Distinct().Where(n => n != WageFields.Scanned && !n.StartsWith(WageFields.NotRecognised, StringComparison.Ordinal)
            // Geht die Gegenprobe in einer der Lesungen auf, stimmen deren Beträge.
            && (n != WageFields.Mismatch || (a.Notes.Contains(n) && b.Notes.Contains(n)))));
        if (missing.Count > 0) notes.Add($"{WageFields.NotRecognised}{string.Join(", ", missing.Select(WageFields.Label))}.");
        var known = a.ToMonth == b.ToMonth ? a : a.ToMonth - a.FromMonth < b.ToMonth - b.FromMonth ? a : b;
        return known with { Figures = figures, YearFigures = year, EmployeeNumber = a.EmployeeNumber == b.EmployeeNumber ? a.EmployeeNumber : null, EntryDate = a.EntryDate ?? b.EntryDate, Notes = notes };
    }

    private static Dictionary<WageField, decimal> Merge(IReadOnlyDictionary<WageField, decimal> a, IReadOnlyDictionary<WageField, decimal> b, out bool differ)
    {
        var merged = new Dictionary<WageField, decimal>();
        differ = false;
        foreach (var field in a.Keys.Union(b.Keys).Order())
        {
            var (inA, inB) = (a.TryGetValue(field, out var x), b.TryGetValue(field, out var y));
            if (inA && inB && x != y) differ = true;
            else merged[field] = inA ? x : y;
        }

        return merged;
    }
}
