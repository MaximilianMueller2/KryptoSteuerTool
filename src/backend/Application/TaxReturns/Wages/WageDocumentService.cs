using System.IO.Compression;
using System.Security.Cryptography;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.TaxReturns.Wages;

/// <summary>Beleg ohne Datei, für Listen.</summary>
public sealed record StoredWageDocument(Guid Id, string ContentHash, string EncryptedData, DateTimeOffset CreatedAtUtc);

/// <summary>Port: hochgeladene Lohnbelege. Die Inhalte sind bereits verschlüsselt.</summary>
public interface IWageDocumentStore
{
    /// <summary>Belege eines Profils in der Reihenfolge des Hochladens.</summary>
    Task<IReadOnlyList<StoredWageDocument>> ListAsync(Guid profileId, CancellationToken cancellationToken);
    Task<WageDocument?> GetAsync(Guid profileId, Guid id, CancellationToken cancellationToken);
    Task SaveAsync(WageDocument document, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid profileId, Guid id, CancellationToken cancellationToken);
}

public sealed record WageUpload(string FileName, byte[] Content);

public enum WageUploadStatus { Added, Duplicate, NotRead, PasswordNeeded, Rejected }

public sealed record WageUploadItem(string FileName, WageUploadStatus Status, string Text);

/// <param name="Profile">Welche leeren Angaben im Steuerprofil aus den Belegen ergänzt wurden.</param>
public sealed record WageUploadResult(IReadOnlyList<WageUploadItem> Files, IReadOnlyList<string> Profile);

/// <param name="Used">Geht in die Summen ein. Ein nicht lesbarer Beleg gilt als gebraucht, solange Monate fehlen.</param>
public sealed record WageDocumentView(Guid Id, string FileName, DateTimeOffset UploadedAtUtc, IReadOnlyList<WageEntry> Entries, bool Used);

/// <summary>Lohnbelege eines Jahres und was sie zusammen ergeben.</summary>
public sealed record WageView(
    IReadOnlyList<WageMonth> Months, IReadOnlyList<int> Missing, IReadOnlyDictionary<WageField, decimal> Values, IReadOnlyList<WageField> Unrecognised,
    string? Source, bool ParallelJobs, IReadOnlyList<string> Notes, IReadOnlyList<WageDocumentView> Documents);

public sealed record WageEntryEdit(
    WageDocumentKind Kind, int Year, int FromMonth, int ToMonth, IReadOnlyDictionary<WageField, decimal> Figures, IReadOnlyDictionary<WageField, decimal>? YearFigures = null);

public sealed record SaveWageDocumentRequest(IReadOnlyList<WageEntryEdit> Entries);

/// <summary>
/// Nimmt Gehaltsabrechnungen und Lohnsteuerbescheinigungen an, liest sie auf dem eigenen Rechner und speichert sie verschlüsselt am Steuerprofil.
/// Beträge und Dateinamen werden nie protokolliert.
/// </summary>
public sealed class WageDocumentService(ITaxReturnStore returns, IWageDocumentStore store, IPdfTextReader reader, IScanTextReader scans, ProtectedJson json, TimeProvider clock)
{
    public const int MaxFiles = 200;
    public const long MaxFileBytes = 20L * 1024 * 1024;
    public const long MaxTotalBytes = 100L * 1024 * 1024;

    /// <param name="Year">Jahr der Steuererklärung, in der hochgeladen wurde; dort erscheint ein Beleg, den die App nicht lesen konnte.</param>
    private sealed record Stored(string FileName, int Year, IReadOnlyList<WageEntry> Entries);

    private sealed record StoredFile(string Content);

    public async Task<WageView> YearAsync(Guid profileId, int year, IReadOnlyCollection<int> monthsWithoutJob, CancellationToken cancellationToken)
    {
        var all = (await store.ListAsync(profileId, cancellationToken)).Select(d => (Document: d, Data: json.Read<Stored>(d.EncryptedData))).ToList();
        var summary = WageYear.Build(year, all.SelectMany(d => d.Data.Entries), monthsWithoutJob, BerlinTime.DateOf(clock.GetUtcNow()));
        var documents = all.Where(d => d.Data.Entries.Count == 0 ? d.Data.Year == year : d.Data.Entries.Any(e => e.Year == year))
            .OrderBy(d => d.Data.Entries.Count == 0 ? 0 : 1).ThenBy(d => d.Data.Entries.Select(e => e.FromMonth).DefaultIfEmpty(0).Min())
            .Select(d => new WageDocumentView(d.Document.Id, d.Data.FileName, d.Document.CreatedAtUtc, d.Data.Entries,
                d.Data.Entries.Count == 0 ? summary.Missing.Count > 0 : d.Data.Entries.Any(e => summary.Used.Any(u => ReferenceEquals(u, e))))).ToList();
        return new WageView(summary.Months, summary.Missing, summary.Values, summary.Unrecognised, summary.Source, summary.ParallelJobs, summary.Notes, documents);
    }

