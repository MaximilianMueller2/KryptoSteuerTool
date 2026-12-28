using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Equities;

/// <summary>Die fünf Fragen: Wächst es? Verdient es gut? Ist es teuer? Ist es solide? Wie stark schwankt es?</summary>
public enum CheckId { Growth, Profit, Price, Solid, Calm }

/// <summary>Warum eine Skala fehlt.</summary>
public enum CheckGap { NoNumbers, NoPrice, NoPrices, Loss, Shares, Bank, NoRate }

public enum CheckWarning { Accruals, Dilution, NegativeEquity }

/// <param name="Score">Beitrag zur Skala von 0 (schwach) bis 100 (stark); <c>null</c>, wenn der Wert nur dabeisteht.</param>
public sealed record CheckReading(string Id, double Value, double? Score);

/// <param name="Position">0 (schwach, teuer, unruhig) bis 100 (stark, günstig, ruhig); <c>null</c>, wenn etwas fehlt.</param>
public sealed record CheckQuestion(CheckId Id, double? Position, CheckGap? Missing, IReadOnlyList<CheckReading> Readings);

/// <summary>Was der Kurs verlangt: So stark müsste der freie Geldzufluss zehn Jahre lang wachsen.</summary>
/// <param name="PastPercent">Umsatzwachstum je Jahr zuletzt.</param>
public sealed record ImpliedGrowth(double GrowthPercent, double? PastPercent);

public sealed record CompanyCheck(IReadOnlyList<CheckQuestion> Questions, decimal? MarketCapUsd, ImpliedGrowth? Implied, IReadOnlyList<CheckWarning> Warnings);

/// <param name="UsdPerUnit">US-Dollar je Einheit der Währung des Berichts.</param>
/// <param name="Closes">Tagesschlusskurse, ältester zuerst.</param>
public sealed record CheckInput(CompanyNumbers? Numbers, decimal? PriceUsd, decimal? UsdPerUnit, string Sector, IReadOnlyList<SeriesPoint> Closes);

/// <summary>Ordnet die Zahlen eines Unternehmens ein. Die Stützstellen der Skalen sind gesetzt, nicht zurückgerechnet; einen Gesamtwert gibt es mit Absicht nicht. Reine Funktion.</summary>
public static class CompanyChecks
{
    public const string Banks = "Banken und Versicherer", Property = "Immobilien";
    /// <summary>Annahmen hinter „Was der Kurs verlangt“: gewünschte Rendite und Wachstum nach zehn Jahren.</summary>
    public const double Discount = 0.08, Forever = 0.025;
    /// <summary>Der Betriebsgewinn steht vor Steuern; mit diesem üblichen Satz wird er mit dem Gewinn vergleichbar.</summary>
    private const double Tax = 0.22;
    private const int Horizon = 10, MinMoves = 60, TradingDays = 252;
    /// <summary>Mehr als so viel Änderung der Aktienzahl in einem Jahr ist fast immer ein Split oder ein Zusammenlegen.</summary>
    private const double Split = 1.4;
    private static readonly decimal[] SplitRatios = [2, 3, 4, 5, 6, 8, 10, 15, 20, 25, 50];

    public static CompanyCheck Of(CheckInput input)
    {
        var (n, now) = (input.Numbers, input.Numbers?.Latest);
        var bank = input.Sector == Banks;
        var (closes, split) = Unsplit(input.Closes);
        var (cap, gap) = CapOf(input);
        // Nach einem Split gilt die gemeldete Aktienzahl erst mit dem nächsten Bericht wieder.
        if (now is not null && split > now.End) (cap, gap) = (null, CheckGap.Shares);
        // Marktwert in der Währung des Berichts, damit er zu Umsatz und Gewinn passt.
        var local = cap is { } c && input.UsdPerUnit is > 0 and var rate ? (double)(c / rate) : (double?)null;
        var fcf = now?.OperatingCash - now?.Capex;
        var past = n is null ? null : Growth(n.Years, y => y.Revenue);
        CheckQuestion[] questions =
        [
            now is null ? Missing(CheckId.Growth) : Question(CheckId.Growth, GrowthOf(n!, past)),
            now is null ? Missing(CheckId.Profit) : Question(CheckId.Profit, ProfitOf(n!, now, fcf, bank)),
            now is null ? Missing(CheckId.Price) : PriceOf(now, local, gap, fcf, bank),
            now is null ? Missing(CheckId.Solid) : SolidOf(now, bank),
            CalmOf(closes),
        ];
        return new(questions, cap, bank || input.Sector == Property || local is null || fcf is not > 0 ? null : new(Math.Round(Required((double)fcf, local.Value) * 100, 1), past), n is null ? [] : [.. WarningsOf(n)]);
    }

