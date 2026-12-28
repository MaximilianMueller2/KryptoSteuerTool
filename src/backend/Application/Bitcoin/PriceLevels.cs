namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Kurs, an dem in den letzten vier Jahren mehrere Hochs oder Tiefs lagen.</summary>
public sealed record PriceLevel(double Price, int Turns);

/// <summary>
/// Unterstützungen und Widerstände aus früheren Wendepunkten. Sie formen nur den Verlauf der Pfeile und verändern keine Chance:
/// In der Rückrechnung drehte der Kurs dort kaum häufiger als an zufälligen Kursen (<c>docs/12-prognose.md</c>).
/// </summary>
public static class PriceLevels
{
    private const int LookBack = 4 * 365, MinTurns = 2;

    /// <summary>So nah liegen zwei Wendepunkte beieinander, dass sie als derselbe Kurs gelten, auf logarithmischer Skala.</summary>
    public static double Width(double swing) => Math.Log(1 + swing) / 5;

    public static IReadOnlyList<PriceLevel> Find(IReadOnlyList<double> closes, double swing)
    {
        var turns = ZigZag.Find(closes, swing).Where(p => p.Index > closes.Count - LookBack).Select(p => Math.Log(p.Price)).Order().ToList();
        var result = new List<PriceLevel>();
        for (var i = 0; i < turns.Count;)
        {
            var near = turns.Skip(i).TakeWhile(t => t - turns[i] <= 2 * Width(swing)).ToArray();
            if (near.Length >= MinTurns) result.Add(new(PriceOutlook.Rounded(Math.Exp(near.Average())), near.Length));
            i += near.Length;
        }

        return result;
    }
}
