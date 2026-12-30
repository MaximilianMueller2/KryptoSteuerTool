using KryptoSteuer.Application.TaxReturns;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KryptoSteuer.Reports;

/// <summary>Ausfüllhilfe für Mein ELSTER: je Anlage die Zeilen mit den Werten der Steuererklärung (A4 hoch).</summary>
public static class ReturnSheetRenderer
{
    static ReturnSheetRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Render(TaxReturnView v) => Document.Create(doc => doc.Page(page =>
    {
        var name = v.Couple is { Separate: false, PartnerReturnId: not null } c ? $"{v.ProfileName} und {c.PartnerName}" : v.ProfileName;
        page.Size(PageSizes.A4);
        page.Margin(45);
        page.DefaultTextStyle(t => t.FontSize(9.5f));
        page.Footer().Row(r =>
        {
            r.RelativeItem().Text($"Ausfüllhilfe {v.Year} · {name} · keine Steuererklärung, keine Steuerberatung").FontSize(7);
            r.AutoItem().Text(t => { t.CurrentPageNumber().FontSize(7); t.Span(" / ").FontSize(7); t.TotalPages().FontSize(7); });
        });
        page.Content().Column(col =>
        {
            col.Spacing(5);
            col.Item().Text($"Ausfüllhilfe Einkommensteuererklärung {v.Year}").FontSize(15).Bold();
            col.Item().Text($"{name} · Stand {ReportFormat.Berlin(v.UpdatedAtUtc)}");
            foreach (var c in v.Checks.Where(c => c.Severity == CheckSeverity.Error))
                col.Item().Background(Colors.Red.Lighten4).Padding(5).Text("Noch offen: " + c.Text);
            col.Item().Text("Die Werte in Mein ELSTER (www.elster.de) in das Formular „Einkommensteuererklärung unbeschränkte Steuerpflicht“ übertragen. " +
                (v.LinesVerified
                    ? $"Die Zeilennummern entsprechen den amtlichen Vordrucken {v.Year}."
                    : $"Die Zeilennummern {v.Year} sind noch nicht mit den amtlichen Vordrucken abgeglichen und fehlen deshalb; die Feldnamen sind maßgeblich."));

            foreach (var f in v.Forms)
            {
                col.Item().PaddingTop(8).ShowEntire().Column(h =>
                {
                    h.Item().Text(f.Name).FontSize(12).Bold();
                    h.Item().Text(f.Title).FontColor(Colors.Grey.Darken2);
                    if (f.Note is not null) h.Item().Text(f.Note).Italic().FontSize(8.5f);
                });
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(x => { x.ConstantColumn(42); x.RelativeColumn(3); x.RelativeColumn(1.4f); });
                    t.Header(h =>
                    {
                        foreach (var title in new[] { "Zeile", "Feld", "Wert" }) h.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text(title).Bold().FontSize(8.5f);
                    });
                    foreach (var l in f.Lines)
                    {
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).Text(l.Line ?? "–");
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).Column(c =>
                        {
                            c.Item().Text(l.Label);
                            if (l.Hint is not null) c.Item().Text(l.Hint).FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).AlignRight().Text(l.Value).SemiBold();
                    }
                });
            }
        });
    })).GeneratePdf();
}
