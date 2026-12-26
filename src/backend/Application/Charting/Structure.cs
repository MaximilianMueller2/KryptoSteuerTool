namespace KryptoSteuer.Application.Charting;

/// <param name="Price">Logarithmischer Kurs des Hochs oder Tiefs, mit Docht.</param>
/// <param name="Known">Kerze, an der die Gegenbewegung groß genug war. Erst ab dann war der Wendepunkt erkennbar.</param>
public readonly record struct Swing(int Index, double Price, bool IsTop, int Known);

public enum TrendState { Up, Down, Mixed }

/// <param name="Since">Kerze, ab der der Trend erkennbar war.</param>
/// <param name="BreakAt">Kurs (logarithmisch), dessen Bruch den Trend beendet; <c>null</c> ohne Trend.</param>
/// <param name="Broken">Der letzte Schluss liegt schon jenseits davon.</param>
public sealed record TrendReading(TrendState State, int Since, double? BreakAt, bool Broken);

/// <summary>Marktstruktur: Wendepunkte und ihre Folge aus höheren oder tieferen Hochs und Tiefs (HH, HL, LH, LL).</summary>
public static class Structure
{
    /// <summary>Wendepunkte, zwischen denen mindestens <paramref name="factor"/> durchschnittliche Schwankungen liegen.</summary>
    public static IReadOnlyList<Swing> Find(Series s, double factor)
    {
        var result = new List<Swing>();
        int high = 0, low = 0;
        bool? up = null;
        for (var i = 1; i < s.Count; i++)
        {
            var move = factor * s.Atr[i];
            if (up != false && s.High[i] > s.High[high]) high = i;
            if (up != true && s.Low[i] < s.Low[low]) low = i;
            if (up != false && high < i && s.High[high] - s.Low[i] >= move)
            {
                result.Add(new(high, s.High[high], true, i));
                (up, low) = (false, i);
            }
            else if (up != true && low < i && s.High[i] - s.Low[low] >= move)
            {
                result.Add(new(low, s.Low[low], false, i));
                (up, high) = (true, i);
            }
        }

        return result;
    }

    /// <summary>HH, LH, HL oder LL im Vergleich zum vorigen Hoch bzw. Tief; <c>null</c> für die beiden ersten.</summary>
    public static string? Label(IReadOnlyList<Swing> swings, int k) =>
        k < 2 ? null : (swings[k].IsTop, swings[k].Price > swings[k - 2].Price) switch { (true, true) => "HH", (true, false) => "LH", (false, true) => "HL", _ => "LL" };

    /// <summary>Aufwärts heißt: letztes Hoch und letztes Tief beide höher als die vorigen; abwärts umgekehrt.</summary>
    public static TrendReading Trend(Series s, IReadOnlyList<Swing> swings)
    {
        TrendState At(int k) => k < 3 ? TrendState.Mixed : (Label(swings, k - 1), Label(swings, k)) switch
        {
            ("HH", "HL") or ("HL", "HH") => TrendState.Up,
            ("LH", "LL") or ("LL", "LH") => TrendState.Down,
            _ => TrendState.Mixed,
        };

        var k = swings.Count - 1;
        var state = At(k);
        var first = k;
        while (first > 3 && At(first - 1) == state) first--;
        var since = k < 0 ? 0 : swings[Math.Max(0, first)].Known;
        if (state == TrendState.Mixed) return new(state, since, null, false);
        var up = state == TrendState.Up;
        var level = swings.Last(p => p.IsTop != up).Price;
        return new(state, since, level, up ? s.Close[^1] < level : s.Close[^1] > level);
    }
}

/// <param name="Price">Mittlerer logarithmischer Kurs der Wendepunkte.</param>
/// <param name="Touches">So viele Wendepunkte lagen dort.</param>
public sealed record PriceLevel(double Price, int Touches, int First, int Last);

/// <summary>Unterstützungen und Widerstände: Kurse, an denen mehrere Wendepunkte dicht beieinanderliegen.</summary>
public static class Levels
{
    private const int LookBack = 300;
    private const double Near = 0.6;

    /// <summary>Nur Wendepunkte, die bei Kerze <paramref name="at"/> schon erkennbar waren.</summary>
    public static IReadOnlyList<PriceLevel> At(Series s, IReadOnlyList<Swing> swings, int at)
    {
        var points = new List<Swing>();
        for (var k = swings.Count - 1; k >= 0 && swings[k].Index >= at - LookBack; k--)
            if (swings[k].Known <= at) points.Add(swings[k]);
        points.Sort((a, b) => a.Price.CompareTo(b.Price));
        var result = new List<PriceLevel>();
        for (var i = 0; i < points.Count;)
        {
            var j = i;
            double sum = 0;
            int first = int.MaxValue, last = 0;
            while (j < points.Count && points[j].Price - points[i].Price <= Near * s.Atr[at])
            {
                sum += points[j].Price;
                (first, last) = (Math.Min(first, points[j].Index), Math.Max(last, points[j].Index));
                j++;
            }

            if (j - i >= 2) result.Add(new(sum / (j - i), j - i, first, last));
            i = j;
        }

        return result;
    }
}
