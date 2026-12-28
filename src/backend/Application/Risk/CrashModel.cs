using System.Globalization;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Risk;

/// <summary>
/// Chance, dass US-Aktien binnen zwölf Monaten mindestens 20 Prozent unter den heutigen Stand fallen. Ein echter Black Swan lässt sich nicht vorhersagen; messen lässt sich nur, wie oft einem Umfeld wie dem heutigen ein
/// Absturz folgte. Gezählt werden vier Zeichen mit festen Grenzen, die in beiden Hälften der Geschichte halfen, dann die Häufigkeit früherer Abstürze je Anzahl. Gerechnet wird mit Monatsdurchschnitten und nur mit dem,
/// was am Ende des Monats bekannt war. Reine Funktionen.
/// </summary>
public static class CrashModel
{
    public const double Drop = 0.2;
    public const int Horizon = 12;

    /// <summary>Ab so vielen Zeichen gilt es als Alarm.</summary>
    public const int Alarm = 2;

    /// <summary>So viele Monate mit üblicher Häufigkeit werden jeder Gruppe zugerechnet, damit wenige Fälle keine extreme Zahl ergeben.</summary>
    private const double Prior = 24;

    /// <summary>So viele Monate Vorgeschichte braucht die Rückrechnung.</summary>
    private const int Warmup = 180;

    private static readonly DateOnly First = MonthGrid.First;
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <returns><c>null</c>, solange zu einem der vier Zeichen Daten fehlen oder veraltet sind.</returns>
    public static CrashResult? Calculate(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today)
    {
        var months = new RiskMonths(series, today);
        if (months.Last < Warmup) return null;
        var values = RiskRules.Counted.Select(r => r.Value(months)).ToArray();
        int? CountAt(int t) => values.All(v => v[t] is not null) ? RiskRules.Counted.Where((r, i) => r.Hits(values[i][t]!.Value)).Count() : null;
        int?[] counts = [.. Enumerable.Range(0, months.Last + 1).Select(CountAt)];
        if (counts[^1] is not { } now) return null;

        var crash = Outcomes(months.Shares, months.Last);
        int[] closed = [.. Enumerable.Range(0, crash.Length).Where(t => counts[t] is not null)];
        if (closed.Length < Warmup) return null;
        var usual = closed.Average(t => crash[t] ? 1.0 : 0);
        int[][] groups = [.. Enumerable.Range(0, RiskRules.Counted.Length + 1).Select(n => closed.Where(t => counts[t] == n).ToArray())];
        var chances = Chances([.. groups.Select(g => g.Count(t => crash[t]))], [.. groups.Select(g => g.Length)], usual);
        RiskStep[] steps = [.. groups.Select((g, n) => new RiskStep(n, g.Length, Phases(g), g.Length == 0 ? null : g.Average(t => crash[t] ? 1.0 : 0), chances[n]))];
        var history = Backwards(counts, crash);
        PastCrash[] crashes = [.. Crashes(months.Shares, months.Last, counts, history)];
        var others = RiskRules.Others.Select(r => (Rule: r, Values: r.Value(months))).ToArray();
        var known = RiskRules.Counted.Select((r, i) => (Rule: r, Values: values[i])).Concat(others).ToDictionary(x => x.Rule.Id, x => x.Values);
        return new(
            First.AddMonths(months.Last), steps[now].Chance, usual, now, [.. RiskRules.Counted.Select((r, i) => SignOf(r, values[i], crash)!)], [.. others.Select(o => SignOf(o.Rule, o.Values, crash)).OfType<RiskSign>()], steps,
            crashes, RecordOf(counts, crash, closed, history),
            new(First, [.. history.Select(h => First.AddMonths(h.Month).DayNumber - First.DayNumber)], [.. history.Select(h => Math.Round(h.Chance, 4))]),
            [.. others.Where(o => o.Values[^1] is null).Select(o => o.Rule.Name)], EarlyWarning.Calculate(months, known, crash, crashes), StressTest.Calculate(months, crashes));
    }

    /// <summary>Fiel der Markt in den zwölf Monaten nach <paramref name="day"/> um 20 Prozent? <c>null</c>, solange es nicht geschah und das Jahr noch läuft.</summary>
    public static bool? Crashed(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly day, DateOnly today)
    {
        var months = new RiskMonths(series, today);
        var start = MonthGrid.Index(day);
        if (start < 0 || start > months.Last || months.Shares[start] is not { } price) return null;
        var end = Math.Min(months.Last, start + Horizon);
        if (Enumerable.Range(start + 1, end - start).Any(i => months.Shares[i] <= price * (1 - Drop))) return true;
        return months.Last >= start + Horizon ? false : null;
    }

    /// <summary>„Üblich“ reicht von der Hälfte bis zum Anderthalbfachen des Durchschnitts, „hoch“ beginnt beim Dreifachen.</summary>
    public static RiskLevel LevelOf(double chance, double usual) => (chance / usual) switch { < 0.5 => RiskLevel.Calm, < 1.5 => RiskLevel.Usual, < 3 => RiskLevel.Raised, _ => RiskLevel.High };

    /// <summary>Chance je Anzahl der Zeichen, bei wenigen Fällen zum Üblichen gezogen. Mehr Zeichen ergeben nie weniger; sonst sänke der Tacho nur, weil die oberste Gruppe klein ist.</summary>
    private static double[] Chances(int[] crashes, int[] months, double usual)
    {
        var result = new double[months.Length];
        for (var n = 0; n < months.Length; n++) result[n] = Math.Max((crashes[n] + Prior * usual) / (months[n] + Prior), n == 0 ? 0 : result[n - 1]);
        return result;
    }

