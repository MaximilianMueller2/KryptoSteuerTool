namespace KryptoSteuer.Application.Bitcoin;

/// <param name="Id">two-year (2-Year MA), 200-week (200-Week MA) oder realized (Realized Price).</param>
public sealed record DcaMark(string Id, double Price);

/// <summary>Kursbereich zwischen zwei Marken und was früher aus Käufen darin wurde.</summary>
/// <param name="From">Untere Grenze; <c>null</c> bei der tiefsten Stufe.</param>
/// <param name="To">Obere Grenze; <c>null</c> bei der höchsten Stufe.</param>
/// <param name="Factor">Vielfaches der üblichen Rate.</param>
/// <param name="Days">Frühere Tage in dieser Stufe, nach denen ein Jahr vergangen ist.</param>
/// <param name="Phases">Getrennte Zeitabschnitte dahinter; einzelne Tage sind keine unabhängigen Fälle.</param>
/// <param name="UpShare">Anteil dieser Tage, nach denen der Kurs ein Jahr später höher stand.</param>
public sealed record DcaStage(double? From, double? To, double Factor, int Days, int Phases, double UpShare);

/// <summary>Gestaffelte gegen gleich große wöchentliche Käufe über denselben Zeitraum.</summary>
/// <param name="Cheaper">Anteil der Zeiträume, in denen gestaffelte Käufe im Schnitt billiger waren.</param>
/// <param name="Median">Mittlerer Unterschied des Durchschnittspreises; negativ heißt billiger.</param>
public sealed record DcaRecord(int Years, int Windows, double Cheaper, double Median);

/// <param name="Stage">Heutige Stufe: so viele Marken liegen über dem Kurs.</param>
/// <param name="Marks">Höchste zuerst.</param>
/// <param name="Stages">Teuerste zuerst, eine mehr als Marken.</param>
/// <param name="UsualUp">Anteil aller Tage, nach denen der Kurs ein Jahr später höher stand.</param>
public sealed record DcaView(int Stage, IReadOnlyList<DcaMark> Marks, IReadOnlyList<DcaStage> Stages, double UsualUp, DateOnly Since, IReadOnlyList<DcaRecord> Records);

/// <summary>
/// Kaufstufen für regelmäßige Käufe: Je mehr der drei Marken 2-Year MA, 200-Week MA und Realized Price über dem Kurs liegen, desto günstiger ist Bitcoin gemessen an seiner Geschichte.
/// Reine Funktion, nur Anzeige, keine Empfehlung.
/// </summary>
public static class DcaPlan
{
    private const int TwoYears = 730, TwoHundredWeeks = 1400, Year = 365;
    private const double Least = 0.5, Most = 2;

    /// <summary>Der Realized Price ändert sich langsam, aber nach einem Monat ohne neuen Wert zählt er nicht mehr.</summary>
    private const int MvrvAge = 30;

    /// <summary>So viele Tage außerhalb einer Stufe trennen zwei Zeitabschnitte.</summary>
    private const int PhaseGap = 180;
    private static readonly DateOnly CheckFrom = new(2015, 1, 1);

    /// <param name="mvrv">Verhältnis von Kurs zu Realized Price je Tag.</param>
    public static DcaView? Calculate(IReadOnlyList<double> closes, DateOnly start, IReadOnlyList<SeriesPoint> mvrv)
    {
        if (closes.Count < TwoHundredWeeks + 2 * Year) return null;
        List<(string Id, double?[] Line)> lines = [("two-year", BitcoinIndicators.Sma(closes, TwoYears)), ("200-week", BitcoinIndicators.Sma(closes, TwoHundredWeeks))];
        var realized = Realized(closes, start, mvrv);
        if (realized[^1] is not null) lines.Add(("realized", realized));

        var first = Math.Max(TwoHundredWeeks - 1, CheckFrom.DayNumber - start.DayNumber);
        // Stufe je Tag oder −1, solange eine Marke fehlt.
        var stages = closes.Select((c, i) => i < first || lines.Any(l => l.Line[i] is null) ? -1 : lines.Count(l => c < l.Line[i])).ToArray();
        var marks = lines.Select(l => new DcaMark(l.Id, PriceOutlook.Rounded(l.Line[^1]!.Value))).OrderByDescending(m => m.Price).ToArray();
        double Factor(int stage) => Least + (Most - Least) * stage / marks.Length;

        var checkedDays = Enumerable.Range(0, closes.Count - Year).Where(i => stages[i] >= 0).ToArray();
        bool Up(int i) => closes[i + Year] > closes[i];
        double Share(int[] days) => days.Length == 0 ? 0 : days.Count(Up) / (double)days.Length;
        var views = Enumerable.Range(0, marks.Length + 1).Select(s =>
        {
            var days = checkedDays.Where(i => stages[i] == s).ToArray();
            var phases = days.Length == 0 ? 0 : 1 + days.Zip(days.Skip(1)).Count(p => p.Second - p.First > PhaseGap);
            return new DcaStage(s < marks.Length ? marks[s].Price : null, s > 0 ? marks[s - 1].Price : null, Factor(s), days.Length, phases, Share(days));
        }).ToArray();
        var known = Array.FindIndex(stages, s => s >= 0);
        return known < 0 ? null : new(stages[^1], marks, views, Share(checkedDays), start.AddDays(known), [.. new[] { 1, 2 }.Select(y => Compare(closes, stages, known, y, Factor))]);
    }

    private static double?[] Realized(IReadOnlyList<double> closes, DateOnly start, IReadOnlyList<SeriesPoint> mvrv)
    {
        var line = new double?[closes.Count];
        foreach (var p in mvrv)
            if (p.Value > 0 && p.Day.DayNumber - start.DayNumber is var i && i >= 0 && i < closes.Count) line[i] = closes[i] / (double)p.Value;
        for (int i = 1, age = 0; i < line.Length; i++)
        {
            age = line[i] is null ? age + 1 : 0;
            if (age is > 0 and <= MvrvAge) line[i] = line[i - 1];
        }

        return line;
    }

    /// <summary>Wöchentliche Käufe ab jedem 30. Tag; die Stufe des Kauftags bestimmt den Betrag.</summary>
    private static DcaRecord Compare(IReadOnlyList<double> closes, int[] stages, int first, int years, Func<int, double> factor)
    {
        var differences = new List<double>();
        for (var from = first; from + years * Year <= closes.Count; from += 30)
        {
            double paid = 0, coins = 0, weeks = 0, equal = 0;
            for (var i = from; i < from + years * Year; i += 7)
            {
                if (stages[i] < 0) continue;
                var amount = factor(stages[i]);
                (paid, coins, weeks, equal) = (paid + amount, coins + amount / closes[i], weeks + 1, equal + 1 / closes[i]);
            }

            differences.Add(paid / coins / (weeks / equal) - 1);
        }

        differences.Sort();
        return new(years, differences.Count, differences.Count(d => d < -1e-6) / (double)Math.Max(1, differences.Count), differences.Count == 0 ? 0 : differences[differences.Count / 2]);
    }
}
