using System.IO.Compression;
using System.Text;
using KryptoSteuer.Application.Reports;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Reports;
using KryptoSteuer.TaxEngine.Rules;

namespace KryptoSteuer.Api.Endpoints;

public static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/reports").WithTags("Berichte");

        group.MapGet("/{year:int}/pdf", async (int year, string? name, bool? reform, ConsumptionMethod? method, ReportService service, CancellationToken ct) =>
                Validate(year) ?? Results.File(PdfReportRenderer.Render(await Build(service, year, name, reform, method, ct)), "application/pdf", $"steuerreport-{year}.pdf"))
            .WithName("ReportPdf")
            .WithSummary("Steuerreport als PDF: Deckblatt, Zusammenfassung zum Eintragen, Einzelaufstellung, Einkünfte, Bestand, Korrekturen, Quellen")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/{year:int}/xlsx", async (int year, string? name, bool? reform, ConsumptionMethod? method, ReportService service, CancellationToken ct) =>
                Validate(year) ?? Results.File(XlsxReportRenderer.Render(await Build(service, year, name, reform, method, ct)),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"steuerreport-{year}.xlsx"))
            .WithName("ReportXlsx")
            .WithSummary("Steuerreport als Excel-Datei (ein Blatt je Abschnitt)")
            .Produces(StatusCodes.Status200OK, contentType: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/{year:int}/csv", async (int year, string? name, bool? reform, ConsumptionMethod? method, ReportService service, CancellationToken ct) =>
            {
                if (Validate(year) is { } problem) return problem;
                var data = await Build(service, year, name, reform, method, ct);
                var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes(data.Disposals.ToCsv())).ToArray();
                return Results.File(bytes, "text/csv; charset=utf-8", $"einzelaufstellung-{year}.csv");
            })
            .WithName("ReportCsv")
            .WithSummary("Einzelaufstellung der Veräußerungen als CSV (gleiche Zeilen und Summen wie PDF und Excel)")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // Bericht zu einer gespeicherten Steuermeldung: mit deren Angaben (Verlustvortrag, Name usw.), gerechnet auf dem aktuellen Datenstand.
        // Mit ?account=<id> der Nachweis eines einzelnen Kontos (Börse, Broker, Wallet).
        var filing = app.MapGroup("/api/tax/filings/{id:guid}").WithTags("Berichte");

        filing.MapGet("/pdf", async (Guid id, Guid? account, TaxRunService runs, ReportService service, CancellationToken ct) =>
                await FilingReport(id, account, runs, service, ct) is { } d
                    ? Results.File(PdfReportRenderer.Render(d), "application/pdf", FileName("Steuerreport", d, "pdf"))
                    : Results.NotFound())
            .WithName("FilingPdf").WithSummary("Steuerreport einer gespeicherten Meldung als PDF (gesamt oder je Konto mit ?account=)");

        filing.MapGet("/xlsx", async (Guid id, Guid? account, TaxRunService runs, ReportService service, CancellationToken ct) =>
                await FilingReport(id, account, runs, service, ct) is { } d
                    ? Results.File(XlsxReportRenderer.Render(d), Xlsx, FileName("Steuerreport", d, "xlsx"))
                    : Results.NotFound())
            .WithName("FilingXlsx").WithSummary("Steuerreport einer gespeicherten Meldung als Excel-Datei (gesamt oder je Konto mit ?account=)");

        filing.MapGet("/csv", async (Guid id, Guid? account, TaxRunService runs, ReportService service, CancellationToken ct) =>
                await FilingReport(id, account, runs, service, ct) is { } d
                    ? Results.File(Csv(d), "text/csv; charset=utf-8", FileName("Einzelaufstellung", d, "csv"))
                    : Results.NotFound())
            .WithName("FilingCsv").WithSummary("Einzelaufstellung einer gespeicherten Meldung als CSV (gesamt oder je Konto mit ?account=)");

        filing.MapGet("/zip", async (Guid id, TaxRunService runs, ReportService service, CancellationToken ct) =>
            {
                if (await FilingReport(id, null, runs, service, ct) is not { } total) return Results.NotFound();
                using var buffer = new MemoryStream();
                using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
                {
                    void Add(string name, byte[] content)
                    {
                        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                        using var stream = entry.Open();
                        stream.Write(content);
                    }

                    Add(FileName("Steuerreport", total, "pdf"), PdfReportRenderer.Render(total));
                    Add(FileName("Steuerreport", total, "xlsx"), XlsxReportRenderer.Render(total));
                    Add(FileName("Einzelaufstellung", total, "csv"), Csv(total));
                    foreach (var account in total.AccountRows)
                        if (await FilingReport(id, account.AccountId, runs, service, ct) is { } scoped)
                            Add(FileName("Steuerreport", scoped, "pdf"), PdfReportRenderer.Render(scoped));
                }

                return Results.File(buffer.ToArray(), "application/zip", $"Steuermeldung-{total.Cover.Year}.zip");
            })
            .WithName("FilingZip").WithSummary("Alle Dokumente einer Meldung: Gesamtbericht (PDF, Excel, CSV) und je Konto ein PDF");

        return app;
    }

    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static byte[] Csv(TaxReportData d) =>
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes(d.Disposals.ToCsv())).ToArray();

    /// <summary>z. B. „Steuerreport-2025-Gesamt.pdf“ oder „Kontonachweis-2025-Trade-Republic.pdf“.</summary>
    private static string FileName(string kind, TaxReportData d, string extension)
    {
        if (d.Scope is not null && kind == "Steuerreport") kind = "Kontonachweis";
        var scope = d.Scope?.Name ?? "Gesamt";
        var safe = string.Join('-', new string(scope.Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return $"{kind}-{d.Cover.Year}-{(safe.Length == 0 ? "Konto" : safe)}.{extension}";
    }

    private static async Task<TaxReportData?> FilingReport(Guid id, Guid? account, TaxRunService runs, ReportService service, CancellationToken ct)
    {
        if (await runs.GetFilingAsync(id, ct) is not { } f) return null;
        try
        {
            return await service.BuildAsync(f.Request, f.TaxpayerName, ct, account);
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    private static IResult? Validate(int year) =>
        year is < 2009 or > 2100 ? Results.Problem(detail: "Steuerjahr außerhalb des gültigen Bereichs.", statusCode: StatusCodes.Status400BadRequest) : null;

    private static Task<TaxReportData> Build(ReportService service, int year, string? name, bool? reform, ConsumptionMethod? method, CancellationToken ct) =>
        service.BuildAsync(new TaxRunRequest { Year = year, ApplyReform2027 = reform ?? false, Method = method ?? ConsumptionMethod.Fifo }, name, ct);
}
