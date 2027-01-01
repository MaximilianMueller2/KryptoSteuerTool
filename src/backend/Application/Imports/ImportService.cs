using System.Security.Cryptography;
using System.Text.Json;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Imports;

public enum ImportFailure { NotFound, Conflict, Invalid }

public sealed class ImportException(ImportFailure failure, string message) : Exception(message)
{
    public ImportFailure Failure { get; } = failure;
}

public sealed record ImportRunInfo(
    Guid Id, string Source, string FileName, Guid AccountId, ImportRunStatus Status,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? CommittedAtUtc, ImportReport Report);

/// <summary>
/// Ablauf: Datei roh speichern (SHA-256), parsen, normalisieren, Duplikate verwerfen, Vorschau liefern;
/// erst nach Bestätigung werden Rohdaten und Buchungen festgeschrieben.
/// </summary>
public sealed class ImportService(IEnumerable<IImporter> importers, IImportStore store, TimeProvider clock, ImportGate? gate = null)
{
    private readonly ImportGate _gate = gate ?? new ImportGate();
    private static readonly TimeSpan EmptyRunEvery = TimeSpan.FromHours(20);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Analysis(
        ImportReport Report, List<Asset> NewAssets, List<RawRecord> Raws, List<Transaction> Transactions);

    /// <param name="source">Optional: Quelle erzwingen; sonst wählt <see cref="IImporter.CanHandle"/>.</param>
    public async Task<ImportRunInfo> PreviewAsync(
        ImportInput input, Guid accountId, string? source, CancellationToken cancellationToken)
    {
        if (input.Content.Length == 0)
            throw new ImportException(ImportFailure.Invalid, "Die Datei ist leer.");
        if (!await store.AccountExistsAsync(accountId, cancellationToken))
            throw new ImportException(ImportFailure.NotFound, "Das Konto existiert nicht.");

        var importer = string.IsNullOrWhiteSpace(source)
            ? importers.FirstOrDefault(i => i.CanHandle(input))
            : importers.FirstOrDefault(i => string.Equals(i.Source, source, StringComparison.OrdinalIgnoreCase));
        if (importer is null)
            throw new ImportException(ImportFailure.Invalid,
                string.IsNullOrWhiteSpace(source)
                    ? importers.Select(i => i.Describe(input)).FirstOrDefault(n => n is not null) is { } note
                        ? note.MissingReason ?? note.Reason
                        : "Dieses Dateiformat kennt die App nicht."
                    : $"Unbekannte Quelle '{source}'.");

        var run = new ImportRun
        {
            Source = importer.Source,
            FileName = input.FileName,
            FileHash = Convert.ToHexString(SHA256.HashData(input.Content)).ToLowerInvariant(),
            Content = input.Content,
            AccountId = accountId,
            OptionsJson = input.Options is { Count: > 0 } ? JsonSerializer.Serialize(input.Options) : null,
            CreatedAtUtc = clock.GetUtcNow(),
            ReportJson = "{}",
        };

        var analysis = await AnalyzeAsync(run, importer, cancellationToken);
        run.ReportJson = JsonSerializer.Serialize(analysis.Report, Json);
        await store.AddRunAsync(run, cancellationToken);
        return ToInfo(run, analysis.Report);
    }

