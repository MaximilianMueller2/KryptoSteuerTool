using System.Text.Json;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Ledger;

/// <summary>Bestätigter Importlauf (Datei oder API-Abruf) ohne Inhalt.</summary>
public sealed record LedgerRun(Guid Id, Guid AccountId, string Source, string FileName, DateTimeOffset CommittedAtUtc, string ReportJson);

/// <summary>Buchungen eines Kontos aus einer Quelle: Anzahl, erste und letzte.</summary>
public sealed record LedgerSourceStats(Guid AccountId, string Source, int Count, DateTimeOffset FirstUtc, DateTimeOffset LastUtc);

/// <summary>Port: Lesezugriff für den Datenbestand. Implementiert in Infrastructure.</summary>
public interface ILedgerStore
{
    Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<LedgerRun>> GetCommittedRunsAsync(CancellationToken cancellationToken);
    Task<byte[]?> GetRunContentAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<LedgerSourceStats>> GetSourceStatsAsync(CancellationToken cancellationToken);
    /// <summary>Alle Buchungen des Kontos samt Beinen.</summary>
    Task<IReadOnlyList<Transaction>> GetTransactionsAsync(Guid accountId, CancellationToken cancellationToken);
    /// <summary>Rohdatensatz → Importlauf, für die Spalte „Herkunft“.</summary>
    Task<IReadOnlyDictionary<Guid, Guid>> GetRawRecordRunsAsync(Guid accountId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Asset>> GetAssetsAsync(CancellationToken cancellationToken);
}

/// <summary>Hochgeladene Datei im Datenbestand mit ihrem Zeitraum (erste bis letzte Buchung).</summary>
public sealed record LedgerFile(
    Guid ImportRunId, string FileName, string Source, DateTimeOffset CommittedAtUtc, int NewTransactions,
    DateTimeOffset? FromUtc, DateTimeOffset? ToUtc);

/// <summary>Zusammenfassung der API-Abrufe eines Kontos.</summary>
public sealed record LedgerApi(
    string Source, int Syncs, DateTimeOffset LastSyncAtUtc, DateTimeOffset? FirstFromUtc, DateTimeOffset? CoveredUntilUtc, int HistoryLimitDays);

/// <summary>
/// Datenbestand eines Kontos: alle bisher importierten Buchungen aus Dateien und API-Abrufen, zusammengeführt und ohne Duplikate.
/// „Lückenlos bis“ (<see cref="CompleteUntilUtc"/>) und Lücken stammen aus <see cref="LedgerCoverage"/>.
/// </summary>
public sealed record AccountLedgerStatus(
    Guid AccountId,
    string Account,
    string Platform,
    string? Identifier,
    int TransactionCount,
    DateTimeOffset? FirstTransactionUtc,
    DateTimeOffset? LastTransactionUtc,
    DateTimeOffset? LastUpdatedUtc,
    LedgerState State,
    DateTimeOffset? CompleteUntilUtc,
    CoverageBasis? Basis,
    IReadOnlyList<LedgerGap> Gaps,
    DateTimeOffset? NextSyncDeadlineUtc,
    IReadOnlyList<string> Hints,
    IReadOnlyList<LedgerFile> Files,
    LedgerApi? Api,
    DateTimeOffset? HistoryMissingBeforeUtc = null);

/// <summary>Fortlaufende CSV eines Kontos.</summary>
public sealed record LedgerCsvFile(string FileName, byte[] Content);

public sealed class LedgerService(ILedgerStore store, IEnumerable<IImporter> importers, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<AccountLedgerStatus>> StatusAsync(CancellationToken cancellationToken)
    {
        var accounts = await store.GetAccountsAsync(cancellationToken);
        var runs = await store.GetCommittedRunsAsync(cancellationToken);
        var stats = await store.GetSourceStatsAsync(cancellationToken);
        var result = new List<AccountLedgerStatus>();
        foreach (var account in accounts.OrderBy(a => a.Name, StringComparer.CurrentCulture))
            result.Add(await BuildAsync(account, runs.Where(r => r.AccountId == account.Id).ToList(),
                stats.Where(s => s.AccountId == account.Id).ToList(), cancellationToken));
        return result;
    }

    public async Task<AccountLedgerStatus?> StatusAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await StatusAsync(cancellationToken)).FirstOrDefault(s => s.AccountId == accountId);