    /// <returns><c>null</c>, wenn es die Steuererklärung nicht gibt.</returns>
    public async Task<WageUploadResult?> UploadAsync(Guid returnId, IReadOnlyList<WageUpload> uploads, string? password, CancellationToken cancellationToken)
    {
        if (await returns.GetReturnAsync(returnId, cancellationToken) is not { } taxReturn) return null;
        var profile = await returns.GetProfileAsync(taxReturn.ProfileId, cancellationToken) ?? throw new KeyNotFoundException();
        var data = json.Read<ProfileData>(profile.EncryptedData);
        var known = (await store.ListAsync(profile.Id, cancellationToken)).Select(d => d.ContentHash).ToHashSet();
        var results = new List<WageUploadItem>();
        var filled = new List<string>();
        var now = clock.GetUtcNow();
        var today = BerlinTime.DateOf(now);

        foreach (var file in Expand(uploads, results))
        {
            void Report(WageUploadStatus status, string text) => results.Add(new WageUploadItem(file.FileName, status, text));

            var hash = Convert.ToHexString(SHA256.HashData(file.Content));
            if (known.Contains(hash))
            {
                Report(WageUploadStatus.Duplicate, "Ist schon da.");
                continue;
            }

            WageReading reading;
            try
            {
                reading = await ReadAsync(file.Content, string.IsNullOrEmpty(password) ? null : password, cancellationToken);
            }
            catch (PdfUnreadableException e)
            {
                Report(e.PasswordNeeded ? WageUploadStatus.PasswordNeeded : WageUploadStatus.Rejected,
                    e.PasswordNeeded ? string.IsNullOrEmpty(password) ? "Diese Datei ist mit einem Passwort geschützt." : "Das Passwort passt nicht zu dieser Datei." : "Die Datei lässt sich nicht öffnen. Lade sie bitte noch einmal bei deinem Arbeitgeber herunter.");
                continue;
            }

            catch (ScanException e)
            {
                Report(WageUploadStatus.Rejected, e.Missing ? "Fotos und Scans kann diese Installation nicht lesen. Lade die Abrechnung als PDF vom Arbeitgeber hoch."
                    : "Dieses Bild kann die App nicht lesen. Lade ein scharfes Foto der ganzen Seite hoch, als JPG oder PNG, oder die PDF vom Arbeitgeber.");
                continue;
            }

            if (reading.Person.TaxId is { } taxId && data.TaxId is { } own && TaxIdentifiers.IsTaxId(own) && TaxIdentifiers.Compact(own) != taxId)
            {
                Report(WageUploadStatus.Rejected, "Auf diesem Beleg steht eine andere Steuer-ID als in deinem Steuerprofil. Er wurde nicht gespeichert.");
                continue;
            }

            var entries = reading.Entries.Where(e => e.Year >= 2015 && e.Year <= today.Year + 1).ToList();
            // Mikrosekunden halten die Reihenfolge der Dateien fest; die Datenbank speichert nichts Feineres.
            await store.SaveAsync(new WageDocument
            {
                ProfileId = profile.Id, ContentHash = hash, CreatedAtUtc = now.AddMicroseconds(results.Count),
                EncryptedFile = json.Write(new StoredFile(Convert.ToBase64String(file.Content))),
                EncryptedData = json.Write(new Stored(file.FileName, taxReturn.TaxYear, entries)),
            }, cancellationToken);
            known.Add(hash);
            data = Complete(data, reading.Person, filled);

            if (entries.Count == 0) Report(WageUploadStatus.NotRead, "Gespeichert, aber die App findet darin keine Gehaltsabrechnung. Trage die Beträge unten ein oder entferne die Datei.");
            else Report(WageUploadStatus.Added, Describe(entries, taxReturn.TaxYear));
        }

        if (filled.Count > 0)
        {
            profile.EncryptedData = json.Write(data);
            profile.UpdatedAtUtc = now;
            await returns.SaveProfileAsync(profile, null, cancellationToken);
        }

        return new WageUploadResult(results, filled);
    }

