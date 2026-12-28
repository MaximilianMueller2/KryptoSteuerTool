namespace KryptoSteuer.Application.News;

/// <param name="Up">Anteil der Fälle, in denen der Kurs danach höher stand.</param>
/// <param name="Usual">Derselbe Anteil über alle Tage.</param>
public sealed record Aftermath(int Days, double Up, double Usual);

/// <param name="Percent">Veränderung in 24 Stunden.</param>
/// <param name="Usual">Übliche Schwankung eines Tages in Prozent (30 Tage).</param>
/// <param name="From">Ab dieser Veränderung, gemessen an der damals üblichen Schwankung, gilt ein früherer Tag als ähnlich.</param>
/// <param name="Cases">Zahl ähnlicher Tage; 0 bei einer gewöhnlichen Bewegung.</param>
public sealed record Reaction(string Symbol, double Percent, double Usual, double From, int Cases, IReadOnlyList<Aftermath> After);

/// <summary>Wie ging es früher weiter, wenn der Kurs an einem Tag ähnlich stark gestiegen oder gefallen war? Hilft einzuschätzen, ob sich eine schnelle Reaktion auf Nachrichten lohnte.</summary>
public static class MoveAftermath
{
    public static readonly IReadOnlyList<int> Horizons = [1, 7, 30];
    private const int Window = 30, MinCases = 30;

    /// <param name="closes">Tageskurse, ältester zuerst.</param>
    /// <param name="percent">Veränderung in den letzten 24 Stunden.</param>
    public static Reaction? Calculate(string symbol, IReadOnlyList<double> closes, double percent)
    {
        if (closes.Count < 400) return null;
        double[] logs = [.. closes.Select(c => Math.Log(c))];
        var usual = Spread(logs, logs.Length - 1);
        var size = Math.Log(1 + percent / 100) / usual;
        // Drei Stufen, damit je Stufe genug Fälle bleiben.
        var from = Math.Abs(size) switch { >= 2.5 => 2.5, >= 1.5 => 1.5, >= 1 => 1, _ => 0 };
        var upTo = from switch { 2.5 => double.MaxValue, 1.5 => 2.5, _ => 1.5 };
        var alike = from == 0 ? [] : Enumerable.Range(Window + 1, logs.Length - Window - 2).Where(t => (logs[t] - logs[t - 1]) / Spread(logs, t - 1) * Math.Sign(size) is var z && z >= from && z < upTo).ToArray();
        IReadOnlyList<Aftermath> after = alike.Length < MinCases ? [] : [.. Horizons.Select(h => new Aftermath(h, Share(alike, h), Share(Enumerable.Range(Window + 1, logs.Length - Window - 2), h)))];
        return new(symbol, percent, (Math.Exp(usual) - 1) * 100, from, alike.Length, after);

        double Share(IEnumerable<int> days, int h) => days.Where(t => t + h < logs.Length).Select(t => logs[t + h] > logs[t] ? 1d : 0).DefaultIfEmpty(0.5).Average();
    }

    /// <summary>Standardabweichung der Tagesveränderungen bis einschließlich <paramref name="end"/>.</summary>
    private static double Spread(double[] logs, int end)
    {
        double sum = 0, squares = 0;
        for (var i = end - Window + 1; i <= end; i++)
        {
            var r = logs[i] - logs[i - 1];
            (sum, squares) = (sum + r, squares + r * r);
        }

        return Math.Sqrt(Math.Max(squares / Window - sum / Window * (sum / Window), 1e-10));
    }
}
