using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.Finance;

/// <summary>Größter Rückschlag, gemessen an Monatsenden.</summary>
/// <param name="Fall">0,5 = die Hälfte weg.</param>
/// <param name="Back">Monat, in dem der alte Stand wieder erreicht war; <c>null</c>, solange nicht.</param>
public sealed record Setback(DateOnly Peak, DateOnly Low, double Fall, DateOnly? Back);

/// <summary>Weltweit gestreute Aktien in Euro mit Ausschüttungen, nach Kosten der Fonds, vor Steuern.</summary>
/// <param name="Months">Gemessene Monate; je weniger, desto unsicherer ist auch der Durchschnitt.</param>
/// <param name="Growth">Anstieg im Jahr, 0,06 = 6 %.</param>
/// <param name="Swing">Schwankung im Jahr, logarithmisch.</param>
/// <param name="Inflation">Mittlerer Preisanstieg in Deutschland in derselben Zeit in Prozent im Jahr.</param>
public sealed record LongRunView(DateOnly From, DateOnly To, int Months, double Growth, double Swing, Setback Worst, double? Inflation);

/// <summary>Grundlage für die Rechnung in der Oberfläche.</summary>
/// <param name="Securities">Wert der Wertpapiere heute.</param>
/// <param name="Invested">Im Schnitt der letzten zwölf Monate im Monat angelegt.</param>
public sealed record GrowthView(LongRunView Run, decimal? Securities, decimal? Invested)
{
    public bool Refreshing { get; init; }
}

/// <summary>Misst die lange Geschichte weltweiter Aktien. Reine Funktion.</summary>
public static class LongRun
{
    /// <summary>Kürzer wäre meist nur eine gute Zeit gemessen.</summary>
    private const int LeastMonths = 240;
    private const decimal LeastInvested = 5m;
    /// <summary>
    /// Den Weltfonds gibt es erst seit 2012, und seither ging es fast nur aufwärts. Davor stehen USA, Europa und Japan mit ihrem ungefähren Anteil am Weltindex. In den gemeinsamen Jahren lief dieser Korb fast
    /// gleich (12,9 statt 13,0 % im Jahr); andere Gewichte ändern das Ergebnis kaum.
    /// </summary>
    private const double Usa = 0.55, Europe = 0.30, Japan = 0.15;

    /// <param name="inflation">Preisanstieg gegenüber dem Vorjahr in Prozent, je Monat.</param>
    /// <returns><c>null</c> ohne genug Geschichte.</returns>
    public static LongRunView? Build(IReadOnlyList<SeriesPoint> usa, IReadOnlyList<SeriesPoint> europe, IReadOnlyList<SeriesPoint> japan, IReadOnlyList<SeriesPoint> world, IReadOnlyList<SeriesPoint> inflation, DateOnly today)
    {
        var levels = Levels(usa, europe, japan, world, today);
        if (levels.Count == 0) return null;
        var from = levels[0].Month;
        var changes = levels.Zip(levels.Skip(1), (a, b) => Math.Log(b.Level / a.Level)).ToList();
        if (changes.Count < LeastMonths) return null;
        var mean = changes.Average();
        var prices = inflation.Where(p => p.Day >= from && p.Day <= levels[^1].Month).Select(p => (double)p.Value).ToList();
        return new(from, levels[^1].Month, changes.Count, Math.Exp(mean * 12) - 1, Math.Sqrt(changes.Sum(c => (c - mean) * (c - mean)) / (changes.Count - 1) * 12), WorstOf(levels), prices.Count > 0 ? prices.Average() : null);
    }

