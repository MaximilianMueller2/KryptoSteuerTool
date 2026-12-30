using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Importers.Tests.Charting;

/// <summary>Struktur, Muster, Kerzen und Zonen an gezeichneten Verläufen.</summary>
public class ChartTests
{
    private static readonly DateTimeOffset Start = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Verbindet Eckwerte mit je <paramref name="steps"/> Kerzen; jede Kerze hat kleine Dochte.</summary>
    private static List<Candle> Path(int steps, params double[] corners)
    {
        var closes = new List<double> { corners[0] };
        foreach (var (a, b) in corners.Zip(corners.Skip(1)))
            for (var i = 1; i <= steps; i++) closes.Add(a * Math.Pow(b / a, i / (double)steps));
        return Candles(closes);
    }

    private static List<Candle> Candles(IReadOnlyList<double> closes) =>
        [.. closes.Select((c, i) =>
        {
            var open = i == 0 ? c : closes[i - 1];
            return new Candle(Start.AddDays(i), open, Math.Max(open, c) * 1.002, Math.Min(open, c) * 0.998, c, 100);
        })];

    /// <summary>Ruhiger Verlauf mit kleinen Schwankungen, an den einzelne Kerzen angehängt werden.</summary>
    private static List<Candle> With(double[] closes, params (double Open, double High, double Low, double Close)[] last)
    {
        var candles = Candles(closes);
        foreach (var (open, high, low, close) in last) candles.Add(new(Start.AddDays(candles.Count), open, high, low, close, 100));
        return candles;
    }

    /// <summary>25 Kerzen um 100, danach gleichmäßig auf den Endwert.</summary>
    private static double[] Run(double to) => [.. Enumerable.Range(0, 25).Select(i => 100 + i % 2 * 1.5), .. Enumerable.Range(1, 6).Select(i => 100 + (to - 100) * i / 6)];

    private static IReadOnlyList<FoundPattern> Patterns(IReadOnlyList<Candle> candles) => PatternFinder.Find(new Series(candles));

    [Fact]
    public void Hoehere_Hochs_und_Tiefs_sind_ein_Aufwaertstrend()
    {
        var s = new Series(Path(8, 100, 130, 115, 150, 132, 172, 152, 165));
        var swings = Structure.Find(s, 3);

        Enumerable.Range(0, swings.Count).Select(k => Structure.Label(swings, k)).Where(l => l is not null).Should().OnlyContain(l => l == "HH" || l == "HL");
        swings.Should().OnlyContain(p => p.Known > p.Index);
        var trend = Structure.Trend(s, swings);
        trend.State.Should().Be(TrendState.Up);
        trend.Broken.Should().BeFalse();
        Math.Exp(trend.BreakAt!.Value).Should().BeApproximately(152, 1);
    }

    [Fact]
    public void Tiefere_Hochs_und_Tiefs_sind_ein_Abwaertstrend()
    {
        var s = new Series(Path(8, 200, 160, 180, 140, 158, 120, 136, 125));
        var swings = Structure.Find(s, 3);

        Enumerable.Range(0, swings.Count).Select(k => Structure.Label(swings, k)).Where(l => l is not null).Should().OnlyContain(l => l == "LH" || l == "LL");
        Structure.Trend(s, swings).State.Should().Be(TrendState.Down);
    }

    [Fact]
    public void Doppelhoch_gilt_erst_mit_Schluss_unter_dem_Zwischentief()
    {
        var open = Patterns(Path(10, 100, 150, 130, 150, 138)).Single(p => p.Id == PatternId.DoubleTop);
        open.State.Should().Be(PatternState.Forming);
        open.Entry.Should().BeNull();
        open.Up.Should().BeFalse();

        var done = Patterns(Path(10, 100, 150, 130, 150, 124)).Single(p => p.Id == PatternId.DoubleTop);
        done.State.Should().Be(PatternState.Active);
        Math.Exp(done.Trigger).Should().BeApproximately(130, 1);
        // Ziel: Höhe des Musters unter den Ausbruch, Stopp auf halber Höhe.
        done.Target.Should().BeLessThan(done.Trigger);
        done.Stop.Should().BeGreaterThan(done.Trigger).And.BeLessThan(Math.Log(150));
    }

    [Fact]
    public void Muster_mit_unsinnig_fernem_Ziel_fallen_weg()
    {
        // Dieselbe Form: einmal ein Doppelhoch über 13 %, einmal über den Faktor 5, dessen Ziel unter einem Fünftel läge.
        Patterns(Path(10, 100, 150, 130, 150, 124)).Should().Contain(p => p.Id == PatternId.DoubleTop);
        Patterns(Path(10, 20, 500, 100, 500, 90)).Should().NotContain(p => p.Id == PatternId.DoubleTop);
    }

    [Fact]
    public void Doppelboden_ist_das_gespiegelte_Muster()
    {
        var p = Patterns(Path(10, 200, 140, 165, 140, 172, 200)).Single(x => x.Id == PatternId.DoubleBottom);

        p.Up.Should().BeTrue();
        p.State.Should().Be(PatternState.Target);
    }

