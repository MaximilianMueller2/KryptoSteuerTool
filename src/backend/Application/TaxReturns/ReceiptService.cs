using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Beleg ohne Datei, für Listen.</summary>
public sealed record StoredReceipt(Guid Id, string ContentHash, string EncryptedData, DateTimeOffset CreatedAtUtc);

/// <summary>Port: Belege zu Ausgaben und der Steuerbescheid. Die Inhalte sind bereits verschlüsselt.</summary>
public interface IReceiptStore
{
    Task<IReadOnlyList<StoredReceipt>> ListAsync(Guid returnId, CancellationToken cancellationToken);
    Task<TaxReceipt?> GetAsync(Guid returnId, Guid id, CancellationToken cancellationToken);
    Task AddAsync(TaxReceipt receipt, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid returnId, Guid id, CancellationToken cancellationToken);
}

/// <param name="Question">Kennung der Frage, zu der der Beleg gehört; „notice“ ist der Steuerbescheid.</param>
public sealed record ReceiptView(Guid Id, string Question, string FileName, DateTimeOffset UploadedAtUtc);

/// <param name="Rejected">Was nicht gespeichert wurde, je Datei ein Satz.</param>
public sealed record ReceiptUploadResult(IReadOnlyList<ReceiptView> Receipts, IReadOnlyList<string> Rejected);

/// <summary>
/// Bewahrt Belege zur Steuererklärung auf, jeweils bei ihrer Frage. Die App liest sie nicht: Beträge trägt der Nutzer selbst ein.
/// Dateien und Namen liegen nur verschlüsselt vor und werden nie protokolliert.
/// </summary>
public sealed partial class ReceiptService(ITaxReturnStore returns, IReceiptStore store, WageDocumentService wages, ProtectedJson json, TimeProvider clock)
{
    public const int MaxPerReturn = 500;

    /// <param name="Label">Überschrift der Frage; gibt dem Ordner im ZIP einen lesbaren Namen.</param>
    private sealed record Stored(string FileName, string Question, string Label);

    private sealed record StoredFile(string Content);

    [GeneratedRegex("^[a-z]{2,30}$")]
    private static partial Regex QuestionId();

    /// <returns><c>null</c>, wenn es die Steuererklärung nicht gibt.</returns>
    public async Task<IReadOnlyList<ReceiptView>?> ListAsync(Guid returnId, CancellationToken cancellationToken) =>
        await returns.GetReturnAsync(returnId, cancellationToken) is null ? null
            : (await store.ListAsync(returnId, cancellationToken)).Select(r => (r, Data: json.Read<Stored>(r.EncryptedData)))
                .Select(x => new ReceiptView(x.r.Id, x.Data.Question, x.Data.FileName, x.r.CreatedAtUtc)).ToList();

    public async Task<ReceiptUploadResult?> UploadAsync(Guid returnId, string question, string? label, IReadOnlyList<WageUpload> files, CancellationToken cancellationToken)
    {
        if (await returns.GetReturnAsync(returnId, cancellationToken) is null) return null;
        if (!QuestionId().IsMatch(question)) throw new TaxReturnException("Zu welcher Frage gehört der Beleg? Bitte neu laden.");
        var existing = await store.ListAsync(returnId, cancellationToken);
        // Eine Rechnung kann zu zwei Fragen gehören, bei derselben Frage zählt sie einmal.
        var known = existing.Select(r => (r.ContentHash, json.Read<Stored>(r.EncryptedData).Question)).ToHashSet();
        var rejected = new List<string>();
        var now = clock.GetUtcNow();
        var added = 0;
        foreach (var file in files)
        {
            var name = file.FileName.Length > 200 ? file.FileName[^200..] : file.FileName;
            var hash = Convert.ToHexString(SHA256.HashData(file.Content));
            if (!TaxFiles.Accepts(file.Content)) rejected.Add($"„{name}“ ist weder PDF noch Foto.");
            else if (file.Content.Length > WageDocumentService.MaxFileBytes) rejected.Add($"„{name}“ ist zu groß (höchstens 20 MB).");
            else if (!known.Add((hash, question))) rejected.Add($"„{name}“ ist schon da.");
            else if (existing.Count + added >= MaxPerReturn) rejected.Add($"„{name}“: Mehr als {MaxPerReturn} Belege je Jahr sind nicht möglich.");
            else
            {
                await store.AddAsync(new TaxReceipt
                {
                    // Mikrosekunden halten die Reihenfolge der Dateien fest; die Datenbank speichert nichts Feineres.
                    ReturnId = returnId, ContentHash = hash, CreatedAtUtc = now.AddMicroseconds(added++),
                    EncryptedFile = json.Write(new StoredFile(Convert.ToBase64String(file.Content))),
                    EncryptedData = json.Write(new Stored(name, question, string.IsNullOrWhiteSpace(label) ? question : label.Trim()[..Math.Min(40, label.Trim().Length)])),
                }, cancellationToken);
            }
        }

        return new ReceiptUploadResult((await ListAsync(returnId, cancellationToken))!, rejected);
    }

    public async Task<WageUpload?> FileAsync(Guid returnId, Guid id, CancellationToken cancellationToken) =>
        await store.GetAsync(returnId, id, cancellationToken) is { } r ? new WageUpload(json.Read<Stored>(r.EncryptedData).FileName, Content(r)) : null;

    public Task<bool> DeleteAsync(Guid returnId, Guid id, CancellationToken cancellationToken) => store.DeleteAsync(returnId, id, cancellationToken);

    /// <summary>Alles zum Jahr in einem Archiv: Belege nach Fragen geordnet, Lohnbelege und die Ausfüllhilfe.</summary>
    /// <param name="sheet">Ausfüllhilfe als PDF.</param>
    public async Task<byte[]?> ZipAsync(Guid returnId, WageView wageView, byte[] sheet, CancellationToken cancellationToken)
    {
        if (await returns.GetReturnAsync(returnId, cancellationToken) is null) return null;
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await AddAsync(zip, used, "", "Ausfuellhilfe.pdf", sheet, cancellationToken);
            foreach (var d in wageView.Documents)
                if (await wages.FileAsync(returnId, d.Id, cancellationToken) is { } file) await AddAsync(zip, used, "Lohn/", file.FileName, file.Content, cancellationToken);
            foreach (var listed in await store.ListAsync(returnId, cancellationToken))
            {
                if (await store.GetAsync(returnId, listed.Id, cancellationToken) is not { } r) continue;
                var data = json.Read<Stored>(r.EncryptedData);
                await AddAsync(zip, used, TaxFiles.Clean(data.Label) + "/", data.FileName, Content(r), cancellationToken);
            }
        }

        return buffer.ToArray();
    }

    private byte[] Content(TaxReceipt r) => Convert.FromBase64String(json.Read<StoredFile>(r.EncryptedFile).Content);

    private static async Task AddAsync(ZipArchive zip, HashSet<string> used, string folder, string name, byte[] content, CancellationToken cancellationToken)
    {
        var clean = TaxFiles.Clean(name);
        var path = folder + clean;
        for (var n = 2; !used.Add(path); n++) path = $"{folder}{Path.GetFileNameWithoutExtension(clean)}-{n}{Path.GetExtension(clean)}";
        await using var stream = await zip.CreateEntry(path).OpenAsync(cancellationToken);
        await stream.WriteAsync(content, cancellationToken);
    }
}
