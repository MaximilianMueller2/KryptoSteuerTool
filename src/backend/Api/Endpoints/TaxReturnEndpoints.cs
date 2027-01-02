using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Reports;
using Microsoft.AspNetCore.Mvc;

namespace KryptoSteuer.Api.Endpoints;

public sealed record CreateReturnRequest(Guid ProfileId, int Year);

public sealed record SubmittedRequest(bool Submitted);

public sealed record CreatedId(Guid Id);

/// <summary>Steuerprofile und Einkommensteuererklärungen. Fehlertexte sind für die Oberfläche; Eingaben werden nie protokolliert.</summary>
public static class TaxReturnEndpoints
{
    public static IEndpointRouteBuilder MapTaxReturnEndpoints(this IEndpointRouteBuilder app)
    {
        var profiles = app.MapGroup("/api/tax-profiles").WithTags("Steuererklärung").AddEndpointFilter(Errors);

        profiles.MapGet("/", (TaxReturnService s, CancellationToken ct) => s.OverviewAsync(ct))
            .WithName("ListTaxProfiles").WithSummary("Steuerprofile mit ihren Steuererklärungen (Steuer-ID gekürzt)");
        profiles.MapGet("/{id:guid}", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.GetProfileAsync(id, ct) is { } p ? Results.Ok(p) : Results.NotFound())
            .WithName("GetTaxProfile").WithSummary("Stammdaten eines Profils zum Bearbeiten").Produces<ProfileDetail>().Produces(StatusCodes.Status404NotFound);
        profiles.MapPost("/", async (SaveProfileRequest r, TaxReturnService s, CancellationToken ct) =>
            {
                var id = await s.SaveProfileAsync(null, r, ct);
                return Results.Created($"/api/tax-profiles/{id}", new CreatedId(id));
            })
            .WithName("CreateTaxProfile").WithSummary("Steuerprofil anlegen (Stammdaten verschlüsselt)")
            .Produces<CreatedId>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest);
        profiles.MapPut("/{id:guid}", async (Guid id, SaveProfileRequest r, TaxReturnService s, CancellationToken ct) =>
                Results.Ok(new CreatedId(await s.SaveProfileAsync(id, r, ct))))
            .WithName("UpdateTaxProfile").WithSummary("Steuerprofil ändern").Produces<CreatedId>()
            .ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        profiles.MapDelete("/{id:guid}", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.DeleteProfileAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteTaxProfile").WithSummary("Profil mit seinen Steuererklärungen löschen; Konten und Buchungen bleiben")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);

        var returns = app.MapGroup("/api/tax-returns").WithTags("Steuererklärung").AddEndpointFilter(Errors);

        returns.MapPost("/", async (CreateReturnRequest r, TaxReturnService s, CancellationToken ct) =>
            {
                var id = await s.CreateReturnAsync(r.ProfileId, r.Year, ct);
                return Results.Created($"/api/tax-returns/{id}", new CreatedId(id));
            })
            .WithName("CreateTaxReturn").WithSummary("Steuererklärung anlegen; Bereiche mit Daten sind vorausgewählt")
            .Produces<CreatedId>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        returns.MapGet("/{id:guid}", (Guid id, TaxReturnService s, CancellationToken ct) => View(id, s, ct))
            .WithName("GetTaxReturn").WithSummary("Steuererklärung mit Schätzung, Hinweisen und ELSTER-Zeilen, frisch gerechnet")
            .Produces<TaxReturnView>().Produces(StatusCodes.Status404NotFound);
        returns.MapPut("/{id:guid}", async (Guid id, SaveReturnRequest r, TaxReturnService s, CancellationToken ct) =>
                await s.SaveReturnAsync(id, r, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("SaveTaxReturn").WithSummary("Bereiche und Angaben speichern und neu rechnen")
            .Produces<TaxReturnView>().ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapPost("/{id:guid}/submitted", async (Guid id, SubmittedRequest r, TaxReturnService s, CancellationToken ct) =>
                await s.SetSubmittedAsync(id, r.Submitted, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("MarkTaxReturnSubmitted").WithSummary("Als abgegeben markieren oder zurücknehmen").Produces<TaxReturnView>().Produces(StatusCodes.Status404NotFound);
        returns.MapPost("/{id:guid}/send", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.SendAsync(id, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("SendTaxReturn").WithSummary("Selbst ans Finanzamt senden; gesperrt, bis die App als Steuersoftware registriert ist")
            .Produces<TaxReturnView>().ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict).Produces(StatusCodes.Status404NotFound);
        returns.MapPut("/{id:guid}/assessment", async (Guid id, AssessmentRequest r, TaxReturnService s, CancellationToken ct) =>
                await s.SetSeparateAsync(id, r.Separate, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("SetTaxReturnAssessment").WithSummary("Als Paar gemeinsam oder einzeln erklären; gilt für beide Personen").Produces<TaxReturnView>().Produces(StatusCodes.Status404NotFound);
        returns.MapPost("/{id:guid}/documents", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.CreateDocumentsAsync(id, ct) is { } filing ? Results.Ok(new CreatedId(filing)) : Results.NotFound())
            .WithName("CreateTaxReturnDocuments").WithSummary("Unterlagen fürs Finanzamt als Krypto-Report speichern; Download über /api/tax/filings/{id}/zip")
            .Produces<CreatedId>().Produces(StatusCodes.Status404NotFound);
        returns.MapGet("/{id:guid}/pdf", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.ViewAsync(id, ct) is { } v ? Results.File(ReturnSheetRenderer.Render(v), "application/pdf", $"Ausfuellhilfe-{v.Year}.pdf") : Results.NotFound())
            .WithName("TaxReturnPdf").WithSummary("Ausfüllhilfe für Mein ELSTER als PDF");
        returns.MapDelete("/{id:guid}", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.DeleteReturnAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteTaxReturn").WithSummary("Steuererklärung löschen").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);

        returns.MapPost("/{id:guid}/reset", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.ResetAsync(id, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("ResetTaxReturn").WithSummary("Fragen von vorn beginnen; Profil, Belege und Konten bleiben").Produces<TaxReturnView>()
            .ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapPut("/{id:guid}/transferred", async (Guid id, TransferredRequest r, TaxReturnService s, CancellationToken ct) =>
                await s.SetTransferredAsync(id, r, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("MarkFormTransferred").WithSummary("Formular als nach Mein ELSTER übertragen abhaken").Produces<TaxReturnView>()
            .ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapPut("/{id:guid}/notice", async (Guid id, AssessmentNotice r, TaxReturnService s, CancellationToken ct) =>
                await s.SetNoticeAsync(id, r, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("SaveAssessmentNotice").WithSummary("Zahlen des Steuerbescheids eintragen und mit der eigenen Rechnung vergleichen").Produces<TaxReturnView>()
            .ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapDelete("/{id:guid}/notice", async (Guid id, TaxReturnService s, CancellationToken ct) =>
                await s.SetNoticeAsync(id, null, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("DeleteAssessmentNotice").WithSummary("Zahlen des Steuerbescheids entfernen").Produces<TaxReturnView>().Produces(StatusCodes.Status404NotFound);

        // Belege zu Ausgaben: Die App hebt sie auf, sie liest sie nicht.
        returns.MapGet("/{id:guid}/receipts", async (Guid id, ReceiptService s, CancellationToken ct) =>
                await s.ListAsync(id, ct) is { } list ? Results.Ok(list) : Results.NotFound())
            .WithName("ListReceipts").WithSummary("Belege zur Steuererklärung").Produces<IReadOnlyList<ReceiptView>>().Produces(StatusCodes.Status404NotFound);
        returns.MapPost("/{id:guid}/receipts", async (Guid id, HttpRequest request, ReceiptService s, CancellationToken ct) =>
            {
                if (await FilesAsync(request, ct) is not { } uploads) return Results.Problem(detail: "Keine Datei ausgewählt.", statusCode: StatusCodes.Status400BadRequest);
                var form = await request.ReadFormAsync(ct);
                return await s.UploadAsync(id, form["question"].ToString(), form["label"], uploads, ct) is { } r ? Results.Ok(r) : Results.NotFound();
            })
            .WithName("UploadReceipts").WithSummary("Belege zu einer Frage verschlüsselt aufheben").DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(WageDocumentService.MaxTotalBytes))
            .Produces<ReceiptUploadResult>().ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapGet("/{id:guid}/receipts/{receiptId:guid}/file", async (Guid id, Guid receiptId, ReceiptService s, CancellationToken ct) =>
                await s.FileAsync(id, receiptId, ct) is { } f ? Results.File(f.Content, TaxFiles.ContentType(f.Content), f.FileName) : Results.NotFound())
            .WithName("ReceiptFile").WithSummary("Beleg unverändert herunterladen");
        returns.MapDelete("/{id:guid}/receipts/{receiptId:guid}", async (Guid id, Guid receiptId, ReceiptService s, CancellationToken ct) =>
                await s.DeleteAsync(id, receiptId, ct) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteReceipt").WithSummary("Beleg entfernen").Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound);
        returns.MapGet("/{id:guid}/zip", async (Guid id, TaxReturnService s, ReceiptService receipts, CancellationToken ct) =>
                await s.ViewAsync(id, ct) is { } v && await receipts.ZipAsync(id, v.Wages, ReturnSheetRenderer.Render(v), ct) is { } zip
                    ? Results.File(zip, "application/zip", $"Steuererklaerung-{v.Year}.zip") : Results.NotFound())
            .WithName("TaxReturnZip").WithSummary("Ausfüllhilfe, Lohnbelege und Belege eines Jahres als ZIP");

        // Lohnbelege: gehören zum Steuerprofil, hochgeladen wird aus der Steuererklärung des Jahres.
        returns.MapPost("/{id:guid}/wage-documents", async (Guid id, HttpRequest request, WageDocumentService s, CancellationToken ct) =>
            {
                if (await FilesAsync(request, ct) is not { } uploads) return Results.Problem(detail: "Keine Datei ausgewählt.", statusCode: StatusCodes.Status400BadRequest);
                return await s.UploadAsync(id, uploads, (await request.ReadFormAsync(ct))["password"], ct) is { } r ? Results.Ok(r) : Results.NotFound();
            })
            .WithName("UploadWageDocuments").WithSummary("Gehaltsabrechnungen und Lohnsteuerbescheinigungen als PDF, Foto oder ZIP lesen und verschlüsselt speichern")
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(WageDocumentService.MaxTotalBytes))
            .Produces<WageUploadResult>().ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapPut("/{id:guid}/wage-documents/{documentId:guid}", async (Guid id, Guid documentId, SaveWageDocumentRequest r, WageDocumentService w, TaxReturnService s, CancellationToken ct) =>
                await w.SaveAsync(id, documentId, r, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("SaveWageDocument").WithSummary("Beträge eines Lohnbelegs berichtigen oder eintragen")
            .Produces<TaxReturnView>().ProducesProblem(StatusCodes.Status400BadRequest).Produces(StatusCodes.Status404NotFound);
        returns.MapGet("/{id:guid}/wage-documents/{documentId:guid}/file", async (Guid id, Guid documentId, WageDocumentService s, CancellationToken ct) =>
                await s.FileAsync(id, documentId, ct) is { } f ? Results.File(f.Content, TaxFiles.ContentType(f.Content), f.FileName) : Results.NotFound())
            .WithName("WageDocumentFile").WithSummary("Hochgeladenen Lohnbeleg unverändert herunterladen");
        returns.MapDelete("/{id:guid}/wage-documents/{documentId:guid}", async (Guid id, Guid documentId, WageDocumentService w, TaxReturnService s, CancellationToken ct) =>
                await w.DeleteAsync(id, documentId, ct) ? await View(id, s, ct) : Results.NotFound())
            .WithName("DeleteWageDocument").WithSummary("Lohnbeleg entfernen").Produces<TaxReturnView>().Produces(StatusCodes.Status404NotFound);
        return app;
    }

    /// <summary>Hochgeladene Dateien; <c>null</c>, wenn keine dabei ist.</summary>
    private static async Task<IReadOnlyList<WageUpload>?> FilesAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType) return null;
        var uploads = new List<WageUpload>();
        foreach (var file in (await request.ReadFormAsync(cancellationToken)).Files)
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
            uploads.Add(new WageUpload(string.IsNullOrWhiteSpace(name) ? "beleg.pdf" : name, buffer.ToArray()));
        }

        return uploads.Count == 0 ? null : uploads;
    }

    private static async Task<IResult> View(Guid id, TaxReturnService s, CancellationToken ct) =>
        await s.ViewAsync(id, ct) is { } v ? Results.Ok(v) : Results.NotFound();

    private static async ValueTask<object?> Errors(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (TaxReturnException ex)
        {
            return Results.Problem(detail: ex.Message, statusCode: ex.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound();
        }
    }
}
