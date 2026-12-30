using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using KryptoSteuer.Application.TaxReturns.Wages;

namespace KryptoSteuer.Importers.Scans;

/// <summary>
/// Macht aus der Antwort der Texterkennung (hOCR) dieselben Wörter mit Positionen, wie sie eine PDF liefert: gedrehte Seiten aufgerichtet, schief Fotografiertes
/// geradegezogen, Maße in Punkten einer A4-Seite. Reine Funktion.
/// </summary>
public static partial class HocrPage
{
    private const double A4Width = 595;
    private const double A4Height = 842;

    /// <summary>Darunter rät die Texterkennung eher, als dass sie liest.</summary>
    private const int LeastConfidence = 30;

    [GeneratedRegex(@"bbox (-?\d+) (-?\d+) (-?\d+) (-?\d+)")]
    private static partial Regex Box();

    [GeneratedRegex(@"textangle (\d+)")]
    private static partial Regex Angle();

    [GeneratedRegex(@"x_size ([\d.]+)")]
    private static partial Regex Size();

    [GeneratedRegex(@"baseline (-?[\d.]+) (-?[\d.]+)")]
    private static partial Regex Baseline();

    [GeneratedRegex(@"x_wconf (\d+)")]
    private static partial Regex Confidence();

    private sealed record Piece(string Text, double X0, double X1, double Base);

    private sealed record Word(string Text, double X0, double Y0, double X1, double Y1);

    /// <param name="BaseAt">Höhe der Grundlinie an einer Stelle der Zeile; fehlt bei gedrehten Zeilen.</param>
    private sealed record Line(int Angle, double Size, Func<double, double>? BaseAt, IReadOnlyList<Word> Words);

    public static IReadOnlyList<PdfPageText> Read(string hocr) => XDocumentOf(hocr).Descendants().Where(e => Class(e) == "ocr_page").Select(Page).ToList();

    private static PdfPageText Page(XElement page)
    {
        if (Box().Match(Title(page)) is not { Success: true } size) return new PdfPageText([]);
        var (width, height) = (Number(size, 3) - Number(size, 1), Number(size, 4) - Number(size, 2));
        var lines = page.Descendants().Where(e => Class(e) is "ocr_line" or "ocr_header" or "ocr_caption" or "ocr_textfloat").Select(LineOf).Where(l => l.Words.Count > 0).ToList();
        if (lines.Count == 0 || width <= 0 || height <= 0) return new PdfPageText([]);

        // Die Seite steht so, wie die meisten Wörter stehen; Einzelnes in anderer Richtung ist Beiwerk am Rand.
        var angle = lines.GroupBy(l => l.Angle).MaxBy(g => g.Sum(l => l.Words.Count))!.Key;
        if (angle is 90 or 270) (width, height) = (height, width);
        var rows = lines.Where(l => l.Angle == angle).Select(l => l.Words.Select(w => Upright(w, l, width, height)).OrderBy(p => p.X0).ToList()).ToList();

        var slope = Slope(rows);
        var scale = width > height ? A4Width / width : Math.Min(A4Width / width, A4Height / height);
        var words = new List<PdfWord>();
        foreach (var row in rows)
        {
            // Die Kästen einzelner Wörter sind oft zu hoch; alle Wörter einer Zeile bekommen deshalb dieselbe Höhe.
            var bases = row.Select(p => p.Base - (slope * (p.X0 + p.X1) / 2)).Order().ToList();
            var y = bases[(bases.Count - 1) / 2] * scale;
            words.AddRange(row.Select(p => new PdfWord(p.Text, p.X0 * scale, p.X1 * scale, y)));
        }

        return new PdfPageText(words);
    }