    [Fact]
    public void Schulter_Kopf_Schulter_mit_Nackenlinie()
    {
        var p = Patterns(Path(10, 100, 140, 125, 158, 125, 140, 118)).Single(x => x.Id == PatternId.HeadAndShoulders);

        p.Up.Should().BeFalse();
        p.Outline[0].Select(o => o.Label).Should().Equal("S", null, "K", null, "S");
        Math.Exp(p.Trigger).Should().BeApproximately(125, 1);
    }

    [Theory]
    [InlineData(PatternId.AscendingTriangle, new double[] { 100, 150, 125, 150, 134, 150, 141, 158 }, true)]
    [InlineData(PatternId.DescendingTriangle, new double[] { 200, 130, 158, 130, 147, 130, 139, 124 }, false)]
    [InlineData(PatternId.RisingWedge, new double[] { 130, 100, 120, 109, 125, 117, 130, 116 }, false)]
    [InlineData(PatternId.FallingWedge, new double[] { 125, 160, 133, 146, 126.5, 135, 121, 138 }, true)]
    [InlineData(PatternId.SymmetricTriangle, new double[] { 110, 150, 115, 143, 121, 137, 126, 143 }, true)]
    [InlineData(PatternId.ExpandingTriangle, new double[] { 110, 130, 122, 136, 116, 143, 109, 152 }, true)]
    public void Dreiecke_und_Keile_werden_an_ihren_Linien_erkannt(PatternId id, double[] corners, bool up)
    {
        // Schon die ersten fünf Punkte können ein Muster bilden; hier zählt das mit allen.
        var p = Patterns(Path(10, corners)).Last(x => x.Id == id && x.Entry is not null);

        p.Up.Should().Be(up);
        p.Outline.Should().HaveCount(2);
        (p.Target > p.Trigger).Should().Be(up);
        (p.Stop < p.Trigger).Should().Be(up);
    }

    [Fact]
    public void Flagge_braucht_einen_Mast()
    {
        // Steiler Anstieg, dann ein kleiner fallender Kanal, dann Ausbruch.
        var candles = Candles([.. Enumerable.Range(0, 30).Select(i => 100 + i % 2), .. Enumerable.Range(1, 12).Select(i => 100 * Math.Pow(1.7, i / 12d)),
            .. Channel(170, 157, 166, 153, 162, 149, 172)]);

        var flag = Patterns(candles).Where(p => p.Id == PatternId.BullishFlag).Should().ContainSingle().Subject;
        flag.Up.Should().BeTrue();
        // Ziel: die Höhe des Masts, nicht nur die der Flagge.
        (flag.Target!.Value - flag.Trigger).Should().BeGreaterThan(0.3);

        Patterns(Candles([.. Enumerable.Range(0, 30).Select(i => 168 + i % 2), .. Channel(170, 157, 166, 153, 162, 149, 172)])).Should().NotContain(p => p.Id == PatternId.BullishFlag);

        static IEnumerable<double> Channel(params double[] corners) => Path(5, corners).Skip(1).Select(c => c.Close);
    }

    [Fact]
    public void Runder_Boden_und_Tasse_mit_Henkel()
    {
        double[] bowl = [.. Enumerable.Range(0, 15).Select(i => 101 - i % 2 * 0.5), .. Enumerable.Range(0, 45).Select(i => 100 - 30 * (1 - Math.Pow(2d * i / 44 - 1, 2)))];

        Patterns(Candles([.. bowl, 103, 106, 109])).Should().Contain(p => p.Id == PatternId.RoundingBottom && p.Up == true && p.Entry != null);
        Patterns(Candles([.. bowl, 97, 94, 92, 93, 96, 99, 104, 108])).Should().Contain(p => p.Id == PatternId.CupAndHandle && p.Up == true);
    }

    [Fact]
    public void Bat_folgt_den_Verhaeltnissen_des_Lehrbuchs()
    {
        // X 100, A 200, B 45 % zurück, C 60 % von AB, D bei 88,6 % von XA – auf logarithmischer Skala.
        double L(double share) => 100 * Math.Pow(2, share);
        var candles = Path(10, 140, 100, 200, L(0.55), L(0.82), L(0.114), L(0.25));

        var bat = Patterns(candles).Where(p => p.Id == PatternId.BullishBat).Should().ContainSingle().Subject;
        bat.Up.Should().BeTrue();
        bat.Outline[0].Select(o => o.Label).Should().Equal("X", "A", "B", "C", "D");
    }

    [Fact]
    public void Kein_Muster_nutzt_spaetere_Kerzen()
    {
        var candles = Noise(900, 5);
        var all = ChartAnalysis.Analyze(candles)!;
        foreach (var cut in (int[])[400, 555, 700, 801])
        {
            var part = ChartAnalysis.Analyze(candles.Take(cut).ToList())!;
            // Was vor dem Schnitt ausgebrochen ist, muss an derselben Stelle auch ohne die Kerzen danach gefunden werden.
            part.Patterns.Where(p => p.Entry < cut).Select(p => (p.Id, p.Entry, p.Trigger, p.Stop, p.Target))
                .Should().BeEquivalentTo(all.Patterns.Where(p => p.Entry < cut).Select(p => (p.Id, p.Entry, p.Trigger, p.Stop, p.Target)));
            part.Signals.Should().BeEquivalentTo(all.Signals.Where(x => x.At < cut));
            part.Zones.Select(z => (z.IsTop, z.Signal)).Should().BeEquivalentTo(all.Zones.Where(z => z.Signal < cut).Select(z => (z.IsTop, z.Signal)));
        }
    }

