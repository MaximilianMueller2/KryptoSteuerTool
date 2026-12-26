namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Spannen je Tag ab heute (Index 0 = heutiger Kurs), in USD.</summary>
public sealed record OutlookBands(IReadOnlyList<double> P10, IReadOnlyList<double> P25, IReadOnlyList<double> P50, IReadOnlyList<double> P75, IReadOnlyList<double> P90);

/// <param name="UpShare">Anteil der Verläufe, die am Ende über dem heutigen Kurs liegen.</param>
/// <param name="RiseShare">Anteil mit mehr als 10 % Plus am Ende.</param>
/// <param name="FallShare">Anteil mit mehr als 10 % Minus am Ende.</param>
/// <param name="Inside80">Rückrechnung: So oft lag der Kurs früher tatsächlich im 80-%-Bereich.</param>
/// <param name="Inside50">Dasselbe für den 50-%-Bereich.</param>
/// <param name="Checks">Zahl der geprüften Tage in der Rückrechnung.</param>
public sealed record OutlookHorizon(int Days, double UpShare, double RiseShare, double FallShare, double Inside80, double Inside50, int Checks);

/// <param name="Reached">Anteil der Verläufe, die den Kurs bis zum Ende des jeweiligen Zeitraums mindestens einmal erreichen; Reihenfolge wie <see cref="PriceOutlook.Horizons"/>.</param>
public sealed record OutlookLevel(double Price, double Factor, IReadOnlyList<double> Reached);

public sealed record OutlookResult(DateOnly Day, double Price, OutlookBands Bands, IReadOnlyList<OutlookHorizon> Horizons, IReadOnlyList<OutlookLevel> Levels);

/// <summary>
/// Mögliche Kursverläufe aus der eigenen Schwankung von Bitcoin: Zufällig gezogene Blöcke aus den Tagesrenditen der letzten vier Jahre werden aneinandergereiht.
/// Die Blöcke erhalten ruhige und unruhige Phasen. Vom durchschnittlichen Anstieg wird nur die Hälfte fortgeschrieben, weil er mit der Größe des Markts abnahm.
/// Kein Merkmal des Markts fließt ein: In der Rückrechnung war ihr Zusammenhang mit dem Kurs meist nicht beständig oder beruhte auf zu wenigen Fällen.
/// </summary>
public static class PriceOutlook
{
    public static readonly IReadOnlyList<int> HorizonDays = [30, 90, 365];
    public const int Runs = 4000;

    /// <summary>Ab dieser Veränderung gilt der Kurs als gestiegen oder gefallen statt seitwärts.</summary>
    public const double Move = 0.1;

    private const int LookBack = 4 * 365;
    private const int Block = 20;
    private const double DriftShare = 0.5;
    private const int CheckRuns = 1000;
    private const int CheckEvery = 10;
    private static readonly double[] LevelFactors = [2, 1.5, 1.25, 0.75, 0.5];
    private static readonly DateOnly CheckFrom = new(2015, 1, 1);

