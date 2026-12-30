using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Knowledge;

namespace KryptoSteuer.Importers.Tests.Knowledge;

/// <summary>Fünf feste Beispiele an der Geschichte gemessen, für alle Leser gleich; alle Reihen sind erfunden.</summary>
public class MixesTests
{
    private static readonly DateOnly Start = new(2000, 1, 1);

    private static List<(DateOnly, double)> World(Func<int, double> factor, int months = 300)
    {
        var levels = new List<(DateOnly, double)> { (Start, 1) };
        for (var i = 1; i <= months; i++) levels.Add((Start.AddMonths(i), levels[^1].Item2 * factor(i)));
        return levels;
    }

    private static List<SeriesPoint> Monthly(Func<int, decimal> value, int months = 301, int from = 0) => [.. Enumerable.Range(from, months - from).Select(i => new SeriesPoint(Start.AddMonths(i), value(i)))];

    private static MixInput Input(Func<int, double> world) => new(World(world), Monthly(_ => 3m), Monthly(_ => 2m), Monthly(_ => 100m), Monthly(i => 50m, from: 60), Monthly(_ => 1m));

    [Fact]
    public void Ohne_Schwankung_bringt_jedes_Beispiel_den_gewichteten_Ertrag()
    {
        var m = Mixes.Measure(Input(_ => 1.005))!;
        (m.From, m.To, m.Months).Should().Be((Start, Start.AddMonths(300), 300));
        MixRecord Of(double stocks) => m.Mixes.Single(x => x.Weights.Stocks == stocks);
        Of(0).Growth.Should().BeApproximately(Math.Pow(1 + 2 / 1200.0, 12) - 1, 1e-9);
        // Bei gleichem Zins bringt das Papier genau diesen Zins.
        var bond = Math.Pow(1.03, 1 / 12.0);
        var year = 0.2 * Math.Pow(1.005, 12) + 0.35 * Math.Pow(bond, 12) + 0.4 * Math.Pow(1 + 2 / 1200.0, 12) + 0.05;
        Of(0.2).Growth.Should().BeApproximately(year - 1, 1e-9);
        m.Mixes.Should().OnlyContain(x => x.Fall == 0 && x.Losses.All(l => l == 0) && Math.Abs(x.Weights.Stocks + x.Weights.Bonds + x.Weights.Cash + x.Weights.Gold - 1) < 1e-9);
        Of(0.8).OneOff.Better.Should().Be(1);
        // Der Verlauf beginnt bei 1 und hat ein Monatsende mehr als Monate.
        (Of(0.8).Path.Count, Of(0.8).Path[0]).Should().Be((301, 1.0));
    }

    [Fact]
    public void Ein_Einbruch_trifft_mehr_Aktien_staerker_und_Raten_mildern_ihn()
    {
        var m = Mixes.Measure(Input(i => i is > 100 and <= 110 ? 0.94 : 1.006))!;
        m.Mixes.Select(x => x.Fall).Should().BeInAscendingOrder();
        var bold = m.Mixes.Single(x => x.Weights.Stocks == 0.8);
        // Nach zehn Jahren hatte sich jeder Beginn erholt; auf dem Tagesgeld gab es nie einen Verlust.
        bold.Losses[0].Should().BeGreaterThan(0);
        bold.Losses[3].Should().Be(0);
        m.Mixes.Single(x => x.Weights.Stocks == 0).Losses.Should().OnlyContain(l => l == 0);
        bold.OneOff.WorstNow.Should().BeLessThan(bold.OneOff.WorstSplit);
    }

    [Fact]
    public void Zu_kurze_oder_lueckenhafte_Geschichte_gibt_keine_Zahl()
    {
        Mixes.Measure(Input(_ => 1.005) with { LongRate = Monthly(_ => 3m, 200) }).Should().BeNull();
        // Amtliche Zinsen kommen später als Kurse.
        Mixes.Measure(Input(_ => 1.005) with { LongRate = Monthly(_ => 3m, 299) })!.Months.Should().Be(300);
        Mixes.Measure(Input(_ => 1.005) with { World = [] }).Should().BeNull();
    }
}
