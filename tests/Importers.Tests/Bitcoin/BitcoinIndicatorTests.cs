using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Kennzahlen des Bitcoin-Bereichs gegen von Hand nachgerechnete Werte.</summary>
public class BitcoinIndicatorTests
{
    private static readonly DateOnly Start = new(2015, 1, 1);

    private static double[] Repeat(double value, int count) => Enumerable.Repeat(value, count).ToArray();

    [Fact]
    public void Gleitender_Durchschnitt_beginnt_erst_mit_vollem_Fenster()
    {
        BitcoinIndicators.Sma([1, 2, 3, 4, 8], 3).Should().Equal(new double?[] { null, null, 2, 3, 5 });
        BitcoinIndicators.Sma([1, 2], 3).Should().Equal(new double?[] { null, null });
    }

    [Fact]
    public void Exponentieller_Durchschnitt_startet_mit_dem_einfachen()
    {
        // Start (1+2+3)/3 = 2, Gewicht 2/(3+1) = 0,5: 4*0,5+2*0,5 = 3; 9*0,5+3*0,5 = 6.
        BitcoinIndicators.Ema([1, 2, 3, 4, 9], 3).Should().Equal(new double?[] { null, null, 2, 3, 6 });
    }

    [Fact]
    public void Rainbow_trifft_eine_reine_Potenzkurve_und_ordnet_den_Kurs_ein()
    {
        // Kurs = Tage^5 * 10^-14: die Regression muss Steigung und Achsenabschnitt genau finden.
        double Curve(int i) => Math.Pow(Start.AddDays(i).DayNumber - BitcoinIndicators.Genesis.DayNumber, 5) * 1e-14;
        var closes = Enumerable.Range(0, 3000).Select(i => Curve(i) * (i % 2 == 0 ? 2 : 0.5)).ToArray();

        var rainbow = BitcoinIndicators.FitRainbow(closes, Start)!;

        rainbow.Slope.Should().BeApproximately(5 * Math.Log(10) / Math.Log(10), 0.01);
        rainbow.Intercept.Should().BeApproximately(-14, 0.05);
        rainbow.Edges.Should().HaveCount(10).And.BeInAscendingOrder();
        rainbow.Edges[0].Should().BeApproximately(-Math.Log10(2), 0.01);
        rainbow.Edges[^1].Should().BeApproximately(Math.Log10(2), 0.01);
        rainbow.PositionOf(Curve(2999), Start.AddDays(2999)).Should().BeApproximately(0.5, 0.02);
        rainbow.PositionOf(Curve(2999) * 100, Start.AddDays(2999)).Should().Be(1);
    }

    [Fact]
    public void Rainbow_braucht_mindestens_zwei_Jahre() => BitcoinIndicators.FitRainbow(Repeat(5, 700), Start).Should().BeNull();

    [Fact]
    public void Staerke_ist_positiv_ueber_dem_Durchschnitt_und_begrenzt()
    {
        var closes = Enumerable.Range(0, 900).Select(i => 100 + 20 * Math.Sin(i / 60d)).ToArray();
        closes[^1] = 1000;
        closes[^2] = 1;

        var strength = BitcoinIndicators.Strength(closes);

        strength.Take(154).Should().OnlyContain(v => v == null);
        strength[^1].Should().Be(2);
        strength[^2].Should().Be(-2);
    }

    [Fact]
    public void Kreuzungen_nennen_nur_den_Tag_des_Uebertritts_nach_oben() =>
        BitcoinIndicators.CrossesAbove([null, 1, 3, 3, 1, 4], [2, 2, 2, 2, 2, 2]).Should().Equal(2, 5);
}

public class BitcoinCycleTests
{
    private static readonly DateOnly Start = new(2016, 1, 1);

    /// <summary>Verbindet Stützpunkte (Tag, Kurs) geradlinig.</summary>
    private static double[] Path(params (int Day, double Price)[] points)
    {
        var result = new double[points[^1].Day + 1];
        for (var k = 1; k < points.Length; k++)
            for (var d = points[k - 1].Day; d <= points[k].Day; d++)
                result[d] = points[k - 1].Price + (points[k].Price - points[k - 1].Price) * (d - points[k - 1].Day) / (points[k].Day - points[k - 1].Day);
        return result;
    }

