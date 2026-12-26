namespace KryptoSteuer.Application.Charting;

/// <summary>Merkmale, an denen Böden und Hochs üblicherweise festgemacht werden. Für Hochs gelten sie gespiegelt.</summary>
public enum TurnSign { Stretched, Momentum, Volume, Rejection, Stalled, Level }

/// <param name="Low">Untere Grenze (logarithmisch).</param>
/// <param name="Signal">Kerze, ab der genug Merkmale zusammenkamen.</param>
/// <param name="Last">Letzte Kerze mit genug Merkmalen.</param>
/// <param name="Score">Höchste Zahl gleichzeitiger Merkmale.</param>
/// <param name="Confirmed">Kerze, die den Kurs aus der Zone heraus in die erwartete Richtung trug, bevor sie brach.</param>
/// <param name="Broken">Kerze, die klar unter dem Boden bzw. über dem Hoch schloss.</param>
public sealed record TurnZone(bool IsTop, int Signal, int Last, double Low, double High, int Score, int? Confirmed, int? Broken);

/// <param name="Signs">Merkmale, die gerade erfüllt sind.</param>
public sealed record TurnReading(bool IsTop, IReadOnlyList<TurnSign> Signs)
{
    public bool IsZone => Signs.Count >= TurnZones.Needed;
}

/// <summary>
/// Zonen, in denen sich ein Boden oder ein Hoch bilden kann. Kein einzelnes Merkmal ist verlässlich; eine Zone entsteht erst, wenn mindestens vier von sechs zugleich erfüllt sind.
/// </summary>
public static class TurnZones
{
    public const int Needed = 4;
    private const int Warmup = 110;

    /// <summary>So lange nach dem letzten Merkmal kann eine Zone noch bestätigt werden.</summary>
    private const int Patience = 20;
    /// <summary>Eine Zone gilt als gehalten, wenn sie so viele Kerzen lang nicht bricht.</summary>
    public const int Hold = 60;

    public static (IReadOnlyList<TurnZone> Zones, TurnReading Bottom, TurnReading Top) Find(Series s, IReadOnlyList<Swing> swings)
    {
        var strength = Strength(s);
        var volume = s.Candles.Select(c => c.Volume).ToArray();
        var (bottoms, bottom) = Side(false);
        var (tops, top) = Side(true);
        return ([.. bottoms.Concat(tops).OrderBy(z => z.Signal)], bottom, top);

        (List<TurnZone> Zones, TurnReading Now) Side(bool isTop)
        {
            var zones = new List<TurnZone>();
            TurnZone? open = null;
            var known = 0;
            IReadOnlyList<PriceLevel> levels = [];
            TurnReading now = new(isTop, []);
            for (var i = Warmup; i < s.Count; i++)
            {
                var before = known;
                while (known < swings.Count && swings[known].Known <= i) known++;
                if (known != before || i % 25 == 0) levels = Levels.At(s, swings, i);
                now = new(isTop, Signs(s, strength, volume, levels, i, isTop));

                // Entschieden wird Kerze für Kerze, damit eine Zone in der Rückrechnung nie mehr weiß als damals.
                if (open is not null)
                {
                    if (Breaks(s, open, i)) open = open with { Broken = i };
                    else if (isTop ? s.Close[i] < open.Low : s.Close[i] > open.High) open = open with { Confirmed = i };
                    if (open.Broken is not null || open.Confirmed is not null || i - open.Last > Patience)
                    {
                        zones.Add(open);
                        open = null;
                        continue;
                    }
                }

                if (!now.IsZone) continue;
                double low = isTop ? Body(i, false) : s.Lowest(i - 3, i), high = isTop ? s.Highest(i - 3, i) : Body(i, true);
                open = open is null
                    ? new(isTop, i, i, low, high, now.Signs.Count, null, null)
                    : open with { Last = i, Low = Math.Min(open.Low, low), High = Math.Max(open.High, high), Score = Math.Max(open.Score, now.Signs.Count) };
            }

            if (open is not null) zones.Add(open);
            for (var n = 0; n < zones.Count; n++)
                for (var i = zones[n].Last + 1; zones[n].Broken is null && i < s.Count && i <= zones[n].Last + Hold; i++)
                    if (Breaks(s, zones[n], i)) zones[n] = zones[n] with { Broken = i };
            return (zones, now);
        }

        // Rand der Zone zur Mitte hin: der äußerste Schluss der letzten vier Kerzen, ohne Dochte.
        double Body(int i, bool highest)
        {
            var edge = s.Close[i];
            for (var j = i - 3; j < i; j++) edge = highest ? Math.Max(edge, s.Close[j]) : Math.Min(edge, s.Close[j]);
            return edge;
        }
    }

