using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Anteile einer Stufe, zusammen 1.</summary>
public sealed record MixWeights(double Stocks, double Bonds, double Cash, double Gold)
{
    public double Of(MoneyKind kind) => kind switch { MoneyKind.Stocks => Stocks, MoneyKind.Bonds => Bonds, MoneyKind.Cash => Cash, MoneyKind.Gold => Gold, _ => 0 };
}

/// <summary>Einmaliger Betrag, sofort angelegt oder in zwölf Monatsraten; verglichen nach einem Jahr.</summary>
/// <param name="Better">So oft war sofort besser, 0,7 = 70 %.</param>
/// <param name="WorstNow">Schlechtestes Ergebnis nach einem Jahr, −0,3 = 30 % Verlust.</param>
public sealed record OneOffRecord(double Better, double WorstNow, double WorstSplit);

/// <param name="Growth">Anstieg im Jahr, vor Steuern.</param>
/// <param name="Swing">Schwankung im Jahr, logarithmisch.</param>
/// <param name="Fall">Größter Rückschlag an Monatsenden, 0,3 = 30 %.</param>
/// <param name="Losses">So oft stand nach 1, 3, 5 und 10 Jahren weniger da als eingezahlt.</param>
public sealed record MixRecord(MixLevel Level, MixWeights Weights, double Growth, double Swing, double Fall, IReadOnlyList<double> Losses, OneOffRecord OneOff);

public sealed record MixesView(DateOnly From, DateOnly To, int Months, IReadOnlyList<MixRecord> Mixes);

/// <summary>Reihen für die Messung. Aktien in Euro; Gold und der Kurs des Dollars getrennt, weil die lange Goldreihe Monatsmittel nennt.</summary>
/// <param name="World">Weltkorb an Monatsenden, siehe <see cref="LongRun.Levels"/>.</param>
/// <param name="LongRate">Zins zehnjähriger deutscher Staatsanleihen in Prozent, je Monat.</param>
/// <param name="ShortRate">Zins am Geldmarkt in Prozent, je Monat.</param>
public sealed record MixInput(IReadOnlyList<(DateOnly Month, double Level)> World, IReadOnlyList<SeriesPoint> LongRate, IReadOnlyList<SeriesPoint> ShortRate, IReadOnlyList<SeriesPoint> GoldMonthly, IReadOnlyList<SeriesPoint> GoldTrust, IReadOnlyList<SeriesPoint> UsdPerEur);

/// <summary>
/// Misst die Stufen an der Geschichte: jedes Jahr zurück auf die Anteile gebracht. Anleihen sind aus dem Zins geschätzt (acht Jahre Laufzeit), Tagesgeld bringt den Zins am Geldmarkt, nie weniger als 0. Reine Funktion, die Anteile sind gesetzt.
/// </summary>
public static class Mixes
{
    private const int LeastMonths = 240, Year = 12, Term = 8;
    /// <summary>So lange gilt der letzte bekannte Zins weiter; amtliche Zahlen kommen ein bis zwei Monate später.</summary>
    private const int RateMonths = 4;
    public static readonly IReadOnlyList<int> LossYears = [1, 3, 5, 10];

    public static readonly IReadOnlyDictionary<MixLevel, MixWeights> Weights = new Dictionary<MixLevel, MixWeights>
    {
        [MixLevel.Savings] = new(0, 0, 1, 0), [MixLevel.Cautious] = new(0.20, 0.35, 0.40, 0.05), [MixLevel.Balanced] = new(0.40, 0.35, 0.15, 0.10), [MixLevel.Growth] = new(0.60, 0.25, 0.05, 0.10), [MixLevel.Bold] = new(0.80, 0.10, 0, 0.10),
    };

