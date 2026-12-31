using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Engine;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Reports;

/// <summary>Port: Daten für den Bericht, die nicht aus der Steuer-Engine kommen.</summary>
public interface IReportStore
{
    Task<IReadOnlyList<AuditLogEntry>> GetAuditAsync(CancellationToken cancellationToken);

    /// <summary>Importläufe ohne Dateiinhalt.</summary>
    Task<IReadOnlyList<ImportRunSummary>> GetImportRunsAsync(CancellationToken cancellationToken);

    /// <summary>Festgeschriebene Originaldateien (CSV-Exporte, API-Abrufe) der Konten, unverändert.</summary>
    Task<IReadOnlyList<ImportFile>> GetImportFilesAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);
}

public sealed record ImportFile(Guid AccountId, string Source, string FileName, string FileHash, DateTimeOffset? CommittedAtUtc, byte[] Content);

public sealed record ImportRunSummary(
    Guid Id, Guid AccountId, string Source, string FileName, string FileHash, ImportRunStatus Status,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? CommittedAtUtc, string ReportJson);

/// <summary>Stellt den Jahresbericht zusammen (P25). Berechnung nur bis zum Jahresende, damit der Bestand dem 31.12. entspricht.</summary>
public sealed class ReportService(TaxRunService taxRuns, IReportStore store, IAccountRepository accounts, TimeProvider clock)
{
    private static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Jahresbericht über alle Konten oder, mit <paramref name="accountId"/>, der Nachweis eines einzelnen Kontos (Börse, Broker, Wallet).
    /// Freigrenzen und Verlustvortrag gelten für die Summe aller Konten; der Kontonachweis zeigt den Beitrag des Kontos.
    /// </summary>
    /// <exception cref="KeyNotFoundException">Das Konto gibt es nicht.</exception>
    public async Task<TaxReportData> BuildAsync(TaxRunRequest request, string? taxpayerName, CancellationToken cancellationToken, Guid? accountId = null)
    {
        var computed = await taxRuns.ComputeAsync(request, cancellationToken, throughYearEnd: true);
        var year = request.Year;
        var assets = computed.Input.Assets;
        var accountList = await accounts.ListAsync(cancellationToken);
        var accountNames = accountList.ToDictionary(a => a.Id, a => a.Name);
        string Acc(Guid id) => accountNames.GetValueOrDefault(id, id.ToString("N")[..8]);
        string Sym(Guid id) => assets.TryGetValue(id, out var a) ? a.Symbol : id.ToString("N")[..8];

        ReportScope? scope = null;
        if (accountId is { } scopeId)
        {
            var account = accountList.FirstOrDefault(a => a.Id == scopeId) ?? throw new KeyNotFoundException("Konto nicht gefunden.");
            scope = new ReportScope(account.Id, account.Name, account.Platform, account.Country, account.Type.ToString(), account.Identifier);
        }

        bool InScope(Guid account) => request.Includes(account) && (scope is null || account == scope.AccountId);
        var result = computed.Result with
        {
            Disposals = computed.Result.Disposals.Where(d => InScope(d.AccountId)).ToList(),
            Incomes = computed.Result.Incomes.Where(i => InScope(i.AccountId)).ToList(),
            Futures = computed.Result.Futures.Where(f => InScope(f.AccountId)).ToList(),
            Lots = computed.Result.Lots.Where(l => InScope(l.AccountId)).ToList(),
        };

        var disposals = DisposalReport.Build(year, result, assets, accountNames);
        var taxableRows = disposals.Rows.Where(r => r.Taxable).ToList();
        var s23 = computed.Summary.Section23;
        var so23 = new AnlageSo23(
            taxableRows.Sum(r => r.ProceedsEur), taxableRows.Sum(r => r.CostEur), taxableRows.Sum(r => r.FeeEur), taxableRows.Sum(r => r.GainEur),
            s23.FreigrenzeEur, s23.BelowFreigrenze, R(s23.TaxableEur),
            R(s23.OtherPrivateSalesEur), R(s23.LossCarryInEur), R(s23.LossUsedEur), R(s23.LossCarryOutEur),
            taxableRows.Sum(r => r.AcquisitionFeeEur));

        var incomes = result.Incomes.Where(i => i.TaxYear == year)
            .OrderBy(i => i.TimestampUtc).ThenBy(i => i.TransactionExternalId, StringComparer.Ordinal)
            .Select(i => new IncomeRow(BerlinTime.DateOf(i.TimestampUtc), Sym(i.AssetId), Acc(i.AccountId), i.Quantity, R(i.ValueEur), ReportLabels.Income(i.Kind),
                i.PriceSource, i.CountsAsIncome, i.TransactionExternalId ?? i.TransactionId.ToString("N")[..8]))
            .ToList();
        var counted = incomes.Where(i => i.CountsAsIncome).Sum(i => i.ValueEur);
        var s22 = computed.Summary.Section22;
        var so22 = new AnlageSo22(counted, R(s22.ExpensesEur), counted - R(s22.ExpensesEur), s22.FreigrenzeEur, s22.BelowFreigrenze, R(s22.TaxableEur));

        var holdings = result.Lots.Where(l => l.RemainingQuantity > 0)
            .OrderBy(l => Acc(l.AccountId), StringComparer.Ordinal).ThenBy(l => Sym(l.AssetId), StringComparer.Ordinal).ThenBy(l => l.AcquiredAtUtc)
            .Select(l => new HoldingRow(Acc(l.AccountId), Sym(l.AssetId), l.AcquiredBerlinDate, l.RemainingQuantity, R(l.RemainingCostEur), ReportLabels.Regime(l.Regime), l.TaxFreeFrom))
            .ToList();

        // Korrekturen gehören zur Gesamtmeldung; der Kontonachweis verweist darauf.
        // Bei mehreren Steuerprofilen zählen nur Korrekturen an Buchungen der eigenen Konten.
        var ownTransactions = computed.Input.Transactions.Select(t => t.Id).ToHashSet();
        var audit = scope is not null ? [] : (await store.GetAuditAsync(cancellationToken))
            .Where(a => request.AccountIds is null || BelongsTo(a, ownTransactions, request.Includes))
            .OrderBy(a => a.TimestampUtc)
            .Select(a => new AuditRow(a.TimestampUtc, ReportLabels.AuditEntity(a.EntityType), a.Reason, a.AfterJson))
            .ToList();

        var scopedTx = computed.Input.Transactions.Where(t => InScope(t.AccountId)).ToList();
        var periods = scopedTx.GroupBy(t => (t.AccountId, t.Source))
            .ToDictionary(g => g.Key, g => (From: g.Min(t => t.TimestampUtc), To: g.Max(t => t.TimestampUtc)));
        var sources = (await store.GetImportRunsAsync(cancellationToken))
            .Where(r => r.Status == ImportRunStatus.Committed && InScope(r.AccountId))
            .OrderBy(r => r.CommittedAtUtc)
            .Select(r => new SourceRow(r.Source, r.FileName, r.FileHash, r.Status.ToString(), r.CommittedAtUtc,
                periods.TryGetValue((r.AccountId, r.Source), out var p) ? p.From : null, periods.TryGetValue((r.AccountId, r.Source), out var q) ? q.To : null))
            .ToList();

        var futuresYear = result.Futures.Where(f => f.TaxYear == year).OrderBy(f => f.TimestampUtc).ToList();
        var futuresMonths = futuresYear
            .GroupBy(f => (Account: Acc(f.AccountId), Month: BerlinTime.DateOf(f.TimestampUtc).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture)))
            .OrderBy(g => g.Key.Account, StringComparer.Ordinal).ThenBy(g => g.Key.Month, StringComparer.Ordinal)
            .Select(g =>
            {
                var m = YearlyAggregator.SummarizeFutures(year, g);
                return new FuturesMonthRow(g.Key.Account, g.Key.Month, m.Records, R(m.RealizedGainsEur + m.RealizedLossesEur), R(m.FundingNetEur),
                    R(m.TradingFeesEur), R(m.LiquidationEur), R(m.NetEur));
            })
            .ToList();
        var futuresRecords = futuresYear
            .Select(f => new FuturesRow(f.TimestampUtc, Acc(f.AccountId), Sym(f.AssetId), ReportLabels.Futures(f.Kind), f.AmountInAsset, R(f.AmountEur), R(f.FeeEur), f.PriceSource,
                f.TransactionExternalId ?? f.TransactionId.ToString("N")[..8]))
            .ToList();

