using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Unterstützungen und Widerstände aus früheren Wendepunkten.</summary>
public class PriceLevelTests
{
    private static double[] Path(params double[] corners) =>
        [corners[0], .. corners.Zip(corners.Skip(1)).SelectMany(p => Enumerable.Range(1, 20).Select(i => p.First * Math.Pow(p.Second / p.First, i / 20d)))];

    [Fact]
    public void Mehrere_Wendepunkte_am_selben_Kurs_ergeben_ein_Niveau()
    {
        var levels = PriceLevels.Find(Path(100, 200, 150, 202, 149, 260, 230), 0.1);

        levels.Select(l => l.Turns).Should().Equal(2, 2);
        levels[0].Price.Should().BeApproximately(149.5, 0.5);
        levels[1].Price.Should().BeApproximately(201, 0.5);
    }

    [Fact]
    public void Ein_einzelner_Wendepunkt_ist_noch_kein_Niveau() => PriceLevels.Find(Path(100, 200, 150, 260), 0.1).Should().BeEmpty();
}
