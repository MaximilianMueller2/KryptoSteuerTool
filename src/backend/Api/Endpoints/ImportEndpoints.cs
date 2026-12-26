using KryptoSteuer.Application.Imports;
using Microsoft.AspNetCore.Mvc;

namespace KryptoSteuer.Api.Endpoints;

public sealed record BatchCommitRequest(IReadOnlyList<Guid> RunIds);

public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/imports").WithTags("Imports");

        // Datei-Upload: speichert die Datei roh, parst und liefert die Vorschau. Geschrieben wird noch nichts.
        group.MapPost("/", async (
                IFormFile file, [FromForm] Guid accountId, [FromForm] string? source, [FromForm] string? timeZone,
                ImportService imports, CancellationToken cancellationToken) =>
            {
                await using var stream = file.OpenReadStream();
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, cancellationToken);

                return await Run(async () =>
                {
                    var run = await imports.PreviewAsync(
                        new ImportInput(Path.GetFileName(file.FileName), buffer.ToArray(), Options(timeZone)), accountId, source, cancellationToken);
                    return Results.Created($"/api/imports/{run.Id}", run);
                });
            })
            .DisableAntiforgery()
            .WithName("CreateImport")
            .WithSummary("Datei hochladen und Importvorschau erzeugen (noch nichts festgeschrieben)")
            .Accepts<IFormFile>("multipart/form-data")
            .Produces<ImportRunInfo>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Sammel-Upload: mehrere Dateien und ZIP-Archive (z. B. ein ganzer Ordner), Zuordnung zum Konto über die erkannte Plattform.
        group.MapPost("/batch", async (
                HttpRequest request, BatchImportService batch, CancellationToken cancellationToken) =>
            {
                if (!request.HasFormContentType)
                    return Results.Problem(detail: "Bitte Dateien als multipart/form-data senden.", statusCode: StatusCodes.Status400BadRequest);
                var form = await request.ReadFormAsync(cancellationToken);
                if (form.Files.Count == 0)
                    return Results.Problem(detail: "Keine Datei ausgewählt.", statusCode: StatusCodes.Status400BadRequest);
                Guid? accountId = Guid.TryParse(form["accountId"], out var id) ? id : null;

                var uploads = new List<ImportInput>();
                foreach (var file in form.Files)
                {
                    await using var stream = file.OpenReadStream();
                    using var buffer = new MemoryStream();
                    await stream.CopyToAsync(buffer, cancellationToken);
                    // Bei Ordner-Uploads schickt der Browser den relativen Pfad mit (z. B. "Exporte/bitget.csv").
                    var name = file.FileName.Replace('\\', '/').TrimStart('/');
                    uploads.Add(new ImportInput(string.IsNullOrWhiteSpace(name) ? "datei" : name, buffer.ToArray()));
                }

                return await Run(async () => Results.Ok(await batch.PreviewAsync(uploads, accountId, form["source"], Options(form["timeZone"]), cancellationToken)));
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(300L * 1024 * 1024))
            .WithName("CreateBatchImport")
            .WithSummary("Mehrere Dateien oder ZIP-Archive hochladen: erkennen, dem Konto der Plattform zuordnen (fehlt es, wird es angelegt), Vorschau je Datei")
            .Accepts<IFormFileCollection>("multipart/form-data")
            .Produces<IReadOnlyList<BatchFileResult>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/batch/commit", (BatchCommitRequest body, BatchImportService batch, CancellationToken cancellationToken) =>
                Run(async () => Results.Ok(await batch.CommitAsync(body.RunIds, cancellationToken))))
            .WithName("CommitBatchImport")
            .WithSummary("Vorschauen eines Sammel-Uploads nacheinander übernehmen; Überschneidungen werden als Duplikate erkannt, Dateien ohne neue Buchungen verworfen")
            .Produces<BatchCommitResult>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}", (Guid id, ImportService imports, CancellationToken cancellationToken) =>
                Run(async () => Results.Ok(await imports.GetAsync(id, cancellationToken))))
            .WithName("GetImport")
            .WithSummary("Importbericht eines Laufs")
            .Produces<ImportRunInfo>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/commit", (Guid id, ImportService imports, CancellationToken cancellationToken) =>
                Run(async () => Results.Ok(await imports.CommitAsync(id, cancellationToken))))
            .WithName("CommitImport")
            .WithSummary("Vorschau bestätigen und Rohdaten sowie Buchungen festschreiben")
            .Produces<ImportRunInfo>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:guid}", (Guid id, ImportService imports, CancellationToken cancellationToken) =>
                Run(async () =>
                {
                    await imports.DeleteAsync(id, cancellationToken);
                    return Results.NoContent();
                }))
            .WithName("DeleteImport")
            .WithSummary("Unbestätigten Importlauf löschen")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    /// <summary>timeZone: Zeitzone der Datei, falls sie nicht erkannt werden soll (z. B. "+02:00", "UTC+2", "UTC").</summary>
    private static Dictionary<string, string>? Options(string? timeZone) =>
        string.IsNullOrWhiteSpace(timeZone) ? null : new Dictionary<string, string> { ["timeZone"] = timeZone.Trim() };

    private static async Task<IResult> Run(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ImportException ex)
        {
            var status = ex.Failure switch
            {
                ImportFailure.NotFound => StatusCodes.Status404NotFound,
                ImportFailure.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest,
            };
            return Results.Problem(detail: ex.Message, statusCode: status);
        }
    }
}
