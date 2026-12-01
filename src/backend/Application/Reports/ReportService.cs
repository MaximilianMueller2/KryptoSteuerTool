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
}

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
            scope = new ReportScope(account.Id, account.Name, account.Platform, account.Country, account.Type.ToString());
        }

        bool InScope(Guid account) => scope is null || account == scope.AccountId;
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
            .Select(i => new IncomeRow(BerlinTime.DateOf(i.TimestampUtc), Sym(i.AssetId), Acc(i.AccountId), i.Quantity, R(i.ValueEur), i.Kind.ToString(),
                i.PriceSource, i.CountsAsIncome, i.TransactionExternalId ?? i.TransactionId.ToString("N")[..8]))
            .ToList();
        var counted = incomes.Where(i => i.CountsAsIncome).Sum(i => i.ValueEur);
        var s22 = computed.Summary.Section22;
        var so22 = new AnlageSo22(counted, R(s22.ExpensesEur), counted - R(s22.ExpensesEur), s22.FreigrenzeEur, s22.BelowFreigrenze, R(s22.TaxableEur));

        var holdings = result.Lots.Where(l => l.RemainingQuantity > 0)
            .OrderBy(l => Acc(l.AccountId), StringComparer.Ordinal).ThenBy(l => Sym(l.AssetId), StringComparer.Ordinal).ThenBy(l => l.AcquiredAtUtc)
            .Select(l => new HoldingRow(Acc(l.AccountId), Sym(l.AssetId), l.AcquiredBerlinDate, l.RemainingQuantity, R(l.RemainingCostEur), l.Regime.ToString(), l.TaxFreeFrom))
            .ToList();

        // Korrekturen gehören zur Gesamtmeldung; der Kontonachweis verweist darauf.
        var audit = scope is not null ? [] : (await store.GetAuditAsync(cancellationToken))
            .OrderBy(a => a.TimestampUtc)
            .Select(a => new AuditRow(a.TimestampUtc, a.EntityType, a.Reason, a.AfterJson))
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
            .Select(f => new FuturesRow(f.TimestampUtc, Acc(f.AccountId), Sym(f.AssetId), f.Kind.ToString(), f.AmountInAsset, R(f.AmountEur), R(f.FeeEur), f.PriceSource,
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
        var findings = allFindings.Where(f => scope is null || f.AccountId is null || f.AccountId == scope.AccountId).Select(f => f.Message).ToList();

        // Status (Entwurf/final) gilt für die ganze Meldung, auch im Kontonachweis.
        var cover = new ReportCover(
            string.IsNullOrWhiteSpace(taxpayerName) ? null : taxpayerName.Trim(), year, clock.GetUtcNow(), $"{computed.Input.Law.Id}@{computed.Input.Law.Version}",
            request.Method.ToString(), request.ApplyReform2027, priceSources, allFindings.Count > 0, allFindings.Count, computed.InputHash);

        var futuresSummary = scope is null ? computed.Summary.Futures : YearlyAggregator.SummarizeFutures(year, result.Futures);
        return new TaxReportData(cover, so23, so22, futuresSummary, disposals, incomes, holdings, audit, sources, findings,
            scope, accountRows, futuresMonths, futuresRecords);
    }

    /// <summary>Konten, für die es im Jahr einen Kontonachweis gibt (Verkäufe, Einkünfte, Futures oder Bestand zum 31.12.).</summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> AccountsWithActivityAsync(TaxRunRequest request, CancellationToken cancellationToken) =>
        (await BuildAsync(request, null, cancellationToken)).AccountRows.Select(a => (a.AccountId, a.Account)).ToList();
}
