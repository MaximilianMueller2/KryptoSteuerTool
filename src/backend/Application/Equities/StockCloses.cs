using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Equities;

/// <summary>Bereinigt Schlusskurse einer Aktie um Aktiensplits. Reine Funktion.</summary>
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
        var (clean, factor, last) = (closes.ToArray(), 1m, (DateOnly?)null);
        for (var i = clean.Length - 2; i >= 0; i--)
        {
            if (closes[i].Value > 0 && closes[i + 1].Value > 0)
            {
                var ratio = closes[i].Value / closes[i + 1].Value;
                var jump = Math.Max(ratio, 1 / ratio);
                var by = Ratios.MinBy(r => Math.Abs(jump / r - 1));
                if (Math.Abs(jump / by - 1) < Slack(by))
                {
                    factor *= ratio >= 1 ? by : 1 / by;
                    last ??= closes[i + 1].Day;
                }
                else if (jump > Broken) return (clean[(i + 1)..], last);
            }

            clean[i] = closes[i] with { Value = closes[i].Value / factor };
        }

        return (clean, last);
    }
}