        // Aufschlüsselung je Konto (nur im Gesamtbericht): alle Konten mit Verkäufen, Einkünften, Futures oder Bestand im Jahr.
        IReadOnlyList<AccountSummaryRow>? accountRows = null;
        if (scope is null)
        {
            var futuresByAccount = futuresYear.GroupBy(f => f.AccountId).ToDictionary(g => g.Key, g => YearlyAggregator.SummarizeFutures(year, g));
            var ids = result.Disposals.Where(d => d.TaxYear == year).Select(d => d.AccountId)
                .Concat(result.Incomes.Where(i => i.TaxYear == year).Select(i => i.AccountId))
                .Concat(futuresYear.Select(f => f.AccountId))
                .Concat(result.Lots.Where(l => l.RemainingQuantity > 0).Select(l => l.AccountId))
                .Distinct();
            accountRows = ids.Select(id =>
                {
                    var name = Acc(id);
                    var rows = disposals.Rows.Where(r => r.Account == name).ToList();
                    var taxable = rows.Where(r => r.Taxable).ToList();
                    var fut = futuresByAccount.GetValueOrDefault(id);
                    return new AccountSummaryRow(id, name, accountList.FirstOrDefault(a => a.Id == id)?.Platform ?? "", rows.Count,
                        taxable.Sum(r => r.ProceedsEur), taxable.Sum(r => r.CostEur), taxable.Sum(r => r.AcquisitionFeeEur), taxable.Sum(r => r.FeeEur),
                        taxable.Sum(r => r.GainEur), rows.Where(r => !r.Taxable).Sum(r => r.GainEur),
                        incomes.Where(i => i.Account == name && i.CountsAsIncome).Sum(i => i.ValueEur),
                        fut is null ? 0m : R(fut.NetEur), fut?.Records ?? 0);
                })
                .OrderBy(r => r.Account, StringComparer.Ordinal)
                .ToList();
        }

