using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Wendepunkte und Elliott-Wellen an gezeichneten Verläufen.</summary>
public class WaveTests
{
    private static readonly DateOnly Start = new(2020, 1, 1);

    /// <summary>Verbindet Eckwerte mit je zehn Tagen gleichmäßiger Bewegung.</summary>
    private static double[] Path(params double[] corners) =>
        [corners[0], .. corners.Zip(corners.Skip(1)).SelectMany(p => Enumerable.Range(1, 10).Select(i => p.First * Math.Pow(p.Second / p.First, i / 10d)))];

    [Fact]
    public void Wendepunkte_sind_erst_nach_der_Gegenbewegung_bekannt()
    {
        var pivots = ZigZag.Find(Path(100, 200, 150, 260, 255), 0.2);

        pivots.Select(p => (Math.Round(p.Price), p.IsTop)).Should().Equal((100, false), (200, true), (150, false));
        pivots.Should().OnlyContain(p => p.Known > p.Index);
    }

    [Fact]
    public void Nach_Welle_zwei_folgt_Ziel_eins_zu_eins_und_Grenze_am_Beginn()
    {
        // Welle 1: 100 → 200, Welle 2 zurück auf 140 (51 % auf logarithmischer Skala), dann Anstieg.
        var wave = ElliottWaves.Open(Path(100, 200, 140, 180), Start).Single(w => w.Swing == 0.2);

        wave.Setup.Should().Be(WaveSetup.Third);
        wave.Up.Should().BeTrue();
        wave.Points.Select(p => p.Label).Should().Equal("0", "1", "2");
        wave.Target.Should().BeApproximately(280, 0.01);
        wave.Limit.Should().BeApproximately(100, 0.01);
        wave.Cases.Should().Be(0);
    }

    [Fact]
    public void Nach_unten_gilt_dasselbe_gespiegelt()
    {
        var wave = ElliottWaves.Open(Path(200, 100, 140, 110), Start).Single(w => w.Swing == 0.2);

        wave.Up.Should().BeFalse();
        wave.Target.Should().BeApproximately(70, 0.01);
        wave.Limit.Should().BeApproximately(200, 0.01);
    }

    [Theory]
    [InlineData(110)] // Welle 2 gibt 86 % ab: mehr als die übliche Spanne
    [InlineData(95)] // Welle 2 läuft hinter den Beginn von Welle 1 zurück
    [InlineData(165)] // Welle 2 gibt nur 28 % ab
    public void Unzulaessige_zweite_Wellen_ergeben_keine_Zaehlung_nach_oben(double second)
    {
        ElliottWaves.Open(Path(100, 200, second, second * 1.3), Start).Should().NotContain(w => w.Setup == WaveSetup.Third && w.Up && w.Points[0].Price == 100);
    }

    [Fact]
    public void Vierte_Welle_darf_die_erste_nicht_ueberschneiden()
    {
        WaveCount[] Fifth(double fourth) => [.. ElliottWaves.Open(Path(100, 150, 120, 300, fourth, fourth * 1.25), Start).Where(w => w.Setup == WaveSetup.Fifth && w.Up && w.Swing == 0.2)];

        var wave = Fifth(200).Should().ContainSingle().Subject;
        wave.Target.Should().BeApproximately(300, 0.01);
        wave.Limit.Should().BeApproximately(150, 0.01);
        Fifth(145).Should().BeEmpty();
    }

    [Fact]
    public void Erreichte_oder_verletzte_Zaehlungen_sind_nicht_mehr_offen_zaehlen_aber_als_Fall()
    {
        ElliottWaves.Open(Path(100, 200, 140, 290), Start).Should().NotContain(w => w.Points[0].Price == 100 && w.Setup == WaveSetup.Third);

        // Erst eine Lage, die ihr Ziel erreicht, danach nach tiefem Rückgang dieselbe Lage offen.
        var open = ElliottWaves.Open(Path(100, 200, 140, 300, 50, 100, 70, 90), Start).Single(w => w.Swing == 0.2 && w.Setup == WaveSetup.Third && w.Up);
        open.Points[0].Price.Should().BeApproximately(50, 0.01);
        open.Cases.Should().Be(1);
        open.Hits.Should().Be(1);
        open.Chance.Should().BeInRange(0.3, 0.8);
    }
}
