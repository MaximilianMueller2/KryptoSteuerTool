using System.Text.Json.Serialization;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Spannen je Tag ab heute (Index 0 = heutiger Kurs), in USD.</summary>
public sealed record OutlookBands(IReadOnlyList<double> P10, IReadOnlyList<double> P25, IReadOnlyList<double> P50, IReadOnlyList<double> P75, IReadOnlyList<double> P90);

/// <param name="UpShare">Anteil der Verläufe, die am Ende über dem heutigen Kurs liegen.</param>
/// <param name="RiseShare">Anteil mit mehr als 10 % Plus am Ende.</param>
/// <param name="FallShare">Anteil mit mehr als 10 % Minus am Ende.</param>
/// <param name="Inside80">Rückrechnung: So oft lag der Kurs früher tatsächlich im 80-%-Bereich.</param>
/// <param name="Inside50">Dasselbe für den 50-%-Bereich.</param>
/// <param name="Checks">Zahl der geprüften Tage in der Rückrechnung; 0, wenn es für den Zeitraum keine gibt.</param>
public sealed record OutlookHorizon(int Days, double UpShare, double RiseShare, double FallShare, double Inside80, double Inside50, int Checks);

/// <param name="Reached">Anteil der Verläufe, die den Kurs bis zum Ende des jeweiligen Zeitraums mindestens einmal erreichen; Reihenfolge wie <see cref="PriceOutlook.HorizonDays"/>.</param>
/// <param name="IsHigh">Das bisherige Allzeithoch.</param>
public sealed record OutlookLevel(double Price, double Factor, bool IsHigh, IReadOnlyList<double> Reached);

/// <summary>Tiefe Kurse, die bis zum Ende des Zeitraums mit einer Chance von 50, 25 und 10 % mindestens einmal erreicht werden, z. B. für Limit-Käufe.</summary>
/// <param name="HitHalf">Rückrechnung: So oft wurde der Kurs mit 50 % Chance tatsächlich erreicht; entsprechend die beiden anderen.</param>
/// <param name="Checks">Zahl der geprüften Tage.</param>
public sealed record OutlookDip(int Days, double Half, double Quarter, double Tenth, double HitHalf, double HitQuarter, double HitTenth, int Checks);

/// <summary>Eine Rechnung mit ihren Spannen: nur Schwankung, nur Zyklus oder je zur Hälfte beides.</summary>
public sealed record OutlookModel(string Id, OutlookBands Bands, IReadOnlyList<OutlookHorizon> Horizons, IReadOnlyList<OutlookLevel> Levels)
{
    public const string Mix = "mix", Cycle = "cycle", Walk = "walk";
}

/// <summary>Mittlerer Fehler der Spannen (Quantilsverlust, logarithmisch) an denselben früheren Tagen, je Zeitraum in <paramref name="Days"/>. Kleiner ist besser.</summary>
public sealed record OutlookComparison(DateOnly From, IReadOnlyList<int> Days, IReadOnlyList<double> Mix, IReadOnlyList<double> Cycle, IReadOnlyList<double> Walk);

/// <param name="Cycle"><c>null</c>, solange zu wenige Zyklen bekannt sind; dann gibt es nur die Rechnung ohne Zyklus.</param>
public sealed record OutlookResult(DateOnly Day, double Price, IReadOnlyList<OutlookModel> Models, CycleView? Cycle, OutlookComparison? Comparison, IReadOnlyList<OutlookDip> Dips)
{
    /// <summary>Je gefragtem Kurs die Chance, dass er bis zum Ende der Zeiträume in <see cref="PriceOutlook.HorizonDays"/> mindestens einmal erreicht wird, ohne Zyklus gerechnet.</summary>
    [JsonIgnore]
    public IReadOnlyList<IReadOnlyList<double>> Reached { get; init; } = [];

    /// <summary>Nur aus der Schwankung.</summary>
    [JsonIgnore]
    public OutlookModel Walk => Models.Single(m => m.Id == OutlookModel.Walk);
}