        var priceSources = result.Disposals.Select(d => d.PriceSource).Concat(result.Incomes.Select(i => i.PriceSource))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var allFindings = computed.Result.Findings;
        var messages = allFindings.Where(f => scope is null || f.AccountId is null || f.AccountId == scope.AccountId).ToLookup(f => OpenPoints.IsHint(f.Kind), f => f.Message);
        var findings = messages[false].ToList();

        // Status (Entwurf/final) gilt für die ganze Meldung, auch im Kontonachweis.
        var cover = new ReportCover(
            string.IsNullOrWhiteSpace(taxpayerName) ? null : taxpayerName.Trim(), year, clock.GetUtcNow(), $"{computed.Input.Law.Id}@{computed.Input.Law.Version}",
            request.Method.ToString(), request.ApplyReform2027, priceSources, OpenPoints.Count(allFindings) > 0, OpenPoints.Count(allFindings), computed.InputHash);

        var futuresSummary = scope is null ? computed.Summary.Futures : YearlyAggregator.SummarizeFutures(year, result.Futures);
        var txById = computed.Input.Transactions.ToDictionary(t => t.Id);
        var arrivals = computed.Input.Arrivals.ToDictionary(t => t.Id);

        // Kontenverzeichnis: alle Konten mit Buchungen bis zum Jahresende.
        var directory = scopedTx.GroupBy(t => t.AccountId)
            .Select(g =>
            {
                var account = accountList.FirstOrDefault(a => a.Id == g.Key);
                return new AccountDirectoryRow(g.Key, Acc(g.Key), account?.Platform ?? "", account?.Country, account is null ? "" : ReportLabels.AccountType(account.Type),
                    account?.Identifier, BerlinTime.DateOf(g.Min(t => t.TimestampUtc)), BerlinTime.DateOf(g.Max(t => t.TimestampUtc)),
                    g.Count(t => BerlinTime.YearOf(t.TimestampUtc) == year),
                    string.Join(", ", g.Select(t => t.Source).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)));
            })
            .OrderBy(r => r.Account, StringComparer.Ordinal)
            .ToList();

        // Eingänge aus Entscheidungen im Prüfschritt (eigenes Zielkonto ohne importierten Eingang) und solche, die erst nach Silvester ankamen, zählen im Zielkonto als Einzahlung.
        var decidedInflows = computed.Result.Transfers
            .Where(t => !txById.ContainsKey(t.InTransactionId) && InScope(t.ToAccountId) && txById.ContainsKey(t.OutTransactionId))
            .Select(t => (t.ToAccountId, t.AssetId, t.InQuantity, txById[t.OutTransactionId].TimestampUtc))
            .ToList();
        // Angaben zu einem ungeklärten Rest zählen nur, soweit die Berechnung sie gebraucht hat.
        var openings = computed.Input.Openings.Where(o => o.Origin != OpeningOrigin.Unexplained).Select(o => (o.AccountId, o.AssetId, o.Quantity, o.HeldAtUtc, o.Origin))
            .Concat(computed.Result.Openings.Where(o => o.Origin == OpeningOrigin.Unexplained).Select(o => (o.AccountId, o.AssetId, o.Quantity, o.HeldAtUtc, o.Origin)))
            .Where(o => InScope(o.AccountId)).ToList();
        var movements = Movements(year, scopedTx, decidedInflows, openings, assets, result.Lots, Acc, Sym);

        var transfers = computed.Result.Transfers
            .Where(t => InScope(t.FromAccountId) || InScope(t.ToAccountId))
            .Select(t => (Transfer: t, Out: txById.GetValueOrDefault(t.OutTransactionId), In: txById.GetValueOrDefault(t.InTransactionId)))
            .Where(x => x.Out is not null && BerlinTime.YearOf(x.Out.TimestampUtc) == year)
            .OrderBy(x => x.Out!.TimestampUtc)
            .Select(x => new TransferRow(x.Out!.TimestampUtc, Sym(x.Transfer.AssetId), Acc(x.Transfer.FromAccountId), Acc(x.Transfer.ToAccountId),
                x.Transfer.OutQuantity, x.Transfer.InQuantity, x.Transfer.NetworkFeeQuantity,
                arrivals.TryGetValue(x.Transfer.InTransactionId, out var late)
                    ? $"automatisch zugeordnet (Konfidenz {x.Transfer.Confidence:P0}), angekommen am {BerlinTime.DateOf(late.TimestampUtc):dd.MM.yyyy}"
                    : x.In is null
                    ? "Entscheidung im Prüfschritt (Eingang nicht importiert)" +
                      (computed.DecisionNotes.TryGetValue(x.Transfer.OutTransactionId, out var note) ? $": {note}" : "")
                    : $"automatisch zugeordnet (Konfidenz {x.Transfer.Confidence:P0})",
                x.Out.ExternalId ?? x.Out.Id.ToString("N")[..8], (late ?? x.In)?.ExternalId ?? (late ?? x.In)?.Id.ToString("N")[..8] ?? "–"))
            .ToList();

        // Kursnachweis nur im Gesamtbericht (Kurse sind kontounabhängig).
        var prices = scope is not null ? [] : computed.PriceUses
            .Where(u => BerlinTime.YearOf(u.UsedForUtc) == year)
            .GroupBy(u => (u.AssetId, u.QuotedAtUtc, u.EurPrice, u.Source))
            .Select(g => new PriceRow(Sym(g.Key.AssetId), g.Key.QuotedAtUtc, g.Key.EurPrice, g.Key.Source, g.Count(), g.Min(u => u.UsedForUtc), g.Max(u => u.UsedForUtc)))
            .OrderBy(p => p.Asset, StringComparer.Ordinal).ThenBy(p => p.QuotedAtUtc).ThenBy(p => p.Source, StringComparer.Ordinal)
            .ToList();

        var openingRows = computed.Result.Openings.Where(o => InScope(o.AccountId))
            .OrderBy(o => Acc(o.AccountId), StringComparer.Ordinal).ThenBy(o => Sym(o.AssetId), StringComparer.Ordinal)
            .Select(o => new OpeningRow(Acc(o.AccountId), Sym(o.AssetId), o.Quantity, BerlinTime.DateOf(o.HeldAtUtc), BerlinTime.DateOf(o.AcquiredAtUtc), R(o.CostEur),
                ReportLabels.Opening(o, OpeningBalances.IsAutomatic(assets[o.AssetId]))))
            .ToList();

        var procedure = ProcedureDocumentation.Build(year, computed.Input, s23.FreigrenzeEur, computed.Summary.Section22.FreigrenzeEur);

        var reported = year < ReportedTotals.FirstYear ? [] : ReportedOf(year, scopedTx, computed.Input, accountList);
        var special = SpecialEvents.Build(year, scopedTx, assets, Acc, computed.Input.Settings.Airdrops == TaxEngine.Rules.AirdropTreatment.WithConsideration);

        return new TaxReportData(cover, so23, so22, futuresSummary, disposals, incomes, holdings, audit, sources, findings,
            scope, accountRows, futuresMonths, futuresRecords, directory, movements, transfers, prices, procedure,
            Tax.NonCryptoSummary.Build(year, scopedTx, assets, accountNames), openingRows, reported, special, messages[true].ToList());
    }

    /// <summary>Summen eines Jahres je Börse und Coin zum Vergleich mit dem, was die Anbieter melden (KStTG).</summary>
    public async Task<IReadOnlyList<ReportedRow>> ReportedAsync(TaxRunRequest request, CancellationToken cancellationToken)
    {
        if (request.Year < ReportedTotals.FirstYear) return [];
        var computed = await taxRuns.ComputeAsync(request, cancellationToken, throughYearEnd: true);
        return ReportedOf(request.Year, computed.Input.Transactions, computed.Input, await accounts.ListAsync(cancellationToken));
    }

    private static IReadOnlyList<ReportedRow> ReportedOf(int year, IReadOnlyList<Transaction> transactions, TaxEngineInput input, IReadOnlyList<Account> accounts) =>
        ReportedTotals.Build(year, transactions, input.Assets, input.Prices is TaxEngine.Pricing.RecordingPriceBook r ? r.Unrecorded : input.Prices, accounts);

    /// <summary>Betrifft ein Eintrag des Audit-Logs Buchungen oder Konten dieses Berichts? Die IDs stehen im protokollierten Stand davor oder danach.</summary>
    private static bool BelongsTo(AuditLogEntry entry, HashSet<Guid> transactions, Func<Guid, bool> includesAccount)
    {
        if (transactions.Contains(entry.EntityId)) return true;
        if ((entry.AfterJson ?? entry.BeforeJson) is not { } json) return false;
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Guid? Id(string name) =>
            doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object && doc.RootElement.TryGetProperty(name, out var e) && e.TryGetGuid(out var id) ? id : null;
        return (Id("transactionId") is { } tx && transactions.Contains(tx)) || (Id("accountId") is { } account && includesAccount(account));
    }

    private static readonly HashSet<TransactionType> Acquisitions = [TransactionType.Buy, TransactionType.Sell, TransactionType.Trade];
    private static readonly HashSet<TransactionType> Inflows =
    [
        TransactionType.Staking, TransactionType.Lending, TransactionType.Airdrop, TransactionType.Mining, TransactionType.Bonus,
        TransactionType.Interest, TransactionType.Dividend, TransactionType.GiftIn,
    ];
    private static readonly HashSet<TransactionType> FuturesTypes = [TransactionType.FuturesPnL, TransactionType.FundingFee, TransactionType.Liquidation];

    /// <summary>Mengenfortschreibung je Konto und Coin aus den Buchungen (ohne Fiat und Wertpapiere); ignorierte und ungeklärte Buchungen zählen nicht.</summary>
    private static List<MovementRow> Movements(
        int year, IReadOnlyList<Transaction> transactions, IReadOnlyList<(Guid Account, Guid Asset, decimal Quantity, DateTimeOffset At)> decidedInflows,
        IReadOnlyList<(Guid AccountId, Guid AssetId, decimal Quantity, DateTimeOffset HeldAtUtc, OpeningOrigin Origin)> openings,
        IReadOnlyDictionary<Guid, Asset> assets, IReadOnlyList<LotRecord> lots, Func<Guid, string> acc, Func<Guid, string> sym)
    {
        const decimal Dust = 0.00000001m;
        var rows = new Dictionary<(Guid Account, Guid Asset), decimal[]>();
        var futuresAccounts = new HashSet<(Guid, Guid)>();
        foreach (var tx in transactions.Where(t => t.Status != TransactionStatus.Ignored && t.Type != TransactionType.Unknown))
        {
            var before = BerlinTime.YearOf(tx.TimestampUtc) < year;
            foreach (var leg in tx.Legs)
            {
                if (!assets.TryGetValue(leg.AssetId, out var asset) || asset.Class is not (AssetClass.Crypto or AssetClass.Stablecoin)) continue;
                var key = (tx.AccountId, leg.AssetId);
                if (!rows.TryGetValue(key, out var r)) rows[key] = r = new decimal[8];
                var signed = leg.Direction == LegDirection.In ? leg.Amount : -leg.Amount;
                if (FuturesTypes.Contains(tx.Type)) futuresAccounts.Add(key);
                if (before) { r[0] += signed; continue; }
                var slot = (leg.IsFee, leg.Direction, tx.Type) switch
                {
                    (true, _, _) => 6,
                    (_, _, var t) when FuturesTypes.Contains(t) => 7,
                    (_, LegDirection.In, var t) when Acquisitions.Contains(t) => 1,
                    (_, LegDirection.In, var t) when Inflows.Contains(t) => 2,
                    (_, LegDirection.In, _) => 3,
                    (_, LegDirection.Out, var t) when Acquisitions.Contains(t) || t == TransactionType.Spend => 4,
                    (_, LegDirection.Out, TransactionType.Fee or TransactionType.Tax) => 6,
                    _ => 5,
                };
                r[slot] += slot == 7 ? signed : Math.Abs(signed);
            }
        }

        // Anfangsbestände lagen schon vor der ersten Buchung auf dem Konto; spätere Zugänge ohne Beleg zählen im Jahr, in dem sie auftauchen.
        foreach (var o in openings)
        {
            if (!rows.TryGetValue((o.AccountId, o.AssetId), out var r)) rows[(o.AccountId, o.AssetId)] = r = new decimal[8];
            if (o.Quantity < 0 && BerlinTime.YearOf(o.HeldAtUtc) >= year) r[5] -= o.Quantity;
            else r[o.Origin == OpeningOrigin.BeforeExport || BerlinTime.YearOf(o.HeldAtUtc) < year ? 0 : 3] += o.Quantity;
        }

        foreach (var (account, assetId, quantity, at) in decidedInflows)
        {
            if (!assets.TryGetValue(assetId, out var asset) || asset.Class is not (AssetClass.Crypto or AssetClass.Stablecoin)) continue;
            if (!rows.TryGetValue((account, assetId), out var r)) rows[(account, assetId)] = r = new decimal[8];
            r[BerlinTime.YearOf(at) < year ? 0 : 3] += quantity;
        }

        return rows
            .Select(kv =>
            {
                var r = kv.Value;
                var closing = r[0] + r[1] + r[2] + r[3] - r[4] - r[5] - r[6] + r[7];
                var calculated = lots.Where(l => l.AccountId == kv.Key.Account && l.AssetId == kv.Key.Asset).Sum(l => l.RemainingQuantity);
                string? note = null;
                if (Math.Abs(closing - calculated) > Dust)
                    note = futuresAccounts.Contains(kv.Key) ? "Abweichung zum Bestand laut Berechnung: Futures nahmen mehr Coins vom Konto, als laut den Daten da waren, siehe Hinweise." : "Abweichung zum Bestand laut Berechnung – siehe offene Befunde (z. B. Ein- oder Auszahlung ohne Gegenstück).";
                return new MovementRow(acc(kv.Key.Account), sym(kv.Key.Asset), r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[7], closing, calculated, note);
            })
            .Where(m => new[] { m.Opening, m.Bought, m.Inflows, m.Deposits, m.Sold, m.Withdrawals, m.Fees, m.Futures, m.Closing }.Any(v => v != 0))
            .OrderBy(m => m.Account, StringComparer.Ordinal).ThenBy(m => m.Asset, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Originaldateien der Konten im Kontenverzeichnis (für das Unterlagenpaket).</summary>
    public Task<IReadOnlyList<ImportFile>> ImportFilesAsync(TaxReportData report, CancellationToken cancellationToken) =>
        store.GetImportFilesAsync(report.DirectoryRows.Select(r => r.AccountId).ToList(), cancellationToken);

    /// <summary>Konten, für die es im Jahr einen Kontonachweis gibt (Verkäufe, Einkünfte, Futures oder Bestand zum 31.12.).</summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> AccountsWithActivityAsync(TaxRunRequest request, CancellationToken cancellationToken) =>
        (await BuildAsync(request, null, cancellationToken)).AccountRows.Select(a => (a.AccountId, a.Account)).ToList();
}
