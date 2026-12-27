using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Watch: wird beobachtet, zählt aber weder für Boden noch für Top.</summary>
public enum SignalKind { Bottom, Top, Watch }

/// <summary>Was in einem Zeitabschnitt ein Jahr nach dem Signal geschah.</summary>
/// <param name="From">Erstes Jahr; der Abschnitt endet vor dem nächsten oder heute.</param>
/// <param name="Phases">Getrennte Phasen; einzelne Tage sind keine unabhängigen Fälle.</param>
/// <param name="UpShare">Anteil der Tage mit Signal, nach denen der Kurs ein Jahr später höher stand.</param>
/// <param name="Change">Mittlere Veränderung nach einem Jahr.</param>
/// <param name="UsualUp">Derselbe Anteil über alle Tage des Abschnitts.</param>
public sealed record SignalEra(int From, int Phases, double UpShare, double Change, double UsualUp);

/// <param name="Active"><c>null</c>, wenn heute Daten fehlen.</param>
/// <param name="Since">Beginn der laufenden Phase.</param>
/// <param name="Last">Letzter Tag mit Signal, falls es gerade nicht anliegt.</param>
/// <param name="Holds">Wich der Ausgang in allen Zeitabschnitten in dieselbe, passende Richtung vom Üblichen ab?</param>
public sealed record ClearSignal(string Id, SignalKind Kind, bool? Active, DateOnly? Since, DateOnly? Last, IReadOnlyList<SignalEra> Eras, bool Holds);

public sealed record SignalsView(IReadOnlyList<ClearSignal> Signals);

/// <summary>
/// Klare Ja/Nein-Signale mit festen Grenzen, die in der Rückrechnung auch bei leicht anderen Grenzen hielten. „Hoch“ und „niedrig“ messen sich an den vier Jahren davor, weil die Ausschläge von Zyklus zu Zyklus
/// kleiner wurden. Jeder Tag nutzt nur, was damals bekannt war. Reine Funktion, nur Anzeige, keine Empfehlung.
/// </summary>
public static class ClearSignals
{
    public const string LongAverage = "200-week", RealizedPrice = "realized-price", PuellLow = "puell-low", HolderSopr = "lth-sopr", SellerExhaustion = "seller-exhaustion",
        TrendBreak = "trend-break", PuellHigh = "puell-high", Rhodl = "rhodl", Rotation = "rotation";

    private const int Year = 365, FourYears = 1460, TwoHundredWeeks = 1400, TwentyWeeks = 140;

    /// <summary>So viele Tage ohne Signal trennen zwei Phasen.</summary>
    private const int PhaseGap = 90;

    /// <summary>Für die Einordnung genügt jeder dritte Tag, davon mindestens so viele.</summary>
    private const int RankStep = 3, RankCases = 250;

    /// <summary>So lange nach einer Überhitzung zählt ein Bruch des Trends.</summary>
    private const int HeatDays = 120;
    private const double Low = 0.05, High = 0.95, Hot = 0.9;

    /// <summary>Zwei Abschnitte mit je mindestens einem vollen Zyklus.</summary>
    private static readonly int[] Eras = [2012, 2019];
    private static readonly DateOnly ScoreFrom = new(2013, 1, 1);

    public static readonly IReadOnlyList<string> Series = [MarketIds.Mvrv, MarketIds.Puell, MarketIds.HolderSopr, MarketIds.SellerExhaustion, MarketIds.Rhodl, MarketIds.Rotation];

    /// <returns><c>null</c>, solange nicht mehr als vier Jahre Kurse bekannt sind.</returns>
    public static SignalsView? Calculate(IReadOnlyList<double> closes, DateOnly start, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        var count = closes.Count;
        if (count <= FourYears) return null;
        int At(int year) => Math.Clamp(new DateOnly(year, 1, 1).DayNumber - start.DayNumber, 0, count);
        double Change(int day) => closes[day + Year] / closes[day] - 1;
        (int Year, int From, int To)[] eras = [.. Eras.Select((y, i) => (y, At(y), i + 1 < Eras.Length ? At(Eras[i + 1]) : count))];
        var usual = eras.Select(e => Up(Enumerable.Range(e.From, e.To - e.From).Where(d => d + Year < count).Select(Change).ToArray())).ToArray();

        return new([.. Detect(closes, start, series).Select(s =>
        {
            var on = Enumerable.Range(0, count).Where(d => s.Days[d] == true).ToArray();
            SignalEra[] past = [.. eras.Select((e, i) =>
            {
                var days = on.Where(d => d >= e.From && d < e.To && d + Year < count).ToArray();
                double[] changes = [.. days.Select(Change).Order()];
                return new SignalEra(e.Year, Phases(days), Up(changes), changes.Length == 0 ? 0 : PriceOutlook.Quantile(changes, 0.5), usual[i]);
            })];
            var active = s.Days[^1];
            return new ClearSignal(s.Id, s.Kind, active, active == true ? start.AddDays(PhaseStart(on)) : null, active == true || on.Length == 0 ? null : start.AddDays(on[^1]), past, Holds(s.Kind, past));
        })]);
    }

