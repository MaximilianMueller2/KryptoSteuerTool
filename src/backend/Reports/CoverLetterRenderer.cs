using KryptoSteuer.Application.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KryptoSteuer.Reports;

/// <summary>Eine beigefügte Datei des Unterlagenpakets.</summary>
public sealed record ReportEnclosure(string FileName, string Description);

/// <summary>
/// Anschreiben an das Finanzamt (A4 hoch): Ergebnis je Anlage, Kontenverzeichnis, Ermittlungsweise in Kürze und Anlagenverzeichnis.
/// Grundlage ist der Gesamtbericht des Krypto-Reports.
/// </summary>
public static class CoverLetterRenderer
{
    static CoverLetterRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Render(TaxReportData d, IReadOnlyList<ReportEnclosure> enclosures)
    {
        if (d.Scope is not null) throw new ArgumentException("Das Anschreiben gehört zum Gesamtbericht.", nameof(d));
        var c = d.Cover;
        var name = c.TaxpayerName ?? "(Name)";
        static string E(decimal v) => ReportFormat.Eur(Math.Round(v, 2, MidpointRounding.AwayFromZero)) + " EUR";

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(50);
            page.DefaultTextStyle(t => t.FontSize(10));
            page.Footer().Row(r =>
            {
                r.RelativeItem().Text($"Erläuterungen Kryptowerte {c.Year} · {name} · Datenstand {c.InputHash[..12]}").FontSize(7);
                r.AutoItem().Text(t => { t.Span("Seite ").FontSize(7); t.CurrentPageNumber().FontSize(7); t.Span(" von ").FontSize(7); t.TotalPages().FontSize(7); });
            });
            page.Content().Column(col =>
            {
                col.Spacing(4);
                col.Item().Text(name).SemiBold();
                col.Item().PaddingTop(8).Text("An das Finanzamt");
                col.Item().AlignRight().Text(ReportFormat.Berlin(c.CreatedAtUtc));

                if (c.IsDraft)
                    col.Item().PaddingTop(8).Background(Colors.Red.Lighten4).Padding(6)
                        .Text($"ENTWURF – {c.OpenFindings} offene Punkte. Vor dem Versand alle Punkte klären und die Unterlagen neu erzeugen.").Bold();

                col.Item().PaddingTop(8).Text($"Einkommensteuererklärung {c.Year} – Erläuterungen zu Einkünften aus Kryptowerten").FontSize(12).Bold();
                col.Item().PaddingTop(8).Text("Sehr geehrte Damen und Herren,");
                col.Item().Text(
                    $"zu meiner Einkommensteuererklärung {c.Year} übersende ich die Aufstellung meiner Geschäfte mit Kryptowerten. Die Werte in den Anlagen SO und KAP " +
                    "stammen aus dem beigefügten Steuerreport; jede Veräußerung ist dort einzeln mit Anschaffung, Haltedauer, Kosten, Gebühren und Kursquelle aufgeführt. " +
                    "Für jedes Konto liegt zusätzlich ein eigener Kontonachweis bei.");

                col.Item().PaddingTop(8).Text("Ergebnis").Bold();
                col.Item().Element(e => Rows(e, [
                    ("Anlage SO, private Veräußerungsgeschäfte (§ 23 EStG): Gewinn/Verlust", E(d.So23.GainEur)),
                    ($"  steuerpflichtig nach Freigrenze ({ReportFormat.Eur(d.So23.FreigrenzeEur)} EUR) und Verlustvortrag", E(d.So23.TaxableEur)),
                    ("Anlage SO, sonstige Leistungen (§ 22 Nr. 3 EStG): Einkünfte", E(d.So22.NetEur)),
                    ($"  steuerpflichtig nach Freigrenze ({ReportFormat.Eur(d.So22.FreigrenzeEur)} EUR)", E(d.So22.TaxableEur)),
                    ("Anlage KAP, Termingeschäfte (Futures): Ergebnis", E(d.Futures.NetEur)),
                    ("Steuerfreie Veräußerungen nach Ablauf der Haltefrist (nachrichtlich)", E(d.Disposals.TaxFreeNetEur)),
                ]));

                col.Item().PaddingTop(8).Text("Konten").Bold();
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(x => { x.RelativeColumn(1.4f); x.RelativeColumn(1.2f); x.RelativeColumn(0.5f); x.RelativeColumn(2.2f); });
                    foreach (var h in new[] { "Konto", "Plattform", "Land", "Kennung" })
                        t.Cell().Background(Colors.Grey.Lighten2).Padding(2).Text(h).Bold().FontSize(8);
                    foreach (var a in d.DirectoryRows)
                    {
                        t.Cell().Padding(2).Text(a.Account).FontSize(8);
                        t.Cell().Padding(2).Text($"{a.Platform} ({a.Type})").FontSize(8);
                        t.Cell().Padding(2).Text(a.Country ?? "–").FontSize(8);
                        t.Cell().Padding(2).Text(a.Identifier ?? "(nicht angegeben)").FontSize(8);
                    }
                });

                col.Item().PaddingTop(8).Text("Ermittlung in Kürze").Bold();
                foreach (var line in new[]
                {
                    $"Verbrauchsfolge {(c.Method == "Fifo" ? "FIFO getrennt je Konto" : "Durchschnittsmethode je Konto")}, in allen Jahren gleich angewendet; Haltefrist nach deutscher Zeit (Europe/Berlin).",
                    "Tausch zwischen Kryptowerten (auch gegen Stablecoins) als Veräußerung und Neuanschaffung; Transfers zwischen eigenen Konten steuerneutral.",
                    "Kaufgebühren als Anschaffungsnebenkosten, Verkaufsgebühren als Veräußerungskosten; Staking und vergleichbare Zuflüsse mit dem Marktwert bei Zufluss.",
                    "Fehlende Kurse oder Anschaffungskosten werden nie ungefragt mit 0 EUR angesetzt. Die Originaldateien der Plattformen liegen unverändert bei (SHA-256-Prüfsummen).",
                })
                    col.Item().Text("• " + line).FontSize(8.5f);
                col.Item().Text("Die vollständige Verfahrensdokumentation steht am Ende des Steuerreports; das verwendete Programm ist in einer eigenen Anlage beschrieben.").FontSize(9);

                col.Item().PaddingTop(8).Text("Anlagen").Bold();
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(x => { x.RelativeColumn(2.2f); x.RelativeColumn(3); });
                    foreach (var enc in enclosures)
                    {
                        t.Cell().PaddingVertical(1).Text(enc.FileName).SemiBold().FontSize(8);
                        t.Cell().PaddingVertical(1).Text(enc.Description).FontSize(8);
                    }
                });

                col.Item().PaddingTop(8).Text("Für Rückfragen stehe ich gern zur Verfügung.");
                col.Item().PaddingTop(4).Text("Mit freundlichen Grüßen");
                col.Item().PaddingTop(16).Text(name);
            });
        })).GeneratePdf();
    }

    private static void Rows(IContainer container, IReadOnlyList<(string Label, string Value)> rows) =>
        container.Table(t =>
        {
            t.ColumnsDefinition(c => { c.RelativeColumn(5); c.RelativeColumn(1.6f); });
            foreach (var (label, value) in rows)
            {
                t.Cell().PaddingVertical(1).Text(label).FontSize(9);
                t.Cell().PaddingVertical(1).AlignRight().Text(value).FontSize(9);
            }
        });
}
