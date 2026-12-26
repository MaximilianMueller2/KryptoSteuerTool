using System.Text.Json;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Prices;
using KryptoSteuer.Application.Reports;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Overview;

public sealed record ImportView(
    Guid Id, string Source, string FileName, Guid AccountId, string Account, string Status, DateTimeOffset CreatedAtUtc, int? New);

public sealed record AccountStats(
    Guid Id, string Name, string Platform, AccountType Type, int Transactions, IReadOnlyList<int> Years, int Imports, DateTimeOffset? LastImportAtUtc,
    string? Identifier = null);

/// <summary>Stand der vier Schritte für die Startseite: Daten, Kurse, Prüfen, Steuerreport.</summary>
public sealed record OverviewView(
    int Accounts,
    int Transactions,
    IReadOnlyList<int> Years,
    IReadOnlyList<ImportView> Imports,
    int Prices,
    DateTimeOffset? EcbRatesUntil,
    int OpenFindings,
    int MissingPrices,
    IReadOnlyDictionary<string, int> FindingsByKind,
    IReadOnlyList<AccountStats> AccountStats);

public sealed class OverviewService(ITaxDataStore taxData, IReportStore reportStore, IAccountRepository accounts, TaxRunService taxRuns, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<OverviewView> GetAsync(CancellationToken cancellationToken)
    {
        var accountList = await accounts.ListAsync(cancellationToken);
        var names = accountList.ToDictionary(a => a.Id, a => a.Name);
        var transactions = await taxData.GetTransactionsAsync(cancellationToken);
        var prices = await taxData.GetPricesAsync(cancellationToken);

        var years = transactions.Where(t => t.Status != TransactionStatus.Ignored)
            .Select(t => BerlinTime.YearOf(t.TimestampUtc)).Distinct().Order().ToList();

        var runs = await reportStore.GetImportRunsAsync(cancellationToken);
        var stats = accountList.Select(a =>
        {
            var own = transactions.Where(t => t.AccountId == a.Id && t.Status != TransactionStatus.Ignored).ToList();
            var ownRuns = runs.Where(r => r.AccountId == a.Id && r.Status == ImportRunStatus.Committed).ToList();
            return new AccountStats(a.Id, a.Name, a.Platform, a.Type, own.Count,
                own.Select(t => BerlinTime.YearOf(t.TimestampUtc)).Distinct().Order().ToList(),
                ownRuns.Count, ownRuns.Max(r => r.CommittedAtUtc), a.Identifier);
        }).ToList();

        var imports = runs
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(20)
            .Select(r => new ImportView(r.Id, r.Source, r.FileName, r.AccountId, names.GetValueOrDefault(r.AccountId, "?"),
                r.Status.ToString(), r.CreatedAtUtc, NewCount(r.ReportJson)))
            .ToList();

        IReadOnlyList<ReviewFinding> findings = [];
        if (transactions.Count > 0)
            findings = (await taxRuns.ComputeAsync(new TaxRunRequest { Year = clock.GetUtcNow().Year }, cancellationToken)).Result.Findings;

        var ecb = prices.Where(p => p.Source == PriceService.EcbSource).Select(p => (DateTimeOffset?)p.TimestampUtc).Max();

        return new OverviewView(
            accountList.Count, transactions.Count, years, imports, prices.Count, ecb,
            OpenPoints.Count(findings), findings.Count(f => f.Kind == FindingKind.MissingPrice),
            findings.GroupBy(f => f.Kind.ToString()).ToDictionary(g => g.Key, g => g.Count()),
            stats);
    }

    private static int? NewCount(string reportJson)
    {
        try
        {
            return JsonSerializer.Deserialize<ImportReport>(reportJson, Json)?.New;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