    private static CheckQuestion Missing(CheckId id) => new(id, null, CheckGap.NoNumbers, []);

    private static CheckQuestion Question(CheckId id, IReadOnlyList<CheckReading> readings) =>
        readings.Where(r => r.Score is not null).Select(r => r.Score!.Value).ToArray() is { Length: > 0 } scores ? new(id, Math.Round(scores.Average()), null, readings) : new(id, null, CheckGap.NoNumbers, readings);

    /// <summary>Geradlinig zwischen den Stützstellen (Wert, Punkte), davor und danach der Rand.</summary>
    public static double Along(double value, params ReadOnlySpan<(double At, double Score)> stops)
    {
        if (value <= stops[0].At) return stops[0].Score;
        for (var i = 1; i < stops.Length; i++)
            if (value <= stops[i].At) return stops[i - 1].Score + (value - stops[i - 1].At) / (stops[i].At - stops[i - 1].At) * (stops[i].Score - stops[i - 1].Score);
        return stops[^1].Score;
    }

    private static double? Percent(decimal? part, decimal? whole) => part is { } p && whole is > 0 and var w ? (double)(p / w) * 100 : null;

    /// <summary>Wachstum je Jahr in Prozent über höchstens fünf, mindestens drei Jahre; nur zwischen zwei positiven Werten.</summary>
    private static double? Growth(IReadOnlyList<CompanyPeriod> years, Func<CompanyPeriod, decimal?> of)
    {
        var known = years.TakeLast(6).Where(y => of(y) is not null).ToArray();
        if (known.Length < 2 || of(known[0]) is not > 0 || of(known[^1]) is not > 0) return null;
        var span = (known[^1].End.DayNumber - known[0].End.DayNumber) / 365.25;
        return span < 2.9 ? null : (Math.Pow((double)(of(known[^1])!.Value / of(known[0])!.Value), 1 / span) - 1) * 100;
    }

    private static List<CheckReading> GrowthOf(CompanyNumbers n, double? past)
    {
        var list = new List<CheckReading>();
        if (past is { } revenue) list.Add(new("revenueGrowth", revenue, Along(revenue, (-5, 0), (0, 25), (5, 50), (12, 75), (25, 100))));
        if (Growth(n.Years, y => y.NetIncome) is { } profit) list.Add(new("profitGrowth", profit, Along(profit, (-10, 0), (0, 25), (7, 50), (15, 75), (30, 100))));
        if (n.Years.Count > 1 && n.Latest!.Revenue is { } now && n.Years.LastOrDefault(y => y.End.DayNumber < n.Latest.End.DayNumber - 300)?.Revenue is > 0 and var before)
            list.Add(new("revenueLately", (double)(now / before - 1) * 100, null));
        return list;
    }

    private static List<CheckReading> ProfitOf(CompanyNumbers n, CompanyPeriod now, decimal? fcf, bool bank)
    {
        var list = new List<CheckReading>();
        void Add(string id, double? value, params ReadOnlySpan<(double, double)> stops)
        {
            if (value is { } v) list.Add(new(id, v, stops.Length == 0 ? null : Along(v, stops)));
        }

        if (bank)
        {
            Add("roe", Percent(now.NetIncome, now.Equity), (0, 0), (5, 30), (10, 55), (15, 75), (20, 95));
            Add("netMargin", Percent(now.NetIncome, now.Revenue));
            return list;
        }

        Add("operatingMargin", Percent(now.OperatingIncome, now.Revenue), (0, 0), (5, 35), (12, 60), (25, 90), (35, 100));
        if (now.OperatingIncome is null) Add("netMargin", Percent(now.NetIncome, now.Revenue), (0, 0), (4, 35), (9, 60), (20, 90), (28, 100));
        Add("grossToAssets", Percent(now.GrossProfit, now.Assets), (0, 0), (15, 35), (30, 60), (50, 85), (70, 100));
        Add("fcfMargin", Percent(fcf, now.Revenue), (-5, 0), (0, 15), (5, 45), (12, 70), (25, 95));
        var before = n.Years.TakeLast(5).Select(y => Percent(y.OperatingIncome, y.Revenue)).OfType<double>().ToArray();
        if (before.Length >= 3) Add("operatingMarginAverage", before.Average());
        Add("roe", Percent(now.NetIncome, now.Equity));
        return list;
    }