    private static bool Breaks(Series s, TurnZone z, int i) => z.IsTop ? s.Close[i] > z.High + 0.25 * s.Atr[z.Last] : s.Close[i] < z.Low - 0.25 * s.Atr[z.Last];

    private static List<TurnSign> Signs(Series s, double[] strength, double[] volume, IReadOnlyList<PriceLevel> levels, int i, bool isTop)
    {
        var result = new List<TurnSign>();
        var sign = isTop ? -1 : 1;
        var atr = s.Atr[i];
        double low = s.Lowest(i - 99, i), high = s.Highest(i - 99, i), place = (s.Close[i] - low) / Math.Max(high - low, 1e-9);

        // Nahe am Rand der letzten 100 Kerzen, nach einer Bewegung von mehr als sechs durchschnittlichen Schwankungen.
        if ((isTop ? 1 - place : place) <= 0.25 && high - low >= 6 * atr) result.Add(TurnSign.Stretched);

        // RSI überverkauft bzw. überkauft, oder neuer Tiefpunkt bei schon nachlassendem Schwung (Divergenz).
        int recent = Extreme(i - 9, i), earlier = Extreme(i - 50, i - 10);
        var extreme = Enumerable.Range(i - 4, 5).Any(j => isTop ? strength[j] >= 70 : strength[j] <= 30);
        var divergence = sign * (s.Close[recent] - s.Close[earlier]) < 0 && sign * (strength[recent] - strength[earlier]) >= 4;
        if (extreme || divergence) result.Add(TurnSign.Momentum);

        double usual = 0;
        for (var j = i - 59; j <= i - 10; j++) usual += volume[j] / 50;
        for (var j = i - 7; j <= i; j++)
        {
            if (volume[j] < 2 * usual) continue;
            result.Add(TurnSign.Volume);
            break;
        }

        double against = 0, with = 0, ranges = 0;
        for (var j = i - 4; j <= i; j++)
        {
            double upper = s.High[j] - Math.Max(s.Open[j], s.Close[j]), lower = Math.Min(s.Open[j], s.Close[j]) - s.Low[j];
            (against, with, ranges) = (against + (isTop ? upper : lower), with + (isTop ? lower : upper), ranges + s.High[j] - s.Low[j]);
        }

        if (against >= 0.35 * ranges && against >= 1.3 * with) result.Add(TurnSign.Rejection);

        var stalled = isTop ? s.Highest(i - 4, i) < s.Highest(i - 24, i - 5) : s.Lowest(i - 4, i) > s.Lowest(i - 24, i - 5);
        if (stalled && (isTop ? 1 - place : place) <= 0.4) result.Add(TurnSign.Stalled);

        var edge = isTop ? s.Highest(i - 4, i) : s.Lowest(i - 4, i);
        if (levels.Any(l => l.Touches >= 3 && Math.Abs(l.Price - edge) <= 0.7 * atr)) result.Add(TurnSign.Level);
        return result;

        int Extreme(int from, int to)
        {
            var best = from;
            for (var j = from; j <= to; j++) if (sign * (s.Close[j] - s.Close[best]) < 0) best = j;
            return best;
        }
    }

    /// <summary>RSI über 14 Kerzen nach Wilder.</summary>
    internal static double[] Strength(Series s)
    {
        var result = new double[s.Count];
        double gain = 0, loss = 0;
        for (var i = 1; i < s.Count; i++)
        {
            var change = s.Candles[i].Close - s.Candles[i - 1].Close;
            var weight = 1d / Math.Min(i, 14);
            gain += (Math.Max(change, 0) - gain) * weight;
            loss += (Math.Max(-change, 0) - loss) * weight;
            result[i] = gain + loss <= 0 ? 50 : 100 * gain / (gain + loss);
        }

        return result;
    }
}
