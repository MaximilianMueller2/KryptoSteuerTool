namespace KryptoSteuer.Application.Bitcoin;

/// <summary>Kursbereich, der gemessen am Vergleichswert selten so günstig war, und was früher aus Käufen darin wurde.</summary>
/// <param name="From">Untere Grenze; <c>null</c> beim tiefsten Bereich.</param>
/// <param name="Rarity">Höchstens dieser Anteil aller Tage war gemessen am Vergleichswert so günstig oder günstiger.</param>
/// <param name="Days">Frühere Tage in diesem Bereich, nach denen ein Jahr vergangen ist.</param>
/// <param name="Phases">Getrennte Zeitabschnitte dahinter; einzelne Tage sind keine unabhängigen Fälle.</param>
/// <param name="UpShare">Anteil dieser Tage, nach denen der Kurs ein Jahr später höher stand.</param>
/// <param name="Gain">Mittlere Veränderung nach einem Jahr.</param>
/// <param name="Drop">Mittlerer tiefster Stand im Jahr nach dem Kauf, höchstens 0.</param>
/// <param name="Reached">Chance, dass der Kurs die obere Grenze in den Zeiträumen aus <see cref="BuyZones.ReachDays"/> erreicht; 1, wenn er schon darunter liegt.</param>
public sealed record BuyZone(double? From, double To, double Rarity, int Days, int Phases, double UpShare, double Gain, double Drop, IReadOnlyList<double> Reached);

/// <summary>Was aus Käufen an bestimmten früheren Tagen nach einem Jahr wurde.</summary>
public sealed record BuyCheck(int Days, int Phases, double UpShare, double Gain);

/// <summary>Nur in den Bereichen kaufen und sonst sparen, gegen wöchentliche Käufe gleicher Größe mit demselben Geld.</summary>
/// <param name="Better">Anteil der Zeiträume, nach denen das Vermögen aus Coins und Erspartem größer war.</param>
/// <param name="Median">Mittlerer Unterschied des Vermögens.</param>
public sealed record BuyWaiting(int Years, int Windows, double Better, double Median);

/// <summary>Wie weit sich die Zonen eines Coins an seiner Geschichte belegen lassen.</summary>
public enum BuyTrust
{
    /// <summary>In mindestens drei getrennten Phasen, und auch mit den jeweils damals bekannten Kursen.</summary>
    Good,
    /// <summary>Bisher gut, aber zu wenige getrennte Fälle.</summary>
    Thin,
    /// <summary>Günstig wurde oft noch günstiger, oder es gibt noch keinen Fall, nach dem ein Jahr vergangen ist.</summary>
    None,
}

/// <param name="Mark">realized (Realized Price) oder 200-week (200-Week MA).</param>
/// <param name="Zone">Bereich, in dem der heutige Kurs liegt; −1, wenn er darüber liegt.</param>
/// <param name="Zones">Höchster zuerst.</param>
/// <param name="Past">Alle Tage in den Zonen zusammen.</param>
/// <param name="Check">Dieselbe Regel, an jedem Tag nur mit den damals bekannten Kursen; <c>null</c> ohne genug Vorgeschichte.</param>
/// <param name="UsualUp">Anteil aller Tage, nach denen der Kurs ein Jahr später höher stand.</param>
public sealed record BuyView(
    string Mark, double MarkPrice, BuyTrust Trust, int Zone, IReadOnlyList<BuyZone> Zones, BuyCheck Past, BuyCheck? Check, double UsualUp, double UsualGain, IReadOnlyList<BuyWaiting> Waiting, DateOnly Since);

/// <summary>
/// Günstige Zonen: nur Kurse, die gemessen an einem langsamen Vergleichswert zu den günstigsten zehn Prozent aller Tage gehören. Für Bitcoin ist das der Realized Price, sonst der 200-Week MA.
/// Reine Funktion, nur Anzeige, keine Empfehlung.
/// </summary>
public static class BuyZones
{
    public static readonly IReadOnlyList<double> Rarities = [0.1, 0.05, 0.02];
    public static readonly IReadOnlyList<int> ReachDays = [90, 365];

