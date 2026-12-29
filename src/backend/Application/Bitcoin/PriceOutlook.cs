using System.Numerics;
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
/// <param name="Typical">So weit lag der Kurs in der Hälfte der geprüften Fälle höchstens neben der Mitte, als Anteil; <c>null</c> ohne Rückrechnung.</param>
public sealed record OutlookHorizon(int Days, double UpShare, double RiseShare, double FallShare, double Inside80, double Inside50, int Checks, double? Typical = null);

public enum AccuracyGrade
{
    /// <summary>Bitcoin: längste Geschichte, eigener Zyklus und alle Einflüsse.</summary>
    Best,
    Good,
    Fair,

    /// <summary>Zu kurze Geschichte, oder der Kurs lag früher zu oft außerhalb der Spannen.</summary>
    Rough,
}

/// <summary>Wie genau die Prognose für diesen Coin früher war; entsteht mit jedem neuen Tag aus der Rückrechnung.</summary>
/// <param name="Years">Jahre, für die sich die Prognose prüfen ließ.</param>
public sealed record Accuracy(AccuracyGrade Grade, double Years);

/// <param name="Reached">Anteil der Verläufe, die den Kurs bis zum Ende des jeweiligen Zeitraums mindestens einmal erreichen; Reihenfolge wie <see cref="PriceOutlook.HorizonDays"/>.</param>
/// <param name="IsHigh">Das bisherige Allzeithoch.</param>
public sealed record OutlookLevel(double Price, double Factor, bool IsHigh, IReadOnlyList<double> Reached);

/// <summary>Tiefe Kurse, die bis zum Ende des Zeitraums mit einer Chance von 50, 25 und 10 % mindestens einmal erreicht werden, z. B. für Limit-Käufe.</summary>
/// <param name="HitHalf">Rückrechnung: So oft wurde der Kurs mit 50 % Chance tatsächlich erreicht; entsprechend die beiden anderen.</param>
/// <param name="Checks">Zahl der geprüften Tage.</param>
public sealed record OutlookDip(int Days, double Half, double Quarter, double Tenth, double HitHalf, double HitQuarter, double HitTenth, int Checks);

/// <param name="Score">Heutiger Stand gegenüber der eigenen Vergangenheit, -2 (bearish) bis 2 (bullish); <c>null</c>, wenn es keine feste Richtung gibt.</param>
/// <param name="Push">Verschiebung der Mitte je Zeitraum als Anteil des Kurses; Reihenfolge wie <see cref="PriceOutlook.HorizonDays"/>.</param>
public sealed record OutlookDriver(string Id, double? Score, IReadOnlyList<double> Push);

/// <summary>Eine Rechnung mit ihren Spannen: ohne Zyklus, nur Zyklus oder je zur Hälfte beides; bei anderen Coins geführt von Bitcoin oder für sich.</summary>
/// <param name="Drivers">Einflüsse, die Spannen verschieben und enger machen; leer, wenn nur die Schwankung zählt.</param>
public sealed record OutlookModel(string Id, OutlookBands Bands, IReadOnlyList<OutlookHorizon> Horizons, IReadOnlyList<OutlookLevel> Levels, IReadOnlyList<OutlookDriver> Drivers)
{
    public const string Mix = "mix", Cycle = "cycle", Walk = "walk", Ai = "ai", Lead = "lead";
}

/// <summary>Mittlerer Fehler der Spannen (Quantilsverlust, logarithmisch) an denselben früheren Tagen, je Zeitraum in <paramref name="Days"/>. Kleiner ist besser.</summary>
/// <param name="Mix">Die erste Rechnung: bei Bitcoin die Mischung, bei anderen Coins die von Bitcoin geführte.</param>
/// <param name="Cycle">Leer bei anderen Coins.</param>
/// <param name="Plain">Nur aus der bisherigen Schwankung, ohne Einflüsse; der Maßstab für alle anderen.</param>
public sealed record OutlookComparison(DateOnly From, IReadOnlyList<int> Days, IReadOnlyList<double> Mix, IReadOnlyList<double> Cycle, IReadOnlyList<double> Walk, IReadOnlyList<double> Plain);

/// <summary>Kursbereich zum Kaufen oder Verkaufen rund um ein Tief oder Hoch des Zyklus. Nur Anzeige, keine Empfehlung.</summary>
/// <param name="From">Untere, <paramref name="To"/> obere Grenze.</param>
/// <param name="Chance">Anteil der Verläufe, die den Bereich bis <paramref name="End"/> erreichen; 1, wenn er in dem Zeitraum schon erreicht wurde.</param>
/// <param name="Start">Zeitraum, in dem der Zyklus das Tief oder Hoch erwarten lässt. Er kann schon laufen.</param>
/// <param name="Touched">Erster Tag des Zeitraums, an dem der Kurs den Bereich erreicht hat.</param>
/// <param name="Year">Chance binnen eines Jahres, falls der Zyklus später dreht als erwartet; nur solange der Zeitraum läuft oder ansteht und der Bereich noch nicht erreicht ist.</param>
public sealed record PriceBox(bool IsSell, double From, double To, double Chance, DateOnly Start, DateOnly End, DateOnly? Touched = null, double? Year = null);

/// <param name="Cycle"><c>null</c>, solange zu wenige Zyklen bekannt sind; dann gibt es nur die Rechnung ohne Zyklus.</param>
public sealed record OutlookResult(DateOnly Day, double Price, IReadOnlyList<OutlookModel> Models, CycleView? Cycle, OutlookComparison? Comparison, IReadOnlyList<OutlookDip> Dips)
{
    /// <summary>Je gefragtem Kurs die Chance, dass er bis zum Ende der Zeiträume in <see cref="PriceOutlook.HorizonDays"/> mindestens einmal erreicht wird, ohne Zyklus gerechnet.</summary>
    [JsonIgnore]
    public IReadOnlyList<IReadOnlyList<double>> Reached { get; init; } = [];

    /// <summary>Bereiche um das gesuchte und das folgende Tief und Hoch des Zyklus, Käufe vor Verkäufen und je Seite der am ehesten erreichbare zuerst; leer ohne Zyklus.</summary>
    [JsonIgnore]
    public IReadOnlyList<PriceBox> Boxes { get; init; } = [];