    private static (decimal? Cap, CheckGap? Gap) CapOf(CheckInput input)
    {
        if (input.PriceUsd is not > 0) return (null, CheckGap.NoPrice);
        if (input.Numbers is not { Shares: > 0 and var shares }) return (null, CheckGap.Shares);
        // Bei mehreren Aktiengattungen passt die gemeldete Zahl manchmal nicht zum Kurs.
        if (input.Numbers.Latest?.DilutedShares is > 0 and var diluted && Math.Max(shares / diluted, diluted / shares) > 1.5m) return (null, CheckGap.Shares);
        return (input.PriceUsd * shares, input.UsdPerUnit is > 0 ? null : CheckGap.NoRate);
    }

    private static CheckQuestion PriceOf(CompanyPeriod now, double? cap, CheckGap? gap, decimal? fcf, bool bank)
    {
        if (cap is not { } value) return new(CheckId.Price, null, gap ?? CheckGap.NoPrice, []);
        var list = new List<CheckReading>();
        double Yield(double percent) => Along(percent, (0, 0), (2, 15), (4, 40), (6, 60), (9, 85), (12, 100));
        var profit = (double?)now.NetIncome;
        // Weniger als zwei Jahresgewinne kostet kein großes Unternehmen: Dann passen Aktienzahl und Kurs nicht zusammen.
        if (profit > value / 2) return new(CheckId.Price, null, CheckGap.Shares, []);
        if (profit > 0) list.Add(new("pe", value / profit.Value, Yield(profit.Value / value * 100)));
        if (!bank && fcf is { } free) list.Add(new("fcfYield", (double)free / value * 100, Yield((double)free / value * 100)));
        if (!bank && now is { OperatingIncome: > 0, Debt: { } debt, Cash: { } cash } && value + (double)(debt - cash) is > 0 and var whole)
            list.Add(new("evEbit", whole / (double)now.OperatingIncome!.Value, Yield((double)now.OperatingIncome.Value / whole * 100 * (1 - Tax))));
        if (now.Revenue is > 0) list.Add(new("ps", value / (double)now.Revenue.Value, null));
        if (now.Equity is > 0) list.Add(new("pb", value / (double)now.Equity.Value, null));
        return profit is > 0 ? Question(CheckId.Price, list) : new(CheckId.Price, null, profit is null ? CheckGap.NoNumbers : CheckGap.Loss, list);
    }

    private static CheckQuestion SolidOf(CompanyPeriod now, bool bank)
    {
        var list = new List<CheckReading>();
        if (Percent(now.Equity, now.Assets) is { } equity) list.Add(new("equityRatio", equity, null));
        if (bank) return new(CheckId.Solid, null, CheckGap.Bank, list);
        if (now is { Debt: { } debt, Cash: { } cash, OperatingCash: { } inflow })
        {
            var net = (double)(debt - cash);
            // Schulden ohne Geldzufluss lassen sich nicht zurückzahlen.
            if (net <= 0) list.Insert(0, new("netCash", -net, 100));
            else if (inflow <= 0) list.Insert(0, new("debtYears", 99, 0));
            else list.Insert(0, new("debtYears", net / (double)inflow, Along(net / (double)inflow, (0, 100), (1, 80), (2.5, 55), (4, 35), (6, 15), (8, 0))));
        }

        if (now is { OperatingIncome: { } profit, Interest: > 0 and var interest }) list.Add(new("interestCover", (double)(profit / interest), Along((double)(profit / interest), (1, 0), (3, 35), (6, 60), (12, 85), (20, 100))));
        if (now is { CurrentAssets: { } assets, CurrentLiabilities: > 0 and var due }) list.Add(new("currentRatio", (double)(assets / due), Along((double)(assets / due), (0.5, 10), (1, 45), (1.5, 70), (2.5, 100))));
        return Question(CheckId.Solid, list);
    }