    /// <summary>Alle Buchungen des Kontos als CSV; <c>null</c>, wenn es das Konto nicht gibt.</summary>
    public async Task<LedgerCsvFile?> CsvAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = (await store.GetAccountsAsync(cancellationToken)).FirstOrDefault(a => a.Id == accountId);
        if (account is null) return null;
        var status = (await StatusAsync(accountId, cancellationToken))!;
        var transactions = await store.GetTransactionsAsync(accountId, cancellationToken);
        var assets = (await store.GetAssetsAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Symbol);
        var rawRuns = await store.GetRawRecordRunsAsync(accountId, cancellationToken);
        var runNames = (await store.GetCommittedRunsAsync(cancellationToken)).Where(r => r.AccountId == accountId)
            .ToDictionary(r => r.Id, r => r.FileName);

        string Origin(Transaction t) =>
            t.RawRecordIds.Select(id => rawRuns.TryGetValue(id, out var run) && runNames.TryGetValue(run, out var name) ? name : null)
                .FirstOrDefault(n => n is not null) ?? t.Source;

        var platform = importers.Select(i => i.Preset)
            .FirstOrDefault(p => p is not null && string.Equals(p.Platform, account.Platform, StringComparison.OrdinalIgnoreCase))?.Name;
        var content = LedgerCsv.Build(account, status, transactions, assets, Origin, clock.GetUtcNow(), platform);
        var until = status.CompleteUntilUtc is { } u ? $"-bis-{TaxEngine.Time.BerlinTime.DateOf(u):yyyy-MM-dd}" : string.Empty;
        return new LedgerCsvFile($"Datenbestand-{LedgerCsv.SafeName(account.Name)}{until}.csv", content);
    }

    private async Task<AccountLedgerStatus> BuildAsync(
        Account account, List<LedgerRun> runs, List<LedgerSourceStats> stats, CancellationToken cancellationToken)
    {
        var intervals = new List<CoverageInterval>();
        var files = new List<LedgerFile>();
        var apiRuns = new List<(LedgerRun Run, ImportPeriod? Period)>();
        int? historyDays = null;
        string? apiSource = null;
        var filesWithoutPeriod = new HashSet<string>();

        foreach (var run in runs.OrderBy(r => r.CommittedAtUtc))
        {
            var importer = importers.FirstOrDefault(i => i.Source == run.Source);
            var report = Read(run.ReportJson);
            DateTimeOffset? from = report?.PeriodFromUtc, to = report?.PeriodToUtc;
            var complete = report?.PeriodComplete ?? false;

            if (importer?.HistoryLimitDays is { } days)
            {
                historyDays = days;
                apiSource = run.Source;
                // Läufe von vor dieser Auswertung: Zeitfenster aus dem gespeicherten Bündel lesen.
                if (from is null && await store.GetRunContentAsync(run.Id, cancellationToken) is { } content
                    && importer.DeclaredPeriod(new ImportInput(run.FileName, content)) is { } declared)
                    (from, to, complete) = (declared.FromUtc, declared.ToUtc, true);
                apiRuns.Add((run, from is { } f && to is { } t && complete ? new ImportPeriod(f, t) : null));
            }
            else
            {
                files.Add(new LedgerFile(run.Id, run.FileName, run.Source, run.CommittedAtUtc, report?.New ?? 0, from, to));
                if (from is null || to is null) filesWithoutPeriod.Add(run.Source);
            }

            if (from is { } a && to is { } b)
                intervals.Add(new CoverageInterval(a, b, FromApi: complete));
        }

        // Ältere Dateiläufe ohne Zeitraum im Bericht: Zeitraum aus den gespeicherten Buchungen dieser Quelle;
        // gibt es nur eine Datei dieser Quelle, gilt er auch für ihre Anzeige.
        foreach (var source in filesWithoutPeriod)
        {
            if (stats.FirstOrDefault(s => s.Source == source) is not { } s) continue;
            intervals.Add(new CoverageInterval(s.FirstUtc, s.LastUtc, FromApi: false));
            if (files.Count(f => f.Source == source) == 1)
            {
                var index = files.FindIndex(f => f.Source == source);
                files[index] = files[index] with { FromUtc = s.FirstUtc, ToUtc = s.LastUtc };
            }
        }

        var first = stats.Count > 0 ? stats.Min(s => s.FirstUtc) : (DateTimeOffset?)null;
        var coverage = LedgerCoverage.Compute(intervals, historyDays, clock.GetUtcNow());
        var missing = await MissingHistoryAsync(runs, cancellationToken);
        var state = missing.Count > 0 && coverage.State == LedgerState.Complete ? LedgerState.Warning : coverage.State;
        var hints = missing.Select(m =>
            $"Vor dem {LedgerCoverage.Day(m.FromUtc)} fehlen Transaktionen ({m.Section}): Zu Beginn der Datei lag schon Guthaben auf dem Konto. Ohne die " +
            "Käufe davor kennt die App Kaufdatum und Kaufpreis nicht. Lade einen älteren Export hoch, der vor diesem Tag beginnt; Überschneidungen sind kein Problem.")
            .Concat(coverage.Hints).ToList();
        var api = apiRuns.Count == 0
            ? null
            : new LedgerApi(apiSource!, apiRuns.Count, apiRuns.Max(r => r.Run.CommittedAtUtc),
                apiRuns.Where(r => r.Period is not null).Select(r => (DateTimeOffset?)r.Period!.FromUtc).Min(),
                apiRuns.Where(r => r.Period is not null).Select(r => (DateTimeOffset?)r.Period!.ToUtc).Max(),
                historyDays!.Value);

        return new AccountLedgerStatus(
            account.Id, account.Name, account.Platform, account.Identifier,
            stats.Sum(s => s.Count),
            first,
            stats.Count > 0 ? stats.Max(s => s.LastUtc) : null,
            runs.Count > 0 ? runs.Max(r => r.CommittedAtUtc) : null,
            state, coverage.CompleteUntilUtc, coverage.Basis, coverage.Gaps, coverage.NextSyncDeadlineUtc, hints,
            files.OrderByDescending(f => f.CommittedAtUtc).ToList(), api,
            missing.Count > 0 ? missing.Max(m => m.FromUtc) : null);
    }

    /// <summary>
    /// Bereiche (z. B. Spot, Futures), deren früheste Datei mit vorhandenem Bestand beginnt. Ein später hochgeladener älterer Export,
    /// der bei 0 beginnt, erledigt den Hinweis.
    /// </summary>
    private async Task<List<(string Section, DateTimeOffset FromUtc)>> MissingHistoryAsync(List<LedgerRun> runs, CancellationToken cancellationToken)
    {
        var reports = runs.Select(r => (Run: r, Report: Read(r.ReportJson))).Where(r => r.Report?.PeriodFromUtc is not null).ToList();
        if (!reports.Any(r => r.Report!.HistoryMissing)) return [];

        var files = new List<(string Section, DateTimeOffset FromUtc, bool Missing)>();
        foreach (var (run, report) in reports)
        {
            var section = report!.Section;
            // Läufe von vor dieser Auswertung nennen keinen Bereich: aus der gespeicherten Datei bestimmen.
            if (section is null && importers.FirstOrDefault(i => i.Source == run.Source) is { HistoryLimitDays: null } importer
                && await store.GetRunContentAsync(run.Id, cancellationToken) is { } content)
                section = importer.SectionOf(new ImportInput(run.FileName, content));
            if (section is not null) files.Add((section, report.PeriodFromUtc!.Value, report.HistoryMissing));
        }

        return files.GroupBy(f => f.Section).Select(g => g.OrderBy(f => f.FromUtc).ThenBy(f => f.Missing).First())
            .Where(f => f.Missing).OrderBy(f => f.Section, StringComparer.Ordinal).Select(f => (f.Section, f.FromUtc)).ToList();
    }

    private static ImportReport? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ImportReport>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
