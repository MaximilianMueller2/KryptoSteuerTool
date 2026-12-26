using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Pricing;

namespace KryptoSteuer.Application.Tax;

/// <summary>
/// Berechnungslauf: liest Buchungen, Assets und Kurse, ruft die Steuer-Engine auf und speichert Parameter, Hash der Eingabedaten und Ergebnis-Snapshot
/// im <see cref="TaxRun"/>. Jede Neuberechnung zeigt die Unterschiede zur letzten desselben Jahres. Ein Lauf mit offenen Befunden gilt nur als Entwurf.
/// </summary>
public sealed class TaxRunService(ITaxDataStore store, IAccountRepository accounts, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = false,
    };

    /// <summary>
    /// Rechnet und speichert einen Lauf. Gerechnet wird mit den Buchungen bis zum Jahresende (Europe/Berlin), damit spätere Jahre
    /// das Ergebnis und den Eingabe-Hash nicht verändern. Mit <paramref name="filing"/> wird der Lauf als Krypto-Report gespeichert.
    /// </summary>
    public async Task<TaxRunResult> RunAsync(TaxRunRequest request, CancellationToken cancellationToken, SaveFilingRequest? filing = null)
    {
        var computed = await ComputeAsync(request, cancellationToken, throughYearEnd: true);
        var names = await AccountNamesAsync(cancellationToken);
        var byAccount = Breakdown(request.Year, computed, names);
        var previous = await store.GetLatestRunAsync(request.Year, cancellationToken);

        var snapshot = new
        {
            summary = computed.Summary,
            counts = computed.Counts,
            findings = computed.Result.Findings.Select(f => new { kind = f.Kind.ToString(), f.Message, f.TransactionId, f.AssetId, f.TaxYear }),
            byAccount,
            isDraft = computed.Result.Findings.Count > 0,
        };
        var snapshotJson = JsonSerializer.Serialize(snapshot, Json);

        var run = new TaxRun
        {
            StartedAtUtc = clock.GetUtcNow(),
            TaxYear = request.Year,
            RuleSetVersion = RuleSetLabel(computed.Input),
            ParametersJson = JsonSerializer.Serialize(new
            {
                request,
                lawRuleSet = JsonNode.Parse(computed.Input.Law.ToJson()),
                reformRuleSet = request.ApplyReform2027 ? JsonNode.Parse(computed.Input.Reform.ToJson()) : null,
            }, Json),
            InputHash = computed.InputHash,
            ResultSnapshotJson = snapshotJson,
            IsFiling = filing is not null,
            Label = Clean(filing?.Label),
            TaxpayerName = Clean(filing?.TaxpayerName),
        };
        await store.AddRunAsync(run, cancellationToken);

        var diff = previous?.ResultSnapshotJson is null ? null : Diff(previous.ResultSnapshotJson, snapshotJson);
        return Build(run.Id, run.TaxYear, run.StartedAtUtc, run.RuleSetVersion, computed, diff,
            previous is not null && previous.InputHash == computed.InputHash && diff is { Count: 0 }, byAccount, names);
    }

    /// <summary>Rechnet ein Jahr wie ein Lauf, speichert aber nichts (Vorschau in der Formularstrecke).</summary>
    public async Task<TaxRunResult> PreviewAsync(TaxRunRequest request, CancellationToken cancellationToken)
    {
        var computed = await ComputeAsync(request, cancellationToken, throughYearEnd: true);
        var names = await AccountNamesAsync(cancellationToken);
        var byAccount = Breakdown(request.Year, computed, names);
        return Build(Guid.Empty, request.Year, clock.GetUtcNow(), RuleSetLabel(computed.Input), computed, null, false, byAccount, names);
    }

    public async Task<TaxRunResult?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await store.GetRunAsync(id, cancellationToken);
        if (run is null) return null;

        // Der gespeicherte Snapshot ist das Ergebnis; die Anfrage steht in den Parametern.
        var request = RequestOf(run);
        var computed = await ComputeAsync(request, cancellationToken, throughYearEnd: true);
        var names = await AccountNamesAsync(cancellationToken);
        var byAccount = Breakdown(request.Year, computed, names);
        return Build(run.Id, run.TaxYear, run.StartedAtUtc, run.RuleSetVersion, computed, null, computed.InputHash == run.InputHash, byAccount, names);
    }

    /// <summary>
    /// Verlustvortrag § 23 für <paramref name="request"/>.Year aus den importierten Daten: Ab dem ersten Datenjahr wird jedes Vorjahr mit
    /// denselben Einstellungen gerechnet und der verbleibende Verlust fortgeschrieben. Andere private Veräußerungsgeschäfte und ein von Hand
    /// eingetragener Vortrag (z. B. aus einem Feststellungsbescheid für die Zeit vor den Daten) kommen aus dem zuletzt gespeicherten
    /// Krypto-Report des jeweiligen Jahres. Maßgeblich bleibt der Feststellungsbescheid des Finanzamts.
    /// </summary>
    public async Task<LossCarryResult> LossCarryAsync(TaxRunRequest request, CancellationToken cancellationToken)
    {
        var transactions = (await store.GetTransactionsAsync(cancellationToken)).Where(t => request.Includes(t.AccountId)).ToList();
        if (transactions.Count == 0) return new LossCarryResult(request.Year, 0m, null, [], 0);
        var firstYear = transactions.Min(t => KryptoSteuer.TaxEngine.Time.BerlinTime.YearOf(t.TimestampUtc));
        if (firstYear >= request.Year) return new LossCarryResult(request.Year, 0m, firstYear, [], 0);

        var saved = (await store.ListFilingsAsync(cancellationToken))
            .Where(r => SameAccounts(RequestOf(r).AccountIds, request.AccountIds))
            .GroupBy(r => r.TaxYear)
            .ToDictionary(g => g.Key, g => RequestOf(g.OrderBy(r => r.StartedAtUtc).Last()));
        // Eine Rechnung bis zum Ende des Vorjahres genügt: Veräußerungen eines Jahres hängen nicht von späteren Buchungen ab.
        var computed = await ComputeAsync(request with { Year = request.Year - 1, LossCarryForwardInEur = 0m, OtherPrivateSalesGainEur = 0m },
            cancellationToken, throughYearEnd: true);

        var rows = new List<LossCarryYear>();
        var carry = 0m;
        for (var year = firstYear; year < request.Year; year++)
        {
            var filing = saved.GetValueOrDefault(year);
            var fromFiling = filing is { LossCarryForwardInEur: > 0m };
            var carryIn = fromFiling ? filing!.LossCarryForwardInEur : carry;
            var summary = YearlyAggregator.Aggregate(computed.Input, computed.Result,
                new YearInputs(year, filing?.OtherPrivateSalesGainEur ?? 0m, carryIn, 0m, filing?.JointAssessment ?? false)).Section23;
            var findings = OpenPoints.Count(computed.Result.Findings.Where(f => f.TaxYear == year));
            rows.Add(new LossCarryYear(year, carryIn, fromFiling, summary.NetEur, summary.OtherPrivateSalesEur, summary.TotalGainEur,
                summary.BelowFreigrenze, summary.LossUsedEur, summary.LossCarryOutEur, findings));
            carry = summary.LossCarryOutEur;
        }

        return new LossCarryResult(request.Year, carry, firstYear, rows, rows.Sum(r => r.OpenFindings));
    }

    private static bool SameAccounts(IReadOnlyList<Guid>? a, IReadOnlyList<Guid>? b) =>
        a is null || b is null ? a is null && b is null : a.ToHashSet().SetEquals(b);

    // ---- Krypto-Reports ----

    public async Task<IReadOnlyList<FilingListItem>> ListFilingsAsync(CancellationToken cancellationToken)
    {
        var items = new List<FilingListItem>();
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var run in await store.ListFilingsAsync(cancellationToken))
        {
            var result = ResultOf(run);
            var changed = await DataChangedAsync(run, hashes, cancellationToken);
            items.Add(new FilingListItem(run.Id, run.TaxYear, run.Label, run.TaxpayerName, run.StartedAtUtc, result.IsDraft, result.Findings,
                result.Summary.Section23.NetEur, result.Summary.Section23.TaxableEur, result.Summary.Section22.TaxableEur, result.Summary.Futures.NetEur,
                result.ByAccount.Count, changed));
        }

        return items;
    }

    public async Task<FilingDetail?> GetFilingAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await store.GetRunAsync(id, cancellationToken);
        if (run is not { IsFiling: true }) return null;
        var changed = await DataChangedAsync(run, [], cancellationToken);
        return new FilingDetail(run.Id, run.TaxYear, run.Label, run.TaxpayerName, run.StartedAtUtc, RequestOf(run), run.RuleSetVersion, run.InputHash,
            changed, ResultOf(run));
    }

    public async Task<bool> FilingExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetRunAsync(id, cancellationToken) is { IsFiling: true };

    /// <summary>Gespeicherter Krypto-Report mit genau diesen Angaben und unveränderten Daten (gleiche Prüfsumme), sonst <c>null</c>.</summary>
    public async Task<Guid?> FindCurrentFilingAsync(TaxRunRequest request, string? taxpayerName, CancellationToken cancellationToken)
    {
        var hash = (await ComputeAsync(request, cancellationToken, throughYearEnd: true)).InputHash;
        return (await store.ListFilingsAsync(cancellationToken))
            .Where(r => r.InputHash == hash && r.TaxpayerName == Clean(taxpayerName))
            .OrderByDescending(r => r.StartedAtUtc).FirstOrDefault()?.Id;
    }

    public Task<bool> DeleteFilingAsync(Guid id, CancellationToken cancellationToken) =>
        store.DeleteFilingAsync(id, new AuditLogEntry
        {
            TimestampUtc = clock.GetUtcNow(), EntityType = nameof(TaxRun), EntityId = id, Reason = "Krypto-Report gelöscht",
        }, cancellationToken);

    /// <summary>Haben sich die Eingabedaten des Jahres seit dem Speichern geändert (neue Importe, Kurse, Entscheidungen)?</summary>
    private async Task<bool> DataChangedAsync(TaxRun run, Dictionary<string, string> cache, CancellationToken cancellationToken)
    {
        var request = RequestOf(run);
        var key = JsonSerializer.Serialize(request, Json);
        if (!cache.TryGetValue(key, out var hash))
            cache[key] = hash = (await ComputeAsync(request, cancellationToken, throughYearEnd: true)).InputHash;
        return hash != run.InputHash;
    }

    private static TaxRunRequest RequestOf(TaxRun run) =>
        JsonSerializer.Deserialize<ParametersEnvelope>(run.ParametersJson, Json)?.Request
        ?? throw new InvalidOperationException("Gespeicherte Parameter sind nicht lesbar.");

    private sealed record SnapshotEnvelope(YearSummary Summary, TaxRunCounts Counts, List<JsonElement>? Findings, List<AccountBreakdown>? ByAccount, bool IsDraft);

    private static FilingResult ResultOf(TaxRun run)
    {
        var snap = JsonSerializer.Deserialize<SnapshotEnvelope>(run.ResultSnapshotJson ?? "{}", Json)
            ?? throw new InvalidOperationException("Gespeichertes Ergebnis ist nicht lesbar.");
        return new FilingResult(snap.Summary, snap.Counts, snap.ByAccount ?? [], OpenPoints.Count((snap.Findings ?? []).Select(KindOf)), snap.IsDraft);
    }

    private static string? KindOf(JsonElement finding) =>
        finding.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String ? kind.GetString() : null;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<IReadOnlyDictionary<Guid, string>> AccountNamesAsync(CancellationToken cancellationToken) =>
        (await accounts.ListAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Name);

    /// <summary>Beiträge je Konto zum Jahresergebnis: § 23 wie in der Jahressumme, § 22 nur Zuflüsse, die als Einkünfte zählen, Futures wie die Futures-Summe.</summary>
    private static IReadOnlyList<AccountBreakdown> Breakdown(int year, ComputedRun c, IReadOnlyDictionary<Guid, string> names)
    {
        var s23 = c.Summary.Section23.ByAssetAndAccount;
        var disposals = c.Result.Disposals.Where(d => d.TaxYear == year && d.Treatment != TaxTreatment.NetworkFeeNeutral).ToList();
        var incomes = c.Result.Incomes.Where(i => i.TaxYear == year && i.CountsAsIncome).ToList();
        var futures = c.Result.Futures.Where(f => f.TaxYear == year).ToList();

        return s23.Select(a => a.AccountId).Concat(disposals.Select(d => d.AccountId)).Concat(incomes.Select(i => i.AccountId)).Concat(futures.Select(f => f.AccountId))
            .Distinct()
            .Select(id => new AccountBreakdown(
                id, names.GetValueOrDefault(id, id.ToString("N")[..8]),
                disposals.Count(d => d.AccountId == id), s23.Where(a => a.AccountId == id).Sum(a => a.NetEur),
                incomes.Count(i => i.AccountId == id), incomes.Where(i => i.AccountId == id).Sum(i => i.ValueEur),
                futures.Count(f => f.AccountId == id), futures.Where(f => f.AccountId == id).Sum(f => f.AmountEur - f.FeeEur)))
            .OrderBy(b => b.Account, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Rechnet ohne zu speichern (z. B. für die Einzelaufstellung); <paramref name="throughYearEnd"/> schneidet spätere Jahre ab.</summary>
    public async Task<ComputedRun> ComputeAsync(TaxRunRequest request, CancellationToken cancellationToken, bool throughYearEnd = false)
    {
        var transactions = await store.GetTransactionsAsync(cancellationToken);
        if (request.AccountIds is not null) transactions = transactions.Where(t => request.Includes(t.AccountId)).ToList();
        // Für Berichte: nur Buchungen bis zum Jahresende (Berlin); der Bestand entspricht dann dem 31.12., spätere Befunde zählen nicht.
        if (throughYearEnd) transactions = transactions.Where(t => KryptoSteuer.TaxEngine.Time.BerlinTime.YearOf(t.TimestampUtc) <= request.Year).ToList();
        var assets = await store.GetAssetsAsync(cancellationToken);
        var priceRows = await store.GetPricesAsync(cancellationToken);

        var prices = new InMemoryPriceBook();
        foreach (var p in priceRows) prices.Add(p.AssetId, p.TimestampUtc, p.EurPrice, p.Source);
        var book = new RecordingPriceBook(prices);

        var decisionRows = await store.GetDecisionsAsync(cancellationToken);
        var decisions = new EngineDecisions(
            decisionRows.Where(d => d is { Kind: ReviewDecisionKind.TransferToOwnAccount, TargetAccountId: not null }).ToDictionary(d => d.TransactionId, d => d.TargetAccountId!.Value),
            decisionRows.Where(d => d.Kind == ReviewDecisionKind.Acknowledged).Select(d => d.TransactionId).ToHashSet());
        var input = TaxEngineInput.Create(transactions, assets, book, request.ToSettings()) with { Decisions = decisions };
        var result = TaxCalculator.Calculate(input);
        var summary = YearlyAggregator.Aggregate(input, result, request.ToYearInputs());
        var counts = new TaxRunCounts(result.Lots.Count, result.Disposals.Count, result.Incomes.Count, result.Futures.Count,
            result.Transfers.Count, OpenPoints.Count(result.Findings), transactions.Count);
        return new ComputedRun(input, result, summary, counts, HashOf(transactions, assets, priceRows, decisionRows, request, input))
        {
            PriceUses = book.Uses,
            DecisionNotes = decisionRows.Where(d => !string.IsNullOrWhiteSpace(d.Note)).GroupBy(d => d.TransactionId)
                .ToDictionary(g => g.Key, g => g.OrderBy(d => d.CreatedAtUtc).Last().Note!),
        };
    }

    public sealed record ComputedRun(TaxEngineInput Input, TaxEngineResult Result, YearSummary Summary, TaxRunCounts Counts, string InputHash)
    {
        /// <summary>Alle Kurse, die die Berechnung verwendet hat (Kursnachweis).</summary>
        public IReadOnlyList<PriceUse> PriceUses { get; init; } = [];

        /// <summary>Begründungen der Entscheidungen im Prüfschritt je Buchung.</summary>
        public IReadOnlyDictionary<Guid, string> DecisionNotes { get; init; } = new Dictionary<Guid, string>();
    }

    private sealed record ParametersEnvelope(TaxRunRequest Request);

    private static TaxRunResult Build(
        Guid id, int year, DateTimeOffset createdAt, string ruleSet, ComputedRun c, IReadOnlyList<TaxRunDiffEntry>? diff, bool unchanged,
        IReadOnlyList<AccountBreakdown> byAccount, IReadOnlyDictionary<Guid, string> names) =>
        new(id, year, createdAt, ruleSet, c.InputHash, unchanged, c.Counts, c.Summary, c.Result.Findings, diff, IsDraft: c.Result.Findings.Count > 0, byAccount,
            NonCryptoSummary.Build(year, c.Input.Transactions, c.Input.Assets, names));

    private static string RuleSetLabel(TaxEngineInput input) =>
        $"{input.Law.Id}@{input.Law.Version}" + (input.Settings.ApplyReform2027 ? $"+{input.Reform.Id}@{input.Reform.Version}" : string.Empty);

    // ---- Hash der Eingabedaten ----

    /// <summary>SHA-256 über alle Eingaben: Buchungen, Assets, Kurse, Einstellungen und Regelsatz. Gleiche Eingabe ergibt gleichen Hash.</summary>
    private static string HashOf(
        IReadOnlyList<Transaction> transactions, IReadOnlyList<Asset> assets, IReadOnlyList<Price> prices, IReadOnlyList<ReviewDecision> decisions, TaxRunRequest request, TaxEngineInput input)
    {
        var sb = new StringBuilder();
        foreach (var t in transactions.OrderBy(t => t.TimestampUtc).ThenBy(t => t.ExternalId, StringComparer.Ordinal).ThenBy(t => t.Id))
        {
            sb.Append("tx|").Append(t.Id).Append('|').Append(t.Type).Append('|').Append(t.TimestampUtc.UtcTicks).Append('|').Append(t.AccountId)
              .Append('|').Append(t.Status).Append('|').Append(t.ExternalId).Append('|');
            foreach (var l in t.Legs.OrderBy(l => l.Id))
                sb.Append(l.AssetId).Append(':').Append(l.Direction).Append(':').Append(l.Amount.ToString(CultureInfo.InvariantCulture)).Append(l.IsFee ? "F" : "L").Append(';');
            sb.Append('\n');
        }

        foreach (var a in assets.OrderBy(a => a.Id)) sb.Append("asset|").Append(a.Id).Append('|').Append(a.Symbol).Append('|').Append(a.Class).Append('\n');
        foreach (var p in prices.OrderBy(p => p.AssetId).ThenBy(p => p.TimestampUtc).ThenBy(p => p.Source, StringComparer.Ordinal))
            sb.Append("price|").Append(p.AssetId).Append('|').Append(p.TimestampUtc.UtcTicks).Append('|').Append(p.EurPrice.ToString(CultureInfo.InvariantCulture)).Append('|').Append(p.Source).Append('\n');
        foreach (var d in decisions.OrderBy(d => d.TransactionId))
            sb.Append("decision|").Append(d.TransactionId).Append('|').Append(d.Kind).Append('|').Append(d.TargetAccountId).Append('\n');
        sb.Append("request|").Append(JsonSerializer.Serialize(request, Json)).Append('\n');
        sb.Append("rules|").Append(RuleSetLabel(input));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
    }

    // ---- Diff zur letzten Berechnung ----

    private static IReadOnlyList<TaxRunDiffEntry> Diff(string beforeJson, string afterJson)
    {
        var before = Flatten(JsonNode.Parse(beforeJson)?["summary"]);
        var after = Flatten(JsonNode.Parse(afterJson)?["summary"]);
        var entries = new List<TaxRunDiffEntry>();
        foreach (var key in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
        {
            before.TryGetValue(key, out var b);
            after.TryGetValue(key, out var a);
            if (!SameValue(b, a)) entries.Add(new TaxRunDiffEntry(key, b, a));
        }

        return entries;
    }

    private static bool SameValue(string? a, string? b) =>
        a == b || (decimal.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                   && decimal.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && x == y);

    private static Dictionary<string, string> Flatten(JsonNode? node)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        void Walk(JsonNode? n, string path)
        {
            switch (n)
            {
                case JsonObject o:
                    foreach (var (k, v) in o) Walk(v, path.Length == 0 ? k : path + "." + k);
                    break;
                case JsonArray arr:
                    for (var i = 0; i < arr.Count; i++) Walk(arr[i], $"{path}[{i}]");
                    break;
                case JsonValue v:
                    map[path] = v.ToString();
                    break;
            }
        }

        Walk(node, string.Empty);
        return map;
    }
}