/// <summary>
/// Mögliche Kursverläufe. Ohne Zyklus: Zufällig gezogene Blöcke aus den Tagesrenditen der letzten vier Jahre werden aneinandergereiht. Die Blöcke erhalten ruhige und unruhige
/// Phasen; vom durchschnittlichen Anstieg wird nur die Hälfte fortgeschrieben, weil er mit der Größe des Markts abnahm. Mit Zyklus: siehe <see cref="CycleModel"/>.
/// Hauptrechnung ist die Mischung; sie lag in der Rückrechnung seit 2018 näher am späteren Kurs als jede der beiden allein.
/// </summary>
public static class PriceOutlook
{
    public static readonly IReadOnlyList<int> HorizonDays = [30, 60, 90, 180, 270, 365, 730, 1095, 1460];
    public const int Runs = 3000;

    /// <summary>Reicht vom Anfang eines Zyklus bis über das übernächste Tief hinaus.</summary>
    public const int Length = 1560;

    /// <summary>Ab dieser Veränderung gilt der Kurs als gestiegen oder gefallen statt seitwärts.</summary>
    public const double Move = 0.1;

    private const int LookBack = 4 * 365;
    private const int Block = 20;
    private const double DriftShare = 0.5;
    private const int CheckRuns = 1000;
    private const int CheckEvery = 10;
    private const int CompareRuns = 300;
    private const int CompareEvery = 20;

    /// <summary>So viele Zeiträume lassen sich im Rückblick prüfen; für längere gibt es zu wenige unabhängige Fälle.</summary>
    private const int CheckedHorizons = 7;

    /// <summary>Tiefe Kurse nennt die App nur für das nächste Jahr, also für so viele der Zeiträume.</summary>
    private const int DipHorizons = 6;
    private static readonly double[] DipChances = [0.5, 0.25, 0.1];

    /// <summary>Später genügt ein Wert alle paar Tage, dazwischen wird verbunden.</summary>
    private const int DailyUntil = 90, Step = 5;

    /// <summary>Runde Kurse in jeder Größenordnung.</summary>
    private static readonly double[] RoundPrices = [1, 1.5, 2, 3, 5, 7.5];
    private static readonly double[] Quantiles = [0.1, 0.25, 0.5, 0.75, 0.9];
    private static readonly DateOnly CheckFrom = new(2015, 1, 1);

    /// <param name="asked">Kurse, für die <see cref="OutlookResult.Reached"/> gefragt ist.</param>
    /// <param name="halvings">Der Vierjahreszyklus gehört zu Bitcoin; andere Coins bekommen nur die Rechnung ohne ihn.</param>
    public static OutlookResult? Calculate(IReadOnlyList<double> closes, DateOnly start, IReadOnlyList<double>? asked = null, bool halvings = true)
    {
        if (closes.Count <= LookBack) return null;
        var logs = closes.Select(c => Math.Log(c)).ToArray();
        // Fester Startwert: Derselbe Tag ergibt dieselbe Anzeige.
        var day = start.AddDays(closes.Count - 1);
        var random = new Random(day.DayNumber);
        var price = closes[^1];
        var levels = Levels(price, closes.Max());

        var walk = Walks(logs, closes.Count - 1, Runs, Length, random);
        var checkFrom = Math.Max(LookBack, CheckFrom.DayNumber - start.DayNumber);
        var walkChecks = HorizonDays.Take(CheckedHorizons).Select(h => Check(logs, h, checkFrom, random)).ToArray();
        var dips = Dips(logs, walk, price, checkFrom, random);
        IReadOnlyList<IReadOnlyList<double>> reached = [.. (asked ?? []).Select(a => Reach(walk, a, price))];
        if (!halvings || CycleModel.Learn(closes, start) is not { } model) return new(day, price, [Model(OutlookModel.Walk, walk, price, levels, walkChecks)], null, null, dips) { Reached = reached };

        var (cycle, plans) = Cycles(model, logs, closes.Count - 1, Runs, Length, random);
        var mix = Mixed(cycle, walk);
        var (comparison, mixChecks, cycleChecks) = Compare(closes, logs, start, random);
        var bound = Math.Log(Math.Exp(model.Seen.Price) / price);
        double Holds(float[][] paths) => 1 - Share(paths, p => Touches(p, 365, bound, model.SeeksTop));
        return new(day, price,
            [Model(OutlookModel.Mix, mix, price, levels, mixChecks), Model(OutlookModel.Cycle, cycle, price, levels, cycleChecks), Model(OutlookModel.Walk, walk, price, levels, walkChecks)],
            model.View(plans, new(Holds(mix), Holds(cycle), Holds(walk)), BitcoinCycles.Extremes(closes, start)), comparison, dips) { Reached = reached };
    }

