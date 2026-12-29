namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Ein Einfluss auf den Kurs, etwa Bewertung oder Geldpolitik. Größere Werte sprechen nach üblicher Lesart für steigende Kurse; je Tag nur mit dem gerechnet, was damals bekannt war.
/// </summary>
/// <param name="Columns">Eine Reihe je Tag; mehrere nur, wenn ein Einfluss keine feste Richtung hat (Halving-Rhythmus).</param>
public sealed record Driver(string Id, IReadOnlyList<double[]> Columns);

/// <summary>Verschiebung (logarithmisch) und Streckung der Spannen je Stützstelle in <see cref="DriverModel.Knots"/>.</summary>
/// <param name="Pushes">Anteil jedes Einflusses an der Verschiebung, Reihenfolge wie <see cref="DriverModel.Drivers"/>.</param>
public sealed record Tilt(double[] Shift, double[] Scale, double[][] Pushes)
{
    public static readonly Tilt None = new([.. DriverModel.Knots.Select(_ => 0d)], [.. DriverModel.Knots.Select(_ => 1d)], []);

    public (double Shift, double Scale) At(int days) => (DriverModel.Between(Shift, days, 0), DriverModel.Between(Scale, days, 1));
    public double Push(int driver, int days) => DriverModel.Between(Pushes[driver], days, 0);
}

/// <summary>
/// Lernt aus der Vergangenheit, wie stark Einflüsse den Kurs nach 30 bis 730 Tagen verschoben. Gelernt wird je Tag nur aus Fällen, deren Ausgang damals schon feststand.
/// Zwei Bremsen halten Zufallstreffer klein: Jeder Einfluss darf nur in seiner üblichen Richtung wirken, und die Gewichte sind stark zur Null hin gedämpft (Ridge).
/// </summary>
public sealed class DriverModel
{
    public static readonly IReadOnlyList<int> Knots = [30, 90, 180, 365, 730];

    private const int LookBack = 4 * 365, MinVolatility = 365, Every = 3, MinCases = 150;
    private const double Ridge = 0.5, Limit = 3;

    private readonly double[][] _x;
    private readonly int[] _owner;
    private readonly double[] _volatility;
    private readonly int[] _rows;
    /// <summary>Je Stützstelle laufende Summen über die Fälle: 1, x, x·x, y, y·y, x·y. So kostet jeder frühere Tag nur eine kleine Gleichung.</summary>
    private readonly double[][][] _sums;

    /// <summary>Mehrere Rückrechnungen fragen dieselben Tage; jeder wird nur einmal gerechnet.</summary>
    private readonly Tilt?[] _tilts;

    public IReadOnlyList<Driver> Drivers { get; }

    /// <param name="logs">Logarithmierte Tageskurse.</param>
    /// <param name="drivers">Einflüsse ohne heutigen Wert fallen weg.</param>
    public DriverModel(double[] logs, IReadOnlyList<Driver> drivers)
    {
        Drivers = [.. drivers.Where(d => d.Columns.All(c => c.Length == logs.Length && double.IsFinite(c[^1])))];
        // Der erste Einfluss bestimmt, ab wann gelernt wird. Beginnt ein anderer später, gilt er davor als unauffällig; das dämpft sein Gewicht, statt frühere Jahre zu verlieren.
        _x = [.. Drivers.SelectMany((d, i) => d.Columns.Select(c => i == 0 ? c : [.. c.Select(v => double.IsFinite(v) ? v : 0)]))];
        _owner = [.. Drivers.SelectMany((d, i) => d.Columns.Select(_ => i))];
        _volatility = Volatility(logs);
        _rows = [.. Enumerable.Range(0, logs.Length).Where(t => t % Every == 0 && double.IsFinite(_volatility[t]) && _x.All(c => double.IsFinite(c[t])))];
        _sums = [.. Knots.Select(h => Sums(logs, h))];
        _tilts = new Tilt?[logs.Length];
    }

    private int Width => _x.Length;

    private double[][] Sums(double[] logs, int horizon)
    {
        var k = Width;
        var known = _rows.TakeWhile(t => t + horizon < logs.Length).ToArray();
        var sums = new double[known.Length + 1][];
        sums[0] = new double[k + k * k + 2 + k];
        for (var r = 0; r < known.Length; r++)
        {
            var t = known[r];
            var y = (logs[t + horizon] - logs[t]) / (_volatility[t] * Math.Sqrt(horizon));
            var s = sums[r + 1] = [.. sums[r]];
            for (var i = 0; i < k; i++)
            {
                s[i] += _x[i][t];
                for (var j = 0; j < k; j++) s[k + i * k + j] += _x[i][t] * _x[j][t];
                s[k + k * k + 2 + i] += _x[i][t] * y;
            }

            s[k + k * k] += y;
            s[k + k * k + 1] += y * y;
        }

        return sums;
    }

