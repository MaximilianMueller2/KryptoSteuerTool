using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Application.Equities;

/// <summary>Bereinigt Schlusskurse und Kerzen einer Aktie um Aktiensplits. Reine Funktion.</summary>
public static class StockCloses
{
    private static readonly decimal[] Ratios = [2, 3, 4, 5, 6, 8, 10, 15, 20, 25, 50];

    /// <summary>Bis 4:1 eng, weil ein Kurs an einem Tag auch wirklich so weit fallen kann; ab 5:1 weiter, weil der Kurs sich am Tag des Splits auch bewegt.</summary>
    private static decimal Slack(decimal ratio) => ratio < 5 ? 0.05m : 0.12m;

    /// <summary>Ein größerer Sprung ohne passenden Split heißt, dass die Reihe davor etwas anderes misst.</summary>
    private const decimal Broken = 5;

    /// <summary>Rechnet Aktiensplits heraus: Ein Tagessprung auf etwa ein Halb, ein Drittel oder ein Zehntel (oder das Vielfache) ist kein Kurssturz.</summary>
    /// <returns>Bereinigte Kurse und der Tag des letzten Splits.</returns>
    public static (IReadOnlyList<SeriesPoint> Closes, DateOnly? Split) Unsplit(IReadOnlyList<SeriesPoint> closes)
    {
        var (first, factors) = Factors(closes.Count, i => (closes[i].Value, closes[i + 1].Value));
        var split = Array.FindLastIndex(factors, f => f != 1);
        return ([.. closes.Skip(first).Select((c, i) => c with { Value = c.Value / factors[first + i] })], split < 0 ? null : closes[split + 1].Day);
    }

    /// <summary>Dasselbe für ganze Kerzen: Kurse durch das Verhältnis, Stückzahl mal das Verhältnis. Verglichen wird der Schluss mit der nächsten Eröffnung.</summary>
    public static IReadOnlyList<Candle> Unsplit(IReadOnlyList<Candle> candles)
    {
        var (first, factors) = Factors(candles.Count, i => ((decimal)candles[i].Close, (decimal)candles[i + 1].Open));
        return [.. candles.Skip(first).Select((c, i) =>
        {
            var f = (double)factors[first + i];
            return f == 1 ? c : new Candle(c.At, c.Open / f, c.High / f, c.Low / f, c.Close / f, c.Volume * f);
        })];
    }

    /// <param name="step">Kurs an einer Stelle und der nächste danach.</param>
    /// <returns>Erste brauchbare Stelle und das Verhältnis, durch das jeder Kurs zu teilen ist.</returns>
    private static (int First, decimal[] Factors) Factors(int count, Func<int, (decimal Before, decimal After)> step)
    {
        var (factors, factor) = (Enumerable.Repeat(1m, count).ToArray(), 1m);
        for (var i = count - 2; i >= 0; i--)
        {
            if (step(i) is { Before: > 0, After: > 0 } s)
            {
                var ratio = s.Before / s.After;
                var jump = Math.Max(ratio, 1 / ratio);
                var by = Ratios.MinBy(r => Math.Abs(jump / r - 1));
                if (Math.Abs(jump / by - 1) < Slack(by)) factor *= ratio >= 1 ? by : 1 / by;
                else if (jump > Broken) return (i + 1, factors);
            }

            factors[i] = factor;
        }

        return (0, factors);
    }
}
