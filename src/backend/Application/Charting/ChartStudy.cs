using System.Text.Json;
using System.Text.Json.Serialization;

namespace KryptoSteuer.Application.Charting;

/// <summary>Ergebnis eines Musters über alle geprüften Coins einer Zeitebene.</summary>
/// <param name="Usual">So oft wäre das Ziel ohne das Muster erreicht worden.</param>
/// <param name="Average">Mittleres Ergebnis nach Gebühren als Vielfaches des Risikos.</param>
/// <param name="Score">Abstand zum Zufall in Standardabweichungen. Coins laufen gemeinsam, deshalb zählen Fälle desselben Zeitraums zusammen als einer.</param>
/// <param name="Steady">Der Vorsprung (oder Rückstand) zeigt sich in beiden Hälften des Zeitraums.</param>
/// <param name="Retest">Mittleres Ergebnis, wenn erst nach einem Rücklauf an die Ausbruchslinie eingestiegen wird.</param>
public sealed record StudyRow(string Timeframe, PatternId Id, bool Up, int Cases, int Right, double Usual, double Average, double Score, bool Steady, int RetestCases, double? Retest)
{
    /// <summary>
    /// Bei rund 45 Mustern auf vier Zeitebenen sehen allein durch Zufall einige gut aus. Deshalb zählt ein Unterschied erst ab drei Standardabweichungen und wenn er in beiden Hälften besteht;
    /// ab zwei gibt es nur einen Hinweis.
    /// </summary>
    [JsonIgnore]
    public string Verdict => Cases < 30 ? "few" : !Steady || Math.Abs(Score) < 2 ? "chance" : Score >= 3 ? "better" : Score > 0 ? "hint" : Score <= -3 ? "worse" : "chance";
}

/// <param name="Held">Anteil der Zonen, die 60 Kerzen lang nicht brachen.</param>
/// <param name="UsualHeld">Dasselbe für das Tief bzw. Hoch der letzten vier Kerzen zu beliebiger Zeit.</param>
/// <param name="Turns">So viele große Wendepunkte gab es, <paramref name="Caught"/> davon lagen in einer Zone.</param>
public sealed record StudyZone(string Timeframe, bool IsTop, int Zones, double Held, double UsualHeld, int Turns, int Caught);