    /// <summary>Rechnet Aktiensplits heraus: Ein Tagessprung auf fast genau ein Halb, ein Drittel oder ein Zehntel (oder das Vielfache) ist kein Kurssturz.</summary>
    private static (IReadOnlyList<SeriesPoint> Closes, DateOnly? Split) Unsplit(IReadOnlyList<SeriesPoint> closes)
    {
        var (clean, factor, last) = (closes.ToArray(), 1m, (DateOnly?)null);
        for (var i = clean.Length - 2; i >= 0; i--)
        {
            if (closes[i].Value > 0 && closes[i + 1].Value > 0)
            {
                var ratio = closes[i].Value / closes[i + 1].Value;
                if (SplitRatios.FirstOrDefault(r => Math.Abs((ratio >= 1 ? ratio : 1 / ratio) / r - 1) < 0.05m) is > 0 and var by)
                {
                    factor *= ratio >= 1 ? by : 1 / by;
                    last ??= closes[i + 1].Day;
                }
            }

            clean[i] = closes[i] with { Value = closes[i].Value / factor };
        }

        return (clean, last);
    }

    private static CheckQuestion CalmOf(IReadOnlyList<SeriesPoint> closes)
    {
        // Kontrakte laufen am Wochenende weiter, die Börse nicht.
        var days = closes.Where(c => c.Value > 0 && c.Day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).TakeLast(TradingDays + 1).ToArray();
        var moves = days.Zip(days.Skip(1)).Where(p => p.Second.Day.DayNumber - p.First.Day.DayNumber <= 5).Select(p => Math.Log((double)(p.Second.Value / p.First.Value))).ToArray();
        if (moves.Length < MinMoves) return new(CheckId.Calm, null, CheckGap.NoPrices, []);
        var mean = moves.Average();
        var volatility = Math.Sqrt(moves.Sum(m => (m - mean) * (m - mean)) / (moves.Length - 1) * TradingDays) * 100;
        var (high, fall) = (0m, 0m);
        foreach (var d in days)
        {
            high = Math.Max(high, d.Value);
            fall = Math.Min(fall, d.Value / high - 1);
        }

        return Question(CheckId.Calm, [new("volatility", volatility, Along(volatility, (12, 100), (25, 70), (40, 35), (60, 10), (80, 0))), new("worstFall", (double)fall * 100, null), new("days", days[^1].Day.DayNumber - days[0].Day.DayNumber, null)]);
    }

    /// <summary>Heutiger Wert eines freien Geldzuflusses, der zehn Jahre lang um <paramref name="growth"/> und danach um 2,5 % wächst.</summary>
    public static double Worth(double fcf, double growth)
    {
        var (sum, flow, factor) = (0.0, fcf, 1.0);
        for (var year = 1; year <= Horizon; year++)
        {
            flow *= 1 + growth;
            factor /= 1 + Discount;
            sum += flow * factor;
        }

        return sum + flow * (1 + Forever) / (Discount - Forever) * factor;
    }

    private static double Required(double fcf, double value)
    {
        var (low, high) = (-0.3, 0.6);
        for (var i = 0; i < 50; i++)
        {
            var middle = (low + high) / 2;
            if (Worth(fcf, middle) < value) low = middle;
            else high = middle;
        }

        return (low + high) / 2;
    }

    private static IEnumerable<CheckWarning> WarningsOf(CompanyNumbers n)
    {
        var last = n.Years.TakeLast(3).ToArray();
        if (last.Length == 3 && last.All(y => y is { NetIncome: not null, OperatingCash: not null }) && last.Sum(y => y.NetIncome!.Value) is > 0 and var profit && last.Sum(y => y.OperatingCash!.Value) < profit * 0.8m) yield return CheckWarning.Accruals;
        var shares = n.Years.TakeLast(4).Select(y => (double?)y.DilutedShares).ToArray();
        if (shares.Length == 4 && shares.All(s => s > 0) && shares.Zip(shares.Skip(1)).All(p => p.Second / p.First is < Split and > 1 / Split) && Math.Pow((shares[^1] / shares[0])!.Value, 1 / 3.0) > 1.03) yield return CheckWarning.Dilution;
        if (n.Latest?.Equity < 0) yield return CheckWarning.NegativeEquity;
    }
}
