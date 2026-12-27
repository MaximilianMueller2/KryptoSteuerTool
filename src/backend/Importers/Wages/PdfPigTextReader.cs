using KryptoSteuer.Application.TaxReturns.Wages;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Exceptions;

namespace KryptoSteuer.Importers.Wages;

/// <summary>Liest PDF-Text mit PdfPig (Apache-2.0) im eigenen Prozess; die Datei verlässt den Rechner nicht.</summary>
public sealed class PdfPigTextReader : IPdfTextReader
{
    /// <summary>Ein Jahr Abrechnungen mit mehreren Seiten je Monat passt hinein; mehr ist kein Lohnbeleg.</summary>
    public const int MaxPages = 200;

    public IReadOnlyList<PdfPageText> Read(byte[] pdf, string? password)
    {
        try
        {
            using var document = PdfDocument.Open(pdf, new ParsingOptions { Password = password ?? "", UseLenientParsing = true });
            if (document.NumberOfPages > MaxPages) throw new PdfUnreadableException(passwordNeeded: false);
            return document.GetPages().Select(page => new PdfPageText(page.GetWords().Select(w =>
            {
                var baseline = w.Letters[0].StartBaseLine;
                return new PdfWord(w.Text, w.BoundingBox.Left, w.BoundingBox.Right, page.Height - baseline.Y);
            }).ToList())).ToList();
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new PdfUnreadableException(passwordNeeded: true);
        }
        catch (Exception e) when (e is not PdfUnreadableException and not OutOfMemoryException)
        {
            // Beschädigte oder ungewöhnliche Dateien lösen in der Bibliothek sehr verschiedene Fehler aus; für den Nutzer ist es einer.
            throw new PdfUnreadableException(passwordNeeded: false);
        }
    }
}