    private static Line LineOf(XElement line)
    {
        var title = Title(line);
        var words = new List<Word>();
        foreach (var w in line.Descendants().Where(e => Class(e) == "ocrx_word"))
        {
            var t = Title(w);
            if (Box().Match(t) is not { Success: true } b || (Confidence().Match(t) is { Success: true } c && Number(c, 1) < LeastConfidence)) continue;
            if (ScanText.Tidy(w.Value) is { Length: > 0 } text) words.Add(new Word(text, Number(b, 1), Number(b, 2), Number(b, 3), Number(b, 4)));
        }

        Func<double, double>? baseAt = null;
        if (Baseline().Match(title) is { Success: true } l && Box().Match(title) is { Success: true } box)
        {
            var (slope, offset, left, bottom) = (Number(l, 1), Number(l, 2), Number(box, 1), Number(box, 4));
            baseAt = x => bottom + offset + (slope * (x - left));
        }

        return new Line(Angle().Match(title) is { Success: true } a ? (int)Number(a, 1) : 0, Size().Match(title) is { Success: true } s ? Number(s, 1) : 0, baseAt, words);
    }

    /// <summary>Bei gedrehten Seiten nennt die Texterkennung die Lage im ungedrehten Bild. <paramref name="width"/> und <paramref name="height"/> gelten für die aufgerichtete Seite.</summary>
    private static Piece Upright(Word w, Line line, double width, double height)
    {
        if (line is { Angle: 0, BaseAt: { } at }) return new Piece(w.Text, w.X0, w.X1, at((w.X0 + w.X1) / 2));
        var (left, right, bottom) = line.Angle switch
        {
            90 => (width - w.Y1, width - w.Y0, w.X1),
            180 => (width - w.X1, width - w.X0, height - w.Y0),
            270 => (w.Y0, w.Y1, height - w.X0),
            _ => (w.X0, w.X1, w.Y1),
        };
        // Unterlängen reichen unter die Grundlinie.
        var deep = w.Text.IndexOfAny(['g', 'j', 'p', 'q', 'y', 'Q', '(', ')', '/']) >= 0 ? 0.22 : w.Text.IndexOfAny([',', ';']) >= 0 ? 0.12 : 0;
        return new Piece(w.Text, left, right, bottom - (deep * line.Size));
    }

    /// <summary>Wie schief liegt die Seite? Mittlere Neigung der langen Zeilen, einzelne Ausreißer zählen nicht.</summary>
    private static double Slope(IReadOnlyList<IReadOnlyList<Piece>> rows)
    {
        var slopes = rows.Where(r => r.Count > 1).Select(r => (Length: r[^1].X0 - r[0].X0, Rise: r[^1].Base - r[0].Base))
            .Where(l => l.Length > 0).Select(l => (l.Length, Slope: l.Rise / l.Length)).OrderBy(l => l.Slope).ToList();
        var half = slopes.Sum(l => l.Length) / 2;
        foreach (var l in slopes)
        {
            half -= l.Length;
            if (half <= 0) return Math.Abs(l.Slope) < 0.2 ? l.Slope : 0;
        }

        return 0;
    }

    private static XDocument XDocumentOf(string hocr)
    {
        // Nur die Struktur zählt: keine Dokumenttypen, keine Verweise nach außen.
        using var reader = XmlReader.Create(new StringReader(hocr), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        return XDocument.Load(reader);
    }

    private static string? Class(XElement e) => (string?)e.Attribute("class");

    private static string Title(XElement e) => (string?)e.Attribute("title") ?? "";

    private static double Number(Match m, int group) => double.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);
}

/// <summary>Übliche Verwechslungen der Texterkennung in Bezeichnungen. An Beträgen wird nie etwas geändert.</summary>
public static partial class ScanText
{
    [GeneratedRegex(@"^(\d{1,2})[A-Z]?[.,;:%]$")]
    private static partial Regex Item();

    public static string Tidy(string word)
    {
        var text = word.Trim().Trim('_', '|', '[', ']', '{', '}');
        // „15,“ und „4A.“ sind Nummern des Vordrucks.
        if (Item().Match(text) is { Success: true } m) return m.Groups[1].Value + ".";
        if (text.Any(char.IsAsciiDigit)) return text;
        if (text == "ct") return "Ct";
        if (text.StartsWith("Ifd", StringComparison.Ordinal)) text = "l" + text[1..];
        return text.Replace("siohn", "slohn", StringComparison.Ordinal);
    }
}
