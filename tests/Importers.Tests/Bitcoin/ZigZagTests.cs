using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Wendepunkte an gezeichneten Verläufen.</summary>
public class ZigZagTests
{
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
}
