using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Finance.Advice;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Merkt sich, was nur an Marktreihen hängt, bis sich eine davon ändert oder ein neuer Monat beginnt.</summary>
public sealed class AdviceCache
{
    internal sealed record History(Func<bool> Current, DateOnly Month, IReadOnlyList<(DateOnly Month, double Level)> World, MixesView? Mixes, IReadOnlyList<MarketNote> Markets, double? Inflation);

    internal History? Known { get; set; }
}

/// <summary>Der Finanzberater: lädt einmal, was der Finanzplan ohnehin kennt, und merkt sich die freiwilligen Angaben. Wartet nie auf eine fremde Quelle.</summary>
public sealed class AdviceService(FinanceService finance, PlanService plan, WealthService wealth, IFinanceStore store, IWealthStore days, IMarketSeriesStore series, AdviceCache cache, MarketOutlooks outlooks, TimeProvider clock)
{
    private static readonly string Inflation = StoryIds.Oecd(StoryIds.Prices, "deu"), LongRate = StoryIds.Oecd(StoryIds.LongRate, "deu"), ShortRate = StoryIds.Oecd(StoryIds.ShortRate, "deu"), GoldMonthly = FactorIds.WorldBank("gold");
    private const int InflationMonths = 12;

    /// <returns><c>null</c> ohne Bankumsätze: Ohne sie wäre jede Aussage geraten.</returns>
    public async Task<AdviceView?> GetAsync(CancellationToken cancellationToken)
    {
        var data = await finance.LoadAsync(cancellationToken);
        if (data.Spending is not { BankSince: not null } spending) return null;
        var money = await wealth.GetAsync(cancellationToken);
        var budget = (await plan.GetAsync(spending, money, cancellationToken))!;
        var notes = await store.ReadAsync<AdviceNotes>(FinanceDocuments.Advice, cancellationToken) ?? AdviceNotes.Empty;
        var (today, history) = (BerlinTime.DateOf(clock.GetUtcNow()), await HistoryAsync(cancellationToken));
        var (balance, protection, profile, allocation) = AllocationOf(data, spending, budget, money, notes, today);
        var investing = new InvestingView(profile, notes.Crypto, Conduct.Of(data.Input.Transactions, data.Input.Assets, history.World, notes.Risk, today), history.Mixes, allocation, Allocation.FormsOf(budget, profile.Level, today),
            [.. history.Markets.Select(m => m with { Year = YearOf(m.Kind) })]);
        var checkup = Checkup.Of(balance, budget, spending.Saving, protection, history.Inflation, profile.Level, allocation);
        // Ein lückenhafter Stand sähe aus wie ein Verlust.
        var worth = money.Refreshing || money.Problems.Count > 0 || money.Groups.Count == 0 ? null : new WorthDay(today, money.Groups.ToDictionary(g => g.Class, g => g.ValueEur));
        var reviews = Reviews.Of(spending, budget, spending.Saving, protection, checkup, profile.Level, allocation, worth, Reviews.Days(await days.SnapshotsAsync(cancellationToken)), notes, today);
        return new(checkup, balance, protection, investing, reviews) { Refreshing = money.Refreshing };
    }

    /// <summary>Nur Stufe und Aufteilung, aus schon Geladenem.</summary>
    public async Task<(MixLevel? Level, AllocationView? Allocation)> AllocationAsync(FinanceData data, SpendingView spending, BudgetView budget, WealthView money, CancellationToken cancellationToken)
    {
        var notes = await store.ReadAsync<AdviceNotes>(FinanceDocuments.Advice, cancellationToken) ?? AdviceNotes.Empty;
        var (_, _, profile, allocation) = AllocationOf(data, spending, budget, money, notes, BerlinTime.DateOf(clock.GetUtcNow()));
        return (profile.Level, allocation);
    }

    private static (BalanceView Balance, ProtectionView Protection, ProfileView Profile, AllocationView? Allocation) AllocationOf(FinanceData data, SpendingView spending, BudgetView budget, WealthView money, AdviceNotes notes, DateOnly today)
    {
        var balance = Balance.Of(money, id => data.Input.Assets.TryGetValue(id, out var asset) ? asset.Class : null);
        var protection = Protection.Of(spending, notes, Holdings.From(money).Debts);
        var profile = RiskProfile.Of(notes.Risk, notes.Level);
        return (balance, protection, profile, profile.Level is { } level ? Allocation.Of(balance, budget, protection.Debts, level, notes.Crypto, today) : null);
    }

    /// <summary>Prognosen entstehen unabhängig davon und werden deshalb jedes Mal frisch gelesen.</summary>
    private YearRange? YearOf(MoneyKind kind) => kind switch
    {
        MoneyKind.Stocks => outlooks.Of(AssetClass.Stocks, AssetCatalog.World.Id), MoneyKind.Gold => outlooks.Of(AssetClass.Commodities, "gold"), MoneyKind.Crypto => outlooks.Bitcoin(), _ => null,
    };

