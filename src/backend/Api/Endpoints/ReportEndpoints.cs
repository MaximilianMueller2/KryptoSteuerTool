using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using KryptoSteuer.Application.Ledger;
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

        // Bericht zu einem gespeicherten Krypto-Report: mit dessen Angaben (Verlustvortrag, Name usw.), gerechnet auf dem aktuellen Datenstand.
        // Mit ?account=<id> der Nachweis eines einzelnen Kontos (Börse, Broker, Wallet).
        var filing = app.MapGroup("/api/tax/filings/{id:guid}").WithTags("Berichte");

        filing.MapGet("/reported", async (Guid id, TaxRunService runs, ReportService service, CancellationToken ct) =>
                await runs.GetFilingAsync(id, ct) is { } saved ? Results.Ok(await service.ReportedAsync(saved.Request, ct)) : Results.NotFound())
            .WithName("FilingReported")
            .WithSummary("Jahressummen je Börse und Coin zum Vergleich mit den Meldungen der Anbieter (KStTG, ab 2026)")
            .Produces<IReadOnlyList<ReportedRow>>()
            .Produces(StatusCodes.Status404NotFound);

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

        filing.MapGet("/zip", async (Guid id, TaxRunService runs, ReportService service, LedgerService ledger, CancellationToken ct) =>
            {
                if (await FilingReport(id, null, runs, service, ct) is not { } total) return Results.NotFound();
                var year = total.Cover.Year;

                // Reihenfolge wie im Anlagenverzeichnis: Anschreiben, Gesamtreport, Kontonachweise, Tabellen, Datenbestand, Rohdaten, Prüfsummen.
                var entries = new List<(string Name, string Description, byte[] Content)>
                {
                    ($"02-Steuerreport-{year}-Gesamt.pdf", "Steuerreport mit allen Konten, Einzelaufstellung, Kursnachweis und Verfahrensdokumentation",
                        PdfReportRenderer.Render(total)),
                };
                var number = 3;
                var accounts = total.DirectoryRows.Where(a => a.TransactionsInYear > 0).Select(a => (a.AccountId, a.Account))
                    .Concat(total.AccountRows.Select(a => (a.AccountId, a.Account)))
                    .DistinctBy(a => a.AccountId).OrderBy(a => a.Account, StringComparer.Ordinal).ToList();
                foreach (var (accountId, account) in accounts)
                    if (await FilingReport(id, accountId, runs, service, ct) is { } scoped)
                        entries.Add(($"{number++:00}-{FileName("Steuerreport", scoped, "pdf")}", $"Kontonachweis {account}: nur die Buchungen dieses Kontos", PdfReportRenderer.Render(scoped)));
                entries.Add(($"{number:00}-Verfahrensdokumentation-Software.pdf", "Beschreibung des Programms: Weg der Daten, Unveränderbarkeit, Kontrollen und Betrieb",
                    SoftwareDocumentationRenderer.Render(total.Cover)));
                entries.Add(($"Tabellen/{FileName("Steuerreport", total, "xlsx")}", "Steuerreport als Excel-Tabelle (alle Abschnitte, Beträge als Zahlen)", XlsxReportRenderer.Render(total)));
                entries.Add(($"Tabellen/{FileName("Einzelaufstellung", total, "csv")}", "Einzelaufstellung aller Veräußerungen als CSV", Csv(total)));
                foreach (var (accountId, account) in accounts)
                    if (await ledger.CsvAsync(accountId, ct) is { } file)
                        entries.Add(($"Datenbestand/{file.FileName}",
                            $"Datenbestand {account}: jede Buchung aller Jahre aus Dateien und API-Abrufen, zusammengeführt und ohne Duplikate",
                            file.Content));

                var names = total.DirectoryRows.ToDictionary(a => a.AccountId, a => Safe(a.Account));
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var file in await service.ImportFilesAsync(total, ct))
                {
                    var folder = names.GetValueOrDefault(file.AccountId, "Konto");
                    var baseName = Path.GetFileName(file.FileName.Replace('\\', '/'));
                    if (string.IsNullOrWhiteSpace(baseName)) baseName = file.Source;
                    var path = $"Rohdaten/{folder}/{baseName}";
                    for (var n = 2; !used.Add(path); n++)
                        path = $"Rohdaten/{folder}/{Path.GetFileNameWithoutExtension(baseName)}-{n}{Path.GetExtension(baseName)}";
                    entries.Add((path, $"Originaldatei der Plattform ({file.Source}), unverändert", file.Content));
                }

                var letter = CoverLetterRenderer.Render(total,
                    [.. entries.Select(e => new ReportEnclosure(e.Name, e.Description)),
                     new ReportEnclosure("Pruefsummen-SHA256.txt", "SHA-256-Prüfsummen aller Dateien (prüfbar mit „sha256sum -c“)")]);
                entries.Insert(0, ($"01-Anschreiben-{year}.pdf", "Anschreiben", letter));

                var sums = new StringBuilder();
                foreach (var e in entries) sums.Append(Convert.ToHexStringLower(SHA256.HashData(e.Content))).Append("  ").Append(e.Name).Append('\n');
                entries.Add(("Pruefsummen-SHA256.txt", "Prüfsummen", Encoding.UTF8.GetBytes(sums.ToString())));

                using var buffer = new MemoryStream();
                using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
                    foreach (var e in entries)
                    {
                        using var stream = zip.CreateEntry(e.Name, CompressionLevel.Optimal).Open();
                        stream.Write(e.Content);
                    }

                return Results.File(buffer.ToArray(), "application/zip", $"Steuerunterlagen-Krypto-{year}.zip");
            })
            .WithName("FilingZip")
            .WithSummary("Unterlagenpaket einer Meldung: Anschreiben, Gesamtreport, Kontonachweise, Tabellen, Datenbestand je Konto, Original-Importdateien und SHA-256-Prüfsummen");

        return app;
    }

    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static byte[] Csv(TaxReportData d) =>
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes(d.Disposals.ToCsv())).ToArray();

    /// <summary>z. B. „Steuerreport-2025-Gesamt.pdf“ oder „Kontonachweis-2025-Trade-Republic.pdf“.</summary>
    private static string FileName(string kind, TaxReportData d, string extension)
    {
        if (d.Scope is not null && kind == "Steuerreport") kind = "Kontonachweis";
        return $"{kind}-{d.Cover.Year}-{Safe(d.Scope?.Name ?? "Gesamt")}.{extension}";
    }

    /// <summary>Dateiname ohne Sonderzeichen, z. B. „Trade-Republic“.</summary>
    private static string Safe(string name)
    {
        var safe = string.Join('-', new string(name.Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return safe.Length == 0 ? "Konto" : safe;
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
