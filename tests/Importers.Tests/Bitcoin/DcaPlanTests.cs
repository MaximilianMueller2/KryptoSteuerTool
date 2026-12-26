using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Kaufstufen für regelmäßige Käufe, mit erfundenen Kursen.</summary>
public class DcaPlanTests
{
    private static readonly DateOnly Start = new(2013, 1, 1);

    /// <summary>Steigt langsam und schwankt dabei in Wellen von vier Jahren.</summary>
    private static double[] Waves(int days = 5000) => [.. Enumerable.Range(0, days).Select(i => 100 * Math.Exp(i * 0.0008 + 0.8 * Math.Sin(i * 2 * Math.PI / 1460)))];

    private static List<SeriesPoint> Mvrv(double[] closes, double realized, int until) => [.. Enumerable.Range(0, until).Select(i => new SeriesPoint(Start.AddDays(i), (decimal)(closes[i] / realized)))];

    [Fact]
    public void Stufen_liegen_lueckenlos_zwischen_den_Marken_und_die_heutige_passt_zum_Kurs()
    {
        var closes = Waves();
        var plan = DcaPlan.Calculate(closes, Start, Mvrv(closes, closes[^1] * 0.5, closes.Length))!;

        plan.Marks.Select(m => m.Id).Should().BeEquivalentTo("two-year", "200-week", "realized");
        plan.Marks.Should().BeInDescendingOrder(m => m.Price);
        plan.Marks.Single(m => m.Id == "realized").Price.Should().BeApproximately(closes[^1] * 0.5, 1);
        plan.Stages.Select(s => s.Factor).Should().Equal(0.5, 1, 1.5, 2);
        plan.Stages[0].To.Should().BeNull();
        plan.Stages[^1].From.Should().BeNull();
        for (var i = 1; i < plan.Stages.Count; i++) plan.Stages[i].To.Should().Be(plan.Stages[i - 1].From);
        plan.Stage.Should().Be(plan.Marks.Count(m => closes[^1] < m.Price));
    }

    [Fact]
    public void Ohne_frischen_Realized_Price_bleiben_zwei_Marken()
    {
        var closes = Waves();
        foreach (var mvrv in new[] { [], Mvrv(closes, 100, closes.Length - 60) })
        {
            var plan = DcaPlan.Calculate(closes, Start, mvrv)!;
            plan.Marks.Select(m => m.Id).Should().BeEquivalentTo("two-year", "200-week");
            plan.Stages.Select(s => s.Factor).Should().Equal(0.5, 1.25, 2);
        }
    }

    [Fact]
    public void Rueckrechnung_zeigt_guenstigere_Kaeufe_wenn_der_Kurs_in_Wellen_laeuft()
    {
        var plan = DcaPlan.Calculate(Waves(), Start, [])!;

        plan.Records.Select(r => r.Years).Should().Equal(1, 2);
        plan.Records[1].Median.Should().BeLessThan(-0.03);
        plan.Records[1].Cheaper.Should().BeGreaterThan(0.7);
        plan.Stages.Sum(s => s.Days).Should().Be(5000 - 365 - 1399, "ab dem ersten Tag mit 200 Wochen Vorgeschichte, soweit das Jahr danach bekannt ist");
        plan.Stages[^1].Phases.Should().BeInRange(2, 3);
        plan.Stages[^1].UpShare.Should().BeGreaterThan(plan.Stages[0].UpShare);
    }

    [Fact]
    public void Bei_stetigem_Anstieg_bringt_die_Staffelung_nichts()
    {
        var plan = DcaPlan.Calculate([.. Enumerable.Range(0, 4000).Select(i => 100 * Math.Exp(i * 0.001))], Start, [])!;
        plan.Stage.Should().Be(0);
        plan.Records.Should().OnlyContain(r => r.Cheaper == 0 && Math.Abs(r.Median) < 1e-9);
        plan.Stages[^1].Days.Should().Be(0);
    }

    [Fact]
    public void Braucht_genug_Vorgeschichte() => DcaPlan.Calculate(Waves(1500), Start, []).Should().BeNull();
}
