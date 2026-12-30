using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Equities;

public sealed class StockForcesTests
{
    private static readonly DateOnly Start = new(2026, 1, 5);
    private readonly Random _random = new(11);

    private double Noise(double size) => size * Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble());

    /// <summary>Erfundene Kurse: Gesamtmarkt, Technologie und eine Aktie, die beidem und eigenen Einflüssen folgt.</summary>
    private (SeriesPoint[] Stock, SeriesPoint[] Market, SeriesPoint[] Tech) World(int days, double beta, double tech, double own, Func<int, double>? shock = null)
    {
        var (s, m, t) = (100.0, 100.0, 100.0);
        var (stock, market, other) = (new List<SeriesPoint>(), new List<SeriesPoint>(), new List<SeriesPoint>());
        var trading = 0;
        for (var i = 0; trading < days; i++)
        {
            var day = Start.AddDays(i);
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            if (!weekend)
            {
                var (x, z) = (Noise(0.01), Noise(0.006));
                (m, t, s) = (m * Math.Exp(x), t * Math.Exp(x + z), s * Math.Exp(beta * x + tech * z + Noise(own) + (shock?.Invoke(trading) ?? 0)));
                market.Add(new(day, (decimal)m));
                other.Add(new(day, (decimal)t));
                trading++;
            }

            // Der Kontrakt läuft am Wochenende weiter.
            stock.Add(new(day, (decimal)(weekend ? s * 1.001 : s)));
        }

        return ([.. stock], [.. market], [.. other]);
    }

    private static StockInfluence? Of((SeriesPoint[] Stock, SeriesPoint[] Market, SeriesPoint[] Tech) w, params DateOnly[] results) => StockForces.Of(w.Stock, w.Market, w.Tech, results, w.Stock[^1].Day);

    [Fact]
    public void Eine_Aktie_die_nur_dem_Markt_folgt_hat_keine_eigenen_Tage()
    {
        var i = Of(World(200, 1.5, 0, 0))!;
        i.Market.Should().BeApproximately(100, 0.01);
        i.Beta.Should().BeApproximately(1.5, 0.001);
        i.OwnDays.Should().BeEmpty();
        i.Recent.Market.Should().BeApproximately(i.Recent.Percent, 0.01);
    }

    [Fact]
    public void Die_Anteile_ergeben_zusammen_hundert_und_treffen_die_Herkunft()
    {
        // Varianzen: Markt 1, Technologie 0,36, Firma 1,44 (jeweils mal 10⁻⁴).
        var i = Of(World(251, 1, 1, 0.012))!;
        (i.Market + i.Tech + i.Own).Should().BeApproximately(100, 1e-9);
        i.Days.Should().Be(250);
        i.Market.Should().BeInRange(26, 46);
        i.Tech.Should().BeInRange(6, 22);
        i.Own.Should().BeInRange(42, 62);
    }

    [Fact]
    public void Ein_Kurssprung_nach_Geschaeftszahlen_ist_ein_eigener_Tag()
    {
        var w = World(150, 1, 0, 0.004, t => t switch { 60 => -0.12, 100 => 0.09, _ => 0 });
        var (first, second, before) = (w.Market[60].Day, w.Market[100].Day, w.Market[99].Day);
        var i = Of(w, before)!;
        i.OwnDays.Select(d => (d.Day, d.Results)).Should().Equal((second, true), (first, false));
        i.OwnDays[1].Percent.Should().BeInRange(-16, -7);
        Math.Abs(i.OwnDays[1].Market).Should().BeLessThan(5);
    }

    [Fact]
    public void Ohne_genug_gemeinsame_oder_frische_Kurse_gibt_es_nichts()
    {
        var w = World(90, 1, 0, 0.01);
        Of(w).Should().BeNull();
        StockForces.Of([], w.Market, w.Tech, [], Start).Should().BeNull();
        var enough = World(150, 1, 0, 0.01);
        StockForces.Of(enough.Stock, [], [], [], enough.Stock[^1].Day).Should().BeNull();
        StockForces.Of(enough.Stock, enough.Market, enough.Tech, [], enough.Stock[^1].Day.AddDays(8)).Should().BeNull();
        StockForces.Of(enough.Stock, [.. enough.Market.Select(p => p with { Value = 100 })], enough.Tech, [], enough.Stock[^1].Day).Should().BeNull("ein Markt, der sich nie bewegt, erklärt nichts");
        StockForces.Of(enough.Stock, enough.Market, enough.Market, [], enough.Stock[^1].Day).Should().BeNull("zweimal derselbe Vergleich lässt sich nicht trennen");
    }
}