    private static OutlookModel Model(string id, float[][] paths, double price, (double Price, bool IsHigh)[] levels, IReadOnlyList<Checked> checks)
    {
        var bands = Quantiles.Select(_ => new double[Length + 1]).ToArray();
        foreach (var b in bands) b[0] = Rounded(price);
        var column = new float[paths.Length];
        for (int d = 1, before = 0; before < Length; before = d, d = Math.Min(Length, d < DailyUntil ? d + 1 : d + Step))
        {
            for (var run = 0; run < paths.Length; run++) column[run] = paths[run][d - 1];
            Array.Sort(column);
            for (var q = 0; q < Quantiles.Length; q++)
            {
                var value = price * Math.Exp(column[(int)Math.Round((column.Length - 1) * Quantiles[q])]);
                for (var i = before + 1; i <= d; i++) bands[q][i] = Rounded(bands[q][before] + (value - bands[q][before]) * (i - before) / (d - before));
            }
        }

        var horizons = HorizonDays.Select((h, i) =>
        {
            var check = i < checks.Count ? checks[i] : default;
            return new OutlookHorizon(h, Share(paths, p => p[h - 1] > 0), Share(paths, p => p[h - 1] > Math.Log(1 + Move)), Share(paths, p => p[h - 1] < Math.Log(1 - Move)), check.Inside80, check.Inside50, check.Count);
        }).ToArray();
        return new(id, new(bands[0], bands[1], bands[2], bands[3], bands[4]), horizons,
            [.. levels.Select(l => new OutlookLevel(l.Price, l.Price / price, l.IsHigh, Reach(paths, l.Price, price)))]);
    }

    private static double[] Reach(float[][] paths, double level, double price) => [.. HorizonDays.Select(h => Share(paths, p => Touches(p, h, Math.Log(level / price), level > price)))];

    /// <summary>Runde Kurse vom 0,4- bis zum 6,5-Fachen des heutigen und das bisherige Hoch, höchster zuerst.</summary>
    private static (double Price, bool IsHigh)[] Levels(double price, double high)
    {
        var scale = Math.Pow(10, Math.Floor(Math.Log10(price)) - 1);
        var round = Enumerable.Range(0, 4).SelectMany(e => RoundPrices.Select(r => r * scale * Math.Pow(10, e))).Where(p => p > price * 0.4 && p < price * 6.5 && Math.Abs(p / price - 1) > 0.05 && Math.Abs(p / high - 1) > 0.05);
        return [.. round.Select(p => (p, false)).Concat(Math.Abs(high / price - 1) > 0.02 ? [(Rounded(high), true)] : []).OrderByDescending(l => l.Item1)];
    }

    private static double Share(float[][] paths, Func<float[], bool> test) => paths.Count(test) / (double)paths.Length;

    private static bool Touches(float[] path, int days, double level, bool above)
    {
        // Verläufe mit Zyklus halten einen Wendepunkt genau ein; Rundungsreste zählen nicht als Überschreiten.
        const double rest = 1e-5;
        for (var d = 0; d < days; d++) if (above ? path[d] > level + rest : path[d] < level - rest) return true;
        return false;
    }

    private static float[][] Mixed(float[][] a, float[][] b) => [.. a.Take(a.Length / 2), .. b.Take(b.Length / 2)];

