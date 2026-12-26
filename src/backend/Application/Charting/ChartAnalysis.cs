namespace KryptoSteuer.Application.Charting;

/// <summary>Alles, was sich aus den Kerzen einer Zeitebene ablesen lässt. Kurse sind hier logarithmisch, Stellen sind Kerzen der ganzen Reihe.</summary>
public sealed record ChartFindings(
    Series Series, IReadOnlyList<Swing> Swings, TrendReading Trend, IReadOnlyList<PriceLevel> Levels, IReadOnlyList<FoundPattern> Patterns, IReadOnlyList<ChartSignal> Signals,
    IReadOnlyList<TurnZone> Zones, TurnReading Bottom, TurnReading Top, IReadOnlyList<PatternCase> Cases);

public static class ChartAnalysis
{
    public const int MinCandles = 150;
    private const double SwingSize = 3;

    /// <param name="candles">Älteste zuerst; die laufende Kerze nur, wenn sie wie eine fertige zählen soll.</param>
    public static ChartFindings? Analyze(IReadOnlyList<Candle> candles)
    {
        if (candles.Count < MinCandles) return null;
        var s = new Series(candles);
        var swings = Structure.Find(s, SwingSize);
        var patterns = PatternFinder.Find(s);
        ChartSignal[] signals = [.. CandleSignals.Find(s).Concat(CandleSignals.Crosses(s)).Concat(LevelTests(s, swings)).OrderBy(x => x.At)];
        var (zones, bottom, top) = TurnZones.Find(s, swings);
        return new(s, swings, Structure.Trend(s, swings), Charting.Levels.At(s, swings, s.Count - 1), patterns, signals, zones, bottom, top, PatternRecords.Cases(s, patterns, signals, zones));
    }

    /// <summary>Der Kurs kommt an eine Unterstützung oder einen Widerstand mit mindestens drei früheren Wendepunkten zurück und schließt nicht dahinter.</summary>
    private static List<ChartSignal> LevelTests(Series s, IReadOnlyList<Swing> swings)
    {
        var result = new List<ChartSignal>();
        IReadOnlyList<PriceLevel> levels = [];
        var known = 0;
        int lastUp = -100, lastDown = -100;
        for (var i = 50; i < s.Count; i++)
        {
            // Nur, was vor dieser Kerze bekannt war.
            var before = known;
            while (known < swings.Count && swings[known].Known < i) known++;
            if (known != before) levels = Charting.Levels.At(s, swings, i - 1);
            foreach (var level in levels)
            {
                if (level.Touches < 3) continue;
                var atr = s.Atr[i - 1];
                if (i - lastUp > 10 && s.Close[i - 1] > level.Price + 0.5 * atr && s.Low[i] <= level.Price + 0.1 * atr && s.Close[i] > level.Price)
                    result.Add(new(PatternId.SupportTest, true, lastUp = i, i));
                if (i - lastDown > 10 && s.Close[i - 1] < level.Price - 0.5 * atr && s.High[i] >= level.Price - 0.1 * atr && s.Close[i] < level.Price)
                    result.Add(new(PatternId.ResistanceTest, false, lastDown = i, i));
            }
        }

        return result;
    }
}