    /// <summary>Für jeden Monat, dessen Folgejahr schon vorbei ist: Lag der Markt darin mindestens einmal 20 Prozent tiefer?</summary>
    private static bool[] Outcomes(double?[] price, int last) =>
        [.. Enumerable.Range(0, last + 1 - Horizon).Select(t => price[t] is { } p && Enumerable.Range(t + 1, Horizon).Any(i => price[i] is { } later && later <= p * (1 - Drop)))];

    /// <summary>Stand des Tachos in jedem früheren Monat, gerechnet nur mit Folgejahren, die damals schon vorbei waren.</summary>
    private static List<(int Month, double Chance, double Usual)> Backwards(int?[] counts, bool[] crash)
    {
        var result = new List<(int, double, double)>();
        var (total, hits) = (new int[RiskRules.Counted.Length + 1], new int[RiskRules.Counted.Length + 1]);
        for (var t = 0; t < counts.Length; t++)
        {
            if (t - Horizon >= 0 && counts[t - Horizon] is { } before)
            {
                total[before]++;
                if (crash[t - Horizon]) hits[before]++;
            }

            if (total.Sum() < Warmup || counts[t] is not { } n) continue;
            // Ohne jeden früheren Absturz lässt sich nichts zählen.
            var usual = Math.Max(hits.Sum(), 1) / (double)total.Sum();
            result.Add((t, Chances(hits, total, usual)[n], usual));
        }

        return result;
    }

    private static RiskRecord RecordOf(int?[] counts, bool[] crash, int[] closed, List<(int Month, double Chance, double Usual)> history)
    {
        (int Month, double Chance, double Usual)[] past = [.. history.Where(h => h.Month < crash.Length)];
        double Error(Func<(int Month, double Chance, double Usual), double> of) => past.Average(h => Math.Pow(of(h) - (crash[h.Month] ? 1 : 0), 2));
        int[] alarm = [.. closed.Where(t => counts[t] >= Alarm)];
        var (phases, right) = EarlyWarning.PhasesOf(alarm, crash);
        return new(First.AddMonths(closed[0]).Year, closed.Length, past.Length == 0 || Error(h => h.Usual) is not (> 0 and var plain) ? 0 : 1 - Error(h => h.Chance) / plain, phases, right);
    }

    /// <summary>Eine Lücke bis zu einem halben Jahr gehört noch zur selben Phase.</summary>
    internal const int Gap = 6;

    private static int Phases(int[] months) => months.Where((t, i) => i == 0 || t - months[i - 1] > Gap).Count();

    private static IEnumerable<PastCrash> Crashes(double?[] price, int last, int?[] counts, List<(int Month, double Chance, double Usual)> history)
    {
        for (var peak = 0; peak < last;)
        {
            // Bis zu einem neuen Hoch gehört alles zum selben Rückgang.
            var (low, next) = (peak, peak + 1);
            for (; next <= last && price[next] <= price[peak]; next++)
                if (price[next] < price[low]) low = next;
            if (price[low] <= price[peak] * (1 - Drop) && counts[Math.Max(0, peak - 2)] is not null)
            {
                var window = Enumerable.Range(peak - 2, 3).ToArray();
                var warned = Enumerable.Range(peak - 2, low - peak + 3).Where(t => counts[t] >= Alarm).Select(t => (int?)t).FirstOrDefault();
                var chances = history.Where(h => window.Contains(h.Month)).ToArray();
                yield return new(
                    First.AddMonths(peak), First.AddMonths(low), price[low]!.Value / price[peak]!.Value - 1, window.Max(t => counts[t] ?? 0), chances.Length == 0 ? null : chances.Max(h => h.Chance),
                    warned is { } w ? First.AddMonths(w) : null, warned is { } v ? v <= peak ? 0 : price[v]!.Value / price[peak]!.Value - 1 : null);
            }

            peak = next;
        }
    }

    private static RiskSign? SignOf(RiskRule rule, double?[] values, bool[] crash)
    {
        if (values[^1] is not { } now) return null;
        int[] known = [.. Enumerable.Range(0, crash.Length).Where(t => values[t] is not null)];
        return new(
            rule.Id, rule.Area, rule.Name, rule.Format(now), (rule.Above ? "über " : "unter ") + rule.Format(rule.Limit), rule.Hits(now), rule.Near(now), rule.Hits(now) ? rule.On : rule.Off, rule.Why, Record(known));

        SignRecord? Record(int[] all)
        {
            int[] on = [.. all.Where(t => rule.Hits(values[t]!.Value))];
            if (on.Length == 0 || on.Length == all.Length) return null;
            var middle = all[all.Length / 2];
            return new(First.AddMonths(all[0]).Year, on.Length, Phases(on), Share(on), Share(all.Except(on)), Better(all.Where(t => t < middle)) && Better(all.Where(t => t >= middle)));
        }

        double Share(IEnumerable<int> of) => of.Select(t => crash[t] ? 1.0 : 0).DefaultIfEmpty(0).Average();
        // Geholfen hat es, wenn danach mindestens anderthalbmal so oft ein Absturz folgte; unter sechs Monaten sagt eine Hälfte nichts aus.
        bool Better(IEnumerable<int> half)
        {
            var parts = half.ToLookup(t => rule.Hits(values[t]!.Value));
            return parts[true].Count() >= 6 && Share(parts[true]) > 1.5 * Share(parts[false]);
        }
    }
}