    public async Task<ImportRunInfo> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await store.GetRunAsync(id, cancellationToken)
            ?? throw new ImportException(ImportFailure.NotFound, "Importlauf nicht gefunden.");
        return ToInfo(run, ReadReport(run));
    }

    public Task<ImportRunInfo> CommitAsync(Guid id, CancellationToken cancellationToken) => _gate.RunAsync(() => CommitCoreAsync(id, cancellationToken), cancellationToken);

    private async Task<ImportRunInfo> CommitCoreAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await store.GetRunAsync(id, cancellationToken)
            ?? throw new ImportException(ImportFailure.NotFound, "Importlauf nicht gefunden.");
        if (run.Status == ImportRunStatus.Committed)
            throw new ImportException(ImportFailure.Conflict, "Der Importlauf ist bereits bestätigt.");

        var importer = importers.FirstOrDefault(i => i.Source == run.Source)
            ?? throw new ImportException(ImportFailure.Invalid, $"Importer '{run.Source}' ist nicht mehr verfügbar.");

        // Neu analysieren: zwischen Vorschau und Bestätigung können andere Läufe festgeschrieben worden sein.
        var analysis = await AnalyzeAsync(run, importer, cancellationToken);
        run.Status = ImportRunStatus.Committed;
        run.CommittedAtUtc = clock.GetUtcNow();
        run.ReportJson = JsonSerializer.Serialize(analysis.Report, Json);
        await store.CommitAsync(run, analysis.NewAssets, analysis.Raws, analysis.Transactions, cancellationToken);
        return ToInfo(run, analysis.Report);
    }

    /// <summary>
    /// Schreibt die Antwort einer Börse fest. Abrufe laufen oft; einer ohne eine einzige neue Buchung bleibt nur einmal am Tag als Nachweis stehen, damit sich keine
    /// Tausende gleichen Belege ansammeln.
    /// </summary>
    public async Task<ImportRunInfo> SyncAsync(ImportInput input, Guid accountId, string source, CancellationToken cancellationToken)
    {
        var run = await PreviewAsync(input, accountId, source, cancellationToken);
        var nothingNew = run.Report is { New: 0, NeedsReview: 0, Errors.Count: 0, UnknownTypes.Count: 0 };
        if (!nothingNew || !await store.CommittedSinceAsync(accountId, source, clock.GetUtcNow() - EmptyRunEvery, cancellationToken)) return await CommitAsync(run.Id, cancellationToken);
        await DeleteAsync(run.Id, cancellationToken);
        return run;
    }

    /// <summary>Löscht einen unbestätigten Lauf; bestätigte Läufe bleiben (Rohdaten sind unveränderlich).</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await store.GetRunAsync(id, cancellationToken)
            ?? throw new ImportException(ImportFailure.NotFound, "Importlauf nicht gefunden.");
        if (run.Status == ImportRunStatus.Committed)
            throw new ImportException(ImportFailure.Conflict, "Bestätigte Importläufe können nicht gelöscht werden.");
        await store.DeleteRunAsync(run, cancellationToken);
    }

    private async Task<Analysis> AnalyzeAsync(ImportRun run, IImporter importer, CancellationToken cancellationToken)
    {
        var assets = new AssetCatalog(await store.GetAssetsAsync(cancellationToken));
        var options = run.OptionsJson is null
            ? null
            : JsonSerializer.Deserialize<Dictionary<string, string>>(run.OptionsJson);
        var context = new ImportContext(run.AccountId, run.Id, clock.GetUtcNow(), run.FileHash, assets, options);
        var input = new ImportInput(run.FileName, run.Content, options);

        var parsed = importer.Parse(input, context).ToList();
        var existing = (await store.FindExistingDedupKeysAsync(run.Source, parsed, cancellationToken)).ToHashSet();
        var twins = parsed.Where(r => r.ExternalId is not null).SelectMany(r => importer.TwinsOf(r.ExternalId!).Select(t => (Raw: r, Twin: t)));
        foreach (var other in twins.GroupBy(t => t.Twin.Source))
        {
            var known = await store.FindExistingIdsAsync(other.Key, [.. other.Select(t => t.Twin.ExternalId).Distinct()], cancellationToken);
            existing.UnionWith(other.Where(t => known.Contains(t.Twin.ExternalId)).Select(t => t.Raw.DedupKey));
        }

        var seen = new HashSet<string>();
        var raws = new List<RawRecord>();
        var transactions = new List<Transaction>();
        var duplicates = 0;
        // Zeitraum der Datei, auch über schon vorhandene Zeilen: ein erneut hochgeladener Export zeigt so, bis wann er reicht.
        var stamps = new List<DateTimeOffset>();
        ImportContext? probe = null;
        var unreadable = new List<(RawRecord Raw, string Reason)>();

        void Unreadable(RawRecord raw, string reason)
        {
            // Eine Datei lässt sich noch einmal hochladen. Den Abruf einer Börse gibt es für diese Tage bald nicht mehr, deshalb geht dort nichts verloren.
            if (importer.IsApi) unreadable.Add((raw, reason));
            else context.AddError(raw.LineNumber, reason);
        }

        foreach (var raw in parsed)
        {
            var key = raw.DedupKey;
            if (existing.Contains(key) || !seen.Add(key))
            {
                duplicates++;
                if (probe is null)
                {
                    probe = new ImportContext(run.AccountId, run.Id, clock.GetUtcNow(), run.FileHash,
                        new AssetCatalog(await store.GetAssetsAsync(cancellationToken)), options);
                    // Beim Lesen bestimmte Angaben (z. B. Zeitzone der Datei) gelten auch hier.
                    foreach (var item in context.Items) probe.Items[item.Key] = item.Value;
                }
                stamps.AddRange(TimestampsOf(importer, raw, probe));
                continue;
            }

            try
            {
                var produced = importer.Normalize(raw, context);
                var invalid = produced.Select(t => t.Validate()).FirstOrDefault(e => e.Count > 0);
                if (invalid is not null)
                {
                    Unreadable(raw, string.Join(" ", invalid));
                    continue;
                }

                raws.Add(raw);
                transactions.AddRange(produced);
                stamps.AddRange(produced.Select(t => t.TimestampUtc));
            }
            catch (ImportRowException ex)
            {
                Unreadable(raw, ex.Message);
            }
        }

        // Dieselbe Buchung aus einer anderen Quelle (z. B. Bitget-CSV und Bitget-API) nicht doppelt zählen.
        var crossSource = await RemoveCrossSourceDuplicatesAsync(run, importer, assets, raws, transactions, parsed.Where(r => r.ExternalId is not null).SelectMany(r => importer.TwinsOf(r.ExternalId!)).ToHashSet(), cancellationToken);
        if (crossSource > 0)
        {
            duplicates += crossSource;
            context.AddWarning(
                $"{crossSource} Buchungen stimmen (Zeitpunkt, Typ, Mengen) mit bereits importierten Buchungen " +
                "einer anderen Quelle überein und wurden als Duplikate verworfen.");
        }

        duplicates += await KeepUnreadableAsync(run, unreadable, raws, transactions, context, cancellationToken);

        var declared = importer.DeclaredPeriod(input);
        var report = new ImportReport(
            context.RowsRead,
            transactions.Count,
            duplicates,
            transactions.Count(t => t.Status == TransactionStatus.NeedsReview),
            context.Errors.OrderBy(e => e.LineNumber).ToList(),
            [.. context.UnknownTypes],
            [.. context.Warnings])
        {
            PeriodFromUtc = declared?.FromUtc ?? (stamps.Count > 0 ? stamps.Min() : null),
            PeriodToUtc = declared?.ToUtc ?? (stamps.Count > 0 ? stamps.Max() : null),
            PeriodComplete = declared is not null,
            Section = importer.SectionOf(input),
            HistoryMissing = context.HistoryMissing,
        };

        return new Analysis(report, [.. assets.NewAssets], raws, transactions);
    }

    private const string UnreadablePrefix = "fehler:";

    /// <summary>
    /// Nicht lesbare Zeilen einer Börse werden einmal zur Prüfung gespeichert, damit sie nicht still fehlen. Ihre eigene Nummer bleibt dabei frei: Kann eine spätere
    /// Fassung der App oder eine Datei die Buchung lesen, kommt sie noch dazu.
    /// </summary>
    /// <returns>Wie viele davon schon früher gespeichert wurden.</returns>
    private async Task<int> KeepUnreadableAsync(
        ImportRun run, List<(RawRecord Raw, string Reason)> rows, List<RawRecord> raws, List<Transaction> transactions, ImportContext context, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return 0;
        var kept = rows.Select(r => (Raw: new RawRecord
        {
            Source = r.Raw.Source, ExternalId = UnreadablePrefix + (r.Raw.ExternalId is { Length: <= 190 } id ? id : r.Raw.ContentHash), Payload = r.Raw.Payload, FileHash = r.Raw.FileHash,
            ContentHash = r.Raw.ContentHash, LineNumber = r.Raw.LineNumber, ImportRunId = r.Raw.ImportRunId, ImportedAtUtc = r.Raw.ImportedAtUtc,
        }, r.Reason)).ToList();
        var known = (await store.FindExistingDedupKeysAsync(run.Source, [.. kept.Select(k => k.Raw)], cancellationToken)).ToHashSet();
        var before = known.Count;
        foreach (var (raw, reason) in kept.Where(k => known.Add(k.Raw.DedupKey)))
        {
            context.AddError(raw.LineNumber, $"{reason} Die Buchung wartet auf deine Prüfung.");
            raws.Add(raw);
            transactions.Add(new Transaction
            {
                Type = TransactionType.Unknown, TimestampUtc = PayloadTime.Find(raw.Payload) ?? raw.ImportedAtUtc, AccountId = run.AccountId, Source = raw.Source, ExternalId = raw.ExternalId,
                ContentHash = raw.ContentHash, Status = TransactionStatus.NeedsReview, Note = $"Nicht lesbare Buchung der Börse: {reason}", Legs = [], RawRecordIds = [raw.Id],
            });
        }

        return rows.Count - (known.Count - before);
    }

    /// <summary>Zeitstempel einer schon vorhandenen Zeile, nur für den Zeitraum der Datei; Fehler zählen hier nicht.</summary>
    private static IEnumerable<DateTimeOffset> TimestampsOf(IImporter importer, RawRecord raw, ImportContext probe)
    {
        try
        {
            return importer.Normalize(raw, probe).Select(t => t.TimestampUtc).ToList();
        }
        catch (Exception ex) when (ex is ImportRowException or FormatException or InvalidOperationException or ArgumentException)
        {
            return [];
        }
    }

    /// <summary>Höchstabweichung der Zeitstempel beim Abgleich zwischen Quellen (Sekundengenauigkeit gegen Millisekunden).</summary>
    private static readonly TimeSpan CrossSourceTolerance = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Ein- und Auszahlungen: Die API nennt den Zeitpunkt des Auftrags, der CSV-Export den der Gutschrift, je nach Netzwerk deutlich später.
    /// </summary>
    private static readonly TimeSpan CrossSourceTransferTolerance = TimeSpan.FromHours(2);

    /// <summary>Umtausch: Auftrag und Gutschrift liegen einige Sekunden auseinander, und jede Quelle nennt einen anderen der beiden Zeitpunkte.</summary>
    private static readonly TimeSpan CrossSourceTradeTolerance = TimeSpan.FromSeconds(10);

    private static TimeSpan ToleranceOf(Transaction tx) => tx.Type switch
    {
        TransactionType.Deposit or TransactionType.Withdrawal => CrossSourceTransferTolerance,
        TransactionType.Buy or TransactionType.Sell or TransactionType.Trade => CrossSourceTradeTolerance,
        _ => CrossSourceTolerance,
    };

    private async Task<int> RemoveCrossSourceDuplicatesAsync(
        ImportRun run, IImporter importer, AssetCatalog assets, List<RawRecord> raws, List<Transaction> transactions, HashSet<SourceId> twins, CancellationToken cancellationToken)
    {
        if (transactions.Count == 0)
            return 0;

        var from = transactions.Min(t => t.TimestampUtc - ToleranceOf(t));
        var to = transactions.Max(t => t.TimestampUtc + ToleranceOf(t));
        // Ohne Mengen gibt es nichts zu vergleichen: Zwei Umbuchungen in derselben Sekunde (Spot gibt ab, Futures nimmt auf) sind nicht dieselbe Buchung.
        // Und was diese Datei selbst unter derselben Nummer nennt, ist schon abgeglichen; sonst verschwände dafür eine andere Ausführung mit gleichem Betrag.
        var others = (await store.FindOtherSourcesAsync(run.AccountId, run.Source, from, to, cancellationToken))
            .Where(o => o.Legs.Count > 0 && (o.ExternalId is null || !twins.Contains(new SourceId(o.Source, o.ExternalId)))).ToList();
        if (others.Count == 0)
            return 0;

        // Jede bestehende Buchung kann nur einmal "verbraucht" werden: zwei gleiche neue Zeilen bei einer bestehenden
        // ergeben ein Duplikat und eine neue Buchung.
        var pool = others.GroupBy(o => o.Fingerprint()).ToDictionary(g => g.Key, g => g.ToList());
        var used = new HashSet<Transaction>();
        var drop = new HashSet<Transaction>();
        foreach (var tx in transactions)
        {
            if (pool.TryGetValue(tx.Fingerprint(), out var same) && Nearest(tx, same) is { } twin)
            {
                used.Add(twin);
                drop.Add(tx);
            }
        }

        if (importer.MatchesByCoin)
        {
            var moves = others.ToDictionary(o => o, o => CoinMoves(o, assets));
            foreach (var tx in transactions.Where(t => !drop.Contains(t)))
            {
                var own = CoinMoves(tx, assets);
                if (own.Count == 0 || Nearest(tx, others.Where(o => own.Overlaps(moves[o]))) is not { } twin) continue;
                used.Add(twin);
                drop.Add(tx);
            }

            // Ein Kauf mit Karte bringt seine Einzahlung mit; beide stammen aus derselben Zeile.
            var rows = drop.SelectMany(t => t.RawRecordIds).ToHashSet();
            drop.UnionWith(transactions.Where(t => t.RawRecordIds.Any(rows.Contains)));
        }

        Transaction? Nearest(Transaction tx, IEnumerable<Transaction> candidates) => candidates
            .Where(o => !used.Contains(o) && (o.TimestampUtc - tx.TimestampUtc).Duration() <= ToleranceOf(tx)).MinBy(o => (o.TimestampUtc - tx.TimestampUtc).Duration());

        if (drop.Count == 0)
            return 0;

        var droppedRaw = drop.SelectMany(t => t.RawRecordIds).ToHashSet();
        transactions.RemoveAll(drop.Contains);
        raws.RemoveAll(r => droppedRaw.Contains(r.Id));
        return drop.Count;
    }

    /// <summary>Welche Coins in welcher Menge kamen oder gingen, je einmal ohne und mit der Gebühr im selben Coin. Landeswährungen zählen nicht, gleiche Beträge sind dort alltäglich.</summary>
    private static HashSet<(Guid Asset, LegDirection Direction, decimal Amount)> CoinMoves(Transaction tx, AssetCatalog assets)
    {
        var moves = new HashSet<(Guid, LegDirection, decimal)>();
        foreach (var leg in tx.Legs.Where(l => !l.IsFee && !assets.IsFiat(l.AssetId)))
        {
            var fee = tx.Legs.Where(l => l.IsFee && l.AssetId == leg.AssetId).Sum(l => l.Amount);
            moves.Add((leg.AssetId, leg.Direction, leg.Amount));
            moves.Add((leg.AssetId, leg.Direction, leg.Direction == LegDirection.Out ? leg.Amount + fee : leg.Amount - fee));
        }

        return moves;
    }

    private static ImportReport ReadReport(ImportRun run) =>
        JsonSerializer.Deserialize<ImportReport>(run.ReportJson, Json)
        ?? new ImportReport(0, 0, 0, 0, [], []);

    private static ImportRunInfo ToInfo(ImportRun run, ImportReport report) =>
        new(run.Id, run.Source, run.FileName, run.AccountId, run.Status, run.CreatedAtUtc, run.CommittedAtUtc, report);
}