    /// <summary>Verläufe nur aus der Schwankung bis zum Tag <paramref name="now"/>: kumulierte logarithmische Rendite je Tag.</summary>
    private static float[][] Walks(double[] logs, int now, int runs, int length, Random random)
    {
        var drift = (logs[now] - logs[now - LookBack]) / LookBack * (1 - DriftShare);
        return [.. Enumerable.Range(0, runs).Select(_ =>
        {
            var path = new float[length];
            double sum = 0;
            for (var d = 0; d < length;)
                for (int from = BlockStart(now, random), i = 0; i < Block && d < length; i++, d++) path[d] = (float)(sum += logs[from + i + 1] - logs[from + i] - drift);
            return path;
        })];
    }

    private static (float[][] Paths, CycleModel.Plan[] Plans) Cycles(CycleModel model, double[] logs, int now, int runs, int length, Random random)
    {
        var mean = (logs[now] - logs[now - LookBack]) / LookBack;
        var plans = new CycleModel.Plan[runs];
        var paths = new float[runs][];
        double[] Noise(int count)
        {
            var sum = new double[count];
            for (var d = 1; d < count;)
                for (int from = BlockStart(now, random), i = 0; i < Block && d < count; i++, d++) sum[d] = sum[d - 1] + logs[from + i + 1] - logs[from + i] - mean;
            return sum;
        }

        for (var run = 0; run < runs; run++) model.Fill(plans[run] = model.Draw(length, random), paths[run] = new float[length], Noise);
        return (paths, plans);
    }

    private static int BlockStart(int now, Random random) => now - LookBack + random.Next(LookBack - Block + 1);

    private readonly record struct Checked(double Inside80, double Inside50, int Count);

    /// <summary>
    /// Tiefe Kurse aus der Rechnung ohne Zyklus, samt Rückrechnung ab 2015. Mit Zyklus wurden solche Kurse früher deutlich seltener erreicht als genannt, deshalb gibt es nur diese eine Rechnung.
    /// </summary>
    private static OutlookDip[] Dips(double[] logs, float[][] today, double price, int from, Random random)
    {
        var (hits, count) = (new int[DipHorizons, DipChances.Length], new int[DipHorizons]);
        for (var t = from; t + HorizonDays[0] < logs.Length; t += CompareEvery)
        {
            var paths = Walks(logs, t, CompareRuns, HorizonDays[DipHorizons - 1], random);
            for (var h = 0; h < DipHorizons && t + HorizonDays[h] < logs.Length; h++)
            {
                var actual = Enumerable.Range(1, HorizonDays[h]).Min(d => logs[t + d] - logs[t]);
                var lowest = Lowest(paths, HorizonDays[h]);
                for (var c = 0; c < DipChances.Length; c++) if (actual <= Quantile(lowest, DipChances[c])) hits[h, c]++;
                count[h]++;
            }
        }

        return [.. HorizonDays.Take(DipHorizons).Select((days, h) =>
        {
            var lowest = Lowest(today, days);
            double At(int c) => Rounded(price * Math.Exp(Quantile(lowest, DipChances[c])));
            double Hit(int c) => count[h] == 0 ? 0 : hits[h, c] / (double)count[h];
            return new OutlookDip(days, At(0), At(1), At(2), Hit(0), Hit(1), Hit(2), count[h]);
        })];
    }

    /// <summary>Tiefster Stand der ersten Tage je Verlauf gegenüber heute, höchstens 0, aufsteigend.</summary>
    private static double[] Lowest(float[][] paths, int days) => [.. paths.Select(p => (double)Math.Min(0, p.Take(days).Min())).Order()];

    /// <summary>Wendet die Rechnung ohne Zyklus auf frühere Tage an, jeweils nur mit den Kursen, die damals bekannt waren.</summary>
    private static Checked Check(double[] logs, int horizon, int from, Random random)
    {
        int inside80 = 0, inside50 = 0, checks = 0;
        for (var t = from; t + horizon < logs.Length; t += CheckEvery, checks++)
        {
            var (in80, in50) = Inside(WalkEnds(logs, t, horizon, CheckRuns, random), logs[t + horizon] - logs[t]);
            if (in80) inside80++;
            if (in50) inside50++;
        }

        return checks == 0 ? default : new(inside80 / (double)checks, inside50 / (double)checks, checks);
    }

