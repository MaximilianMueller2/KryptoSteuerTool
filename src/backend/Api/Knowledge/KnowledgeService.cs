using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Knowledge;
using KryptoSteuer.Application.Market;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Api.Knowledge;

/// <summary>Merkt sich die lange Geschichte, bis sich eine ihrer Reihen ändert oder ein neuer Monat beginnt.</summary>
public sealed class KnowledgeCache
{
    internal sealed record History(Func<bool> Current, DateOnly Month, KnowledgeView? View);

    internal History? Known { get; set; }
}

/// <summary>„Geldanlage verstehen“. Liest nur gespeicherte Marktreihen, wartet nie auf eine fremde Quelle und bekommt keine Daten des Nutzers.</summary>
public sealed class KnowledgeService(IMarketSeriesStore series, KnowledgeCache cache, TimeProvider clock)
{
    /// <summary>USA, Europa, Japan und die Welt.</summary>
    private static readonly string[] Funds = [MarketIds.Fund("ivv"), MarketIds.Fund("iev"), MarketIds.Fund("ewj"), MarketIds.Fund("urth")];
    private static readonly string LongRate = StoryIds.Oecd(StoryIds.LongRate, "deu"), ShortRate = StoryIds.Oecd(StoryIds.ShortRate, "deu"), GoldMonthly = FactorIds.WorldBank("gold");

    /// <returns><c>null</c>, solange die lange Geschichte fehlt.</returns>
    public async Task<KnowledgeView?> GetAsync(CancellationToken cancellationToken)
    {
        var today = BerlinTime.DateOf(clock.GetUtcNow());
        var month = new DateOnly(today.Year, today.Month, 1);
        if (cache.Known is { } known && known.Month == month && known.Current()) return known.View;
        string[] ids = [.. Funds, MarketIds.UsdPerEur, GermanPrices.Id, LongRate, ShortRate, GoldMonthly, MarketIds.GoldTrust];
        await series.PreloadAsync(ids, cancellationToken);
        var all = new Dictionary<string, IReadOnlyList<SeriesPoint>>();
        foreach (var id in ids) all[id] = await series.LoadAsync(id, cancellationToken);
        var rates = all[MarketIds.UsdPerEur];
        var funds = Funds.Select(f => Euro.From(all[f], rates)).ToList();
        var run = LongRun.Build(funds[0], funds[1], funds[2], funds[3], all[GermanPrices.Id], today);
        var mixes = Mixes.Measure(new(LongRun.Levels(funds[0], funds[1], funds[2], funds[3], today), all[LongRate], all[ShortRate], all[GoldMonthly], all[MarketIds.GoldTrust], rates));
        var view = run is null || mixes is null ? null : new KnowledgeView(run, mixes);
        cache.Known = new(series.Unchanged(ids), month, view);
        return view;
    }
}

/// <summary>Preisanstieg in Deutschland, wie ihn die OECD meldet.</summary>
public static class GermanPrices
{
    public static readonly string Id = StoryIds.Oecd(StoryIds.Prices, "deu");
    private const int Year = 12;

    /// <returns>Schnitt der letzten zwölf Monate in Prozent im Jahr; <c>null</c>, solange einer fehlt.</returns>
    public static async Task<double?> LastYearAsync(IMarketSeriesStore series, CancellationToken cancellationToken) =>
        (await series.LoadAsync(Id, cancellationToken)).TakeLast(Year).ToList() is { Count: Year } last ? last.Average(p => (double)p.Value) : null;
}
