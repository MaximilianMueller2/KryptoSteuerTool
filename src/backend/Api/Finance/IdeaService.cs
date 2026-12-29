using KryptoSteuer.Api.Exchanges;
using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Api.Finance;

/// <summary>Stellt zusammen, woraus <see cref="Ideas"/> Vorschläge findet, und merkt sich, welche der Nutzer umsetzt.</summary>
public sealed class IdeaService(FinanceService finance, WealthService wealth, ExchangeHub hub, IFinanceStore store, TimeProvider clock)
{
    public async Task<IdeasView> GetAsync(CancellationToken cancellationToken) => (await FindAsync(cancellationToken)).View;

    /// <summary>Dasselbe aus schon Geladenem.</summary>
    public async Task<IdeasView> GetAsync(FinanceData data, WealthView money, TaxRunService.ComputedRun computed, CancellationToken cancellationToken) => (await FindAsync(data, money, computed, cancellationToken)).View;

    private async Task<(IdeasView View, DateOnly Today)> FindAsync(CancellationToken cancellationToken)
    {
        var data = await finance.LoadAsync(cancellationToken);
        var (money, computed) = await wealth.WithTaxAsync(cancellationToken);
        return await FindAsync(data, money, computed, cancellationToken);
    }

    private async Task<(IdeasView View, DateOnly Today)> FindAsync(FinanceData data, WealthView money, TaxRunService.ComputedRun computed, CancellationToken cancellationToken)
    {
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        var decisions = await store.ReadAsync<FinanceDecisions>(FinanceDocuments.Decisions, cancellationToken);
        var accepted = decisions?.Accepted ?? new Dictionary<string, AcceptedIdea>();
        var (input, accounts, spending) = data;
        // Ein Jahr für die Vorschläge, für die Messung ab der ältesten Zusage.
        var (costs, complete) = await wealth.CostsAsync(input, accounts, accepted.Values.Select(a => a.On).Append(today.AddYears(-1)).Min(), cancellationToken);
        var section = computed.Summary.Section23;

        var last = accounts.Where(a => a.CheckedAtUtc is not null).Select(a => (a.Id, At: a.CheckedAtUtc!.Value))
            .Concat(input.Transactions.GroupBy(t => t.AccountId).Select(g => (Id: g.Key, At: g.Max(t => t.TimestampUtc))))
            .Concat((await hub.StatusAsync(cancellationToken)).Accounts.Where(c => c is { Bookings: true, Error: null, LastSyncAtUtc: not null }).Select(c => (Id: c.AccountId, At: c.LastSyncAtUtc!.Value)));
        var prices = money.Groups.SelectMany(g => g.Positions).Where(p => p is { AssetId: not null, PriceEur: not null, Basis: not WealthBasis.OpenFutures }).GroupBy(p => p.AssetId!.Value).ToDictionary(g => g.Key, g => g.First().PriceEur);
        var view = Ideas.Find(new IdeaInput(today)
        {
            Spending = spending, Costs = costs, Accounts = accounts.ToDictionary(a => a.Id, a => a.Name),
            KnownUntil = last.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => BerlinTime.DateOf(g.Max(l => l.At))),
            PrivateGain = section.TotalGainEur, PrivateLimit = section.FreigrenzeEur, Habits = (await store.ReadAsync<FinancePlan>(FinanceDocuments.Plan, cancellationToken))?.Habits ?? [], OpenPoints = computed.Counts.Findings > 0,
            Lots = [.. computed.Result.Lots.Where(l => l.RemainingQuantity > 0 && computed.Input.Assets[l.AssetId].Class is AssetClass.Crypto or AssetClass.Stablecoin).OrderBy(l => l.Sequence)
                .Select(l => new OpenLot(l.AccountId, l.AssetId, l.TaxFreeFrom, l.RemainingCostEur, l.RemainingQuantity * prices.GetValueOrDefault(l.AssetId)))],
            Dismissed = [.. decisions?.Dismissed.Keys ?? []], Accepted = accepted,
        });
        return (view with { Refreshing = money.Refreshing || !complete }, today);
    }

    /// <summary>Merkt sich die Kosten von heute als Ausgangspunkt oder nimmt die Zusage zurück.</summary>
    /// <returns>Was dagegen spricht, sonst <c>null</c>.</returns>
    public async Task<string?> AcceptAsync(string id, bool accepted, CancellationToken cancellationToken)
    {
        AcceptedIdea? idea = null;
        if (accepted)
        {
            var (view, today) = await FindAsync(cancellationToken);
            if (view.Accepted.Any(a => a.Id == id)) return null;
            if (view.Open.Concat(view.Hidden).FirstOrDefault(i => i.Id == id) is not { } found) return "Diesen Vorschlag gibt es nicht mehr.";
            idea = Ideas.Accept(found, today);
        }

        await store.UpdateAsync<FinanceDecisions>(FinanceDocuments.Decisions, before =>
        {
            var (dismissed, all) = (new Dictionary<string, DateOnly>(before?.Dismissed ?? new Dictionary<string, DateOnly>()), new Dictionary<string, AcceptedIdea>(before?.Accepted ?? new Dictionary<string, AcceptedIdea>()));
            if (idea is null) all.Remove(id);
            else { all.TryAdd(id, idea); dismissed.Remove(id); }
            return new(dismissed, all);
        }, cancellationToken);
        return null;
    }
}