    private async Task<AdviceCache.History> HistoryAsync(CancellationToken cancellationToken)
    {
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        var month = new DateOnly(today.Year, today.Month, 1);
        if (cache.Known is { } known && known.Month == month && known.Current()) return known;
        string[] ids = [.. LongRunService.Funds, MarketIds.UsdPerEur, Inflation, LongRate, ShortRate, GoldMonthly, MarketIds.GoldTrust, MarketSeries.History, MarketSeries.Recent];
        await series.PreloadAsync(ids, cancellationToken);
        var all = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var id in ids) all[id] = await series.LoadAsync(id, cancellationToken);
        var rates = all[MarketIds.UsdPerEur];
        var funds = LongRunService.Funds.Select(f => Euro.From(all[f], rates)).ToList();
        var world = LongRun.Levels(funds[0], funds[1], funds[2], funds[3], today);
        double? RateOf(string id) => all[id].Count > 0 ? (double)all[id][^1].Value : null;
        var coins = all[MarketSeries.History];
        var prices = all[Inflation].TakeLast(InflationMonths).Select(p => (double)p.Value).ToList();
        return cache.Known = new(series.Unchanged(ids), month, world, Mixes.Measure(new(world, all[LongRate], all[ShortRate], all[GoldMonthly], all[MarketIds.GoldTrust], rates)),
        [
            .. new[]
            {
                RateOf(ShortRate) is { } cash ? new MarketNote(MoneyKind.Cash, null, null, null, null, cash) : null, RateOf(LongRate) is { } bonds ? new MarketNote(MoneyKind.Bonds, null, null, null, null, bonds) : null,
                MarketNotes.Of(MoneyKind.Stocks, funds[3], null), MarketNotes.Of(MoneyKind.Gold, Euro.From(all[MarketIds.GoldTrust], rates), null),
                MarketNotes.Of(MoneyKind.Crypto, [.. coins, .. all[MarketSeries.Recent].Where(p => coins.Count == 0 || p.Day > coins[^1].Day)], null),
            }.OfType<MarketNote>(),
        ], prices.Count == InflationMonths ? prices.Average() : null);
    }

    public Task SaveLifeAsync(LifeFacts? life, CancellationToken cancellationToken) => ChangeAsync(n => n with { Life = life }, cancellationToken);

    /// <summary>Ohne <paramref name="has"/> gilt wieder, was die Umsätze sagen.</summary>
    public Task SaveCoverAsync(CoverKind kind, bool? has, CancellationToken cancellationToken) => ChangeAsync(n =>
    {
        var covers = new Dictionary<CoverKind, bool>(n.Covers ?? new Dictionary<CoverKind, bool>());
        if (has is { } known) covers[kind] = known;
        else covers.Remove(kind);
        return n with { Covers = covers };
    }, cancellationToken);

    /// <summary>Neue Antworten zählen sofort: Eine früher selbst gewählte Stufe gilt dann nicht mehr.</summary>
    public Task SaveRiskAsync(RiskAnswers? answers, CancellationToken cancellationToken) => ChangeAsync(n => n with { Risk = answers, Level = null }, cancellationToken);

    /// <summary>Ohne <paramref name="level"/> gilt wieder die Stufe aus den Antworten.</summary>
    public Task SaveLevelAsync(MixLevel? level, CancellationToken cancellationToken) => ChangeAsync(n => n with { Level = level }, cancellationToken);

    public Task SaveCryptoAsync(decimal? share, CancellationToken cancellationToken) => ChangeAsync(n => n with { Crypto = share }, cancellationToken);

    /// <summary>Wer das Jahr durchgeht, hat auch Vierteljahr und Monat gesehen.</summary>
    /// <param name="done"><c>false</c> nimmt es für genau diesen Abschnitt zurück.</param>
    public Task SaveReviewAsync(ReviewSpan span, bool done, CancellationToken cancellationToken) => ChangeAsync(n =>
    {
        var reviewed = new Dictionary<ReviewSpan, DateOnly>(n.Reviewed ?? new Dictionary<ReviewSpan, DateOnly>());
        if (!done) reviewed.Remove(span);
        else foreach (var s in Enum.GetValues<ReviewSpan>().Where(s => s <= span)) reviewed[s] = BerlinTime.DateOf(clock.GetUtcNow());
        return n with { Reviewed = reviewed };
    }, cancellationToken);

    private Task ChangeAsync(Func<AdviceNotes, AdviceNotes> change, CancellationToken cancellationToken) => store.UpdateAsync<AdviceNotes>(FinanceDocuments.Advice, before => change(before ?? AdviceNotes.Empty), cancellationToken);
}