    private static double[] WalkEnds(double[] logs, int now, int horizon, int runs, Random random)
    {
        var mean = (logs[now] - logs[now - LookBack]) / LookBack;
        var ends = new double[runs];
        for (var run = 0; run < runs; run++)
        {
            double sum = 0;
            for (var left = horizon; left > 0; left -= Block)
            {
                var at = BlockStart(now, random);
                sum += logs[at + Math.Min(Block, left)] - logs[at];
            }

            ends[run] = sum - mean * (1 - DriftShare) * horizon;
        }

        Array.Sort(ends);
        return ends;
    }

    private static (bool In80, bool In50) Inside(double[] sorted, double actual) =>
        (actual >= Quantile(sorted, 0.1) && actual <= Quantile(sorted, 0.9), actual >= Quantile(sorted, 0.25) && actual <= Quantile(sorted, 0.75));

    /// <summary>Alle drei Rechnungen an denselben früheren Tagen, ab dem ersten, an dem sich ein Zyklus fortschreiben ließ.</summary>
    private static (OutlookComparison? Comparison, Checked[] Mix, Checked[] Cycle) Compare(IReadOnlyList<double> closes, double[] logs, DateOnly start, Random random)
    {
        var days = HorizonDays.Take(CheckedHorizons).ToArray();
        var length = days[^1];
        // Je Rechnung (Mischung, Zyklus, Schwankung) und Zeitraum: Treffer im 80- und 50-%-Bereich und Summe der Fehler.
        var (hit80, hit50, miss, count) = (new int[3, days.Length], new int[3, days.Length], new double[3, days.Length], new int[days.Length]);
        DateOnly? first = null;
        for (var t = LookBack; t + days[0] < closes.Count; t += CompareEvery)
        {
            if (CycleModel.Learn([.. closes.Take(t + 1)], start) is not { } model) continue;
            first ??= start.AddDays(t);
            var (paths, _) = Cycles(model, logs, t, CompareRuns, length, random);
            for (var h = 0; h < days.Length && t + days[h] < closes.Count; h++)
            {
                var actual = logs[t + days[h]] - logs[t];
                var walk = WalkEnds(logs, t, days[h], CompareRuns, random);
                double[] cycle = [.. paths.Select(p => (double)p[days[h] - 1]).Order()];
                double[] mix = [.. walk.Concat(cycle).Order()];
                double[][] all = [mix, cycle, walk];
                for (var m = 0; m < 3; m++)
                {
                    var (in80, in50) = Inside(all[m], actual);
                    hit80[m, h] += in80 ? 1 : 0;
                    hit50[m, h] += in50 ? 1 : 0;
                    miss[m, h] += Quantiles.Average(q => Quantile(all[m], q) is var v && actual >= v ? q * (actual - v) : (1 - q) * (v - actual));
                }

                count[h]++;
            }
        }

        if (first is not { } from) return (null, [], []);
        Checked[] Of(int m) => [.. days.Select((_, h) => count[h] == 0 ? default : new Checked(hit80[m, h] / (double)count[h], hit50[m, h] / (double)count[h], count[h]))];
        // Verglichen werden die langen Zeiträume; bei kurzen unterscheiden sich die Rechnungen kaum.
        int[] compared = [days.Length - 2, days.Length - 1];
        double[] Miss(int m) => [.. compared.Select(h => miss[m, h] / count[h])];
        return (count[^1] == 0 ? null : new(from, days[^2..], Miss(0), Miss(1), Miss(2)), Of(0), Of(1));
    }

    internal static double Quantile(double[] sorted, double q) => sorted[(int)Math.Round((sorted.Length - 1) * q)];

    /// <summary>Ganze Dollar ab 1.000, sonst mindestens zwei Stellen und vier gültige Ziffern.</summary>
    internal static double Rounded(double v) => v >= 1000 || v <= 0 ? Math.Round(v) : Math.Round(v, Math.Clamp(3 - (int)Math.Floor(Math.Log10(v)), 2, 15));
}
