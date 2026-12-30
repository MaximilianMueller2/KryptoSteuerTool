using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Merkt sich die lange Geschichte, bis sich eine ihrer Reihen ändert oder ein neuer Tag beginnt.</summary>
public sealed class LongRunCache
{
    internal (Func<bool> Current, DateOnly Day, LongRunView? Run)? Known { get; set; }
}

/// <summary>Grundlage für „Wie baue ich Vermögen auf?“. Liest nur gespeicherte Reihen und wartet nie auf eine fremde Quelle.</summary>
public sealed class LongRunService(IMarketSeriesStore series, WealthService wealth, TaxRunService tax, LongRunCache cache, TimeProvider clock)
{
    /// <summary>USA, Europa, Japan und die Welt.</summary>
    internal static readonly string[] Funds = [MarketIds.Fund("ivv"), MarketIds.Fund("iev"), MarketIds.Fund("ewj"), MarketIds.Fund("urth")];
    private static readonly string Inflation = StoryIds.Oecd(StoryIds.Prices, "deu");

    /// <returns><c>null</c>, solange die lange Geschichte fehlt.</returns>
    public async Task<GrowthView?> GetAsync(CancellationToken cancellationToken)
    {
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        if (await RunAsync(today, cancellationToken) is not { } run) return null;
        var money = await wealth.GetAsync(cancellationToken);
        // Nur Buchungen: Bankumsätze zu entschlüsseln wäre hier umsonst.
        var data = await tax.DataAsync(cancellationToken);
        return new(run, money.Groups.FirstOrDefault(g => g.Class == WealthClass.Securities)?.ValueEur, LongRun.InvestedPerMonth(data.Transactions, data.AssetsById, today)) { Refreshing = money.Refreshing };
    }

    private async Task<LongRunView?> RunAsync(DateOnly today, CancellationToken cancellationToken)
    {
        if (cache.Known is { } known && known.Day == today && known.Current()) return known.Run;
        string[] ids = [.. Funds, Inflation, MarketIds.UsdPerEur];
        await series.PreloadAsync(ids, cancellationToken);
        var rates = await series.LoadAsync(MarketIds.UsdPerEur, cancellationToken);
        var funds = new List<IReadOnlyList<SeriesPoint>>();
        foreach (var fund in Funds) funds.Add(Euro.From(await series.LoadAsync(fund, cancellationToken), rates));
        var run = LongRun.Build(funds[0], funds[1], funds[2], funds[3], await series.LoadAsync(Inflation, cancellationToken), today);
        cache.Known = (series.Unchanged(ids), today, run);
        return run;
    }
}
