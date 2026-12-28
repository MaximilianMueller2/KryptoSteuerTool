using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Application.Assets;

/// <param name="Points">Beitrag in Prozentpunkten; alle Teile zusammen ergeben genau die Veränderung.</param>
public sealed record ReturnPart(string Id, double Points);

/// <summary>Woher die Entwicklung eines Zeitraums kam.</summary>
/// <param name="Total">Veränderung in Euro in Prozent.</param>
/// <param name="Rate">Veränderung der Währung gegenüber dem Euro in Prozent; <c>null</c>, wenn der Markt keine einzelne hat.</param>
public sealed record ReturnSplit(string Period, DateOnly From, DateOnly To, double Total, double? Rate, IReadOnlyList<ReturnPart> Parts);

/// <summary>Zerlegt die Entwicklung in Kurs, Ausschüttungen und Währung. Reine Funktion.</summary>
public static class ReturnSplits
{
    /// <summary>Kurs in Landeswährung, Kurs samt Wechselkursen (mehrere Währungen), Ausschüttungen, Währung; bei den USA steckt der Kurs in Gewinnen und Bewertung.</summary>
    public const string Price = "price", Mixed = "mixed", Payout = "payout", Currency = "currency", Earnings = "earnings", Valuation = "valuation";

    /// <summary>Länger zurück darf ein Wert nicht liegen, sonst beschreibt er einen anderen Zeitraum.</summary>
    private const int Stale = 10, StaleMonthly = 45;

    /// <summary>Dieselben Zeiträume wie in der Marktlage: Tageskurse nach Tagen, Monatswerte nach Monaten.</summary>
    private static readonly (string Id, int Days, int Months)[] Periods = [("month", 30, 1), ("quarter", 90, 3), ("year", 365, 12), ("five", 1826, 60)];

    /// <param name="Value">Kurs in US-Dollar ohne Ausschüttungen.</param>
    /// <param name="Total">Mit wieder angelegten Ausschüttungen; <c>null</c>, wenn es keine gibt oder die Quelle sie nicht nennt.</param>
    /// <param name="UsdPerEur">Ohne sie gibt es keine Aufteilung.</param>
    /// <param name="PerEuro">Landeswährung je Euro; leer bei mehreren Währungen.</param>
    /// <param name="Growth">Gewinnwachstum der Unternehmen in Prozent je Zeitraum, nur wo bekannt.</param>
    public sealed record Input(IReadOnlyList<SeriesPoint> Value, IReadOnlyList<SeriesPoint>? Total, IReadOnlyList<SeriesPoint> UsdPerEur, IReadOnlyList<SeriesPoint> PerEuro, bool Monthly = false)
    {
        public IReadOnlyDictionary<string, double> Growth { get; init; } = new Dictionary<string, double>();
    }

    public static IReadOnlyList<ReturnSplit> Calculate(Input input)
    {
        if (input.Value.Count == 0 || input.UsdPerEur.Count == 0) return [];
        var to = input.Value[^1].Day;
        return [.. Periods.Select(p => Of(input, p.Id, input.Monthly ? to.AddMonths(-p.Months) : to.AddDays(-p.Days), to)).OfType<ReturnSplit>()];
    }

    private static ReturnSplit? Of(Input input, string period, DateOnly from, DateOnly to)
    {
        double? Ratio(IReadOnlyList<SeriesPoint> points, bool rate = false)
        {
            // Ein Monatsmittel steht unter dem Monatsersten; sein Kurs ist der aus der Monatsmitte.
            var shift = input.Monthly && rate ? 14 : 0;
            return At(points, to.AddDays(shift), input.Monthly) / At(points, from.AddDays(shift), input.Monthly);
        }

        if (Ratio(input.Value) is not { } value || Ratio(input.UsdPerEur, rate: true) is not { } dollar) return null;
        var total = input.Total is null ? value : Ratio(input.Total);
        if (total is not { } all) return null;
        var local = input.PerEuro.Count == 0 ? null : Ratio(input.PerEuro, rate: true);
        var result = all / dollar;
        var logs = new List<(string Id, double Log)>();
        // Kurs in Euro mal Landeswährung je Euro ist der Kurs in Landeswährung.
        var price = Math.Log(value / dollar * (local ?? 1));
        if (local is not null && input.Growth.TryGetValue(period, out var growth) && growth > -100)
        {
            var earned = Math.Log(1 + growth / 100);
            logs.AddRange([(Earnings, earned), (Valuation, price - earned)]);
        }
        else logs.Add((local is null ? Mixed : Price, price));
        if (input.Total is not null) logs.Add((Payout, Math.Log(all / value)));
        if (local is { } l) logs.Add((Currency, -Math.Log(l)));

        // Teile multiplizieren sich; erst auf der logarithmischen Skala lassen sie sich addieren. Danach werden sie auf die echte Veränderung umgelegt.
        var sum = Math.Log(result);
        var scale = Math.Abs(sum) < 1e-9 ? 1 : (result - 1) / sum;
        return new(period, from, to, Round((result - 1) * 100), local is { } c ? Round((1 / c - 1) * 100) : null, [.. logs.Select(x => new ReturnPart(x.Id, Round(x.Log * scale * 100)))]);
    }

    private static double Round(double value) => Math.Round(value, 2) + 0d;

    private static double? At(IReadOnlyList<SeriesPoint> points, DateOnly day, bool monthly)
    {
        var (low, high) = (0, points.Count - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (points[middle].Day <= day) low = middle + 1; else high = middle - 1;
        }

        return high >= 0 && day.DayNumber - points[high].Day.DayNumber <= (monthly ? StaleMonthly : Stale) && points[high].Value > 0 ? (double)points[high].Value : null;
    }
}
