using KryptoSteuer.Application;
using KryptoSteuer.Application.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KryptoSteuer.Reports;

/// <summary>Verfahrensdokumentation des Programms als eigenes PDF (A4 hoch) im Unterlagenpaket.</summary>
public static class SoftwareDocumentationRenderer
{
    static SoftwareDocumentationRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Render(ReportCover cover) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(50);
            page.DefaultTextStyle(t => t.FontSize(10).LineHeight(1.25f));
            page.Footer().Row(r =>
            {
                r.RelativeItem().Text($"Verfahrensdokumentation {ProductName.Full} · Kennung {SoftwareDocumentation.EngineId}").FontSize(7);
                r.AutoItem().Text(t => { t.Span("Seite ").FontSize(7); t.CurrentPageNumber().FontSize(7); t.Span(" von ").FontSize(7); t.TotalPages().FontSize(7); });
            });
            page.Content().Column(col =>
            {
                col.Spacing(5);
                col.Item().Text("Verfahrensdokumentation der Software").FontSize(16).Bold();
                col.Item().Text($"{ProductName.Full}, Stand {ReportFormat.Berlin(cover.CreatedAtUtc)}, Anlage zum Steuerreport {cover.Year}").FontColor(Colors.Grey.Darken2);
                foreach (var section in SoftwareDocumentation.Build(cover.RuleSet))
                {
                    col.Item().PaddingTop(8).EnsureSpace(60).Text(section.Title).FontSize(12).Bold();
                    foreach (var paragraph in section.Paragraphs)
                        col.Item().Text(t =>
                        {
                            // Kurzes Stichwort am Anfang („Rohzeile: …“) hervorheben.
                            var label = paragraph.IndexOf(": ", StringComparison.Ordinal) is > 0 and < 25 and var i ? i + 1 : 0;
                            t.Span(paragraph[..label]).SemiBold();
                            t.Span(paragraph[label..]);
                        });
                }
            });
        })).GeneratePdf();
}
