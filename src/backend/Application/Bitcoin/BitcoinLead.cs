using System.Collections.Concurrent;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Bitcoin als Leitkurs für andere Coins: Ihre Verläufe folgen der Bitcoin-Prognose samt Zyklus, so stark wie der Coin in den vier Jahren davor mitging, dazu kommt seine eigene Schwankung.
/// Einen eigenen Trend bekommt der Coin nicht; der frühere setzte sich im Rückblick nicht fort.
/// </summary>
public sealed class BitcoinLead
{
    private const int LookBack = 4 * 365, Week = 7;

    /// <summary>Ungekürzt lagen 91 bis 95 % der früheren Kurse im 80-%-Bereich.</summary>
    private const double Width = 0.8;
    private const int WidthFrom = 30;

    private readonly double[] _closes;
    private readonly double[] _logs;
    private readonly DateOnly _start;
    private readonly DriverModel _tilts;
    private readonly ConcurrentDictionary<(int Day, int Runs, int Length), Lazy<float[][]?>> _paths = new();

    /// <param name="drivers">Einflüsse auf Bitcoin, auch der Stand zwischen zwei Halvings.</param>
    public BitcoinLead(double[] closes, DateOnly start, IReadOnlyList<Driver> drivers)
    {
        (_closes, _start, _logs) = (closes, start, [.. closes.Select(c => Math.Log(c))]);
        _tilts = new(_logs, drivers);
    }

    /// <summary>Verläufe von Bitcoin aus Sicht eines Tages; die heutigen bleiben für die übrigen Coins liegen.</summary>
    private float[][]? Bitcoin(int day, int runs, int length)
    {
        float[][]? Calculate() => PriceOutlook.PathsAt(_closes, _logs, _tilts, _start, day, runs, length, cycles: true);
        return day == _closes.Length - 1 ? _paths.GetOrAdd((day, runs, length), _ => new(Calculate)).Value : Calculate();
    }

    /// <summary>Verläufe des Coins und wie stark er Bitcoin folgt; <c>null</c>, wenn für den Tag Kurse oder frühere Zyklen fehlen.</summary>
    /// <param name="logs">Logarithmierte Kurse des Coins.</param>
    public (float[][] Paths, double Beta, double[] Middle)? Follow(double[] logs, DateOnly start, int now, int runs, int length)
    {
        // Der Coin kann einen Tag weiter sein als Bitcoin.
        var shift = start.DayNumber - _start.DayNumber;
        var day = Math.Min(now + shift, _closes.Length - 1);
        if (now < LookBack || now + shift - day > 7 || day < LookBack || Bitcoin(day, runs, length) is not { } lead) return null;
        shift = day - now;
        var beta = Beta(logs, now, shift);
        var own = (logs[now] - logs[now - LookBack] - beta * (_logs[day] - _logs[day - LookBack])) / LookBack;
        var random = new Random(start.DayNumber + now);
        var paths = lead.Select(b =>
        {
            var path = new float[length];
            double sum = 0;
            for (var d = 0; d < length;)
                for (int from = PriceOutlook.BlockStart(now, random), i = 0; i < PriceOutlook.Block && d < length; i++, d++)
                {
                    sum += logs[from + i + 1] - logs[from + i] - beta * (_logs[from + i + 1 + shift] - _logs[from + i + shift]) - own;
                    path[d] = (float)(beta * b[d] + sum);
                }

            return path;
        }).ToArray();
        var middle = PriceOutlook.Squeeze(paths, d => 1 - (1 - Width) * Math.Min(1, d / (double)WidthFrom));
        return (paths, beta, middle);
    }

    /// <summary>Um wie viel der Coin sich bewegte, wenn Bitcoin sich um 1 bewegte; aus Wochen statt Tagen, weil Börsen den Tag verschieden abgrenzen.</summary>
    private double Beta(double[] logs, int now, int shift)
    {
        var pairs = Enumerable.Range(0, LookBack / Week).Select(w => now - w * Week).Select(t => (X: _logs[t + shift] - _logs[t + shift - Week], Y: logs[t] - logs[t - Week])).ToArray();
        var (x, y) = (pairs.Average(p => p.X), pairs.Average(p => p.Y));
        return pairs.Sum(p => (p.X - x) * (p.Y - y)) / pairs.Sum(p => (p.X - x) * (p.X - x));
    }
}