    [Fact]
    public void Findet_bestaetigte_Hochs_und_Tiefs_und_ueberspringt_Zwischenkorrekturen()
    {
        // Rückgang um 60 % (Tag 200) ist kein Zyklushoch, der um 80 % schon.
        var closes = Path((0, 100), (100, 1000), (200, 400), (400, 5000), (700, 1000), (1000, 6000), (1100, 5500));

        BitcoinCycles.Extremes(closes, Start).Should().BeEquivalentTo(new[]
        {
            new CycleExtreme(Start.AddDays(400), 5000, true, true),
            new CycleExtreme(Start.AddDays(700), 1000, false, true),
        });
    }

    [Fact]
    public void Nach_deutlichem_Rueckgang_gilt_das_letzte_Hoch_als_vorlaeufig()
    {
        var closes = Path((0, 100), (400, 5000), (700, 1000), (1000, 6000), (1100, 3000), (1120, 3300));

        BitcoinCycles.Extremes(closes, Start).Skip(2).Should().BeEquivalentTo(new[]
        {
            new CycleExtreme(Start.AddDays(1000), 6000, true, false),
            new CycleExtreme(Start.AddDays(1100), 3000, false, false),
        });
    }

    [Fact]
    public void Zyklustheorie_leitet_das_naechste_Fenster_aus_den_bisherigen_Abstaenden_ab()
    {
        CycleExtreme Top(int y, int m, int d, bool ok = true) => new(new DateOnly(y, m, d), 1, true, ok);
        CycleExtreme Low(int y, int m, int d, bool ok = true) => new(new DateOnly(y, m, d), 1, false, ok);
        // Hoch 2011 lag vor dem ersten Halving und zählt nicht mit.
        var theory = BitcoinCycles.Theory([Top(2011, 6, 8), Low(2011, 11, 18), Top(2013, 12, 4), Low(2015, 1, 14), Top(2017, 12, 16), Low(2018, 12, 15),
            Top(2021, 11, 8), Low(2022, 11, 21), Top(2025, 10, 6, false), Low(2026, 6, 1, false)]);

        theory.HalvingToTop.Should().Be(new DayRange(371, 546));
        theory.TopToLow.Should().Be(new DayRange(364, 406));
        theory.NextLow.Should().Be(new DateRange(new DateOnly(2026, 10, 5), new DateOnly(2026, 11, 16)));
        theory.NextTop!.From.Should().Be(theory.NextHalving.AddDays(371));
    }
}

public class LiquidationEstimateTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private static OpenInterestHour Hour(int h, double low, double high, double close, double openInterest) => new(T0.AddHours(h), low, high, close, openInterest);

    [Fact]
    public void Neue_Positionen_ergeben_Schwellen_ueber_und_unter_dem_Kurs()
    {
        var view = LiquidationEstimate.Calculate([Hour(0, 100_000, 100_000, 100_000, 1000), Hour(1, 100_000, 100_000, 100_000, 1100)])!;

        view.Price.Should().Be(100_000);
        // 100 BTC zu 100.000 $ = 10 Mio. $ je Seite, vollständig verteilt.
        view.Levels.Sum(l => l.LongUsd).Should().BeApproximately(10_000_000, 1);
        view.Levels.Sum(l => l.ShortUsd).Should().BeApproximately(10_000_000, 1);
        view.Levels.Where(l => l.LongUsd > 0).Should().OnlyContain(l => l.To <= 100_000);
        view.Levels.Where(l => l.ShortUsd > 0).Should().OnlyContain(l => l.From >= 100_000);
        // 10-fach: 100.000 * (1 - 1/10 + 0,4 %) = 90.400.
        view.Levels.Should().Contain(l => l.From <= 90_400 && l.To > 90_400 && l.LongUsd > 0);
    }

    [Fact]
    public void Erreichte_Schwellen_und_geschlossene_Positionen_fallen_weg()
    {
        // In Stunde 2 fällt der Kurs um 5 %: alle Longs mit 25-, 50- und 100-fachem Hebel sind liquidiert. Danach halbiert sich das offene Interesse.
        var view = LiquidationEstimate.Calculate([
            Hour(0, 100_000, 100_000, 100_000, 1000), Hour(1, 100_000, 100_000, 100_000, 1100),
            Hour(2, 95_000, 100_000, 100_000, 1100), Hour(3, 100_000, 100_000, 100_000, 550)])!;

        view.Levels.Where(l => l.LongUsd > 0).Should().ContainSingle();
        view.Levels.Sum(l => l.LongUsd).Should().BeApproximately(10_000_000 * LiquidationEstimate.Leverages.Single(l => l.Factor == 10).Share / 2, 1);
    }

    [Fact]
    public void Ohne_Daten_keine_Schaetzung() => LiquidationEstimate.Calculate([Hour(0, 1, 1, 1, 1)]).Should().BeNull();
}
