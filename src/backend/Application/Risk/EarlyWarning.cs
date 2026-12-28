using KryptoSteuer.Application.Assets;

namespace KryptoSteuer.Application.Risk;

/// <summary>
/// Frühwarn-Score von 0 bis 100 aus allen Zeichen: In acht Bereichen zählt der Anteil der Zeichen, die anschlagen; der Score ist das Mittel der Bereiche. So wiegt ein Bereich mit vielen Zeichen nicht mehr als einer mit wenigen.
/// Als Vorhersage war er in der Rückrechnung schwächer als die vier Zeichen des Tachos, darum steht er daneben und ändert die Chance nicht. Reine Funktionen.
/// </summary>
internal static class EarlyWarning
{
    public static readonly IReadOnlyList<string> Areas = ["credit", "valuation", "stress", "banks", "state", "economy", "world", "investors"];

    /// <summary>Grenzen der Stufen; im Nachhinein gewählt, weil sich die Häufigkeit der Abstürze dort deutlich ändert.</summary>
    public const int Raised = 25, Critical = 40;

    /// <summary>Mit weniger Bereichen wäre der Score kein Überblick.</summary>
    private const int LeastAreas = 5;

    /// <summary>Vorher fehlen den Vergleichen über drei Jahre die Werte.</summary>
    private const int Start = 48;

    private static readonly int[] Before = [24, 12, 6, 0];

    /// <param name="values">Werte je Monat zu <see cref="RiskRules.All"/>.</param>
    /// <param name="crash">Folgte dem Monat binnen eines Jahres ein Absturz?</param>
    /// <returns><c>null</c>, wenn heute zu wenige Bereiche Daten haben.</returns>
    public static WarningScore? Calculate(RiskMonths months, IReadOnlyDictionary<string, double?[]> values, bool[] crash, IReadOnlyList<PastCrash> crashes)
    {
        var rules = RiskRules.All.ToArray();
        var last = months.Last;
        bool? HitAt(RiskRule r, int t) => values[r.Id][t] is { } v ? r.Hits(v) : null;
        double? AreaAt(string area, int t)
        {
            bool[] known = [.. rules.Where(r => r.Area == area).Select(r => HitAt(r, t)).OfType<bool>()];
            return known.Length == 0 ? null : known.Count(h => h) / (double)known.Length;
        }

        double? ScoreAt(int t)
        {
            double[] known = [.. Areas.Select(a => AreaAt(a, t)).OfType<double>()];
            return t < Start || known.Length < LeastAreas ? null : known.Average() * 100;
        }

        var scores = months.Each(ScoreAt);
        if (scores[last] is not { } now) return null;
        WarningMoment MomentAt(int t, int before) =>
            new(before, scores[t], Areas.ToDictionary(a => a, a => AreaAt(a, t)), rules.ToDictionary(r => r.Id, r => HitAt(r, t)));

        int[] closed = [.. Enumerable.Range(0, crash.Length).Where(t => scores[t] is not null)];
        WarningStep StepOf(WarningLevel level, int from, int to)
        {
            int[] at = [.. closed.Where(t => LevelOf(scores[t]!.Value) == level)];
            var (phases, followed) = PhasesOf(at, crash);
            return new(level, from, to, at.Length, phases, followed, ShareOf(at, crash));
        }

        string[] Changed(bool on) => last < 3 ? [] : [.. rules.Where(r => HitAt(r, last) == on && HitAt(r, last - 3) == !on).Select(r => r.Name)];
        int[] shown = [.. Enumerable.Range(0, last + 1).Where(t => scores[t] is not null)];
        return new(
            now, LevelOf(now), last < 3 ? null : scores[last - 3], Changed(true), Changed(false),
            [.. Areas.Select(a => new WarningArea(a, rules.Count(r => r.Area == a && HitAt(r, last) == true), rules.Count(r => r.Area == a && HitAt(r, last) is not null)))],
            [StepOf(WarningLevel.Normal, 0, Raised), StepOf(WarningLevel.Raised, Raised, Critical), StepOf(WarningLevel.Critical, Critical, 100)],
            [.. crashes.Select(c => (Crash: c, Peak: Market.MonthGrid.Index(c.Peak))).Select(c => new WarningCrisis(c.Crash.Peak, c.Crash.Depth, [.. Before.Where(b => c.Peak >= b).Select(b => MomentAt(c.Peak - b, b))]))],
            MomentAt(last, 0), [.. CombosOf(months, values).Select(c => ComboOf(c, last, crash))],
            new(Market.MonthGrid.First, [.. shown.Select(t => Market.MonthGrid.First.AddMonths(t).DayNumber - Market.MonthGrid.First.DayNumber)], [.. shown.Select(t => Math.Round(scores[t]!.Value, 1))]));
    }

    public static WarningLevel LevelOf(double score) => score < Raised ? WarningLevel.Normal : score < Critical ? WarningLevel.Raised : WarningLevel.Critical;

    /// <summary>Getrennte Phasen; eine Lücke bis zu einem halben Jahr gehört noch zur selben.</summary>
    /// <returns>Zahl der Phasen und wie vielen ein Absturz folgte.</returns>
    public static (int Phases, int Followed) PhasesOf(IReadOnlyList<int> months, bool[] crash)
    {
        var phases = new List<bool>();
        for (var i = 0; i < months.Count; i++)
        {
            if (i == 0 || months[i] - months[i - 1] > CrashModel.Gap) phases.Add(false);
            phases[^1] |= crash[months[i]];
        }

        return (phases.Count, phases.Count(p => p));
    }