    /// <summary>Weltkorb an Monatsenden, der erste Monat steht bei 1; leer ohne gemeinsame Geschichte.</summary>
    public static IReadOnlyList<(DateOnly Month, double Level)> Levels(IReadOnlyList<SeriesPoint> usa, IReadOnlyList<SeriesPoint> europe, IReadOnlyList<SeriesPoint> japan, IReadOnlyList<SeriesPoint> world, DateOnly today)
    {
        var running = First(today);
        Dictionary<DateOnly, double> Ends(IReadOnlyList<SeriesPoint> points) => points.Where(p => p.Value > 0 && p.Day < running).GroupBy(p => First(p.Day)).ToDictionary(g => g.Key, g => (double)g.MaxBy(p => p.Day)!.Value);
        var (u, e, j, w) = (Ends(usa), Ends(europe), Ends(japan), Ends(world));
        if (u.Count == 0 || e.Count == 0 || j.Count == 0) return [];
        var from = new[] { u.Keys.Min(), e.Keys.Min(), j.Keys.Min() }.Max();
        var levels = new List<(DateOnly Month, double Level)> { (from, 1) };
        for (var month = from.AddMonths(1); month < running; month = month.AddMonths(1))
        {
            double? Change(Dictionary<DateOnly, double> of) => of.TryGetValue(month, out var now) && of.TryGetValue(month.AddMonths(-1), out var before) ? now / before : null;
            // Fehlt ein Monat, endet die Geschichte dort, statt eine Lücke zu überspringen.
            if ((Change(w) ?? Usa * Change(u) + Europe * Change(e) + Japan * Change(j)) is not { } change) break;
            levels.Add((month, levels[^1].Level * change));
        }

        return levels;
    }

    private static Setback WorstOf(IReadOnlyList<(DateOnly Month, double Level)> levels)
    {
        var (peak, worst) = (levels[0], new Setback(levels[0].Month, levels[0].Month, 0, null));
        var before = peak.Level;
        foreach (var l in levels)
        {
            if (l.Level >= peak.Level) peak = l;
            else if (1 - l.Level / peak.Level is var fall && fall > worst.Fall) (worst, before) = (new(peak.Month, l.Month, fall, null), peak.Level);
        }

        return worst with { Back = worst.Fall == 0 ? null : levels.Where(l => l.Month > worst.Low && l.Level >= before).Select(l => (DateOnly?)l.Month).FirstOrDefault() };
    }

    /// <summary>Käufe minus Verkäufe von Wertpapieren in den letzten zwölf vollen Monaten, je Monat; bei kürzerer Geschichte ab dem ersten Kauf. <c>null</c>, wenn nichts dazukam.</summary>
    public static decimal? InvestedPerMonth(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets, DateOnly today)
    {
        var end = First(today);
        var trades = TradesOf(transactions, assets).Where(t => t.Day < end).ToList();
        if (trades.Count == 0) return null;
        var from = First(trades.Min(t => t.Day)) is var first && first > end.AddMonths(-12) ? first : end.AddMonths(-12);
        var sum = trades.Where(t => t.Day >= from).Sum(t => t.Eur);
        var perMonth = sum / ((end.Year - from.Year) * 12 + end.Month - from.Month);
        // Umschichten ergibt fast nie genau 0.
        return perMonth >= LeastInvested ? Math.Round(perMonth, 2) : null;
    }

    /// <summary>Käufe (positiv) und Verkäufe (negativ) von Wertpapieren in Euro.</summary>
    internal static IEnumerable<(DateOnly Day, decimal Eur)> TradesOf(IReadOnlyList<Transaction> transactions, IReadOnlyDictionary<Guid, Asset> assets) => transactions
        .Where(t => t.Status != TransactionStatus.Ignored && t.Type is TransactionType.Buy or TransactionType.Sell && t.Legs.Any(l => assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Stock or AssetClass.Etf or AssetClass.Etn }))
        .Select(t => (BerlinTime.DateOf(t.TimestampUtc), t.Legs.Where(l => !l.IsFee && assets.GetValueOrDefault(l.AssetId) is { Class: AssetClass.Fiat, Symbol: "EUR" }).Sum(l => l.Direction == LegDirection.Out ? l.Amount : -l.Amount)));

    private static DateOnly First(DateOnly day) => new(day.Year, day.Month, 1);
}
