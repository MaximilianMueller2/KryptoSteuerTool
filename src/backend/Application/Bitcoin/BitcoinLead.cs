using System.Collections.Concurrent;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>
/// Bitcoin als Leitkurs für andere Coins: Ihre Verläufe folgen der Bitcoin-Prognose samt Zyklus, so stark wie der Coin in den vier Jahren davor mitging, dazu kommt seine eigene Schwankung.
/// Einen eigenen Trend bekommt der Coin nicht; der frühere setzte sich im Rückblick nicht fort. Wohl aber zählt, in welcher Phase Bitcoin steckt: Korrigiert er im Bullenmarkt, verlieren die
/// meisten Coins Woche für Woche mehr, als ihr Gleichlauf erwarten lässt. Wie viel, lernt die App aus allen Coins zusammen, weil einer allein zu wenige solche Phasen erlebt hat.
/// </summary>
public sealed class BitcoinLead
{
    private const int LookBack = 4 * 365, Week = 7;

    /// <summary>Ungekürzt lagen 91 bis 95 % der früheren Kurse im 80-%-Bereich.</summary>
    private const double Width = 0.8;
    private const int WidthFrom = 30;

    /// <summary>Von der Wirkung der Phasen zählt die Hälfte: Voll angerechnet lag sie auf lange Sicht im Rückblick daneben.</summary>
    private const double PhaseShare = 0.5;

    /// <summary>Mindestens so viele Coins und Tage je Phase; einzelne Ausreißer zählen höchstens so viel.</summary>
    public const int MinPeers = 5;
    private const int MinPhaseDays = 200;
    private const double MaxDay = 0.2;

    private readonly double[] _closes;
    private readonly double[] _logs;
    private readonly DateOnly _start;
    private readonly DriverModel _tilts;
    private readonly IReadOnlyList<PeerSeries> _peers;
    private readonly PhaseTracker[] _phases;
    private readonly ConcurrentDictionary<(int Day, int Runs, int Length), Lazy<float[][]?>> _paths = new();
    private readonly ConcurrentDictionary<int, double[]> _pushes = new();
    private readonly ConcurrentDictionary<int, Lazy<(CycleView View, DateOnly Anchor)?>> _cycles = new();

    /// <param name="drivers">Einflüsse auf Bitcoin, auch der Stand zwischen zwei Halvings.</param>
    /// <param name="peers">Coins, aus denen die Wirkung der Phasen folgt.</param>
    public BitcoinLead(double[] closes, DateOnly start, IReadOnlyList<Driver> drivers, IReadOnlyList<PeerSeries>? peers = null)
    {
        (_closes, _start, _logs, _peers) = (closes, start, [.. closes.Select(c => Math.Log(c))], peers ?? []);
        _tilts = new(_logs, drivers);
        _phases = PhaseTracker.Along(_logs);
    }

    public IReadOnlyList<PhaseTracker> Phases => _phases;
    public IReadOnlyList<double> Logs => _logs;
    public DateOnly Start => _start;

    /// <summary>Verläufe des Coins samt den Bitcoin-Verläufen, denen sie folgen.</summary>
    /// <param name="Bitcoin">Gleiche Reihenfolge wie <paramref name="Paths"/>.</param>
    /// <param name="Middle">Mittlerer Verlauf.</param>
    /// <param name="Day">Bitcoins Tag, von dem aus gerechnet ist.</param>
    public sealed record Led(float[][] Paths, double Beta, double[] Middle, float[][] Bitcoin, int Day);

    /// <summary>Verläufe von Bitcoin aus Sicht eines Tages.</summary>
    /// <param name="keep">Für die übrigen Coins liegen lassen.</param>
    private float[][]? Bitcoin(int day, int runs, int length, bool keep)
    {
        float[][]? Calculate() => PriceOutlook.PathsAt(_closes, _logs, _tilts, _start, day, runs, length, cycles: true);
        return keep || day == _closes.Length - 1 ? _paths.GetOrAdd((day, runs, length), _ => new(Calculate)).Value : Calculate();
    }

    /// <summary>Zeiträume von Bitcoins Hoch und Tief aus Sicht eines Tages und sein letzter bestätigter Wendepunkt; <c>null</c> ohne frühere Zyklen.</summary>
    public (CycleView View, DateOnly Anchor)? Cycle(int day) => _cycles.GetOrAdd(day, _ => new(() =>
    {
        double[] known = [.. _closes.Take(day + 1)];
        if (CycleModel.Learn(known, _start) is not { } model) return ((CycleView, DateOnly)?)null;
        var random = new Random(_start.DayNumber + day);
        var extremes = BitcoinCycles.Extremes(known, _start);
        return (model.View([.. Enumerable.Range(0, 1000).Select(_ => model.Draw(PriceOutlook.Length, random))], new(0, 0, 0), extremes), (extremes[^1].Confirmed ? extremes[^1] : extremes[^2]).Day);
    })).Value;

