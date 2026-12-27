using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Künftige Wellen an gezeichneten Kursen und Verläufen.</summary>
public class WaveScenarioTests
{
    private static readonly DateOnly Start = new(2020, 1, 1);

    /// <summary>Verbindet Eckwerte mit je zwanzig Tagen gleichmäßiger Bewegung.</summary>
    private static double[] Path(params double[] corners) =>
        [corners[0], .. corners.Zip(corners.Skip(1)).SelectMany(p => Enumerable.Range(1, 20).Select(i => p.First * Math.Pow(p.Second / p.First, i / 20d)))];

    /// <summary>Verläufe über <paramref name="days"/> Tage, die beim letzten Kurs beginnen und nacheinander die genannten Kurse erreichen.</summary>
    private static float[][] Futures(double price, int days, params double[][] runs) =>
        [.. runs.Select(r => Path([price, .. r]).Skip(1).Select(p => (float)Math.Log(p / price))).Select(p => p.Concat(Enumerable.Repeat(p.Last(), Math.Max(0, days - p.Count()))).Take(days).ToArray())];

    private static ScenarioView Months(double[] closes, float[][] paths) => WaveScenarios.Today(closes, Start, paths).Single(s => s.Id == "months");

    [Fact]
    public void Nach_fuenf_Wellen_und_einem_Einbruch_folgen_B_und_C_oder_ein_neues_Hoch()
    {
        // Fünf Wellen von 100 auf 400, dann A auf 200, kleine Erholung.
        double[] closes = Path(100, 180, 130, 300, 220, 400, 200, 240);
        var paths = Futures(closes[^1], 365, [300, 150], [310, 140], [305, 450], [150, 140]);

        var view = Months(closes, paths);

        (view.Running, view.Up).Should().Be(("B", true));
        view.Points.Select(p => p.Label).Should().Equal("0", "1", "2", "3", "4", "5", "A");
        view.Scenarios.Select(s => (s.Kind, s.Chance)).Should().BeEquivalentTo([(ScenarioKind.Count, 0.5), (ScenarioKind.Turn, 0.25), (ScenarioKind.Straight, 0.25)]);
        view.Open.Should().Be(0);
        var first = view.Scenarios[0];
        first.Kind.Should().Be(ScenarioKind.Count);
        first.Limit.Should().BeApproximately(400, 1);
        first.Steps.Select(s => (s.Label, s.Up)).Should().Equal(("B", true), ("C", false));
        view.Scenarios.Single(s => s.Kind == ScenarioKind.Turn).Limit.Should().BeApproximately(200, 1);
        // 50 bis 78,6 % des Rückgangs von 400 auf 200, logarithmisch.
        first.Steps[0].From.Should().BeApproximately(283, 1);
        first.Steps[0].To.Should().BeApproximately(345, 1);
        first.Steps[0].Chance.Should().Be(0.75);
        first.Steps[1].From.Should().BeApproximately(200, 1);
        first.Steps[1].Early.Should().BeAfter(first.Steps[0].Middle);
    }

    [Fact]
    public void Abwaerts_gilt_dasselbe_gespiegelt()
    {
        double[] closes = Path(400, 222, 308, 133, 182, 100, 200, 167);

        var view = Months(closes, Futures(closes[^1], 365, [135, 260]));

        (view.Running, view.Up).Should().Be(("B", false));
        view.Scenarios[0].Steps.Select(s => (s.Label, s.Up)).Should().Equal(("B", false), ("C", true));
        view.Scenarios[0].Chance.Should().Be(1);
    }

    [Fact]
    public void Nach_Welle_zwei_folgen_drei_vier_und_fuenf()
    {
        double[] closes = Path(100, 200, 140, 170);

        var view = Months(closes, Futures(closes[^1], 365, [360, 230, 460], [90, 80]));

        view.Running.Should().Be("3");
        var count = view.Scenarios.Single(s => s.Kind == ScenarioKind.Count);
        count.Steps.Select(s => (s.Label, s.Up)).Should().Equal(("3", true), ("4", false), ("5", true));
        count.Steps[0].From.Should().BeApproximately(280, 1);
        count.Limit.Should().BeApproximately(140, 1);
        view.Scenarios.Single(s => s.Kind == ScenarioKind.Broken).Chance.Should().Be(0.5);
    }

    [Fact]
    public void Was_bis_zum_Ende_offen_bleibt_steht_daneben()
    {
        double[] closes = Path(100, 200, 140, 170);

        var view = Months(closes, Futures(closes[^1], 365, [171, 170], [171, 172], [171, 173], [300, 290]));

        view.Open.Should().Be(0.75);
        view.Scenarios.Single(s => s.Kind == ScenarioKind.Broken).Steps[0].Chance.Should().Be(0);
    }

    [Fact]
    public void Eine_schon_erreichte_Gegenbewegung_zaehlt_nicht_noch_einmal()
    {
        double[] closes = Path(100, 180, 130, 300, 220, 400, 200, 300);

        var view = Months(closes, Futures(closes[^1], 365, [150, 140], [450, 460]));

        view.Scenarios.Select(s => s.Kind).Should().BeEquivalentTo([ScenarioKind.Count, ScenarioKind.Turn]);
        view.Scenarios.Single(s => s.Kind == ScenarioKind.Count).Steps.Select(s => s.Label).Should().Equal("C");
    }

    [Fact]
    public void Die_Rueckrechnung_kennt_am_frueheren_Tag_nur_die_damaligen_Kurse()
    {
        double[] closes = Path(100, 200, 140, 170, 360, 340, 330, 320, 310, 300, 290, 280, 270, 260, 250, 240, 230, 220, 210, 200, 190, 180, 170, 160);
        var at = 3 * 20;

        var check = WaveScenarios.Check(closes, at, new("months", 6, 365), Futures(170, 365, [360, 260], [90, 80], [360, 200]));

        check!.Running.Should().Be("3");
        check.Named.Should().BeApproximately(2 / 3d, 0.001);
        check.Happened.Should().BeTrue();
    }
}
