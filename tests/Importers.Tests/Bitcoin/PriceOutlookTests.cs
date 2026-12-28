using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Kursspannen aus der eigenen Schwankung.</summary>
public class PriceOutlookTests
{
    private static readonly DateOnly Start = new(2015, 1, 1);

    /// <summary>Zufällige Tagesrenditen mit fester Streuung, Startwert 100.</summary>
    private static double[] Walk(int days, double sigma, double drift = 0, int seed = 7)
    {
        var random = new Random(seed);
        var closes = new double[days];
        closes[0] = 100;
        for (var i = 1; i < days; i++)
            closes[i] = closes[i - 1] * Math.Exp(drift + sigma * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble()));
        return closes;
    }

    [Fact]
    public void Braucht_mehr_als_vier_Jahre_Kurse() => PriceOutlook.Calculate(Walk(1460, 0.02), Start).Should().BeNull();

    [Fact]
    public void Spannen_beginnen_beim_heutigen_Kurs_und_entsprechen_der_Streuung()
    {
        var closes = Walk(3000, 0.03);
        var outlook = PriceOutlook.Calculate(closes, Start)!;
        outlook.Day.Should().Be(Start.AddDays(2999));
        outlook.Price.Should().Be(closes[^1]);
        var result = outlook.Walk;
        result.Bands.P10[0].Should().BeApproximately(closes[^1], 1);
        result.Bands.P90[0].Should().BeApproximately(closes[^1], 1);
        result.Bands.P50.Should().HaveCount(PriceOutlook.Length + 1);
        // Außerhalb von ±10 % liegen bei einer Streuung von 0,285 etwa 72,5 %; die Drift verschiebt nur zwischen beiden Seiten.
        var h = result.Horizons.Single(x => x.Days == 90);
        (h.RiseShare + h.FallShare).Should().BeApproximately(0.725, 0.03);
        h.RiseShare.Should().BeInRange(0.25, h.UpShare);
        h.FallShare.Should().BeInRange(0.25, 1 - h.UpShare);
        for (var d = 1; d <= 365; d++)
            new[] { result.Bands.P10[d], result.Bands.P25[d], result.Bands.P50[d], result.Bands.P75[d], result.Bands.P90[d] }.Should().BeInAscendingOrder();
        // 80 % einer Normalverteilung liegen zwischen ±1,28 Streuungen; Streuung nach 90 Tagen = 0,03 * Wurzel(90).
        Math.Log(result.Bands.P90[90] / result.Bands.P10[90]).Should().BeApproximately(2 * 1.2816 * 0.03 * Math.Sqrt(90), 0.09);
    }

    [Fact]
    public void Vom_bisherigen_Anstieg_wird_nur_die_Haelfte_fortgeschrieben()
    {
        var closes = Walk(3000, 0.01, 0.002);
        var history = Math.Log(closes[^1] / closes[^1461]) / 1460;

        var result = PriceOutlook.Calculate(closes, Start)!.Walk;

        (Math.Log(result.Bands.P50[365] / closes[^1]) / 365).Should().BeApproximately(history / 2, 0.0001);
        result.Horizons.Select(h => h.Days).Should().Equal(30, 60, 90, 180, 270, 365, 730, 1095, 1460);
        result.Horizons[5].UpShare.Should().BeGreaterThan(0.9);
    }

    [Fact]
    public void Rueckrechnung_trifft_bei_echtem_Zufall_etwa_die_genannten_Anteile()
    {
        var result = PriceOutlook.Calculate(Walk(6000, 0.02), Start)!.Walk;

        result.Horizons[0].Checks.Should().Be(((6000 - 30 - 1 - 1460) / 10) + 1);
        result.Horizons[0].Inside80.Should().BeInRange(0.74, 0.86);
        result.Horizons[0].Inside50.Should().BeInRange(0.42, 0.58);
    }

    [Fact]
    public void Tiefe_Kurse_werden_so_oft_erreicht_wie_genannt()
    {
        var closes = Walk(6000, 0.02);
        var dips = PriceOutlook.Calculate(closes, Start)!.Dips;

        dips.Select(d => d.Days).Should().Equal(30, 60, 90, 180, 270, 365);
        dips.Should().OnlyContain(d => d.Tenth < d.Quarter && d.Quarter < d.Half && d.Half <= Math.Ceiling(closes.Last()));
        dips.Should().BeInDescendingOrder(d => d.Tenth);
        // Spiegelungsprinzip: Das Minimum eines Zufallspfads ohne Drift liegt mit 50 % unter −0,674 Streuungen; Tagesschlüsse treffen es etwas seltener.
        Math.Log(dips[2].Half / closes[^1]).Should().BeApproximately(-0.674 * 0.02 * Math.Sqrt(90), 0.035);
        dips[0].Checks.Should().BeGreaterThan(200);
        dips[0].HitHalf.Should().BeInRange(0.4, 0.6);
        dips[0].HitTenth.Should().BeInRange(0.04, 0.17);
    }

    [Fact]
    public void Kursmarken_werden_mit_der_Zeit_wahrscheinlicher_und_liegen_um_den_Kurs()
    {
        var closes = Walk(3000, 0.03);
        var result = PriceOutlook.Calculate(closes, Start)!.Walk;

        result.Levels.Should().BeInDescendingOrder(l => l.Price);
        result.Levels.Should().Contain(l => Math.Abs(l.Price - closes.Max()) < 1, "das bisherige Hoch gehört dazu");
        result.Levels.Should().OnlyContain(l => l.Reached[0] <= l.Reached[1] && l.Reached[1] <= l.Reached[2]);
    }

    [Fact]
    public void Derselbe_Tag_ergibt_dasselbe_Ergebnis()
    {
        var closes = Walk(2000, 0.03);
        var (one, two) = (PriceOutlook.Calculate(closes, Start)!, PriceOutlook.Calculate(closes, Start)!);
        one.Should().BeEquivalentTo(two, o => o.Excluding(x => x.Corrected));
        one.Corrected!(d => (0.0001 * d, 0.9)).Should().BeEquivalentTo(two.Corrected!(d => (0.0001 * d, 0.9)));
    }

    [Fact]
    public void Nach_ruhigen_Monaten_werden_lange_Zeitraeume_enger_und_kurze_nicht()
    {
        double[] logs = [.. Walk(2000, 0.03).Select(c => Math.Log(c))];
        for (var i = 1900; i < 2000; i++) logs[i] = logs[i - 1] + (i % 2 == 0 ? 0.01 : -0.01);

        var calm = PriceOutlook.Calm(logs, 1999);

        calm.Should().BeApproximately(Math.Pow(0.01 / 0.03, 1 / 3d), 0.03);
        PriceOutlook.CalmAt(calm, 30).Should().Be(1);
        PriceOutlook.CalmAt(calm, 60).Should().BeApproximately((1 + calm) / 2, 1e-9);
        PriceOutlook.CalmAt(calm, 365).Should().Be(calm);
    }

    [Fact]
    public void Kurze_Geschichte_gilt_als_grob_und_jede_Pruefung_nennt_die_uebliche_Abweichung()
    {
        var kurz = PriceOutlook.Calculate(Walk(1460 + 700, 0.02), Start)!;
        var lang = PriceOutlook.Calculate(Walk(1460 + 2000, 0.02), Start)!;

        kurz.Accuracy.Should().Be(new Accuracy(AccuracyGrade.Rough, 1.9));
        lang.Accuracy!.Grade.Should().Be(AccuracyGrade.Good);
        // Die Hälfte einer Normalverteilung liegt innerhalb von 0,67 Streuungen.
        lang.Walk.Horizons.Single(h => h.Days == 90).Typical.Should().BeApproximately(Math.Exp(0.6745 * 0.02 * Math.Sqrt(90)) - 1, 0.05);
        lang.Walk.Horizons[^1].Typical.Should().BeNull();
    }
}
