namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Bärenmarkt: unter dem 200-Day MA. Korrektur: darüber, aber unter dem 50-Day MA oder 12 % unter dem 90-Tage-Hoch. Sonst Bullenmarkt.</summary>
public enum MarketPhase { Bear, Correction, Bull }

/// <summary>Der größte geschätzte Liquidationsbereich auf einer Seite des Kurses.</summary>
/// <param name="Shorts">Über dem Kurs liegen Shorts, darunter Longs.</param>
/// <param name="Chance">Chance je Zeitraum aus <see cref="LiquidationTargets.Days"/>, dass der Kurs den Bereich erreicht.</param>
/// <param name="Usual">Dieselbe Chance für irgendeinen Kurs in gleichem Abstand.</param>
public sealed record LiquidationTarget(bool Shorts, double From, double To, double Usd, IReadOnlyList<double> Chance, IReadOnlyList<double> Usual);

/// <summary>
/// Welche Liquidationsbereiche der Kurs als Nächstes erreichen könnte. Grundlage ist eine Rückrechnung an 2.013 Tagen von Ende 2020 bis Ende 2026 (Binance, dieselbe Schätzung wie
/// <see cref="LiquidationEstimate"/>): Wie oft ein Kurs erreicht wird, hängt fast nur von Abstand und Schwankung ab. Der größte Bereich je Seite wich davon je nach Marktphase ab, in beiden Hälften ähnlich.
/// </summary>
public static class LiquidationTargets
{
    public static readonly IReadOnlyList<int> Days = [7, 14, 30];

    /// <summary>Näher wird fast jeder Kurs erreicht, weiter weg fehlen Fälle.</summary>
    private const double Nearest = 0.02, Farthest = 0.15;

    /// <summary>Abstand geteilt durch die übliche Schwankung bis dahin, und wie oft ein solcher Kurs erreicht wurde.</summary>
    private static readonly (double Distance, double Reached)[] Curve =
        [(0, 1), (0.05, 0.94), (0.15, 0.87), (0.25, 0.79), (0.35, 0.7), (0.45, 0.61), (0.55, 0.53), (0.7, 0.42), (0.9, 0.32), (1.12, 0.25), (1.37, 0.19), (1.62, 0.15), (1.87, 0.12), (2.5, 0.1)];

    /// <summary>Abweichung davon beim größten Bereich, je Zeitraum. Gemessen bei Chancen um 50 %; bei fast sicheren oder sehr seltenen Kursen wirkt sie schwächer.</summary>
    private static double[] Extra(MarketPhase phase, bool shorts) => (phase, shorts) switch
    {
        (MarketPhase.Bear, true) => [-0.04, 0.01, 0.08],
        (MarketPhase.Bear, false) => [-0.05, -0.07, -0.07],
        (MarketPhase.Correction, true) => [-0.04, -0.05, 0.02],
        (MarketPhase.Correction, false) => [0.05, 0.11, 0.12],
        (MarketPhase.Bull, true) => [0.03, 0.06, 0.09],
        _ => [-0.07, -0.07, 0],
    };

    /// <param name="closes">Tagesschlusskurse; <c>null</c> ohne 200 Tage Vorgeschichte.</param>
    public static MarketPhase? PhaseOf(IReadOnlyList<double> closes)
    {
        if (closes.Count < 200) return null;
        var now = closes[^1];
        if (now < closes.TakeLast(200).Average()) return MarketPhase.Bear;
        return now < closes.TakeLast(50).Average() || now < 0.88 * closes.TakeLast(90).Max() ? MarketPhase.Correction : MarketPhase.Bull;
    }

    public static IReadOnlyList<LiquidationTarget> Calculate(LiquidationView view, IReadOnlyList<OpenInterestHour> hours, MarketPhase phase)
    {
        var returns = hours.Skip(1).Zip(hours, (b, a) => Math.Log(b.Close / a.Close)).ToArray();
        if (returns.Length < 24 * 7) return [];
        var mean = returns.Average();
        var volatility = Math.Sqrt(returns.Average(r => (r - mean) * (r - mean)));
        if (volatility <= 0) return [];
        return [.. new[] { true, false }.SelectMany(shorts => Largest(view, shorts) is { } level ? new[] { TargetOf(level, view.Price, shorts, volatility, phase) } : [])];
    }

    private static LiquidationLevel? Largest(LiquidationView view, bool shorts) =>
        view.Levels.Where(l => shorts ? l.ShortUsd > 0 : l.LongUsd > 0).Where(l => DistanceOf(l, view.Price) is >= Nearest and <= Farthest).MaxBy(l => shorts ? l.ShortUsd : l.LongUsd);

    private static double DistanceOf(LiquidationLevel level, double price) => Math.Abs((level.From + level.To) / 2 / price - 1);

    private static LiquidationTarget TargetOf(LiquidationLevel level, double price, bool shorts, double volatility, MarketPhase phase)
    {
        double[] usual = [.. Days.Select(d => Reached(Math.Log(1 + DistanceOf(level, price)) / (volatility * Math.Sqrt(d * 24))))];
        double[] chance = [.. usual.Zip(Extra(phase, shorts), (u, e) => Math.Clamp(u + e * 4 * u * (1 - u), 0.02, 0.97))];
        // Wer binnen 7 Tagen da war, war es auch binnen 14.
        for (var i = 1; i < chance.Length; i++) chance[i] = Math.Max(chance[i], chance[i - 1]);
        return new(shorts, level.From, level.To, shorts ? level.ShortUsd : level.LongUsd, chance, usual);
    }

    private static double Reached(double distance)
    {
        for (var i = 1; i < Curve.Length; i++)
            if (distance <= Curve[i].Distance)
                return Curve[i - 1].Reached + (Curve[i].Reached - Curve[i - 1].Reached) * (distance - Curve[i - 1].Distance) / (Curve[i].Distance - Curve[i - 1].Distance);
        return Curve[^1].Reached;
    }
}