    /// <summary>Um wie viel der Coin sich bewegt, wenn Bitcoin sich um 1 bewegt; <c>null</c> bei Bitcoin selbst.</summary>
    public double? Beta { get; init; }

    /// <summary>Wie genau die Prognose für diesen Coin ist.</summary>
    public Accuracy? Accuracy { get; init; }

    /// <summary>Zermürbende Phasen, in denen Bitcoin im Bullenmarkt korrigiert; nur bei Coins, die Bitcoin folgen.</summary>
    [JsonIgnore]
    public GrindView? Grind { get; init; }

    /// <summary>Elliott-Zählungen mit den Szenarien danach, für Wochen, Monate und Jahre.</summary>
    public IReadOnlyList<ScenarioView> Scenarios { get; init; } = [];

    /// <summary>Rechnet die erste Rechnung mit verschobener Mitte (logarithmisch) und veränderter Breite je Tag noch einmal.</summary>
    [JsonIgnore]
    public Func<Func<int, (double Shift, double Scale)>, OutlookModel>? Corrected { get; init; }

    /// <summary>Ohne Zyklus.</summary>
    [JsonIgnore]
    public OutlookModel Walk => Models.Single(m => m.Id == OutlookModel.Walk);

    [JsonIgnore]
    public OutlookHistory? History { get; init; }
}

/// <summary>Rückrechnung zu einer Kursreihe. Sie kostet am meisten Zeit und ändert sich nur mit einem neuen Tag, nicht mit jedem neuen Kurs.</summary>
public sealed class OutlookHistory
{
    internal IReadOnlyList<PriceOutlook.Checked> Walk { get; init; } = [];
    internal (int[,] Hits, int[] Count) Dips { get; init; }
    internal IReadOnlyDictionary<string, ScenarioRecord> Scenarios { get; init; } = new Dictionary<string, ScenarioRecord>();
    internal (OutlookComparison? Comparison, IReadOnlyList<PriceOutlook.Checked> Mix, IReadOnlyList<PriceOutlook.Checked> Cycle) Compared { get; init; }
}