    /// <summary>Verläufe des Coins und wie stark er Bitcoin folgt; <c>null</c>, wenn für den Tag Kurse oder frühere Zyklen fehlen.</summary>
    /// <param name="logs">Logarithmierte Kurse des Coins.</param>
    /// <param name="keep">Auch andere Coins fragen nach genau diesem Tag.</param>
    public Led? Follow(double[] logs, DateOnly start, int now, int runs, int length, bool keep = false)
    {
        // Der Coin kann einen Tag weiter sein als Bitcoin.
        var shift = start.DayNumber - _start.DayNumber;
        var day = Math.Min(now + shift, _closes.Length - 1);
        if (now < LookBack || now + shift - day > 7 || day < LookBack || Bitcoin(day, runs, length, keep) is not { } lead) return null;
        shift = day - now;
        var (beta, own) = Fit(logs, now, shift);
        var push = _pushes.GetOrAdd(day, Pushes);
        // Je Tag der vier Jahre und je Phase, wie weit sich der Coin über Bitcoin hinaus bewegte.
        var moves = new double[push.Length][];
        for (var p = 0; p < push.Length; p++)
        {
            moves[p] = new double[LookBack];
            for (var i = 0; i < LookBack; i++) moves[p][i] = Own(logs, now - LookBack + i, shift, beta, own) + push[p];
        }

        var random = new Random(start.DayNumber + now);
        var paths = lead.Select(b =>
        {
            var path = new float[length];
            var (phase, today) = (_phases[day], _logs[day]);
            double sum = 0;
            for (var d = 0; d < length;)
                for (int from = PriceOutlook.BlockStart(LookBack, random), i = 0; i < PriceOutlook.Block && d < length; i++, d++)
                {
                    sum += moves[(int)phase.Now][from + i];
                    path[d] = (float)(beta * b[d] + sum);
                    phase.Add(today + b[d]);
                }

            return path;
        }).ToArray();
        var calm = PriceOutlook.Calm(logs, now);
        var middle = PriceOutlook.Squeeze(paths, d => (1 - (1 - Width) * Math.Min(1, d / (double)WidthFrom)) * PriceOutlook.CalmAt(calm, d));
        return new(paths, beta, middle, lead, day);
    }

    /// <summary>Bewegung des Coins am Tag nach <paramref name="i"/>, die Bitcoin nicht erklärt.</summary>
    private double Own(double[] logs, int i, int shift, double beta, double own) => logs[i + 1] - logs[i] - beta * (_logs[i + 1 + shift] - _logs[i + shift]) - own;

    /// <summary>Wie viel Coins je Tag und Phase zusätzlich verlieren oder gewinnen, gelernt aus den vier Jahren vor dem Tag.</summary>
    private double[] Pushes(int day)
    {
        var (sum, count, coins) = (new double[3], new int[3], 0);
        foreach (var (start, logs) in _peers)
        {
            var shift = start.DayNumber - _start.DayNumber;
            // Einzelne Reihen können ein paar Tage zurückliegen.
            var now = Math.Min(day - shift, logs.Length - 1);
            if (now < LookBack || day - shift - now > 30) continue;
            coins++;
            var (beta, own) = Fit(logs, now, shift);
            for (var i = now - LookBack; i < now; i++)
            {
                var phase = (int)_phases[i + shift].Now;
                sum[phase] += Math.Clamp(Own(logs, i, shift, beta, own), -MaxDay, MaxDay);
                count[phase]++;
            }
        }

        return [.. sum.Select((s, p) => coins < MinPeers || count[p] < MinPhaseDays ? 0 : PhaseShare * s / count[p])];
    }

    /// <summary>Gleichlauf mit Bitcoin und der eigene Trend je Tag daneben.</summary>
    private (double Beta, double Own) Fit(double[] logs, int now, int shift)
    {
        var beta = Beta(logs, now, shift);
        return (beta, (logs[now] - logs[now - LookBack] - beta * (_logs[now + shift] - _logs[now + shift - LookBack])) / LookBack);
    }

    /// <summary>Um wie viel der Coin sich bewegte, wenn Bitcoin sich um 1 bewegte; aus Wochen statt Tagen, weil Börsen den Tag verschieden abgrenzen.</summary>
    private double Beta(double[] logs, int now, int shift)
    {
        var pairs = Enumerable.Range(0, LookBack / Week).Select(w => now - w * Week).Select(t => (X: _logs[t + shift] - _logs[t + shift - Week], Y: logs[t] - logs[t - Week])).ToArray();
        var (x, y) = (pairs.Average(p => p.X), pairs.Average(p => p.Y));
        return pairs.Sum(p => (p.X - x) * (p.Y - y)) / pairs.Sum(p => (p.X - x) * (p.X - x));
    }
}