    /// <returns><c>null</c> ohne genug gemeinsame Geschichte.</returns>
    public static MixesView? Measure(MixInput input)
    {
        var (longRate, shortRate) = (ByMonth(input.LongRate), ByMonth(input.ShortRate));
        var (usd, monthly, trust) = (ByMonth(input.UsdPerEur), ByMonth(input.GoldMonthly), ByMonth(input.GoldTrust));
        var (first, months) = (default(DateOnly), new List<(double Stocks, double Bonds, double Cash, double Gold)>());
        for (var i = 1; i < input.World.Count; i++)
        {
            var (month, before) = (input.World[i].Month, input.World[i - 1].Month);
            double? Change(Dictionary<DateOnly, double> of) => of.TryGetValue(month, out var now) && of.TryGetValue(before, out var then) && usd.TryGetValue(month, out var rate) && usd.TryGetValue(before, out var old) ? now / rate / (then / old) : null;
            if ((Change(trust) ?? Change(monthly)) is not { } gold || RateAt(longRate, before) is not { } y0 || RateAt(longRate, month) is not { } y1 || RateAt(shortRate, before) is not { } cash)
            {
                // Am Anfang fehlt noch etwas; später endet die Geschichte dort, statt eine Lücke zu überspringen.
                if (months.Count > 0) break;
                continue;
            }

            if (months.Count == 0) first = before;
            months.Add((input.World[i].Level / input.World[i - 1].Level, Bond(y0 / 100, y1 / 100), 1 + Math.Max(0, cash) / 1200, gold));
        }

        if (months.Count < LeastMonths) return null;
        return new(first, first.AddMonths(months.Count), months.Count, [.. Weights.Select(w => Record(w.Key, w.Value, months))]);
    }

    private static MixRecord Record(MixLevel level, MixWeights w, List<(double Stocks, double Bonds, double Cash, double Gold)> months)
    {
        var path = new double[months.Count + 1];
        (path[0], var (s, b, c, g)) = (1, (w.Stocks, w.Bonds, w.Cash, w.Gold));
        for (var i = 0; i < months.Count; i++)
        {
            var m = months[i];
            (s, b, c, g) = (s * m.Stocks, b * m.Bonds, c * m.Cash, g * m.Gold);
            var all = path[i + 1] = s + b + c + g;
            if ((i + 1) % Year == 0) (s, b, c, g) = (all * w.Stocks, all * w.Bonds, all * w.Cash, all * w.Gold);
        }

        var logs = path.Zip(path.Skip(1), (x, y) => Math.Log(y / x)).ToList();
        var mean = logs.Average();
        var (peak, fall) = (0.0, 0.0);
        foreach (var p in path) (peak, fall) = (Math.Max(peak, p), Math.Max(fall, 1 - p / Math.Max(peak, p)));
        return new(level, w, Math.Exp(mean * Year) - 1, Math.Sqrt(logs.Sum(l => (l - mean) * (l - mean)) / (logs.Count - 1) * Year), fall, [.. LossYears.Select(y => Share(path.Length - y * Year, i => path[i + y * Year] < path[i]))], OneOff(path, months));
    }

    private static double Share(int count, Func<int, bool> hit) => count <= 0 ? 0 : Enumerable.Range(0, count).Count(hit) / (double)count;

    /// <summary>Was noch wartet, liegt auf dem Tagesgeld.</summary>
    private static OneOffRecord OneOff(double[] path, List<(double Stocks, double Bonds, double Cash, double Gold)> months)
    {
        var cases = Enumerable.Range(0, path.Length - Year).Select(i =>
        {
            var (split, cash) = (0.0, 1.0);
            for (var j = 0; j < Year; j++)
            {
                split += cash / Year * path[i + Year] / path[i + j];
                cash *= months[i + j].Cash;
            }

            return (Now: path[i + Year] / path[i], Split: split);
        }).ToList();
        return new(cases.Count(c => c.Now > c.Split) / (double)cases.Count, cases.Min(c => c.Now) - 1, cases.Min(c => c.Split) - 1);
    }

    /// <summary>Ein neues Papier zum Zins <paramref name="before"/>, einen Monat später zum Zins <paramref name="now"/> bewertet.</summary>
    private static double Bond(double before, double now)
    {
        const double Month = 1 / 12.0;
        return Enumerable.Range(1, Term).Sum(k => before * Math.Pow(1 + now, Month - k)) + Math.Pow(1 + now, Month - Term);
    }

    private static Dictionary<DateOnly, double> ByMonth(IReadOnlyList<SeriesPoint> points)
    {
        var result = new Dictionary<DateOnly, double>();
        // Die Reihen sind nach Tag sortiert, der letzte Wert des Monats bleibt stehen.
        foreach (var p in points) result[new(p.Day.Year, p.Day.Month, 1)] = (double)p.Value;
        return result;
    }

    private static double? RateAt(Dictionary<DateOnly, double> rates, DateOnly month)
    {
        for (var back = 0; back <= RateMonths; back++) if (rates.TryGetValue(month.AddMonths(-back), out var rate)) return rate;
        return null;
    }
}
