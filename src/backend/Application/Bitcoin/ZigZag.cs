namespace KryptoSteuer.Application.Bitcoin;

/// <param name="Index">Tag des Hochs oder Tiefs.</param>
/// <param name="Known">Tag, an dem die Gegenbewegung groß genug war. Erst ab dann war der Wendepunkt erkennbar.</param>
public readonly record struct Pivot(int Index, double Price, bool IsTop, int Known);

/// <summary>Zerlegt einen Kursverlauf in Wendepunkte, zwischen denen jeweils mindestens eine Bewegung von <c>threshold</c> liegt.</summary>
public static class ZigZag
{
    public static IReadOnlyList<Pivot> Find(IReadOnlyList<double> closes, double threshold)
    {
        var result = new List<Pivot>();
        int high = 0, low = 0;
        bool? up = null;
        for (var i = 1; i < closes.Count; i++)
        {
            if (up != false && closes[i] > closes[high]) high = i;
            if (up != true && closes[i] < closes[low]) low = i;
            if (up != false && closes[i] * (1 + threshold) <= closes[high])
            {
                result.Add(new(high, closes[high], true, i));
                up = false;
                low = i;
            }
            else if (up != true && closes[i] >= closes[low] * (1 + threshold))
            {
                result.Add(new(low, closes[low], false, i));
                up = true;
                high = i;
            }
        }

        return result;
    }
}
