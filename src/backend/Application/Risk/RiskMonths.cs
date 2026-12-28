using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Application.Risk;

/// <summary>Reihen je Monat seit Januar 1957. Jeder Wert steht in dem Monat, an dessen Ende er bekannt war.</summary>
internal sealed class RiskMonths : MonthGrid
{
    /// <summary>Quartalswerte stehen unter ihrem ersten Monat, erscheinen fünf Monate danach und gelten bis zum nächsten samt Verspätung.</summary>
    private const int Balance = 5, QuarterKeep = 6;
    private const int SwingDays = 20, TradingDays = 252;

    public RiskMonths(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, DateOnly today) : this(series, UsShares(series), Index(today)) { }

    // Reicht der Aktienindex nur bis vor einem Vierteljahr, ist er kein heutiger Stand.
    private RiskMonths(IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>> series, SortedDictionary<int, double> prices, int running)
        : base(series, prices.Keys.Where(k => k <= running).DefaultIfEmpty(-1).Max() is var last && running - last > Stale ? -1 : last) => Shares = Fill(prices);

    public double?[] Shares { get; }

    /// <summary>Private Schulden in Prozent der Wirtschaftsleistung.</summary>
    public double?[] Debt => Of(RiskIds.PrivateDebt, Balance, QuarterKeep);

    /// <summary>Credit-to-GDP Gap, je Quartal nur aus den Quartalen bis dahin.</summary>
    public double?[] Gap
    {
        get
        {
            var quarters = Points(RiskIds.PrivateDebt);
            var gaps = CreditCycle.Gap([.. quarters.Values]);
            return Of(new SortedDictionary<int, double>(quarters.Keys.Zip(gaps).Where(x => x.Second is not null).ToDictionary(x => x.First, x => x.Second!.Value)), Balance, QuarterKeep);
        }
    }

    /// <summary>Zins und Tilgung in Prozent des Einkommens, Abstand zum Schnitt von 15 Jahren. Alte Kredite laufen weiter, darum zählt der Zins im Schnitt von fünf Jahren.</summary>
    public double?[] Service
    {
        get
        {
            var (yield10, corporate) = (Of(RiskIds.Yield10), Of(RiskIds.Corporate));
            var now = Each(t => (yield10[t] + corporate[t]) / 200);
            var paid = Rolling(now, 60, w => w.Average());
            var debt = Debt;
            var service = Each(t => debt[t] is { } d && (paid[t] ?? now[t]) is { } r ? CreditCycle.Service(d, r) : null);
            return Minus(service, Rolling(service, 180, w => w.Average()));
        }
    }

    /// <summary>CAPE und Equity Risk Premium.</summary>
    public (double?[] Cape, double?[] Premium) Earnings => FactorMath.Earnings(this, Shares);

    /// <summary>Tägliche Schwankung des Zinses für zehn Jahre über 20 Handelstage, aufs Jahr gerechnet, in Basispunkten; Schnitt des Monats.</summary>
    public double?[] BondSwings
    {
        get
        {
            var days = Daily(RiskIds.Yield10Daily);
            var moves = days.Skip(1).Zip(days, (now, before) => (now.Day, Move: (double)(now.Value - before.Value))).ToArray();
            var swings = new List<(DateOnly Day, double Value)>();
            for (var i = SwingDays; i <= moves.Length; i++)
            {
                var window = moves[(i - SwingDays)..i];
                var mean = window.Average(m => m.Move);
                swings.Add((window[^1].Day, Math.Sqrt(window.Average(m => (m.Move - mean) * (m.Move - mean)) * TradingDays) * 100));
            }

            return Of(ByMonth(swings));
        }
    }

    /// <summary>COT Index der großen Spekulanten für den S&amp;P 500.</summary>
    public double?[] Crowding => Of(ByMonth(FactorMath.PositionIndex([.. Daily(RiskIds.SharePositions).Select(p => new FactorPoint(p.Day, (double)p.Value))]).Select(p => (p.Day, p.Value)), last: true));

    /// <summary>Betrag in Millionen US-Dollar, gemessen an der Wirtschaftsleistung, in Prozent.</summary>
    public double?[] Share(string id)
    {
        var (amount, output) = (Of(id, Balance, QuarterKeep), Of(RiskIds.Output, 4, QuarterKeep));
        return Each(t => amount[t] / 1000 / output[t] * 100);
    }

    /// <summary>Schnitt der Werte eines Monats.</summary>
    public SortedDictionary<int, double> Averages(string id) => ByMonth(Daily(id).Select(p => (p.Day, (double)p.Value)));

    public double?[] Zip(double?[] a, double?[] b, Func<double, double, double> of) => Each(t => a[t] is { } x && b[t] is { } y ? of(x, y) : null);

    private static SortedDictionary<int, double> ByMonth(IEnumerable<(DateOnly Day, double Value)> points, bool last = false) =>
        new(points.GroupBy(p => Index(p.Day)).ToDictionary(g => g.Key, g => last ? g.Last().Value : g.Average(p => p.Value)));
}