    private const int TwoHundredWeeks = 1400, TwoYears = 730, Year = 365;

    /// <summary>Der Realized Price ändert sich langsam, aber nach einem Monat ohne neuen Wert zählt er nicht mehr.</summary>
    private const int MvrvAge = 30;

    /// <summary>So viele Tage außerhalb eines Bereichs trennen zwei Zeitabschnitte.</summary>
    private const int PhaseGap = 180;

    /// <summary>So viel günstiger als an einem gewöhnlichen Tag muss ein Kurs sein; sonst schwankt der Coin zu wenig, um von Zonen zu sprechen.</summary>
    private const double Below = 0.85;

    /// <summary>Beim Warten geht in einer Zone jede Woche dieser Teil des Ersparten in Käufe.</summary>
    private const double Spend = 0.1;
    private static readonly DateOnly CheckFrom = new(2014, 1, 1);

    /// <summary>Beim ersten Start fehlt der Realized Price noch. Zonen nach einem anderen Maßstab stünden sonst kurz da und wären dann weg.</summary>
    public static BuyView? ForBitcoin(IReadOnlyList<double> closes, DateOnly start, IReadOnlyList<SeriesPoint> mvrv) => mvrv.Count == 0 ? null : Calculate(closes, start, mvrv);

    /// <param name="mvrv">Verhältnis von Kurs zu Realized Price je Tag; leer, wenn unbekannt.</param>
    /// <param name="from">Erster Tag, der zählt; bei Coins 2014, weil der Markt davor winzig war.</param>
    public static BuyView? Calculate(IReadOnlyList<double> closes, DateOnly start, IReadOnlyList<SeriesPoint> mvrv, DateOnly? from = null)
    {
        var first = Math.Max(TwoYears - 1, (from ?? CheckFrom).DayNumber - start.DayNumber);
        if (closes.Count < first + TwoYears) return null;
        var realized = Realized(closes, start, mvrv);
        var mark = realized[^1] is null ? "200-week" : "realized";
        var line = realized[^1] is null ? Average(closes) : realized;

        // Verhältnis zum Vergleichswert je Tag; NaN, solange er fehlt.
        var ratios = closes.Select((c, i) => i < first || line[i] is not { } l ? double.NaN : c / l).ToArray();
        double[] sorted = [.. ratios.Where(r => !double.IsNaN(r)).Order()];
        if (sorted.Length < TwoYears) return null;
        var limits = Rarities.Select(r => PriceOutlook.Quantile(sorted, r)).ToArray();
        if (limits[0] > PriceOutlook.Quantile(sorted, 0.5) * Below) return null;

        var days = Enumerable.Range(0, closes.Count - Year).Where(i => !double.IsNaN(ratios[i])).ToArray();
        var lows = YearLows(closes);
        var zones = limits.Select((limit, z) =>
        {
            var low = z + 1 < limits.Length ? limits[z + 1] : (double?)null;
            var (count, phases, up, gain) = Of(closes, [.. days.Where(i => ratios[i] <= limit && (low is null || ratios[i] > low))], lows, out var drop);
            double Price(double ratio) => PriceOutlook.Rounded(ratio * line[^1]!.Value);
            return new BuyZone(low is { } l ? Price(l) : null, Price(limit), Rarities[z], count, phases, up, gain, drop, []);
        }).ToArray();
        var usual = Of(closes, days, lows, out _);
        var past = Of(closes, [.. days.Where(i => ratios[i] <= limits[0])], lows, out _);
        var check = Check(closes, ratios, lows);
        var known = Enumerable.Range(first, closes.Count - first).First(i => !double.IsNaN(ratios[i]));
        return new(mark, PriceOutlook.Rounded(line[^1]!.Value), TrustOf(past, check), limits.Count(l => ratios[^1] <= l) - 1, zones, past, check, usual.UpShare, usual.Gain,
            [.. new[] { 2, 4 }.Select(y => Waiting(closes, ratios, limits[0], known, y)).Where(w => w.Windows > 0)], start.AddDays(known));
    }

