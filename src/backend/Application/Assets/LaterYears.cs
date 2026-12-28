namespace KryptoSteuer.Application.Assets;

/// <summary>Was in den Jahren nach günstigen und teuren Zeiten kam. Bewertungen wirken über viele Jahre; das Zeugnis der Signale misst nur eines. Reine Funktion.</summary>
public static class LaterYears
{
    /// <summary>Lage und Preis eines Werts je Monat.</summary>
    /// <param name="Zones">0 günstig, 1 mittel, 2 teuer.</param>
    public sealed record Market(int?[] Zones, double?[] Prices);

    private static readonly string[] Keys = ["low", "middle", "high"];

    /// <param name="first">Jahr des ersten Monats der Reihen.</param>
    /// <param name="split">Erstes Jahr des zweiten Zeitraums; es zählt der Beginn.</param>
    /// <returns><c>null</c>, wenn ein Zeitraum leer bleibt.</returns>
    public static LaterReturns? Calculate(string indicator, int years, int first, int split, IReadOnlyList<Market> markets, int? now)
    {
        var cases = new List<(int Month, int Zone, double Gain)>();
        foreach (var market in markets)
            for (var t = 0; t + 1 + years * 12 < market.Prices.Length; t++)
                if (market.Zones[t] is { } zone && market.Prices[t + 1] is > 0 and var start && market.Prices[t + 1 + years * 12] is > 0 and var end) cases.Add((t, zone, Math.Log(end / start) / years));
        if (cases.Count == 0) return null;
        var middle = (split - first) * 12;
        LaterHalf?[] halves = [Half(cases.Where(c => c.Month < middle)), Half(cases.Where(c => c.Month >= middle))];
        return halves.Any(h => h is null) ? null : new(indicator, years, now is { } n ? Keys[n] : null, halves!);

        LaterHalf? Half(IEnumerable<(int Month, int Zone, double Gain)> all)
        {
            var part = all.ToArray();
            if (part.Length == 0) return null;
            var (separate, free) = (0, int.MinValue);
            foreach (var month in part.Select(c => c.Month).Distinct().Order())
                if (month >= free) (separate, free) = (separate + 1, month + years * 12);
            return new(first + part.Min(c => c.Month) / 12, first + part.Max(c => c.Month) / 12, separate, [.. Keys.Select((key, zone) =>
            {
                var group = part.Where(c => c.Zone == zone).ToArray();
                return new LaterGroup(key, group.Length, group.Length == 0 ? null : Math.Round((Math.Exp(group.Average(c => c.Gain)) - 1) * 100, 1));
            })]);
        }
    }
}