/// <summary>
/// Mögliche Kursverläufe. Ohne Zyklus: Zufällig gezogene Blöcke aus den Tagesrenditen der letzten vier Jahre werden aneinandergereiht. Die Blöcke erhalten ruhige und unruhige
/// Phasen; vom durchschnittlichen Anstieg wird nur die Hälfte fortgeschrieben, weil er mit der Größe des Markts abnahm. Einflüsse wie Bewertung oder Geldpolitik verschieben die Verläufe und
/// machen sie enger, so weit sie sich früher bewährt haben (<see cref="DriverModel"/>). Mit Zyklus: siehe <see cref="CycleModel"/>.
/// Hauptrechnung ist die Mischung; sie lag in der Rückrechnung seit 2018 näher am späteren Kurs als jede der beiden allein und wird etwas enger gezogen, weil sie sonst zu breit streut.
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
    internal const int Block = 20;
    private const double DriftShare = 0.5;

    /// <summary>Zwei verschiedene Rechnungen zusammen streuen zu breit: Ungekürzt lagen 90 bis 99 % der früheren Kurse im 80-%-Bereich, auf lange Sicht am meisten. So viel enger trifft er immer noch mindestens 80 %.</summary>
    private static readonly (int Days, double Width)[] MixWidths = [(0, 1), (30, 0.8), (90, 0.8), (270, 0.64)];

    /// <summary>Ruhige Zeiten blieben auf lange Sicht meist ruhiger als der Schnitt der vier Jahre davor, unruhige unruhiger. So viele Tage zählen als „zurzeit“, mit der dritten Wurzel gedämpft.</summary>
    private const int CalmDays = 90, CalmFrom = 30, CalmFull = 90;
    private const double CalmPower = 1 / 3d;

    /// <summary>Für eine gute Einstufung reichen fünf geprüfte Jahre; unter zweieinhalb steckt kein ganzer Zyklus darin. Im 80-%-Bereich nach drei Monaten müssen mindestens 70 % gelegen haben.</summary>
    private const double GoodYears = 5, FairYears = 2.5, FairInside = 0.7;
    private const int CheckRuns = 1000;
    private const int CheckEvery = 10;
    private const int CompareRuns = 300;
    private const int CompareEvery = 20;
    private const int MinScenarioChecks = 30;

    /// <summary>Verläufe mit Zyklus sind je geprüftem Tag aufwendig, deshalb in größeren Schritten.</summary>
    private const int LeadEvery = 40, MinLeadChecks = 10;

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
    /// <param name="drivers">Einflüsse je Tag von <paramref name="closes"/>; ohne sie zählt nur die Schwankung.</param>
    /// <param name="lead">Bitcoin als Leitkurs; nur bei anderen Coins.</param>
    /// <param name="history">Rückrechnung desselben Tages und derselben Einflüsse, falls schon vorhanden.</param>
    public static OutlookResult? Calculate(IReadOnlyList<double> closes, DateOnly start, IReadOnlyList<double>? asked = null, bool halvings = true, IReadOnlyList<Driver>? drivers = null, OutlookHistory? history = null, BitcoinLead? lead = null)
    {
        if (closes.Count <= LookBack) return null;
        var logs = closes.Select(c => Math.Log(c)).ToArray();
        // Fester Startwert: Derselbe Tag ergibt dieselbe Anzeige.
        var day = start.AddDays(closes.Count - 1);
        var random = new Random(day.DayNumber);
        var price = closes[^1];
        var levels = Levels(price, closes.Max());

        var now = closes.Count - 1;
        var tilts = new DriverModel(logs, drivers ?? []);
        var plain = Walks(logs, now, Runs, Runs, Length, random);
        var walk = Tilted(plain, tilts.At(now), Drift(logs, now));
        var cycleModel = halvings ? CycleModel.Learn(closes, start) : null;
        // In der Mischung kennt auch die andere Hälfte den Stand zwischen zwei Halvings.
        var rhythm = drivers is null || cycleModel is null ? tilts : new DriverModel(logs, [.. drivers, OutlookDrivers.HalvingRhythm(start, closes.Count)]);
        if (history is null)
        {
            var (seed, from) = (day.DayNumber + 1, Math.Max(LookBack, CheckFrom.DayNumber - start.DayNumber));
            var led = lead is null || cycleModel is not null ? (null, [], []) : Compare(closes, logs, tilts, lead, start);
            history = new()
            {
                Walk = [.. HorizonDays.Take(CheckedHorizons).Select(h => Check(logs, tilts, h, from, seed))], Dips = DipHits(logs, tilts, from, seed),
                Compared = cycleModel is null ? (led.Item1, led.Item2, []) : Compare(closes, logs, tilts, rhythm, start, seed),
                Scenarios = lead is not null && cycleModel is null ? led.Item3 : ScenarioChecks(closes, from, cycleModel is null ? CompareEvery : LeadEvery, (t, length) => PathsAt(closes, logs, rhythm, start, t, CompareRuns, length, cycleModel is not null)),
            };
        }

        var dips = Dips(history.Dips, walk, price);
        var reaches = new Reaches(walk);
        IReadOnlyList<IReadOnlyList<double>> reached = [.. (asked ?? []).Select(a => reaches.Of(a, price))];
        var free = Model(OutlookModel.Walk, walk, price, levels, history.Walk, Pushes(tilts, now));
        if (cycleModel is not { } model)
        {
            if (lead?.Follow(logs, start, now, Runs, Length) is not { } follow)
                return new(day, price, [free], null, null, dips) { Accuracy = AccuracyOf(free, closes.Count, leading: false), Reached = reached, History = history, Scenarios = WaveScenarios.Today(closes, start, walk, history.Scenarios), Corrected = Correction(walk, free, price, levels) };
            var led = Model(OutlookModel.Lead, follow.Paths, price, levels, history.Compared.Mix, [new(OutlookModel.Lead, null, [.. HorizonDays.Select(h => Math.Exp(follow.Middle[h - 1]) - 1)])]);
            var cycleOf = LedCycle.Build(closes, logs, start, lead, follow, walk);
            return new(day, price, [led, free], cycleOf?.View, history.Compared.Comparison, dips) { Accuracy = AccuracyOf(led, closes.Count, leading: false), Reached = reached, History = history, Beta = follow.Beta, Boxes = cycleOf?.Boxes ?? [], Grind = GrindPhases.Build(logs, start, lead, follow), Scenarios = WaveScenarios.Today(closes, start, follow.Paths, history.Scenarios) };
        }

        var (cycle, plans) = Cycles(model, logs, now, Runs, Length, random);
        var mix = Squeezed(Mixed(cycle, Tilted(plain, rhythm.At(now), Drift(logs, now))), Calm(logs, now));
        var (comparison, mixChecks, cycleChecks) = history.Compared;
        var bound = Math.Log(Math.Exp(model.Seen.Price) / price);
        double Holds(float[][] paths) => 1 - Share(paths, p => Touches(p, 365, bound, model.SeeksTop));
        var view = model.View(plans, new(Holds(mix), Holds(cycle), Holds(walk)), BitcoinCycles.Extremes(closes, start));
        var first = Model(OutlookModel.Mix, mix, price, levels, mixChecks, Pushes(rhythm, now));
        return new(day, price,
            [first, Model(OutlookModel.Cycle, cycle, price, levels, cycleChecks, []), free],
            view, comparison, dips)
        {
            Accuracy = AccuracyOf(first, closes.Count, leading: true), Reached = reached, History = history, Scenarios = WaveScenarios.Today(closes, start, mix, history.Scenarios), Corrected = Correction(mix, first, price, levels),
            Boxes = [.. Boxes(view.Current.Due, view.Current.Window, current: true).Concat(Boxes(view.Next[0], view.Next[0].Window, current: false)).OrderBy(b => b.IsSell)],
        };

        // Die Grenzen und der Zeitraum folgen aus dem Zyklus, die Chance aus der Mischung, weil sie früher besser traf.
        IEnumerable<PriceBox> Boxes(CycleStage s, (DateOnly Start, DateOnly End) window, bool current)
        {
            (double From, double To)[] ranges = s.IsTop ? [(s.P10, s.P25), (s.P25, s.P50), (s.P50, s.P75)] : [(s.P75, s.P90), (s.P50, s.P75), (s.P25, s.P50)];
            foreach (var (from, to) in ranges.Where(r => r.From < r.To)) yield return Box(closes, start, mix, s.IsTop, from, to, window, current);
        }
    }

    /// <summary>Hält nur die Verläufe einer Rechnung fest. Als Funktion innerhalb von <see cref="Calculate"/> blieben alle übrigen mit im Speicher, zusammen etwa 60 MB.</summary>
    private static Func<Func<int, (double Shift, double Scale)>, OutlookModel> Correction(float[][] paths, OutlookModel from, double price, (double Price, bool IsHigh)[] levels) => correction =>
    {
        var at = Enumerable.Range(1, Length).Select(correction).ToArray();
        var middle = from.Bands.P50.Skip(1).Select(m => Math.Log(m / price)).ToArray();
        float[][] corrected = [.. paths.Select(p => p.Select((v, d) => (float)(middle[d] + at[d].Shift + (v - middle[d]) * at[d].Scale)).ToArray())];
        return Model(OutlookModel.Ai, corrected, price, levels, [], [.. from.Drivers, new(OutlookModel.Ai, null, [.. HorizonDays.Select(h => Math.Exp(at[h - 1].Shift) - 1)])]);
    };

    private static Accuracy AccuracyOf(OutlookModel model, int days, bool leading)
    {
        var years = Math.Round((days - LookBack) / 365d, 1);
        var checkedAt = model.Horizons.First(h => h.Days == 90);
        if (checkedAt.Checks == 0 || checkedAt.Inside80 < FairInside || years < FairYears) return new(AccuracyGrade.Rough, years);
        return new(leading ? AccuracyGrade.Best : years >= GoodYears ? AccuracyGrade.Good : AccuracyGrade.Fair, years);
    }

    /// <summary>Bereich mit der Chance, dass der Kurs seinen näheren Rand im Zeitraum erreicht.</summary>
    /// <param name="current">Der Zyklus sucht diesen Wendepunkt gerade; er kann auch später kommen als erwartet.</param>
    internal static PriceBox Box(IReadOnlyList<double> closes, DateOnly start, float[][] paths, bool isTop, double from, double to, (DateOnly Start, DateOnly End) window, bool current)
    {
        var level = isTop ? from : to;
        var (chance, touched) = Meets(closes, start, paths, level, window, isTop);
        return new(isTop, from, to, chance, window.Start, window.End, touched, current && touched is null ? Share(paths, p => Touches(p, 365, Math.Log(level / closes[^1]), isTop)) : null);
    }

    /// <summary>Ob und wann der Kurs ein Niveau in einem Zeitraum erreicht hat, sonst die Chance, dass es bis zu dessen Ende noch geschieht.</summary>
    private static (double Chance, DateOnly? Touched) Meets(IReadOnlyList<double> closes, DateOnly start, float[][] paths, double level, (DateOnly Start, DateOnly End) window, bool above)
    {
        var now = closes.Count - 1;
        for (var i = Math.Max(0, window.Start.DayNumber - start.DayNumber); i <= Math.Min(now, window.End.DayNumber - start.DayNumber); i++)
            if (above ? closes[i] >= level : closes[i] <= level) return (1, start.AddDays(i));
        var days = Math.Min(Length, window.End.DayNumber - start.DayNumber - now);
        var distance = Math.Log(level / closes[now]);
        // Steht der Kurs vor Beginn des Zeitraums schon jenseits des Niveaus, zählt, ob er darin noch einmal dort steht.
        var skip = (above ? distance <= 0 : distance >= 0) ? Math.Clamp(window.Start.DayNumber - start.DayNumber - now - 1, 0, Length) : 0;
        return (days <= skip ? 0 : Share(paths, p => Touches(p, days, distance, above, skip)), null);
    }

    private static OutlookModel Model(string id, float[][] paths, double price, (double Price, bool IsHigh)[] levels, IReadOnlyList<Checked> checks, IReadOnlyList<OutlookDriver> drivers)
    {
        var bands = Quantiles.Select(_ => new double[Length + 1]).ToArray();
        foreach (var b in bands) b[0] = Rounded(price);
        var days = new List<int>();
        for (int d = 1, before = 0; before < Length; before = d, d = Math.Min(Length, d < DailyUntil ? d + 1 : d + Step)) days.Add(d);
        var values = Ranks.PerDay(paths, [.. days.Select(d => d - 1)], Five.RanksOf(paths.Length), parallel: true);
        for (int at = 0, before = 0; at < days.Count; before = days[at++])
        {
            var d = days[at];
            for (var q = 0; q < Quantiles.Length; q++)
            {
                var value = price * Math.Exp(values[at][q]);
                for (var i = before + 1; i <= d; i++) bands[q][i] = Rounded(bands[q][before] + (value - bands[q][before]) * (i - before) / (d - before));
            }
        }

        var (rise, fall) = (Math.Log(1 + Move), Math.Log(1 - Move));
        var horizons = HorizonDays.Select((h, i) =>
        {
            var check = i < checks.Count ? checks[i] : default;
            return new OutlookHorizon(h, Share(paths, p => p[h - 1] > 0), Share(paths, p => p[h - 1] > rise), Share(paths, p => p[h - 1] < fall), check.Inside80, check.Inside50, check.Count, check.Count == 0 ? null : Math.Exp(check.Off) - 1);
        }).ToArray();
        var reaches = new Reaches(paths);
        return new(id, new(bands[0], bands[1], bands[2], bands[3], bands[4]), horizons,
            [.. levels.Select(l => new OutlookLevel(l.Price, l.Price / price, l.IsHigh, reaches.Of(l.Price, price)))], drivers);
    }

    private static IReadOnlyList<OutlookDriver> Pushes(DriverModel model, int now)
    {
        var tilt = model.At(now);
        return [.. model.Drivers.Select((d, i) => new OutlookDriver(d.Id, d.Columns.Count == 1 ? Math.Round(d.Columns[0][now], 2) : null, [.. HorizonDays.Select(h => Math.Exp(tilt.Push(i, h)) - 1)]))];
    }

    /// <summary>Höchster und tiefster Stand je Verlauf bis zu jedem Zeitraum. Damit kostet jeder gefragte Kurs nur einen Vergleich je Verlauf statt eines Durchgangs.</summary>
    private sealed class Reaches
    {
        private readonly float[][] _high, _low;

        public Reaches(float[][] paths)
        {
            (_high, _low) = ([.. HorizonDays.Select(_ => new float[paths.Length])], [.. HorizonDays.Select(_ => new float[paths.Length])]);
            for (var run = 0; run < paths.Length; run++)
            {
                var (high, low, path) = (float.MinValue, float.MaxValue, paths[run]);
                for (int h = 0, d = 0; h < HorizonDays.Count; h++)
                {
                    for (; d < HorizonDays[h]; d++) (high, low) = (path[d] > high ? path[d] : high, path[d] < low ? path[d] : low);
                    (_high[h][run], _low[h][run]) = (high, low);
                }
            }
        }

        /// <summary>Anteil der Verläufe, die den Kurs bis zu jedem Zeitraum erreichen.</summary>
        public double[] Of(double level, double price)
        {
            var (at, above) = (Math.Log(level / price), level > price);
            return [.. (above ? _high : _low).Select(runs => runs.Count(v => above ? v > at + Rest : v < at - Rest) / (double)runs.Length)];
        }
    }

    /// <summary>Runde Kurse vom 0,4- bis zum 6,5-Fachen des heutigen und das bisherige Hoch, höchster zuerst.</summary>
    private static (double Price, bool IsHigh)[] Levels(double price, double high)
    {
        var scale = Math.Pow(10, Math.Floor(Math.Log10(price)) - 1);
        var round = Enumerable.Range(0, 4).SelectMany(e => RoundPrices.Select(r => r * scale * Math.Pow(10, e))).Where(p => p > price * 0.4 && p < price * 6.5 && Math.Abs(p / price - 1) > 0.05 && Math.Abs(p / high - 1) > 0.05);
        return [.. round.Select(p => (p, false)).Concat(Math.Abs(high / price - 1) > 0.02 ? [(Rounded(high), true)] : []).OrderByDescending(l => l.Item1)];
    }

    private static double Share(float[][] paths, Func<float[], bool> test) => paths.Count(test) / (double)paths.Length;

    /// <summary>Verläufe mit Zyklus halten einen Wendepunkt genau ein; Rundungsreste zählen nicht als Überschreiten.</summary>
    private const double Rest = 1e-5;

    internal static bool Touches(float[] path, int days, double level, bool above, int skip = 0)
    {
        var limit = above ? level + Rest : level - Rest;
        for (var d = skip; d < days; d++) if (above ? path[d] > limit : path[d] < limit) return true;
        return false;
    }

    /// <summary>Je die erste Hälfte. Nur die Verläufe aus <paramref name="a"/> sind Kopien, weil sie noch gebraucht werden; die aus <paramref name="b"/> nicht.</summary>
    private static float[][] Mixed(float[][] a, float[][] b) => [.. a.Take(a.Length / 2).Select(p => p.ToArray()), .. b.Take(b.Length / 2)];

    private static double WidthAt(int days)
    {
        for (var i = 1; i < MixWidths.Length; i++)
            if (MixWidths[i - 1] is var (from, start) && MixWidths[i] is var (to, end) && days <= to) return start + (end - start) * (days - from) / (to - from);
        return MixWidths[^1].Width;
    }

    /// <summary>Schwankung der letzten drei Monate gegenüber den vier Jahren davor als Faktor für die Breite auf lange Sicht.</summary>
    public static double Calm(double[] logs, int now)
    {
        double Usual(int days) => Math.Sqrt(Enumerable.Range(now - days + 1, days).Average(i => (logs[i] - logs[i - 1]) * (logs[i] - logs[i - 1])));
        var all = Usual(LookBack);
        return all <= 0 ? 1 : Math.Pow(Math.Clamp(Usual(CalmDays) / all, 0.3, 2.5), CalmPower);
    }

    /// <summary>Auf Wochen half die Anpassung nicht, deshalb setzt sie erst allmählich ein.</summary>
    public static double CalmAt(double calm, int days) => 1 + (calm - 1) * Math.Clamp((days - CalmFrom) / (double)(CalmFull - CalmFrom), 0, 1);

    private static Five Squeezed(Five all, int days, double calm)
    {
        var (middle, width) = (all.P50, WidthAt(days) * CalmAt(calm, days));
        return all.Each(v => middle + (v - middle) * width);
    }

    private static float[][] Squeezed(float[][] paths, double calm)
    {
        Squeeze(paths, d => WidthAt(d) * CalmAt(calm, d));
        return paths;
    }

    /// <summary>Zieht die Verläufe je Tag um ihre Mitte zusammen und nennt diese Mitte.</summary>
    internal static double[] Squeeze(float[][] paths, Func<int, double> width)
    {
        // Rückrechnungen mit wenigen Verläufen laufen schon je Tag gleichzeitig; dort lohnt keine weitere Aufteilung.
        var middles = Ranks.Middles(paths, paths[0].Length, parallel: paths.Length >= CheckRuns);
        float[] factors = [.. Enumerable.Range(1, middles.Length).Select(d => (float)width(d))];
        foreach (var path in paths)
        {
            var d = 0;
            for (; d <= path.Length - Vector<float>.Count; d += Vector<float>.Count)
            {
                var middle = new Vector<float>(middles, d);
                (middle + (new Vector<float>(path, d) - middle) * new Vector<float>(factors, d)).CopyTo(path, d);
            }

            for (; d < path.Length; d++) path[d] = middles[d] + (path[d] - middles[d]) * factors[d];
        }

        return [.. middles.Select(m => (double)m)];
    }

    /// <summary>Verläufe nur aus der Schwankung bis zum Tag <paramref name="now"/>: kumulierte logarithmische Rendite je Tag.</summary>
    /// <param name="used">So viele Verläufe werden gebraucht. Für die übrigen fallen nur die Zufallszahlen an, damit alles danach gleich bleibt.</param>
    private static float[][] Walks(double[] logs, int now, int runs, int used, int length, Random random)
    {
        var drift = Drift(logs, now) * (1 - DriftShare) / DriftShare;
        var moves = new double[LookBack];
        for (var i = 0; i < LookBack; i++) moves[i] = logs[now - LookBack + i + 1] - logs[now - LookBack + i] - drift;
        var paths = new float[used][];
        for (var run = 0; run < used; run++)
        {
            var path = paths[run] = new float[length];
            double sum = 0;
            for (var d = 0; d < length;)
                for (int from = BlockStart(LookBack, random), i = 0; i < Block && d < length; i++, d++) path[d] = (float)(sum += moves[from + i]);
        }

        for (var skip = (runs - used) * ((length + Block - 1) / Block); skip > 0; skip--) BlockStart(LookBack, random);
        return paths;
    }

    /// <summary>Anstieg je Tag, der fortgeschrieben wird.</summary>
    private static double Drift(double[] logs, int now) => (logs[now] - logs[now - LookBack]) / LookBack * DriftShare;

    /// <summary>Verschiebt die Verläufe um die Wirkung der Einflüsse und zieht sie um ihre Mitte zusammen. Der erste Tag bleibt dabei fast unberührt, der volle Betrag gilt am Ende.</summary>
    /// <param name="own">Die Verläufe braucht danach niemand mehr; sie werden überschrieben.</param>
    private static float[][] Tilted(float[][] paths, Tilt tilt, double drift, bool own = false)
    {
        var length = paths[0].Length;
        var (line, middle, scale) = (new double[length], new double[length], new double[length]);
        for (var d = 0; d < length; d++)
        {
            line[d] = drift * (d + 1);
            (var shift, scale[d]) = tilt.At(d + 1);
            middle[d] = line[d] + shift;
        }

        var result = own ? paths : new float[paths.Length][];
        for (var run = 0; run < paths.Length; run++)
        {
            var from = paths[run];
            var to = own ? from : result[run] = new float[length];
            for (var d = 0; d < length; d++) to[d] = (float)(middle[d] + (from[d] - line[d]) * scale[d]);
        }

        return result;
    }

    private static (float[][] Paths, CycleModel.Plan[] Plans) Cycles(CycleModel model, double[] logs, int now, int runs, int length, Random random)
    {
        var mean = (logs[now] - logs[now - LookBack]) / LookBack;
        var plans = new CycleModel.Plan[runs];
        var paths = new float[runs][];
        // Ein Feld für alle Verläufe; die erste Stelle bleibt immer 0.
        var sum = new double[2 * length];
        double[] Noise(int count)
        {
            if (sum.Length < count) sum = new double[count];
            for (var d = 1; d < count;)
                for (int from = BlockStart(now, random), i = 0; i < Block && d < count; i++, d++) sum[d] = sum[d - 1] + logs[from + i + 1] - logs[from + i] - mean;
            return sum;
        }

        for (var run = 0; run < runs; run++) model.Fill(plans[run] = model.Draw(length, random), paths[run] = new float[length], Noise);
        return (paths, plans);
    }

    internal static int BlockStart(int now, Random random) => now - LookBack + random.Next(LookBack - Block + 1);

    internal readonly record struct Checked(double Inside80, double Inside50, int Count, double Off);

    /// <summary>Wie oft tiefe Kurse ab 2015 tatsächlich erreicht wurden, je Zeitraum und Chance.</summary>
    private static (int[,] Hits, int[] Count) DipHits(double[] logs, DriverModel tilts, int from, int seed)
    {
        var (hits, count) = (new int[DipHorizons, DipChances.Length], new int[DipHorizons]);
        var known = HorizonDays.Take(DipHorizons).ToArray();
        // Je geprüftem Tag und Zeitraum, ob der tiefe Kurs der jeweiligen Chance erreicht wurde.
        var tested = PastDays(from, logs.Length - HorizonDays[0], CompareEvery).Select(t =>
        {
            var lowest = Lowest(Tilted(Walks(logs, t, CompareRuns, CompareRuns, known[^1], new Random(seed + t)), tilts.At(t), Drift(logs, t), own: true));
            return known.Where(days => t + days < logs.Length).Select((days, h) =>
            {
                var actual = double.MaxValue;
                for (var d = 1; d <= days; d++) actual = Math.Min(actual, logs[t + d] - logs[t]);
                return lowest[h].Select(low => actual <= low).ToArray();
            }).ToArray();
        });
        foreach (var row in tested)
            for (var h = 0; h < row.Length; h++)
            {
                for (var c = 0; c < DipChances.Length; c++) if (row[h][c]) hits[h, c]++;
                count[h]++;
            }

        return (hits, count);
    }

    /// <summary>Frühere Tage zum Prüfen, auf alle Prozessorkerne verteilt; jeder Tag würfelt für sich, damit die Reihenfolge nichts ändert.</summary>
    private static ParallelQuery<int> PastDays(int from, int to, int every) => Enumerable.Range(0, Math.Max(0, (to - from + every - 1) / every)).Select(i => from + i * every).ToArray().Spread();

    /// <summary>Tiefe Kurse aus der Rechnung ohne Zyklus. Mit Zyklus wurden solche Kurse früher deutlich seltener erreicht als genannt, deshalb gibt es nur diese eine Rechnung.</summary>
    private static OutlookDip[] Dips((int[,] Hits, int[] Count) past, float[][] today, double price)
    {
        var lowest = Lowest(today);
        return [.. HorizonDays.Take(DipHorizons).Select((days, h) =>
        {
            double At(int c) => Rounded(price * Math.Exp(lowest[h][c]));
            double Hit(int c) => past.Count[h] == 0 ? 0 : past.Hits[h, c] / (double)past.Count[h];
            return new OutlookDip(days, At(0), At(1), At(2), Hit(0), Hit(1), Hit(2), past.Count[h]);
        })];
    }

    /// <summary>Tiefster Stand der Verläufe gegenüber heute, höchstens 0: je Zeitraum der Wert zu jeder Chance.</summary>
    private static double[][] Lowest(float[][] paths)
    {
        float[][] lows = [.. Enumerable.Range(0, DipHorizons).Select(_ => new float[paths.Length])];
        for (var run = 0; run < paths.Length; run++)
        {
            var (low, path) = (0f, paths[run]);
            for (int h = 0, d = 0; h < DipHorizons; h++)
            {
                for (; d < HorizonDays[h]; d++) if (path[d] < low) low = path[d];
                lows[h][run] = low;
            }
        }

        int[] at = [.. DipChances.Select(c => (int)Math.Round((paths.Length - 1) * c))];
        int[] ranks = [.. at.Order()];
        foreach (var row in lows) Ranks.Place(row.AsSpan(), ranks);
        return [.. lows.Select(row => at.Select(i => (double)row[i]).ToArray())];
    }

    /// <summary>Wendet die Rechnung ohne Zyklus auf frühere Tage an, jeweils nur mit den Kursen, die damals bekannt waren.</summary>
    private static Checked Check(double[] logs, DriverModel tilts, int horizon, int from, int seed)
    {
        var tested = PastDays(from, logs.Length - horizon, CheckEvery)
            .Select(t => (Ends: Five.Of(WalkEnds(logs, t, horizon, CheckRuns, new Random(seed + horizon + t))).Each(Tilting(logs, t, horizon, tilts)), Actual: logs[t + horizon] - logs[t]))
            .Select(t => (Hit: Inside(t.Ends, t.Actual), Off: Math.Abs(t.Ends.P50 - t.Actual))).ToArray();
        return tested.Length == 0 ? default : new(tested.Count(t => t.Hit.In80) / (double)tested.Length, tested.Count(t => t.Hit.In50) / (double)tested.Length, tested.Length, Median(tested.Select(t => t.Off)));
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

        return ends;
    }

    /// <summary>Wirkung der Einflüsse auf einen einzelnen Endstand. Sie ändert die Reihenfolge nicht, deshalb genügt es, sie auf die gesuchten Werte anzuwenden.</summary>
    private static Func<double, double> Tilting(double[] logs, int now, int horizon, DriverModel tilts)
    {
        var ((shift, scale), middle) = (tilts.At(now).At(horizon), Drift(logs, now) * horizon);
        return e => middle + shift + (e - middle) * scale;
    }

    private static (bool In80, bool In50) Inside(Five all, double actual) => (actual >= all.P10 && actual <= all.P90, actual >= all.P25 && actual <= all.P75);

    /// <summary>Die fünf Werte aus <see cref="Quantiles"/>; mehr braucht keine Prüfung.</summary>
    private readonly record struct Five(double P10, double P25, double P50, double P75, double P90)
    {
        public static int[] RanksOf(int count) => [.. Quantiles.Select(q => (int)Math.Round((count - 1) * q))];

        /// <summary>Ordnet <paramref name="values"/> um.</summary>
        public static Five Of(double[] values)
        {
            var at = RanksOf(values.Length);
            Ranks.Place(values.AsSpan(), at);
            return new(values[at[0]], values[at[1]], values[at[2]], values[at[3]], values[at[4]]);
        }

        public Five Each(Func<double, double> change) => new(change(P10), change(P25), change(P50), change(P75), change(P90));
        public double this[int i] => i switch { 0 => P10, 1 => P25, 2 => P50, 3 => P75, _ => P90 };
    }

    /// <summary>Alle Rechnungen an denselben früheren Tagen, ab dem ersten, an dem sich ein Zyklus fortschreiben ließ.</summary>
    private static (OutlookComparison? Comparison, Checked[] Mix, Checked[] Cycle) Compare(IReadOnlyList<double> closes, double[] logs, DriverModel tilts, DriverModel rhythm, DateOnly start, int seed)
    {
        var days = HorizonDays.Take(CheckedHorizons).ToArray();
        var length = days[^1];
        // Je Tag und Zeitraum für Mischung, Zyklus, ohne Zyklus und nur Schwankung: ob der 80- und 50-%-Bereich traf, und der Fehler.
        var rows = PastDays(LookBack, closes.Count - days[0], CompareEvery).Select(t =>
        {
            if (CycleModel.Learn([.. closes.Take(t + 1)], start) is not { } model) return null;
            var (random, calm) = (new Random(seed + t), Calm(logs, t));
            var (paths, _) = Cycles(model, logs, t, CompareRuns, length, random);
            return new CompareRow(t, days.Where(d => t + d < closes.Count).Select(d =>
            {
                var actual = logs[t + d] - logs[t];
                var plain = WalkEnds(logs, t, d, CompareRuns, random);
                double[] cycle = [.. paths.Select(p => (double)p[d - 1])];
                var mix = Squeezed(Five.Of([.. plain.Select(Tilting(logs, t, d, rhythm)), .. cycle]), d, calm);
                var alone = Five.Of(plain);
                return new[] { mix, Five.Of(cycle), alone.Each(Tilting(logs, t, d, tilts)), alone }.Select(m => (Hit: Inside(m, actual), Miss: Miss(m, actual), Off: Math.Abs(m.P50 - actual))).ToArray();
            }).ToArray());
        }).OfType<CompareRow>().ToArray();

        var (hit80, hit50, miss, count) = (new int[4, days.Length], new int[4, days.Length], new double[4, days.Length], new int[days.Length]);
        foreach (var (_, cases) in rows)
            for (var h = 0; h < cases.Length; h++)
            {
                for (var m = 0; m < 4; m++)
                {
                    hit80[m, h] += cases[h][m].Hit.In80 ? 1 : 0;
                    hit50[m, h] += cases[h][m].Hit.In50 ? 1 : 0;
                    miss[m, h] += cases[h][m].Miss;
                }

                count[h]++;
            }

        if (rows.Length == 0) return (null, [], []);
        var from = start.AddDays(rows[0].Day);
        Checked[] Of(int m) => [.. days.Select((_, h) => count[h] == 0 ? default : new Checked(hit80[m, h] / (double)count[h], hit50[m, h] / (double)count[h], count[h], Median(rows.Where(r => r.Cases.Length > h).Select(r => r.Cases[h][m].Off))))];
        // Verglichen werden die langen Zeiträume; bei kurzen unterscheiden sich die Rechnungen kaum.
        int[] compared = [days.Length - 2, days.Length - 1];
        double[] Error(int m) => [.. compared.Select(h => miss[m, h] / count[h])];
        return (count[^1] == 0 ? null : new(from, days[^2..], Error(0), Error(1), Error(2), Error(3)), Of(0), Of(1));
    }

    /// <summary>Verläufe aus Sicht eines früheren Tages, gerechnet wie die heutigen, mit <paramref name="runs"/> Durchläufen; <c>null</c>, wenn damals noch kein Zyklus zu erkennen war.</summary>
    /// <param name="cycles">Je zur Hälfte mit Zyklus.</param>
    public static float[][]? PathsAt(IReadOnlyList<double> closes, double[] logs, DriverModel tilts, DateOnly start, int t, int runs, int length, bool cycles)
    {
        var model = cycles ? CycleModel.Learn([.. closes.Take(t + 1)], start) : null;
        if (cycles && model is null) return null;
        var random = new Random(start.DayNumber + t);
        // Von beiden Rechnungen zählt nur die erste Hälfte der Verläufe; die zweite entsteht deshalb gar nicht erst.
        var used = cycles ? runs / 2 : runs;
        var walk = Tilted(Walks(logs, t, runs, used, length, random), tilts.At(t), Drift(logs, t), own: true);
        return model is null ? walk : Squeezed([.. Cycles(model, logs, t, used, length, random).Paths, .. walk], Calm(logs, t));
    }

    /// <summary>Szenarien aus Sicht früherer Tage, mit derselben Rechnung wie heute. Für Jahre gibt es zu wenige unabhängige Fälle.</summary>
    /// <param name="pathsAt">Verläufe aus Sicht eines Tages in der gefragten Länge.</param>
    public static Dictionary<string, ScenarioRecord> ScenarioChecks(IReadOnlyList<double> closes, int from, int every, Func<int, int, float[][]?> pathsAt, Action<string, int, WaveScenarios.Checked>? log = null)
    {
        var days = Enumerable.Range(0, closes.Count).Where(t => t >= from && (t - from) % every == 0 && t + CheckedScales.Min(s => s.Days) < closes.Count).ToArray();
        var found = days.Spread().Select(t => (Day: t, Checks: ScenariosAt(closes, t, days => pathsAt(t, days)))).ToArray();
        foreach (var (t, checks) in found) foreach (var (scale, check) in checks) log?.Invoke(scale, t, check);
        return Records(found.SelectMany(f => f.Checks));
    }

    /// <summary>Für Jahre gibt es zu wenige unabhängige Fälle.</summary>
    private static readonly WaveScenarios.Scale[] CheckedScales = [.. WaveScenarios.Scales.Where(s => s.Days <= 365)];

    private static (string Scale, WaveScenarios.Checked Check)[] ScenariosAt(IReadOnlyList<double> closes, int t, Func<int, float[][]?> pathsOf)
    {
        var known = CheckedScales.Where(s => t + s.Days < closes.Count).ToArray();
        if (known.Length == 0 || pathsOf(known.Max(s => s.Days)) is not { } paths) return [];
        return [.. known.Select(s => (s.Id, WaveScenarios.Check(closes, t, s, paths))).Where(c => c.Item2 is not null).Select(c => (c.Id, c.Item2!))];
    }

    private static Dictionary<string, ScenarioRecord> Records(IEnumerable<(string Scale, WaveScenarios.Checked Check)> checks) =>
        checks.GroupBy(c => c.Scale, c => c.Check).Where(g => g.Count() >= MinScenarioChecks).ToDictionary(g => g.Key, g => new ScenarioRecord(g.Count(), g.Average(c => c.Named), g.Count(c => c.Happened) / (double)g.Count(), g.Average(c => c.Inside)));

    private sealed record CompareRow(int Day, ((bool In80, bool In50) Hit, double Miss, double Off)[][] Cases);

    private sealed record LeadRow((bool In80, bool In50, double Off)[] Hits, double[][] Misses, (string Scale, WaveScenarios.Checked Check)[] Scenarios);

    /// <summary>Ein anderer Coin, geführt von Bitcoin: Treffer, Fehler neben den Rechnungen ohne Bitcoin und Szenarien, an denselben früheren Tagen.</summary>
    private static (OutlookComparison? Comparison, Checked[] Lead, Dictionary<string, ScenarioRecord> Scenarios) Compare(IReadOnlyList<double> closes, double[] logs, DriverModel tilts, BitcoinLead lead, DateOnly start)
    {
        var days = HorizonDays.Take(CheckedHorizons).ToArray();
        LeadRow? At(int t)
        {
            if (lead.Follow(logs, start, t, CompareRuns, days[^1]) is not { } follow) return null;
            var random = new Random(start.DayNumber + t);
            var ends = days.Where(d => t + d < closes.Count).Select(d =>
            {
                var actual = logs[t + d] - logs[t];
                var plain = WalkEnds(logs, t, d, CompareRuns, random);
                var led = Five.Of([.. follow.Paths.Select(p => (double)p[d - 1])]);
                var alone = Five.Of(plain);
                return (Hit: (Inside(led, actual).In80, Inside(led, actual).In50, Math.Abs(led.P50 - actual)), Miss: new[] { Miss(led, actual), Miss(alone.Each(Tilting(logs, t, d, tilts)), actual), Miss(alone, actual) });
            }).ToArray();
            return new([.. ends.Select(e => e.Hit)], [.. ends.Select(e => e.Miss)], ScenariosAt(closes, t, _ => follow.Paths));
        }

        var tested = Enumerable.Range(0, closes.Count).Where(t => t >= LookBack && (t - LookBack) % LeadEvery == 0 && t + days[0] < closes.Count).ToArray();
        var rows = tested.Spread().Select(t => (Day: t, Row: At(t))).Where(r => r.Row is not null).Select(r => (r.Day, Row: r.Row!)).ToArray();
        if (rows.Length == 0) return (null, [], []);
        Checked[] hits = [.. days.Select((_, h) => rows.Where(r => r.Row.Hits.Length > h).Select(r => r.Row.Hits[h]).ToArray()).Select(r => r.Length == 0 ? default : new Checked(r.Count(x => x.In80) / (double)r.Length, r.Count(x => x.In50) / (double)r.Length, r.Length, Median(r.Select(x => x.Off))))];
        int[] compared = [.. new[] { days.Length - 2, days.Length - 1 }.Where(h => hits[h].Count >= MinLeadChecks)];
        double[] Errors(int model) => [.. compared.Select(h => rows.Where(r => r.Row.Misses.Length > h).Average(r => r.Row.Misses[h][model]))];
        return (compared.Length == 0 ? null : new(start.AddDays(rows[0].Day), [.. compared.Select(h => days[h])], Errors(0), [], Errors(1), Errors(2)), hits, Records(rows.SelectMany(r => r.Row.Scenarios)));
    }

    /// <summary>Fehler der Spannen gegenüber dem tatsächlichen Verlauf (Quantilsverlust).</summary>
    private static double Miss(Five all, double actual)
    {
        double sum = 0;
        for (var i = 0; i < Quantiles.Length; i++) sum += all[i] is var v && actual >= v ? Quantiles[i] * (actual - v) : (1 - Quantiles[i]) * (v - actual);
        return sum / Quantiles.Length;
    }

    private static double Median(IEnumerable<double> values) => Quantile([.. values.Order()], 0.5);

    internal static double Quantile(double[] sorted, double q) => sorted[(int)Math.Round((sorted.Length - 1) * q)];

    /// <summary>Ganze Dollar ab 1.000, sonst mindestens zwei Stellen und vier gültige Ziffern.</summary>
    internal static double Rounded(double v) => v >= 1000 || v <= 0 ? Math.Round(v) : Math.Round(v, Math.Clamp(3 - (int)Math.Floor(Math.Log10(v)), 2, 15));
}
