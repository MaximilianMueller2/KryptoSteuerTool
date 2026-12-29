using System.Globalization;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Market;

/// <summary>Größenklassen der Bitcoin-Adressen, von den größten zu den kleinsten.</summary>
public static class HolderClasses
{
    private const int Days = 30;

    /// <param name="Source">Namen der Klassen bei Bitview.</param>
    public sealed record Range(decimal From, decimal? To, string[] Source);

    public static readonly IReadOnlyList<Range> All =
    [
        new(10_000, null, ["10k_to_100k_btc", "over_100k_btc"]), new(1_000, 10_000, ["1k_to_10k_btc"]), new(100, 1_000, ["100_to_1k_btc"]), new(10, 100, ["10_to_100_btc"]),
        new(1, 10, ["1_to_10_btc"]), new(0.1m, 1, ["10m_to_100m_sats"]), new(0.01m, 0.1m, ["1m_to_10m_sats"]),
    ];

    /// <summary>Name der Reihe mit der Zahl der Adressen, z. B. <c>btc-addr-10000</c>.</summary>
    public static string Count(decimal from) => "btc-addr-" + from.ToString(CultureInfo.InvariantCulture);

    /// <summary>Name der Reihe mit dem Bestand dieser Adressen.</summary>
    public static string Supply(decimal from) => "btc-held-" + from.ToString(CultureInfo.InvariantCulture);

    /// <summary>Stand heute und vor 30 Tagen; leer, solange Daten fehlen.</summary>
    public static IReadOnlyList<HolderClass> Build(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        if (Values(series, MarketIds.Addresses) is not { } all) return [];
        var result = new List<HolderClass>();
        foreach (var c in All)
        {
            if (Values(series, Count(c.From)) is not { } count || Values(series, Supply(c.From)) is not { } supply) return [];
            result.Add(new(c.From, c.To, (int)count.Now, (int)count.Before, supply.Now, supply.Before));
        }

        result.Add(new(0, All[^1].From, (int)all.Now - result.Sum(c => c.Addresses), (int)all.Before - result.Sum(c => c.AddressesBefore), null, null));
        return result;
    }

    private static (decimal Now, decimal Before)? Values(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, string id)
    {
        if (!series.TryGetValue(id, out var points) || points.Count == 0) return null;
        var before = points.LastOrDefault(p => p.Day <= points[^1].Day.AddDays(-Days));
        return before == default ? null : (points[^1].Value, before.Value);
    }
}