    /// <summary>Verschiebung aus Sicht des Tages <paramref name="now"/>; ohne genügend Fälle keine.</summary>
    public Tilt At(int now) => _tilts[now] ??= Calculate(now);

    private Tilt Calculate(int now)
    {
        if (Width == 0 || !double.IsFinite(_volatility[now]) || _x.Any(c => !double.IsFinite(c[now]))) return None();
        var (shift, scale, pushes) = (new double[Knots.Count], new double[Knots.Count], Drivers.Select(_ => new double[Knots.Count]).ToArray());
        for (var h = 0; h < Knots.Count; h++)
        {
            scale[h] = 1;
            var known = Array.BinarySearch(_rows, now - Knots[h]);
            var n = Math.Min(known >= 0 ? known + 1 : ~known, _sums[h].Length - 1);
            if (n < MinCases) continue;
            var (weights, mean, deviation, rest) = Fit(_sums[h][n], n);
            scale[h] = rest;
            var size = _volatility[now] * Math.Sqrt(Knots[h]);
            for (var i = 0; i < Width; i++)
            {
                var push = weights[i] * Math.Clamp((_x[i][now] - mean[i]) / deviation[i], -Limit, Limit) * size;
                pushes[_owner[i]][h] += push;
                shift[h] += push;
            }
        }

        return new(shift, scale, pushes);
    }

    private Tilt None() => Tilt.None with { Pushes = [.. Drivers.Select(_ => new double[Knots.Count])] };

    private (double[] Weights, double[] Mean, double[] Deviation, double Spread) Fit(double[] s, int n)
    {
        var k = Width;
        var (mean, deviation, pair, goal) = (new double[k], new double[k], new double[k * k], new double[k]);
        for (var i = 0; i < k; i++)
        {
            mean[i] = s[i] / n;
            deviation[i] = Math.Sqrt(Math.Max(s[k + i * k + i] / n - mean[i] * mean[i], 1e-12));
        }

        var (my, vy) = (s[k + k * k] / n, 0d);
        vy = Math.Max(s[k + k * k + 1] / n - my * my, 1e-12);
        for (var i = 0; i < k; i++)
        {
            goal[i] = (s[k + k * k + 2 + i] / n - mean[i] * my) / deviation[i];
            for (var j = 0; j < k; j++) pair[i * k + j] = (s[k + i * k + j] / n - mean[i] * mean[j]) / (deviation[i] * deviation[j]);
        }

        // Koordinatenabstieg; negative Gewichte hießen „wirkt entgegen der üblichen Lesart“ und werden auf 0 gesetzt.
        var weights = new double[k];
        for (var round = 0; round < 60; round++)
            for (var i = 0; i < k; i++)
                weights[i] = Math.Max(0, (goal[i] - Product(i, skip: i)) / (1 + Ridge));
        var (direct, mutual) = (0d, 0d);
        for (var i = 0; i < k; i++)
        {
            direct += weights[i] * goal[i];
            mutual += weights[i] * Product(i, skip: -1);
        }

        var left = vy - 2 * direct + mutual;
        return (weights, mean, deviation, Math.Sqrt(Math.Clamp(left / vy, 0, 1)));

        double Product(int i, int skip)
        {
            double sum = 0;
            for (var j = 0; j < k; j++) if (j != skip) sum += pair[i * k + j] * weights[j];
            return sum;
        }
    }

    private static double[] Volatility(double[] logs)
    {
        var result = new double[logs.Length];
        double sum = 0, squares = 0;
        for (var t = 0; t < logs.Length; t++)
        {
            var r = t == 0 ? 0 : logs[t] - logs[t - 1];
            (sum, squares) = (sum + r, squares + r * r);
            if (t >= LookBack)
            {
                var old = t == LookBack ? 0 : logs[t - LookBack] - logs[t - LookBack - 1];
                (sum, squares) = (sum - old, squares - old * old);
            }

            var n = Math.Min(t + 1, LookBack);
            result[t] = n < MinVolatility ? double.NaN : Math.Sqrt(Math.Max(squares / n - sum / n * (sum / n), 1e-10));
        }

        return result;
    }

    internal static double Between(double[] values, int days, double atStart)
    {
        var (day, value) = (0, atStart);
        for (var i = 0; i < Knots.Count; i++)
        {
            if (days <= Knots[i]) return value + (values[i] - value) * (days - day) / (Knots[i] - day);
            (day, value) = (Knots[i], values[i]);
        }

        return value;
    }
}