    [Fact]
    public void Auf_reinem_Zufall_besteht_kein_Muster_die_Pruefung()
    {
        // 45 Muster auf mehreren Reihen: Wer hier „besser als Zufall“ meldet, würde auch am Markt Muster erfinden.
        var rows = ChartStudy.Run([.. Enumerable.Range(1, 6).Select(seed => ($"C{seed}", Timeframe.Of("1h")!, (IReadOnlyList<Candle>)Noise(6000, seed)))]).Rows;

        rows.Should().HaveCountGreaterThan(30);
        rows.Count(r => r.Verdict is "better" or "worse").Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public void Kerzenmuster_brauchen_die_passende_Bewegung_davor()
    {
        PatternId[] Ids(List<Candle> c) => [.. CandleSignals.Find(new Series(c)).Where(x => x.At == c.Count - 1).Select(x => x.Id)];

        Ids(With(Run(85), (85, 85.6, 80, 85.5))).Should().Equal(PatternId.Hammer);
        Ids(With(Run(115), (115, 115.6, 110, 115.5))).Should().Equal(PatternId.HangingMan);
        Ids(With(Run(115), (115, 120, 114.9, 114.5))).Should().Equal(PatternId.ShootingStar);
        Ids(With(Run(85), (85, 85.2, 82.8, 83), (82.9, 88.2, 82.7, 88))).Should().Equal(PatternId.BullishEngulfing);
        Ids(With(Run(115), (115, 117.2, 114.8, 117), (117.1, 117.3, 111.8, 112))).Should().Equal(PatternId.BearishEngulfing);
        Ids(With(Run(85), (85, 85.2, 80.8, 81), (81, 81.5, 80.2, 81.2), (81.3, 85.2, 81.1, 85))).Should().Equal(PatternId.MorningStar);
        Ids(With(Run(85), (85, 87.7, 84.8, 87.5), (87.5, 90.2, 87.3, 90), (90, 92.7, 89.8, 92.5))).Should().Equal(PatternId.ThreeWhiteSoldiers);
        Ids(With(Run(100), (100, 103, 97, 100.012))).Should().Equal(PatternId.Doji);
    }

    [Fact]
    public void Bodenzone_entsteht_nach_Ausverkauf_mit_Umsatz_und_Dochten()
    {
        var candles = Candles([.. Enumerable.Range(0, 140).Select(i => 100 + 3 * Math.Sin(i / 4d)), .. Enumerable.Range(1, 14).Select(i => 100 - i * 2.8)]);
        double price = candles[^1].Close;
        // Schwere Kerzen mit langem Docht nach unten, danach kein neues Tief mehr.
        for (var i = 0; i < 9; i++) candles.Add(new(Start.AddDays(candles.Count), price, price * 1.004, price * (i < 2 ? 0.95 : 0.975), price * 1.002, i < 3 ? 400 : 120));

        var f = ChartAnalysis.Analyze(candles)!;

        f.Bottom.IsZone.Should().BeTrue();
        f.Bottom.Signs.Should().Contain([TurnSign.Stretched, TurnSign.Momentum, TurnSign.Volume, TurnSign.Rejection]);
        f.Zones.Should().Contain(z => !z.IsTop && z.Last == candles.Count - 1 && z.Broken == null);
        f.Top.IsZone.Should().BeFalse();
    }

    [Fact]
    public void Ziel_und_Stopp_in_derselben_Kerze_zaehlen_als_Stopp()
    {
        var s = new Series([.. Enumerable.Range(0, 5).Select(i => new Candle(Start.AddDays(i), 100, i == 3 ? 120 : 101, i == 3 ? 80 : 99, 100, 1))]);

        TradeRun.Follow(s, 1, Math.Log(110), Math.Log(90), 20).Should().Be((PatternState.Stopped, 3));
        TradeRun.Follow(s, 3, Math.Log(110), Math.Log(90), 20).Should().Be((PatternState.Active, (int?)null));
    }

    [Fact]
    public void Zu_kurze_Geschichte_ergibt_keine_Auswertung() => ChartAnalysis.Analyze(Path(10, 100, 120, 110)).Should().BeNull();

    internal static List<Candle> Noise(int count, int seed)
    {
        var random = new Random(seed);
        var candles = new List<Candle>();
        var price = 100d;
        for (var i = 0; i < count; i++)
        {
            double open = price, high = price, low = price;
            for (var j = 0; j < 12; j++)
            {
                price *= Math.Exp((random.NextDouble() - 0.5) * 0.02);
                (high, low) = (Math.Max(high, price), Math.Min(low, price));
            }

            candles.Add(new(Start.AddHours(i), open, high, low, price, 50 + 100 * random.NextDouble()));
        }

        return candles;
    }
}