    /// <summary>Boden- gegen Top-Signale je Tag, von -2 (Top) bis 2 (Boden); zwei Boden-Signale zählen so viel wie ein Top-Signal, weil sie öfter zusammen auftreten. NaN, solange eine Reihe fehlt.</summary>
    public static double[] Score(IReadOnlyList<double> closes, DateOnly start, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        var signals = Detect(closes, start, series);
        int Active(int day, SignalKind kind) => signals.Count(s => s.Kind == kind && s.Days[day] == true);
        // Der 200-Week MA entsteht erst nach vier Jahren; bis dahin lag der Kurs ohnehin weit über jedem langen Schnitt.
        bool Known(int day) => start.AddDays(day) >= ScoreFrom && signals.All(s => s.Id == LongAverage || s.Kind == SignalKind.Watch || s.Days[day] is not null);
        return [.. Enumerable.Range(0, closes.Count).Select(d => Known(d) ? Math.Clamp(Active(d, SignalKind.Bottom) / 2.0 - Active(d, SignalKind.Top), -2, 2) : double.NaN)];
    }

    public static bool Holds(SignalKind kind, IReadOnlyList<SignalEra> eras)
    {
        bool Better() => eras.All(e => e.UpShare > e.UsualUp);
        bool Worse() => eras.All(e => e.UpShare < e.UsualUp);
        return eras.All(e => e.Phases > 0) && kind switch { SignalKind.Bottom => Better(), SignalKind.Top => Worse(), _ => Better() || Worse() };
    }

    private static (string Id, SignalKind Kind, bool?[] Days)[] Detect(IReadOnlyList<double> closes, DateOnly start, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series)
    {
        double[] price = [.. closes];
        double[] Daily(string id) => MarketMath.Align(series.TryGetValue(id, out var p) ? p : [], start, price.Length, MarketSignals.LagOf(id));
        double[] Average(int days) => [.. BitcoinIndicators.Sma(price, days).Select(v => v ?? double.NaN)];
        static bool?[] Below(double[] a, Func<int, double> limit) => [.. a.Select((v, i) => double.IsFinite(v) && double.IsFinite(limit(i)) ? v < limit(i) : (bool?)null)];
        static bool?[] Above(double[] a, double limit) => [.. a.Select(v => double.IsFinite(v) ? v > limit : (bool?)null)];

        var (mvrv, puell, twenty) = (Daily(MarketIds.Mvrv), Daily(MarketIds.Puell), Average(TwentyWeeks));
        var (heat, puellRank, twoHundred) = (Rank(mvrv), Rank(puell), Average(TwoHundredWeeks));
        var heated = new int[price.Length];
        for (var i = 0; i < price.Length; i++) heated[i] = i > 0 && heat[i - 1] > Hot ? i - 1 : i > 0 ? heated[i - 1] : -HeatDays - 1;
        return
        [
            (LongAverage, SignalKind.Bottom, Below(price, i => twoHundred[i])),
            (RealizedPrice, SignalKind.Bottom, Below(mvrv, _ => 1)),
            (PuellLow, SignalKind.Bottom, Below(puell, _ => 0.5)),
            (HolderSopr, SignalKind.Bottom, Below(Daily(MarketIds.HolderSopr), _ => 1)),
            (SellerExhaustion, SignalKind.Bottom, Below(Rank(Daily(MarketIds.SellerExhaustion)), _ => Low)),
            (TrendBreak, SignalKind.Top, [.. price.Select((p, i) => double.IsFinite(heat[i]) && double.IsFinite(twenty[i]) ? p < twenty[i] && i - heated[i] <= HeatDays : (bool?)null)]),
            (PuellHigh, SignalKind.Top, Above(puellRank, High)),
            (Rhodl, SignalKind.Top, Above(Rank(Daily(MarketIds.Rhodl)), High)),
            (Rotation, SignalKind.Watch, Above(Rank(Daily(MarketIds.Rotation)), Hot)),
        ];
    }

    /// <summary>Anteil der Werte aus den vier Jahren davor, die kleiner waren.</summary>
    private static double[] Rank(double[] x)
    {
        var result = Enumerable.Repeat(double.NaN, x.Length).ToArray();
        for (var i = 0; i < x.Length; i++)
        {
            if (!double.IsFinite(x[i])) continue;
            var (smaller, all) = (0, 0);
            for (var j = i - RankStep; j >= Math.Max(0, i - FourYears); j -= RankStep)
                if (double.IsFinite(x[j])) (smaller, all) = (smaller + (x[j] < x[i] ? 1 : 0), all + 1);
            if (all >= RankCases) result[i] = (double)smaller / all;
        }

        return result;
    }

    private static double Up(double[] changes) => changes.Length == 0 ? 0 : changes.Count(c => c > 0) / (double)changes.Length;

    private static int Phases(int[] days) => days.Where((d, i) => i == 0 || d - days[i - 1] > PhaseGap).Count();

    private static int PhaseStart(int[] days)
    {
        var i = days.Length - 1;
        while (i > 0 && days[i] - days[i - 1] <= PhaseGap) i--;
        return days[i];
    }
}