    /// <summary>Liest die PDF oder, wenn sie nur Bilder enthält, mit Texterkennung.</summary>
    private async Task<WageReading> ReadAsync(byte[] content, string? password, CancellationToken cancellationToken)
    {
        if (!IsPdf(content)) return ScanReading.Read(await scans.ReadImageAsync(content, cancellationToken));
        var pages = reader.Read(content, password);
        // Ein Beleg hat hunderte Wörter. Weniger heißt: Die Seite ist ein Bild, höchstens mit einem Stempel des Scanners.
        if (password is not null || pages.Sum(p => p.Words.Count) >= 20) return WageDocumentParser.Read(pages);
        return ScanReading.Read(await scans.ReadPdfAsync(content, pages.Count, cancellationToken));
    }

    private static bool IsPdf(byte[] content) => content.AsSpan(0, Math.Min(content.Length, 1024)).IndexOf("%PDF-"u8) >= 0;

    /// <summary>JPG, PNG, TIFF und WebP. HEIC von iPhones liest die Texterkennung nicht.</summary>
    private static string? ImageType(ReadOnlySpan<byte> c) =>
        c.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : c.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? "image/png"
        : c.StartsWith("II*\0"u8) || c.StartsWith("MM\0*"u8) ? "image/tiff"
        : c.Length > 12 && c.StartsWith("RIFF"u8) && c[8..12].SequenceEqual("WEBP"u8) ? "image/webp" : null;

    private static bool IsHeic(byte[] c) => c.Length > 12 && c.AsSpan(4, 4).SequenceEqual("ftyp"u8) && (c.AsSpan(8, 3).SequenceEqual("hei"u8) || c.AsSpan(8, 3).SequenceEqual("mif"u8));

    public static string ContentType(byte[] content) => ImageType(content) ?? "application/pdf";

    /// <summary>Berichtigt oder ergänzt die Beträge eines Belegs. Personalnummer, Eintritt und weitere Hinweise bleiben erhalten.</summary>
    public async Task<bool> SaveAsync(Guid returnId, Guid documentId, SaveWageDocumentRequest request, CancellationToken cancellationToken)
    {
        if (await FindAsync(returnId, documentId, cancellationToken) is not { } document) return false;
        if (request.Entries.Count is 0 or > 24) throw new TaxReturnException("Bitte mindestens einen Monat eintragen.");
        foreach (var e in request.Entries) Validate(e, BerlinTime.DateOf(clock.GetUtcNow()).Year);

        var stored = json.Read<Stored>(document.EncryptedData);
        var entries = request.Entries.Select((e, i) =>
        {
            var before = i < stored.Entries.Count ? stored.Entries[i] : null;
            return new WageEntry
            {
                Kind = e.Kind, Year = e.Year, FromMonth = e.FromMonth, ToMonth = e.ToMonth, Figures = e.Figures, YearFigures = e.YearFigures is { Count: > 0 } y ? y : null,
                EmployeeNumber = before?.EmployeeNumber, EntryDate = before?.EntryDate, Scanned = before?.Scanned ?? false, Corrected = true,
                Notes = before?.Notes.Where(n => n != WageFields.Mismatch && n != WageFields.Scanned && !n.StartsWith(WageFields.NotRecognised, StringComparison.Ordinal)).ToList() ?? [],
            };
        }).ToList();
        document.EncryptedData = json.Write(stored with { Entries = entries });
        await store.SaveAsync(document, cancellationToken);
        return true;
    }

    public async Task<WageUpload?> FileAsync(Guid returnId, Guid documentId, CancellationToken cancellationToken) =>
        await FindAsync(returnId, documentId, cancellationToken) is { } d
            ? new WageUpload(Path.GetFileName(json.Read<Stored>(d.EncryptedData).FileName), Convert.FromBase64String(json.Read<StoredFile>(d.EncryptedFile).Content)) : null;

    public async Task<bool> DeleteAsync(Guid returnId, Guid documentId, CancellationToken cancellationToken) =>
        await returns.GetReturnAsync(returnId, cancellationToken) is { } r && await store.DeleteAsync(r.ProfileId, documentId, cancellationToken);

    private async Task<WageDocument?> FindAsync(Guid returnId, Guid documentId, CancellationToken cancellationToken) =>
        await returns.GetReturnAsync(returnId, cancellationToken) is { } r ? await store.GetAsync(r.ProfileId, documentId, cancellationToken) : null;