/// <summary>Rückrechnung über mehrere Coins, erzeugt mit <c>tools/ChartStudy</c> und mit der App ausgeliefert, weil sie sehr viele Kerzen braucht.</summary>
public sealed record ChartStudy(DateOnly Until, IReadOnlyList<string> Coins, IReadOnlyList<StudyRow> Rows, IReadOnlyList<StudyZone> Zones)
{
    public static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }, WriteIndented = false };

    private static readonly Dictionary<ChartKind, Lazy<ChartStudy>> Stored = Enum.GetValues<ChartKind>().ToDictionary(k => k, k => new Lazy<ChartStudy>(() =>
    {
        using var stream = typeof(ChartStudy).Assembly.GetManifestResourceStream($"KryptoSteuer.Application.Charting.{FileOf(k)}")!;
        return JsonSerializer.Deserialize<ChartStudy>(stream, Format)!;
    }));

    /// <summary>Rückrechnung der Coins.</summary>
    public static ChartStudy Current => Of(ChartKind.Coins);

    public static ChartStudy Of(ChartKind kind) => Stored[kind].Value;

    public static string FileOf(ChartKind kind) => kind == ChartKind.Coins ? "study.json" : $"study-{kind.ToString().ToLowerInvariant()}.json";

    public StudyRow? Of(string timeframe, PatternId id, bool up) => Rows.FirstOrDefault(r => r.Timeframe == timeframe && r.Id == id && r.Up == up);

    public static ChartStudy Run(IReadOnlyList<(string Coin, Timeframe Timeframe, IReadOnlyList<Candle> Candles)> data)
    {
        var rows = new List<StudyRow>();
        var zones = new List<StudyZone>();
        foreach (var group in data.GroupBy(d => d.Timeframe))
        {
            // Ein Zeitraum umfasst rund 170 Kerzen, damit Fälle derselben Marktbewegung nicht mehrfach zählen.
            // Mit Handelspausen dauern sie entsprechend länger.
            var block = Spacing(group.Key, [.. group.Select(d => d.Candles)]) * 170;
            var found = group.AsParallel().AsOrdered().Select(d => ChartAnalysis.Analyze([.. d.Candles])).OfType<ChartFindings>().ToArray();
            var cases = found.SelectMany(f => f.Cases.Select(c => (Case: c, At: f.Series.Candles[c.At].At))).ToArray();
            var retests = found.AsParallel().AsOrdered().SelectMany(Retests).ToArray();
            if (cases.Length == 0) continue;
            var middle = cases.OrderBy(c => c.At).ElementAt(cases.Length / 2).At;
            foreach (var g in cases.GroupBy(c => (c.Case.Id, c.Case.Up)).OrderBy(g => g.Key.Id).ThenBy(g => g.Key.Up))
            {
                double Edge((PatternCase Case, DateTimeOffset At) c) => (c.Case.Right ? 1 : 0) - c.Case.Usual;
                var blocks = g.GroupBy(c => c.At.UtcTicks / block.Ticks).Select(b => b.Sum(Edge)).ToArray();
                double sum = blocks.Sum(), early = g.Where(c => c.At < middle).Sum(Edge), late = sum - early;
                // Untergrenze ist die Streuung unabhängiger Fälle, sonst wirken wenige Zeiträume zu sicher.
                var spread = Math.Sqrt(Math.Max(blocks.Sum(b => b * b), g.Sum(c => c.Case.Usual * (1 - c.Case.Usual))));
                var again = retests.Where(r => r.Id == g.Key.Id && r.Up == g.Key.Up).ToArray();
                rows.Add(new(group.Key.Id, g.Key.Id, g.Key.Up, g.Count(), g.Count(c => c.Case.Right), Math.Round(g.Average(c => c.Case.Usual), 3), Math.Round(g.Average(c => c.Case.Result), 3),
                    Math.Round(sum / Math.Max(spread, 0.5), 2), early * late > 0, again.Length, again.Length == 0 ? null : Math.Round(again.Average(r => r.Result), 3)));
            }

            zones.Add(Turns(group.Key.Id, found, false));
            zones.Add(Turns(group.Key.Id, found, true));
        }

        return new(DateOnly.FromDateTime(data.Max(d => d.Candles[^1].At).UtcDateTime), [.. data.Select(d => d.Coin).Distinct()], rows, zones);
    }

    /// <summary>Mittlerer Abstand der Kerzen in der längsten Reihe; ohne Handelspausen genau eine Kerzendauer.</summary>
    private static TimeSpan Spacing(Timeframe frame, IReadOnlyList<Candle>[] all)
    {
        var longest = all.MaxBy(c => c.Count)!;
        var mean = longest.Count < 2 ? frame.Length : (longest[^1].At - longest[0].At) / (longest.Count - 1);
        return mean > frame.Length * 1.2 ? mean : frame.Length;
    }

    /// <summary>Wie im Lehrbuch: nach dem Ausbruch warten, bis der Kurs die Linie wieder berührt, und einsteigen, sobald eine Kerze von dort in Ausbruchsrichtung schließt.</summary>
    private static List<PatternCase> Retests(ChartFindings f)
    {
        var (s, trade, result) = (f.Series, PatternRecords.Trader(f.Series), new List<PatternCase>());
        foreach (var p in f.Patterns)
        {
            if (p is not { Entry: { } entry, Up: { } up, Target: { } target, Stop: { } stop } || p.Outline.Count < 2) continue;
            var sign = up ? 1 : -1;
            for (var i = entry + 1; i < s.Count && i <= entry + 20; i++)
            {
                if (sign * (target - (up ? s.High[i] : s.Low[i])) <= 0 || sign * ((up ? s.Low[i] : s.High[i]) - stop) <= 0) break;
                if (sign * ((up ? s.Low[i] : s.High[i]) - p.Trigger) > 0.25 * s.Atr[i] || sign * (s.Close[i] - s.Open[i]) <= 0 || sign * (s.Close[i] - p.Trigger) <= 0) continue;
                if (trade(i, target, stop, TradeRun.Limit(p.Known - p.Start)) is { } t) result.Add(new(p.Id, up, i, t.Right, t.Usual, t.Result));
                break;
            }
        }

        return result;
    }

    private static StudyZone Turns(string timeframe, ChartFindings[] found, bool isTop)
    {
        int zones = 0, held = 0, tried = 0, usual = 0, turns = 0, caught = 0;
        foreach (var f in found)
        {
            var s = f.Series;
            foreach (var z in f.Zones.Where(z => z.IsTop == isTop && z.Last + TurnZones.Hold < s.Count)) (zones, held) = (zones + 1, held + (z.Broken is null ? 1 : 0));
            for (var i = 120; i + TurnZones.Hold < s.Count; i += 7)
            {
                tried++;
                var edge = isTop ? s.Highest(i - 3, i) + 0.25 * s.Atr[i] : s.Lowest(i - 3, i) - 0.25 * s.Atr[i];
                var broken = false;
                for (var j = i + 1; j <= i + TurnZones.Hold && !broken; j++) broken = isTop ? s.Close[j] > edge : s.Close[j] < edge;
                if (!broken) usual++;
            }

            foreach (var p in Structure.Find(s, 8).Where(p => p.IsTop == isTop && p.Index > 120))
            {
                turns++;
                if (f.Zones.Any(z => z.IsTop == isTop && p.Index >= z.Signal - 4 && p.Index <= z.Last + 2)) caught++;
            }
        }

        return new(timeframe, isTop, zones, Math.Round((double)held / Math.Max(zones, 1), 3), Math.Round((double)usual / Math.Max(tried, 1), 3), turns, caught);
    }
}
