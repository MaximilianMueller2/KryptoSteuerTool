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

    /// <summary>Monatswerte dürfen so viele Monate alt sein, Quartalswerte drei mehr.</summary>
    private const int Stale = 3;

    private static readonly DateOnly First = new(1957, 1, 1);
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <param name="Value">Wert je Monat aus damals Bekanntem.</param>
    /// <param name="Margin">So nah an der Grenze steht es „kurz davor“.</param>
    private sealed record Rule(string Id, string Area, string Name, Func<Months, double?[]> Value, double Limit, bool Above, double Margin, Func<double, string> Format, string On, string Off, string Why)
    {
        public bool Hits(double value) => Above ? value > Limit : value < Limit;
        public bool Near(double value) => !Hits(value) && Math.Abs(value - Limit) <= Margin;
    }

    /// <summary>Nur diese vier bestimmen die Zahl.</summary>
    private static readonly Rule[] Counted =
    [
        new("curve", "credit", "Yield Curve", m => m.Rolling(m.Minus(m.Of(RiskIds.Yield10), m.Of(RiskIds.Bill)), 12, w => w.Min()), 0, false, 0.25, Points,
            "In den letzten zwölf Monaten brachten kurze Staatsanleihen mehr Zinsen als lange.", "Lange Staatsanleihen brachten das ganze Jahr mehr Zinsen als kurze. Das ist der Normalfall.",
            "Kurze Zinsen über langen heißen: Die Notenbank bremst, und der Markt erwartet schwächere Zeiten. Gezeigt ist der kleinste Abstand der letzten zwölf Monate zwischen zehn Jahren und drei Monaten."),
        new("trend", "prices", "10-Month MA", m => m.Ratio(m.Shares, m.Rolling(m.Shares, 10, w => w.Average())), 0, false, 0.02, Percent,
            "US-Aktien stehen unter dem Durchschnitt der letzten zehn Monate.", "US-Aktien stehen über dem Durchschnitt der letzten zehn Monate.",
            "Große Abstürze begannen selten aus einem steigenden Markt heraus. Meist drehte der Trend vorher, und der größte Teil des Verlusts kam danach."),
        new("permits", "economy", "Building Permits", m => m.Change(m.Of(RiskIds.Permits, 1), 12), -0.1, false, 0.03, Percent,
            "In den USA werden mindestens 10 % weniger Wohnungen genehmigt als vor einem Jahr.", "Die Zahl der genehmigten Wohnungen in den USA ist nicht eingebrochen.",
            "Wohnungen werden mit Kredit gebaut. Brechen die Genehmigungen ein, leidet die Wirtschaft oft einige Monate später."),
        new("oil", "economy", "Oil Price", m => m.Change(m.Of(RiskIds.Oil, 1), 12), 0.5, true, 0.1, Percent, "Öl kostet mindestens die Hälfte mehr als vor einem Jahr.", "Öl hat sich in einem Jahr nicht sprunghaft verteuert.",
            "Ein Sprung des Ölpreises, oft durch Krieg oder Sperrung eines Seewegs, belastet fast jedes Unternehmen."),
    ];

    /// <summary>Zur Einordnung, jeweils mit eigener Bilanz; sie ändern die Zahl nicht.</summary>
    private static readonly Rule[] Others =
    [
        new("sahm", "economy", "Sahm Rule", m => m.Of(RiskIds.Sahm, 1), 0.5, true, 0.1, Points, "Die Arbeitslosigkeit steigt so schnell wie sonst nur zu Beginn einer Rezession.", "Die Arbeitslosigkeit steigt nicht auffällig.",
            "Vergleicht die Arbeitslosenquote der letzten drei Monate mit dem tiefsten Stand des Jahres davor."),
        new("inflation", "economy", "Inflation (CPI)", m => m.Change(m.Of(RiskIds.Prices, 1), 12), 0.04, true, 0.005, Percent, "Die Preise in den USA steigen schnell.", "Die Preise in den USA steigen nicht außergewöhnlich schnell.",
            "Hohe Inflation zwingt die Notenbank zu hohen Zinsen. Das drückt die Kurse und nimmt ihr Spielraum, in einer Krise zu helfen."),
        new("spread", "credit", "Credit Spread", m => m.Difference(m.Minus(m.Of(RiskIds.Corporate), m.Of(RiskIds.Yield10)), 6), 0.5, true, 0.1, Points, "Unternehmen müssen deutlich höhere Aufschläge auf ihre Schulden zahlen als vor einem halben Jahr.",
            "Die Zinsaufschläge für Unternehmen sind nicht gesprungen.", "Verlangen Geldgeber plötzlich mehr, rechnen sie mit Ausfällen. Gezeigt ist die Veränderung des Aufschlags in sechs Monaten."),
        new("premium", "credit", "Excess Bond Premium", m => m.Of(RiskIds.BondPremium, 1), 0.5, true, 0.1, Points, "Geldgeber verlangen mehr Aufschlag, als die Zahlen der Unternehmen erklären. Sie sind nervös.",
            "Geldgeber sind nicht auffällig nervös.", "Die US-Notenbank rechnet aus den Zinsen der Unternehmen heraus, was sich mit deren Lage erklären lässt. Der Rest ist Angst. Frühere Werte werden nachträglich neu berechnet."),
        new("lending", "credit", "Bank Lending Standards", m => m.Of(RiskIds.Lending, 1, 6), 20, true, 5, v => v.ToString("+0;−0;0", German) + " %", "Viele US-Banken vergeben strenger Kredite.", "Die US-Banken vergeben Kredite nicht auffällig strenger.",
            "Anteil der Banken, die strenger wurden, minus Anteil der lockereren. Wird Kredit knapp, geraten schwache Unternehmen in Not."),
        new("conditions", "credit", "Financial Conditions (NFCI)", m => m.Of(RiskIds.Conditions), 0, true, 0.1, Points, "Geld und Kredit sind knapper als im langjährigen Mittel.", "Geld und Kredit sind leichter zu haben als im langjährigen Mittel.",
            "Fasst über hundert Werte aus Geld-, Anleihe- und Aktienmarkt zusammen. Frühere Werte werden nachträglich geändert, deshalb sieht die Bilanz besser aus, als sie damals war."),
        new("valuation", "prices", "Buffett Indicator", m => m.Rank(m.Ratio(m.Of(RiskIds.Equities, 5, 6), m.Of(RiskIds.Output, 4, 6))), 0.8, true, 0.05, v => "Rang " + v.ToString("P0", German).Replace(' ', ' '),
            "US-Aktien sind im Vergleich zur Wirtschaftsleistung teurer als in den meisten Jahren zuvor.", "US-Aktien sind im Vergleich zur Wirtschaftsleistung nicht außergewöhnlich teuer.",
            "Hohe Bewertungen können Jahre anhalten und sagen nichts darüber, wann es fällt. Sie lassen aber mehr Raum nach unten. 100 % heißt: so teuer wie nie zuvor."),
        new("runup", "prices", "3-Year Return", m => m.Change(m.Shares, 36), 0.5, true, 0.05, Percent, "US-Aktien sind in drei Jahren um mehr als die Hälfte gestiegen.", "US-Aktien sind in drei Jahren nicht außergewöhnlich stark gestiegen.",
            "Studien fanden nach steilen Anstiegen einzelner Branchen mehr Abstürze. Für den ganzen Markt bestätigt sich das hier nicht."),
        new("threats", "politics", "Geopolitical Threats", m => m.Of(RiskIds.Threats), 150, true, 20, v => v.ToString("0", German), "Zeitungen schreiben ungewöhnlich viel über drohende Kriege.",
            "Drohende Kriege sind kein außergewöhnlich großes Thema.", "Zählt seit 1900 Artikel über Kriegsdrohungen, Aufmarsch, Atomwaffen und Terrorgefahr. 100 ist der Durchschnitt. Kriege und Drohungen allein ließen die Kurse früher selten abstürzen."),
        new("policy", "politics", "Economic Policy Uncertainty", m => m.Mean(RiskIds.Policy), 200, true, 25, v => v.ToString("0", German), "Zeitungen in den USA schreiben sehr viel über unsichere Wirtschaftspolitik.",
            "Unsichere Wirtschaftspolitik ist kein auffällig großes Thema.", "Zählt Artikel über Zölle, Haushalt, Steuern und Notenbank. 100 ist der Durchschnitt der Jahre 1985 bis 2009."),
    ];

    /// <returns><c>null</c>, solange zu einem der vier Zeichen Daten fehlen oder veraltet sind.</returns>
    public static CrashResult? Calculate(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today)
    {
        var months = new Months(series, today);
        if (months.Last < Warmup) return null;
        var values = Counted.Select(r => r.Value(months)).ToArray();
        int? CountAt(int t) => values.All(v => v[t] is not null) ? Counted.Where((r, i) => r.Hits(values[i][t]!.Value)).Count() : null;
        int?[] counts = [.. Enumerable.Range(0, months.Last + 1).Select(CountAt)];
        if (counts[^1] is not { } now) return null;

        var crash = Outcomes(months.Shares, months.Last);
        int[] closed = [.. Enumerable.Range(0, crash.Length).Where(t => counts[t] is not null)];
        if (closed.Length < Warmup) return null;
        var usual = closed.Average(t => crash[t] ? 1.0 : 0);
        int[][] groups = [.. Enumerable.Range(0, Counted.Length + 1).Select(n => closed.Where(t => counts[t] == n).ToArray())];
        var chances = Chances([.. groups.Select(g => g.Count(t => crash[t]))], [.. groups.Select(g => g.Length)], usual);
        RiskStep[] steps = [.. groups.Select((g, n) => new RiskStep(n, g.Length, Phases(g), g.Length == 0 ? null : g.Average(t => crash[t] ? 1.0 : 0), chances[n]))];
        var history = Backwards(counts, crash);
        return new(
            First.AddMonths(months.Last), steps[now].Chance, usual, now, [.. Counted.Select((r, i) => SignOf(r, values[i], crash)!)], [.. Others.Select(r => SignOf(r, r.Value(months), crash)).OfType<RiskSign>()], steps,
            [.. Crashes(months.Shares, months.Last, counts, history)], RecordOf(counts, crash, closed, history),
            new(First, [.. history.Select(h => First.AddMonths(h.Month).DayNumber - First.DayNumber)], [.. history.Select(h => Math.Round(h.Chance, 4))]),
            [.. Others.Where(r => r.Value(months)[^1] is null).Select(r => r.Name)]);
    }

    /// <summary>Fiel der Markt in den zwölf Monaten nach <paramref name="day"/> um 20 Prozent? <c>null</c>, solange es nicht geschah und das Jahr noch läuft.</summary>
    public static bool? Crashed(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly day, DateOnly today)
    {
        var months = new Months(series, today);
        var start = Months.Index(day);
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
        var (total, hits) = (new int[Counted.Length + 1], new int[Counted.Length + 1]);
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
        var phases = new List<bool>();
        for (var i = 0; i < alarm.Length; i++)
        {
            // Eine Lücke bis zu einem halben Jahr gehört noch zur selben Phase.
            if (i == 0 || alarm[i] - alarm[i - 1] > Gap) phases.Add(false);
            phases[^1] |= crash[alarm[i]];
        }

        return new(First.AddMonths(closed[0]).Year, closed.Length, past.Length == 0 || Error(h => h.Usual) is not (> 0 and var plain) ? 0 : 1 - Error(h => h.Chance) / plain, phases.Count, phases.Count(p => p));
    }

    private const int Gap = 6;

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

    private static RiskSign? SignOf(Rule rule, double?[] values, bool[] crash)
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

    private static string Percent(double value) => (value * 100).ToString("+0.#;−0.#;0", German) + " %";
    private static string Points(double value) => value.ToString("+0.00;−0.00;0", German);

    /// <summary>Reihen je Monat seit Januar 1957. Jeder Wert steht in dem Monat, an dessen Ende er bekannt war.</summary>
    private sealed class Months
    {
        private readonly IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> _series;

        public Months(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today)
        {
            _series = series;
            var running = Index(today);
            var prices = Group(RiskIds.Shares, g => g.Average());
            if (prices.Count > 0) Continue(prices, Group(MarketIds.LargeCapEtf, g => g.Average()));
            Last = prices.Keys.Where(k => k <= running).DefaultIfEmpty(-1).Max();
            // Reicht der Aktienindex nur bis vor einem Vierteljahr, ist er kein heutiger Stand.
            if (running - Last > Stale) Last = -1;
            Shares = [.. Enumerable.Range(0, Last + 1).Select(t => prices.TryGetValue(t, out var p) ? p : (double?)null)];
        }

        public int Last { get; }
        public double?[] Shares { get; }

        /// <summary>Letzter Wert je Monat; Lücken gelten bis zu <paramref name="keep"/> Monate mit dem Wert davor.</summary>
        /// <param name="lag">So viele Monate nach dem Berichtsmonat wird er veröffentlicht.</param>
        public double?[] Of(string id, int lag = 0, int keep = Stale)
        {
            var values = Group(id, g => g.Last());
            return [.. Enumerable.Range(0, Last + 1).Select(t => Enumerable.Range(0, keep + 1).Select(back => values.TryGetValue(t - lag - back, out var v) ? v : (double?)null).FirstOrDefault(v => v is not null))];
        }

        public double?[] Mean(string id)
        {
            var values = Group(id, g => g.Average());
            return [.. Enumerable.Range(0, Last + 1).Select(t => values.TryGetValue(t, out var v) ? v : (double?)null)];
        }

        public double?[] Minus(double?[] a, double?[] b) => [.. a.Zip(b, (x, y) => x - y)];
        public double?[] Ratio(double?[] a, double?[] b) => [.. a.Zip(b, (x, y) => x / y - 1)];
        public double?[] Change(double?[] a, int months) => [.. a.Select((x, t) => t < months ? null : x / a[t - months] - 1)];
        public double?[] Difference(double?[] a, int months) => [.. a.Select((x, t) => t < months ? null : x - a[t - months])];

        public double?[] Rolling(double?[] a, int months, Func<IEnumerable<double>, double> of) =>
            [.. a.Select((_, t) => t + 1 >= months && a[(t + 1 - months)..(t + 1)] is var w && w.All(v => v is not null) ? of(w.Select(v => v!.Value)) : (double?)null)];

        /// <summary>Anteil der bisherigen Monate mit kleinerem oder gleichem Wert, frühestens nach zwanzig Jahren.</summary>
        public double?[] Rank(double?[] a)
        {
            var before = new List<double>();
            var result = new double?[a.Length];
            for (var t = 0; t < a.Length; t++)
            {
                if (a[t] is not { } v) continue;
                before.Add(v);
                if (before.Count >= 240) result[t] = before.Count(x => x <= v) / (double)before.Count;
            }

            return result;
        }

        public static int Index(DateOnly day) => (day.Year - First.Year) * 12 + day.Month - 1;

        private SortedDictionary<int, double> Group(string id, Func<IEnumerable<double>, double> of) =>
            new(_series.GetValueOrDefault(id, []).GroupBy(p => Index(p.Day)).ToDictionary(g => g.Key, g => of(g.OrderBy(p => p.Day).Select(p => (double)p.Value))));

        /// <summary>Der Index erscheint mit Verzug; ein Fonds auf den S&amp;P 500 setzt ihn über den letzten gemeinsamen Monat bis heute fort.</summary>
        private static void Continue(SortedDictionary<int, double> prices, SortedDictionary<int, double> fund)
        {
            var end = prices.Keys.Last();
            if (!fund.TryGetValue(end, out var same) || same <= 0) return;
            var level = prices[end];
            foreach (var (month, value) in fund.Where(f => f.Key > end)) prices[month] = level * value / same;
        }
    }
}