    private static void Validate(WageEntryEdit e, int currentYear)
    {
        if (e.Year < 2015 || e.Year > currentYear) throw new TaxReturnException("Bitte ein gültiges Jahr eintragen.");
        if (e.FromMonth < 1 || e.ToMonth > 12 || e.FromMonth > e.ToMonth || (e.Kind == WageDocumentKind.Payslip && e.FromMonth != e.ToMonth))
            throw new TaxReturnException("Bitte einen gültigen Monat wählen.");
        if (e.Figures.Values.Concat(e.YearFigures?.Values ?? []).Any(v => Math.Abs(v) > 10_000_000m)) throw new TaxReturnException("Ein Betrag ist zu groß.");
        if (!e.Figures.ContainsKey(WageField.GrossWage)) throw new TaxReturnException("Bitte den Bruttolohn eintragen.");
    }

    private static ProfileData Complete(ProfileData data, WagePerson person, List<string> filled)
    {
        if (string.IsNullOrWhiteSpace(data.TaxId) && person.TaxId is { } id && TaxIdentifiers.IsTaxId(id))
        {
            data = data with { TaxId = id };
            filled.Add("Steuer-ID");
        }

        if (data.BirthDate is null && person.BirthDate is { } birth)
        {
            data = data with { BirthDate = birth };
            filled.Add("Geburtsdatum");
        }

        if (string.IsNullOrWhiteSpace(data.Religion) && person.Religion is { } religion)
        {
            data = data with { Religion = religion };
            filled.Add("Konfession");
        }

        return data;
    }

    private static string Describe(IReadOnlyList<WageEntry> entries, int year)
    {
        var parts = new List<string>();
        foreach (var group in entries.GroupBy(e => e.Year).OrderBy(g => g.Key))
        {
            var months = group.Where(e => e.Kind == WageDocumentKind.Payslip).Select(e => e.FromMonth).Distinct().ToList();
            if (group.Any(e => e.Kind == WageDocumentKind.Certificate)) parts.Add($"Lohnsteuerbescheinigung {group.Key}");
            if (months.Count > 0) parts.Add($"{WageYear.MonthList(months)} {group.Key}");
        }

        var text = string.Join(", ", parts);
        return entries.All(e => e.Year != year) ? $"{text}. Zählt nicht für {year}, sondern für die Steuererklärung des anderen Jahres." : $"{text} gelesen.";
    }

    private static List<WageUpload> Expand(IReadOnlyList<WageUpload> uploads, List<WageUploadItem> results)
    {
        var files = new List<WageUpload>();
        long total = 0;
        foreach (var upload in uploads)
        {
            if (!BatchImportService.IsZip(upload.Content))
            {
                Add(upload.FileName, upload.Content);
                continue;
            }

            try
            {
                using var zip = new ZipArchive(new MemoryStream(upload.Content), ZipArchiveMode.Read);
                foreach (var entry in zip.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal))
                {
                    var path = entry.FullName.Replace('\\', '/');
                    if (Path.GetFileName(path) is not { Length: > 0 } name || name.StartsWith('.') || path.StartsWith("__MACOSX/", StringComparison.Ordinal)) continue;
                    using var stream = entry.Open();
                    using var buffer = new MemoryStream();
                    if (files.Count >= MaxFiles || !BatchImportService.CopyBounded(stream, buffer, Math.Min(MaxFileBytes, MaxTotalBytes - total)))
                    {
                        results.Add(new WageUploadItem(path, WageUploadStatus.Rejected, "Das Archiv ist zu groß. Lade die Dateien bitte einzeln hoch."));
                        break;
                    }

                    total += buffer.Length;
                    Add(path, buffer.ToArray());
                }
            }
            catch (InvalidDataException)
            {
                results.Add(new WageUploadItem(upload.FileName, WageUploadStatus.Rejected, "Das ZIP-Archiv ist beschädigt."));
            }
        }

        return files;

        void Add(string name, byte[] content)
        {
            if (content.Length > MaxFileBytes) results.Add(new WageUploadItem(name, WageUploadStatus.Rejected, "Die Datei ist zu groß (höchstens 20 MB)."));
            else if (IsPdf(content) || ImageType(content) is not null) files.Add(new WageUpload(name.Length > 200 ? name[^200..] : name, content));
            else results.Add(new WageUploadItem(name, WageUploadStatus.Rejected, IsHeic(content) ? "HEIC-Fotos kann die App nicht lesen. Speichere das Foto als JPG und lade es noch einmal hoch." : "Die App liest Gehaltsabrechnungen als PDF oder als Foto (JPG, PNG)."));
        }
    }
}