    private static double? ShareOf(IReadOnlyCollection<int> months, bool[] crash) => months.Count == 0 ? null : months.Average(t => crash[t] ? 1.0 : 0);

    private sealed record Side(string Name, bool?[] Hits);

    private sealed record Combo(string Id, string Name, string Why, Side[] Sides);

    private static Combo[] CombosOf(RiskMonths m, IReadOnlyDictionary<string, double?[]> values)
    {
        var rules = RiskRules.All.ToDictionary(r => r.Id);
        // Eine Seite trifft zu, sobald eines ihrer Zeichen anschlägt.
        Side Any(string name, params string[] ids) => new(name, [.. m.Each(t => ids.Select(id => values[id][t] is { } v ? rules[id].Hits(v) ? 1.0 : 0 : (double?)null).Max()).Select(v => v is { } x ? x > 0 : (bool?)null)]);
        Side When(string name, double?[] value, Func<double, bool> hits) => new(name, [.. value.Select(v => v is { } x ? hits(x) : (bool?)null)]);

        var profits = When("Fallende Unternehmensgewinne", m.Change(m.Of(FactorIds.Profits, 5, 6), 12), v => v < 0);
        var fragile = Any("Finanzsystem schon instabil", "conditions", "systemic", "lending");
        return
        [
            new("leverage", "Teure Aktien und steigende Schulden", "Viel Kredit macht aus einer Korrektur eine Krise.", [Any("Teure Aktien", "valuation", "cape"), Any("Steigende Verschuldung", "gap", "service", "credit", "corporate")]),
            new("sovereign", "Hohe Staatsschulden und steigende Zinsen", "Der Staat zahlt mehr Zinsen und verdrängt andere Schuldner.", [When("Hohe Staatsschulden", m.Rank(m.Of(RiskIds.PublicDebt, 5, 6), 120), v => v > 0.8), Any("Stark steigende Zinsen", "yields")]),
            new("contagion", "Steigende Kreditaufschläge und Stress der Banken", "Zweifel an Firmen greifen auf die Banken über.", [Any("Steigende Kreditaufschläge", "spread"), Any("Banken unter Druck", "funding", "eurobanks")]),
            new("swings", "Aktien und Anleihen schwanken stark", "Dann bieten auch Anleihen keinen ruhigen Hafen.", [Any("VIX hoch", "vix"), Any("Anleihen schwanken stark", "bonds")]),
            new("dryup", "Knappe Liquidität und steigende Schwankung", "Wer verkaufen muss, findet keine Käufer.", [Any("Knappe Liquidität", "conditions", "systemic"), When("Steigende Schwankung", m.Difference(m.Mean(RiskIds.Vix), 3), v => v > 3)]),
            new("recession", "Steigende Arbeitslosigkeit und fallende Gewinne", "So sieht eine beginnende Rezession aus.", [Any("Steigende Arbeitslosigkeit", "sahm"), profits]),
            new("crowded", "Viele Anleger auf Kredit und Verkaufsdruck", "Fallende Kurse erzwingen weitere Verkäufe.", [Any("Viel geliehenes Geld", "margin"), Any("Kurse unter dem Trend", "trend")]),
            new("credit", "Kreditausfälle und Stress der Banken", "Ersatz für private Kredite, zu denen es keine freie Reihe gibt: Ausfälle bei Firmenkrediten.", [Any("Mehr Ausfälle bei Firmenkrediten", "defaults", "losses"), Any("Banken verleihen weniger", "lending")]),
            new("disappointment", "Sehr teure Aktien und enttäuschende Gewinne", "Gilt auch für die Riesen der künstlichen Intelligenz, die einen großen Teil des Markts ausmachen.", [Any("Sehr teure Aktien", "cape"), profits]),
            new("shock", "Geopolitischer Schock in einem instabilen Finanzsystem", "Ein Schock wirkt stärker, wenn das System schon wackelt.", [Any("Geopolitischer Schock", "threats", "oil"), fragile]),
            new("triple", "Stress bei Aktien, Anleihen und Krediten zugleich", "Dann hilft keine Streuung mehr.", [Any("Aktien unter Druck", "trend", "vix"), Any("Anleihen schwanken stark", "bonds"), Any("Steigende Kreditaufschläge", "spread")]),
        ];
    }

    private static WarningCombo ComboOf(Combo combo, int last, bool[] crash)
    {
        bool? AllAt(int t) => combo.Sides.Any(s => s.Hits[t] == false) ? false : combo.Sides.All(s => s.Hits[t] == true) ? true : null;
        // Gezählt wird nur, solange zu allen Seiten Daten vorliegen.
        int[] known = [.. Enumerable.Range(Start, Math.Max(0, crash.Length - Start)).Where(t => combo.Sides.All(s => s.Hits[t] is not null))];
        int[] on = [.. known.Where(t => AllAt(t) == true)];
        var (phases, followed) = PhasesOf(on, crash);
        return new(
            combo.Id, combo.Name, combo.Why, [.. combo.Sides.Select(s => new ComboSide(s.Name, s.Hits[last]))], AllAt(last), known.Length == 0 ? 0 : Market.MonthGrid.First.AddMonths(known[0]).Year, phases, followed,
            ShareOf(on, crash), ShareOf([.. known.Except(on)], crash));
    }
}