    public static BuyTrust TrustOf(BuyCheck past, BuyCheck? check) =>
        past.Days == 0 || past.UpShare < 0.75 || check is { UpShare: < 0.75 } ? BuyTrust.None : past.Phases >= 3 && check is { Phases: >= 2 } ? BuyTrust.Good : BuyTrust.Thin;

    private static BuyCheck Of(IReadOnlyList<double> closes, int[] days, double[] lows, out double drop)
    {
        drop = 0;
        if (days.Length == 0) return new(0, 0, 0, 0);
        double[] gains = [.. days.Select(i => closes[i + Year] / closes[i] - 1).Order()];
        drop = PriceOutlook.Quantile([.. days.Select(i => lows[i] / closes[i] - 1).Order()], 0.5);
        return new(days.Length, 1 + days.Zip(days.Skip(1)).Count(p => p.Second - p.First > PhaseGap), gains.Count(g => g > 0) / (double)gains.Length, PriceOutlook.Quantile(gains, 0.5));
    }

    /// <summary>Tiefster Kurs im Jahr ab jedem Tag, in einem Durchgang von hinten: In der Schlange stehen nur Tage, die noch ein Tiefststand werden können.</summary>
    private static double[] YearLows(IReadOnlyList<double> closes)
    {
        var lows = new double[closes.Count];
        var queue = new int[closes.Count];
        var (head, tail) = (0, 0);
        for (var i = closes.Count - 1; i >= 0; i--)
        {
            while (tail > head && closes[queue[tail - 1]] >= closes[i]) tail--;
            queue[tail++] = i;
            if (queue[head] > i + Year) head++;
            lows[i] = closes[queue[head]];
        }

        return lows;
    }

    /// <summary>Oberste Grenze an jedem früheren Tag nur aus den Tagen davor, sobald zwei Jahre bekannt sind.</summary>
    private static BuyCheck? Check(IReadOnlyList<double> closes, double[] ratios, double[] lows)
    {
        var before = new List<double>();
        var bought = new List<int>();
        for (var i = 0; i < closes.Count - Year; i++)
        {
            if (double.IsNaN(ratios[i])) continue;
            if (before.Count >= TwoYears && ratios[i] <= before[(int)Math.Round((before.Count - 1) * Rarities[0])]) bought.Add(i);
            var at = before.BinarySearch(ratios[i]);
            before.Insert(at < 0 ? ~at : at, ratios[i]);
        }

        return bought.Count == 0 ? null : Of(closes, [.. bought], lows, out _);
    }

    private static BuyWaiting Waiting(IReadOnlyList<double> closes, double[] ratios, double limit, int first, int years)
    {
        var differences = new List<double>();
        for (var from = first; from + years * Year <= closes.Count; from += 30)
        {
            double saved = 0, coins = 0, equal = 0;
            for (var i = from; i < from + years * Year; i += 7)
            {
                (saved, equal) = (saved + 1, equal + 1 / closes[i]);
                if (!(ratios[i] <= limit)) continue;
                var amount = Math.Min(saved, Math.Max(1, saved * Spend));
                (saved, coins) = (saved - amount, coins + amount / closes[i]);
            }

            var last = closes[from + years * Year - 1];
            differences.Add((coins * last + saved) / (equal * last) - 1);
        }

        differences.Sort();
        return new(years, differences.Count, differences.Count(d => d > 1e-6) / (double)Math.Max(1, differences.Count), differences.Count == 0 ? 0 : differences[differences.Count / 2]);
    }

    /// <summary>200-Week MA; bei jüngeren Coins der Durchschnitt seit Beginn, sobald er zwei Jahre umfasst.</summary>
    private static double?[] Average(IReadOnlyList<double> closes)
    {
        var line = new double?[closes.Count];
        double sum = 0;
        for (var i = 0; i < line.Length; i++)
        {
            sum += closes[i] - (i >= TwoHundredWeeks ? closes[i - TwoHundredWeeks] : 0);
            if (i >= TwoYears - 1) line[i] = sum / Math.Min(i + 1, TwoHundredWeeks);
        }

        return line;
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
}
