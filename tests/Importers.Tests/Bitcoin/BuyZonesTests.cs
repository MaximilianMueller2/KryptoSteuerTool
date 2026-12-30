using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Günstige Zonen, mit erfundenen Kursen.</summary>
public class BuyZonesTests
{
    private static readonly DateOnly Start = new(2013, 1, 1);

    /// <summary>Steigt langsam und schwankt dabei in Wellen von vier Jahren.</summary>
    private static double[] Waves(int days = 5000) => [.. Enumerable.Range(0, days).Select(i => 100 * Math.Exp(i * 0.0008 + 0.8 * Math.Sin(i * 2 * Math.PI / 1460)))];

    private static List<SeriesPoint> Mvrv(double[] closes, Func<int, double> realized, int until) => [.. Enumerable.Range(0, until).Select(i => new SeriesPoint(Start.AddDays(i), (decimal)(closes[i] / realized(i))))];

    [Fact]
    public void Zonen_sind_selten_und_liegen_lueckenlos_untereinander()
    {
        var closes = Waves();
        var view = BuyZones.Calculate(closes, Start, Mvrv(closes, i => 80 * Math.Exp(i * 0.0008), closes.Length))!;

        view.Mark.Should().Be("realized");
        view.MarkPrice.Should().BeApproximately(80 * Math.Exp(4999 * 0.0008), 1);
        view.Zones.Select(z => z.Rarity).Should().Equal(0.1, 0.05, 0.02);
        view.Zones[^1].From.Should().BeNull();
        for (var i = 1; i < view.Zones.Count; i++) view.Zones[i].To.Should().Be(view.Zones[i - 1].From);
        view.Zone.Should().Be(view.Zones.Count(z => closes[^1] <= z.To) - 1);
        // Höchstens jeder zehnte Tag war so günstig.
        view.Zones.Sum(z => z.Days).Should().BeInRange(250, 470);
    }

    [Fact]
    public void In_den_Zonen_brachten_Kaeufe_mehr_als_an_gewoehnlichen_Tagen()
    {
        var closes = Waves();
        var view = BuyZones.Calculate(closes, Start, Mvrv(closes, i => 100 * Math.Exp(i * 0.0008), closes.Length))!;

        view.Zones[0].UpShare.Should().BeGreaterThan(0.8).And.BeGreaterThan(view.UsualUp);
        view.Zones[0].Gain.Should().BeGreaterThan(view.UsualGain * 2);
        view.Zones[0].Phases.Should().BeInRange(2, 4);
        view.Zones[0].Drop.Should().BeInRange(-0.3, 0);
        view.Check!.UpShare.Should().BeGreaterThan(0.9, "auch ohne Wissen über die Zukunft");
        view.Waiting.Select(w => w.Years).Should().Equal(2, 4);
        view.Since.Should().Be(Start.AddDays(729));
        view.Trust.Should().Be(BuyTrust.Good);
    }

    [Theory]
    [InlineData(300, 3, 0.98, 2, 1, BuyTrust.Good)]
    [InlineData(300, 2, 1, 2, 1, BuyTrust.Thin)]
    [InlineData(300, 3, 1, 1, 1, BuyTrust.Thin)]
    [InlineData(300, 3, 0.95, 1, 0.54, BuyTrust.None)]
    [InlineData(300, 3, 0.6, 2, 0.9, BuyTrust.None)]
    [InlineData(0, 0, 0, 0, 0, BuyTrust.None)]
    public void Verlaesslich_sind_Zonen_nur_mit_mehreren_guten_Faellen(int days, int phases, double up, int checkPhases, double checkUp, BuyTrust expected) =>
        BuyZones.TrustOf(new(days, phases, up, 0.5), new(10, checkPhases, checkUp, 0.5)).Should().Be(expected);

    [Fact]
    public void Ein_Coin_der_immer_nur_faellt_bekommt_keine_belegten_Zonen()
    {
        var closes = Enumerable.Range(0, 3000).Select(i => 100 * Math.Exp(-i * 0.0015 + 0.3 * Math.Sin(i * 2 * Math.PI / 700))).ToArray();
        BuyZones.Calculate(closes, Start, [])!.Trust.Should().Be(BuyTrust.None);
    }

    [Fact]
    public void Ohne_frischen_Realized_Price_gilt_der_200_Week_MA()
    {
        var closes = Waves();
        BuyZones.Calculate(closes, Start, Mvrv(closes, _ => 100, closes.Length - 60))!.Mark.Should().Be("200-week");
    }

    [Fact]
    public void Warten_bringt_nichts_wenn_der_Kurs_stark_steigt()
    {
        var closes = Enumerable.Range(0, 5000).Select(i => 100 * Math.Exp(i * 0.003 + 0.5 * Math.Sin(i * 2 * Math.PI / 1460))).ToArray();
        var view = BuyZones.Calculate(closes, Start, [])!;
        view.Waiting[1].Better.Should().BeLessThan(0.1);
        view.Waiting[1].Median.Should().BeNegative();
    }

    [Fact]
    public void Ohne_Schwankung_gibt_es_keine_Zonen() => BuyZones.Calculate([.. Enumerable.Range(0, 4000).Select(i => 100 * Math.Exp(i * 0.001))], Start, []).Should().BeNull();

    [Fact]
    public void Braucht_genug_Vorgeschichte() => BuyZones.Calculate(Waves(1400), Start, []).Should().BeNull();

    [Fact]
    public void Auch_winzige_Kurse_behalten_ihre_Stellen()
    {
        var view = BuyZones.Calculate([.. Waves().Select(c => c / 1e8)], Start, [])!;
        view.Zones.Select(z => z.To).Should().OnlyHaveUniqueItems().And.OnlyContain(p => p > 0);
    }

    [Fact]
    public void Bitcoin_wartet_auf_den_Realized_Price()
    {
        var closes = Waves();
        BuyZones.ForBitcoin(closes, Start, []).Should().BeNull("ein anderer Maßstab ergäbe andere Zonen");
        BuyZones.ForBitcoin(closes, Start, Mvrv(closes, i => 80 * Math.Exp(i * 0.0008), closes.Length))!.Mark.Should().Be("realized");
    }
}
