using System.Globalization;
using System.Text.RegularExpressions;

namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>Ein Wort mit Position in Punkten; <paramref name="Y"/> ist die Grundlinie, von oben gezählt.</summary>
public sealed record PdfWord(string Text, double X0, double X1, double Y);

public sealed record PdfPageText(IReadOnlyList<PdfWord> Words);

/// <summary>Port: liest den Text einer PDF samt Positionen, ohne Netz. Bilder ergeben hier keinen Text.</summary>
public interface IPdfTextReader
{
    /// <exception cref="PdfUnreadableException">Die Datei ist geschützt oder keine lesbare PDF.</exception>
    IReadOnlyList<PdfPageText> Read(byte[] pdf, string? password);
}

/// <summary>Port: Texterkennung für Fotos und eingescannte PDF, auf dem eigenen Rechner. Liefert dieselben Wörter mit Positionen wie <see cref="IPdfTextReader"/>,
/// und das in mehreren Lesungen, die sich gegenseitig prüfen (<see cref="ScanReading"/>).</summary>
public interface IScanTextReader
{
    /// <exception cref="ScanException">Das Bild lässt sich nicht lesen, oder die Texterkennung ist nicht eingerichtet.</exception>
    Task<IReadOnlyList<IReadOnlyList<PdfPageText>>> ReadImageAsync(byte[] image, CancellationToken cancellationToken);

    /// <param name="pages">Seitenzahl der PDF.</param>
    /// <exception cref="ScanException">Die Datei lässt sich nicht lesen, oder die Texterkennung ist nicht eingerichtet.</exception>
    Task<IReadOnlyList<IReadOnlyList<PdfPageText>>> ReadPdfAsync(byte[] pdf, int pages, CancellationToken cancellationToken);
}

public sealed class ScanException(bool missing) : Exception
{
    /// <summary>Die Texterkennung fehlt auf diesem Rechner.</summary>
    public bool Missing { get; } = missing;
}

public sealed class PdfUnreadableException(bool passwordNeeded) : Exception
{
    public bool PasswordNeeded { get; } = passwordNeeded;
}

/// <summary>Wörter einer Seite in Zeilen, von oben nach unten und von links nach rechts. Kleine Höhenunterschiede (Hochzahlen, andere Schrift) zählen als eine Zeile.</summary>
internal sealed class PageLayout
{
    private const double SameRow = 3.5;

    public IReadOnlyList<IReadOnlyList<PdfWord>> Rows { get; }
    public string Text { get; }

    public PageLayout(IEnumerable<PdfWord> words)
    {
        var rows = new List<List<PdfWord>>();
        foreach (var w in words.Where(w => !string.IsNullOrWhiteSpace(w.Text)).OrderBy(w => w.Y).ThenBy(w => w.X0))
        {
            if (rows.Count > 0 && w.Y - rows[^1][0].Y <= SameRow) rows[^1].Add(w);
            else rows.Add([w]);
        }

        Rows = rows.Select(r => (IReadOnlyList<PdfWord>)r.OrderBy(w => w.X0).ToList()).ToList();
        Text = string.Join('\n', Rows.Select(r => string.Join(' ', r.Select(w => w.Text))));
    }

    /// <summary>Text unter einer Überschrift: die nächste Zeile darunter, deren Wort in derselben Spalte steht.</summary>
    public PdfWord? Below(PdfWord label, double maxDistance = 16, Func<PdfWord, bool>? accept = null) =>
        Rows.SelectMany(r => r).Where(w => w.Y - label.Y > SameRow && w.Y - label.Y <= maxDistance && w.X0 <= label.X1 + 6 && w.X1 >= label.X0 - 6)
            .Where(w => accept is null || accept(w)).OrderBy(w => w.Y).ThenBy(w => Math.Abs(w.X1 - label.X1)).FirstOrDefault();

    public PdfWord? Find(Func<string, bool> match) => Rows.SelectMany(r => r).FirstOrDefault(w => match(w.Text));
}

/// <summary>Beträge, wie sie auf Lohnbelegen stehen: „1.234,56“, „887,25-“ oder ohne Komma („3.00000“ = 3.000,00).</summary>
internal static partial class PayAmount
{
    [GeneratedRegex(@"^[-−–+]?(\d{1,3}(\.\d{3})+|\d+),\d{2}[-−–]?$")]
    private static partial Regex WithComma();

    [GeneratedRegex(@"^[-−–]?\d[\d.]*[-−–]?$")]
    private static partial Regex Digits();

    public static decimal? Parse(string text, bool impliedCents = false)
    {
        var t = text.Trim().TrimEnd('€').Trim();
        var negative = t.Length > 1 && ("-−–".Contains(t[0]) || "-−–".Contains(t[^1]));
        var digits = t.Trim('-', '−', '–', '+');
        decimal value;
        if (WithComma().IsMatch(t)) value = decimal.Parse(digits.Replace(".", "", StringComparison.Ordinal).Replace(',', '.'), CultureInfo.InvariantCulture);
        else if (impliedCents && Digits().IsMatch(t) && digits.Length <= 14) value = decimal.Parse(digits.Replace(".", "", StringComparison.Ordinal), CultureInfo.InvariantCulture) / 100m;
        else return null;
        return negative ? -value : value;
    }
}