    public static OutlookResult? Calculate(IReadOnlyList<double> closes, DateOnly start)
    {
        if (closes.Count <= LookBack) return null;
        var returns = new double[closes.Count - 1];
        for (var i = 0; i < returns.Length; i++) returns[i] = Math.Log(closes[i + 1] / closes[i]);
        // Fester Startwert: Derselbe Tag ergibt dieselbe Anzeige.
        var day = start.AddDays(closes.Count - 1);
        var random = new Random(day.DayNumber);
        var length = HorizonDays[^1];
        var price = closes[^1];

        var paths = new double[Runs][];
        var history = returns[^LookBack..];
        var drift = history.Average() * DriftShare;
        for (var run = 0; run < Runs; run++) paths[run] = Path(history, drift, length, random);

        var bands = Enumerable.Range(0, 5).Select(_ => new double[length + 1]).ToArray();
        double[] quantiles = [0.1, 0.25, 0.5, 0.75, 0.9];
        var column = new double[Runs];
        for (var d = 0; d <= length; d++)
        {
            for (var run = 0; run < Runs; run++) column[run] = d == 0 ? 0 : paths[run][d - 1];
            Array.Sort(column);
            for (var q = 0; q < quantiles.Length; q++) bands[q][d] = Rounded(price * Math.Exp(Quantile(column, quantiles[q])));
        }

        var levels = LevelFactors.Append(closes.Max() / price).Where(f => Math.Abs(f - 1) > 0.02).Distinct().OrderDescending().Select(f => new OutlookLevel(Rounded(price * f), f,
            [.. HorizonDays.Select(h => paths.Count(p => Touches(p, h, Math.Log(f))) / (double)Runs)])).ToArray();
        var horizons = HorizonDays.Select(h =>
        {
            var (inside80, inside50, checks) = Check(returns, closes, h, Math.Max(LookBack, CheckFrom.DayNumber - start.DayNumber), random);
            double Share(Func<double, bool> end) => paths.Count(p => end(p[h - 1])) / (double)Runs;
            return new OutlookHorizon(h, Share(v => v > 0), Share(v => v > Math.Log(1 + Move)), Share(v => v < Math.Log(1 - Move)), inside80, inside50, checks);
        }).ToArray();
        return new OutlookResult(day, price, new(bands[0], bands[1], bands[2], bands[3], bands[4]), horizons, levels);
    }

    /// <summary>Kumulierte logarithmische Rendite je Tag.</summary>
    private static double[] Path(double[] history, double drift, int length, Random random)
    {
        var mean = drift / DriftShare;
        var path = new double[length];
        double sum = 0;
        for (var d = 0; d < length;)
            for (int from = random.Next(history.Length - Block + 1), i = 0; i < Block && d < length; i++, d++) path[d] = sum += history[from + i] - mean + drift;
        return path;
    }

    private static bool Touches(double[] path, int days, double level)
    {
        for (var d = 0; d < days; d++) if (level > 0 ? path[d] >= level : path[d] <= level) return true;
        return false;
    }

    /// <summary>Wendet das Verfahren auf frühere Tage an, jeweils nur mit den Kursen, die damals bekannt waren.</summary>
    private static (double Inside80, double Inside50, int Checks) Check(double[] returns, IReadOnlyList<double> closes, int horizon, int from, Random random)
    {
        var sums = new double[returns.Length + 1];
        for (var i = 0; i < returns.Length; i++) sums[i + 1] = sums[i] + returns[i];
        int inside80 = 0, inside50 = 0, checks = 0;
        var ends = new double[CheckRuns];
        for (var t = from; t + horizon < closes.Count; t += CheckEvery)
        {
            // Rendite i führt von Tag i zu Tag i+1; am Tag t sind also die Renditen bis t-1 bekannt.
            var mean = (sums[t] - sums[t - LookBack]) / LookBack;
            for (var run = 0; run < CheckRuns; run++)
            {
                double sum = 0;
                for (var left = horizon; left > 0; left -= Block)
                {
                    var size = Math.Min(Block, left);
                    var at = t - LookBack + random.Next(LookBack - Block + 1);
                    sum += sums[at + size] - sums[at];
                }

                ends[run] = sum - mean * (1 - DriftShare) * horizon;
            }

            Array.Sort(ends);
            var actual = Math.Log(closes[t + horizon] / closes[t]);
            if (actual >= Quantile(ends, 0.1) && actual <= Quantile(ends, 0.9)) inside80++;
            if (actual >= Quantile(ends, 0.25) && actual <= Quantile(ends, 0.75)) inside50++;
            checks++;
        }

        return checks == 0 ? (0, 0, 0) : (inside80 / (double)checks, inside50 / (double)checks, checks);
    }

    private static double Quantile(double[] sorted, double q) => sorted[(int)Math.Round((sorted.Length - 1) * q)];

    private static double Rounded(double v) => Math.Round(v, v >= 1000 ? 0 : 2);
}
