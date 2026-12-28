using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using KryptoSteuer.Application.Accounts;

namespace KryptoSteuer.Application.Imports;

/// <summary>Ergebnis einer Datei im Sammel-Upload: zugeordnetes Konto und Vorschau, oder warum sie übersprungen wurde.</summary>
/// <param name="AccountCreated">Das Konto gab es noch nicht und wurde mit den Vorgaben der Plattform angelegt.</param>
/// <param name="Skipped">Grund, warum die Datei bewusst nicht importiert wird (z. B. doppelt im Upload).</param>
/// <param name="Error">Fehler, z. B. kein Importer erkennt die Datei.</param>
public sealed record BatchFileResult(
    string FileName, string? Source, Guid? AccountId, string? Account, bool AccountCreated,
    ImportRunInfo? Run, string? Skipped, string? Error);

/// <summary>Übernommene Dateien und Dateien ohne neue Buchungen, die nicht gespeichert wurden.</summary>
public sealed record BatchCommitResult(IReadOnlyList<ImportRunInfo> Committed, IReadOnlyList<string> Unchanged);

/// <summary>
/// Sammel-Upload: mehrere Dateien und ZIP-Archive auf einmal. Jede Datei wird erkannt, dem Konto ihrer Plattform zugeordnet
/// (fehlt es, wird es angelegt) und als Vorschau gespeichert. Übernommen wird erst mit <see cref="CommitAsync"/>;
/// dabei werden Überschneidungen zwischen den Dateien wie bei jedem Import als Duplikate erkannt.
/// </summary>
public sealed class BatchImportService(ImportService imports, IEnumerable<IImporter> importers, AccountUseCases accounts)
{
    /// <summary>Grenzen gegen übergroße oder bösartige Archive (ZIP-Bombe).</summary>
    public const int MaxEntries = 500;
    public const long MaxEntryBytes = 100L * 1024 * 1024;
    public const long MaxTotalBytes = 300L * 1024 * 1024;

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".csv", ".json", ".txt" };

    /// <param name="accountId">Optional: alle Dateien in dieses Konto; sonst Zuordnung über die Plattform der erkannten Quelle.</param>
    /// <param name="source">Optional: Dateityp für alle Dateien erzwingen, wenn die Erkennung danebenliegt.</param>
    /// <param name="options">Optional: Import-Optionen für alle Dateien (z. B. <c>timeZone</c>).</param>
    public async Task<IReadOnlyList<BatchFileResult>> PreviewAsync(
        IReadOnlyList<ImportInput> uploads, Guid? accountId, string? source, IReadOnlyDictionary<string, string>? options, CancellationToken cancellationToken)
    {
        var forced = string.IsNullOrWhiteSpace(source) ? null : importers.FirstOrDefault(i => string.Equals(i.Source, source, StringComparison.OrdinalIgnoreCase))
            ?? throw new ImportException(ImportFailure.Invalid, $"Unbekannter Dateityp '{source}'.");
        var results = new List<BatchFileResult>();
        var files = new List<ImportInput>();
        foreach (var upload in uploads)
            Expand(upload, files, results);

        var seen = new HashSet<string>();
        foreach (var entry in files)
        {
            var file = options is null ? entry : entry with { Options = options };
            // Zuerst: Leere Exporte verschiedener Bereiche sind oft Byte für Byte gleich und wären sonst "doppelt".
            if (HasOnlyHeader(file))
            {
                results.Add(Skip(file.FileName, "Leer: Die Datei enthält keine Buchungen."));
                continue;
            }

            if (!seen.Add(Convert.ToHexString(SHA256.HashData(file.Content))))
            {
                results.Add(Skip(file.FileName, "Die gleiche Datei ist mehrfach im Upload enthalten."));
                continue;
            }

            if (IsLedgerExport(file.Content))
            {
                results.Add(Skip(file.FileName,
                    "Das ist ein Datenbestand-Export dieser App. Seine Buchungen sind bereits gespeichert."));
                continue;
            }

            var importer = forced ?? importers.FirstOrDefault(i => i.CanHandle(file));
            if (importer is null)
            {
                if (importers.Select(i => i.Describe(file)).FirstOrDefault(n => n is not null) is { } note)
                {
                    var missing = note.CoveredBy is { } covers && !files.Any(covers);
                    results.Add(note.IsProblem || missing
                        ? Fail(file.FileName, null, missing ? note.MissingReason ?? note.Reason : note.Reason)
                        : Skip(file.FileName, note.Reason));
                    continue;
                }

                results.Add(Fail(file.FileName, null, "Dieses Dateiformat kennt die App nicht. Unterstützt: Bitget, Trade Republic, Scalable, Bitvavo und das allgemeine CSV-Format."));
                continue;
            }

            var (account, created, problem) = await ResolveAccountAsync(importer, accountId, cancellationToken);
            if (account is null)
            {
                results.Add(Fail(file.FileName, importer.Source, problem!));
                continue;
            }

            try
            {
                var run = await imports.PreviewAsync(file, account.Value.Id, importer.Source, cancellationToken);
                results.Add(new BatchFileResult(file.FileName, importer.Source, account.Value.Id, account.Value.Name, created, run, null, null));
            }
            catch (ImportException ex)
            {
                results.Add(new BatchFileResult(file.FileName, importer.Source, account.Value.Id, account.Value.Name, created, null, null, ex.Message));
            }
        }

        return results;
    }

    /// <summary>
    /// Übernimmt die Vorschauen nacheinander; jede wird neu gegen den Bestand geprüft (Duplikate zwischen den Dateien).
    /// Dateien ohne neue Buchungen (z. B. derselbe Export ein zweites Mal) werden verworfen, damit der Datenbestand übersichtlich bleibt.
    /// </summary>
    public async Task<BatchCommitResult> CommitAsync(IReadOnlyList<Guid> runIds, CancellationToken cancellationToken)
    {
        var committed = new List<ImportRunInfo>();
        var unchanged = new List<string>();
        foreach (var id in runIds.Distinct())
        {
            var preview = await imports.GetAsync(id, cancellationToken);
            if (preview.Status == Domain.Ledger.ImportRunStatus.Pending && preview.Report.New == 0)
            {
                await imports.DeleteAsync(id, cancellationToken);
                unchanged.Add(preview.FileName);
                await accounts.ConfirmUpToDateAsync(preview.AccountId, cancellationToken);
                continue;
            }

            committed.Add(await imports.CommitAsync(id, cancellationToken));
        }

        return new BatchCommitResult(committed, unchanged);
    }

    private async Task<((Guid Id, string Name)? Account, bool Created, string? Problem)> ResolveAccountAsync(
        IImporter importer, Guid? accountId, CancellationToken cancellationToken)
    {
        var all = await accounts.ListAsync(cancellationToken);
        if (accountId is { } id)
            return all.FirstOrDefault(a => a.Id == id) is { } chosen
                ? ((chosen.Id, chosen.Name), false, null)
                : (null, false, "Das gewählte Konto existiert nicht.");

        if (importer.Preset is not { } preset)
            return (null, false, "Zu welchem Konto gehört diese Datei? Wähle es unter „Konto oder Dateityp selbst festlegen“.");

        var matches = all.Where(a => Normalize(a.Platform) == Normalize(preset.Platform) || Normalize(a.Platform) == Normalize(preset.Name)).ToList();
        if (matches.Count == 1)
            return ((matches[0].Id, matches[0].Name), false, null);
        if (matches.Count > 1)
            return (null, false, $"Es gibt mehrere Konten bei {preset.Name} ({string.Join(", ", matches.Select(m => m.Name))}). " +
                                 "Wähle das richtige unter „Konto oder Dateityp selbst festlegen“.");

        var name = preset.Name;
        for (var n = 2; all.Any(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)); n++)
            name = $"{preset.Name} {n}";
        var account = await accounts.CreateAsync(name, preset.Type, preset.Platform, preset.Country, null, cancellationToken);
        return ((account.Id, account.Name), true, null);
    }

    private static void Expand(ImportInput upload, List<ImportInput> files, List<BatchFileResult> results)
    {
        if (!IsZip(upload))
        {
            files.Add(upload);
            return;
        }

        try
        {
            using var zip = new ZipArchive(new MemoryStream(upload.Content), ZipArchiveMode.Read);
            long total = 0;
            var count = 0;
            foreach (var entry in zip.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal))
            {
                var path = entry.FullName.Replace('\\', '/');
                var name = Path.GetFileName(path);
                if (string.IsNullOrEmpty(name) || path.StartsWith("__MACOSX/", StringComparison.Ordinal) || name.StartsWith('.'))
                    continue;

                var display = $"{upload.FileName}/{path}";
                if (string.Equals(Path.GetExtension(name), ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(Skip(display, "ZIP-Dateien innerhalb eines ZIP werden nicht entpackt."));
                    continue;
                }

                if (!Extensions.Contains(Path.GetExtension(name)))
                {
                    results.Add(Skip(display, "Kein unterstützter Dateityp (CSV, JSON oder TXT)."));
                    continue;
                }

                if (++count > MaxEntries)
                {
                    results.Add(Fail(upload.FileName, null, $"Das Archiv enthält mehr als {MaxEntries} Dateien; die übrigen wurden nicht gelesen."));
                    return;
                }

                // Tatsächlich gelesene Bytes zählen, nicht die Angabe im Archiv (die kann bei einer ZIP-Bombe falsch sein).
                using var stream = entry.Open();
                using var buffer = new MemoryStream();
                var limit = Math.Min(MaxEntryBytes, MaxTotalBytes - total);
                if (!CopyBounded(stream, buffer, limit))
                {
                    results.Add(Fail(display, null, "Die Datei ist zu groß zum Entpacken."));
                    return;
                }

                total += buffer.Length;
                if (buffer.Length == 0)
                {
                    results.Add(Skip(display, "Die Datei ist leer."));
                    continue;
                }

                files.Add(new ImportInput(display, buffer.ToArray(), upload.Options));
            }
        }
        catch (InvalidDataException)
        {
            results.Add(Fail(upload.FileName, null, "Das ZIP-Archiv ist beschädigt und lässt sich nicht öffnen."));
        }
    }

    internal static bool CopyBounded(Stream source, MemoryStream target, long limit)
    {
        var chunk = new byte[81920];
        int read;
        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (target.Length + read > limit) return false;
            target.Write(chunk, 0, read);
        }

        return true;
    }

    private static bool IsZip(ImportInput input) => IsZip(input.Content);

    internal static bool IsZip(byte[] content) =>
        content.Length >= 4 && content[0] == 'P' && content[1] == 'K' && content[2] == 3 && content[3] == 4;

    /// <summary>CSV, die nur aus der Kopfzeile besteht (Bitget liefert für jeden ungenutzten Bereich eine solche Datei).</summary>
    private static bool HasOnlyHeader(ImportInput file)
    {
        if (!string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase)) return false;
        var text = Encoding.UTF8.GetString(file.Content).Trim('\uFEFF', ' ', '\r', '\n');
        return !text.Contains('\n') && text.IndexOfAny([',', ';']) >= 0 && !text.Any(char.IsAsciiDigit) && text[0] is not ('{' or '[');
    }

    private static bool IsLedgerExport(byte[] content)
    {
        var text = Encoding.UTF8.GetString(content, 0, Math.Min(content.Length, 64)).TrimStart('\uFEFF');
        return text.StartsWith(Ledger.LedgerCsv.Marker + ";", StringComparison.Ordinal);
    }

    private static string Normalize(string platform) =>
        new(platform.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static BatchFileResult Skip(string fileName, string reason) => new(fileName, null, null, null, false, null, reason, null);

    private static BatchFileResult Fail(string fileName, string? source, string error) => new(fileName, source, null, null, false, null, null, error);
}
