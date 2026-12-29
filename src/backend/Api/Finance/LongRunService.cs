using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Finance;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Finance;

/// <summary>Grundlage für „Wie baue ich Vermögen auf?“. Liest nur gespeicherte Reihen und wartet nie auf eine fremde Quelle.</summary>
public sealed class LongRunService(IMarketSeriesStore series, WealthService wealth, PaymentSource source, TimeProvider clock)
{
    /// <summary>USA, Europa, Japan und die Welt.</summary>
    internal static readonly string[] Funds = [MarketIds.Fund("ivv"), MarketIds.Fund("iev"), MarketIds.Fund("ewj"), MarketIds.Fund("urth")];
    private static readonly string Inflation = StoryIds.Oecd(StoryIds.Prices, "deu");

    /// <returns><c>null</c>, solange die lange Geschichte fehlt.</returns>
    public async Task<GrowthView?> GetAsync(CancellationToken cancellationToken)
    {
        await series.PreloadAsync([.. Funds, Inflation, MarketIds.UsdPerEur], cancellationToken);
        var rates = await series.LoadAsync(MarketIds.UsdPerEur, cancellationToken);
        var funds = new List<IReadOnlyList<SeriesPoint>>();
        foreach (var fund in Funds) funds.Add(Euro.From(await series.LoadAsync(fund, cancellationToken), rates));
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        if (LongRun.Build(funds[0], funds[1], funds[2], funds[3], await series.LoadAsync(Inflation, cancellationToken), today) is not { } run) return null;
        var money = await wealth.GetAsync(cancellationToken);
        var (input, _) = await source.LoadAsync(cancellationToken);
        return new(run, money.Groups.FirstOrDefault(g => g.Class == WealthClass.Securities)?.ValueEur, LongRun.InvestedPerMonth(input.Transactions, input.Assets, today)) { Refreshing = money.Refreshing };
    }
}
