using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Assets;

public class ReturnSplitTests
{
    private static readonly DateOnly To = new(2026, 12, 23);
    private static readonly DateOnly From = To.AddYears(-1);

    private static SeriesPoint[] Two(double before, double now) => [new(From, (decimal)before), new(To, (decimal)now)];
    private static ReturnSplit Year(ReturnSplits.Input input) => ReturnSplits.Calculate(input).Single(s => s.Period == "year");

    [Fact]
    public void Kurs_Ausschuettung_und_Waehrung_ergeben_zusammen_genau_die_Veraenderung_in_Euro()
    {
        // Japan: Kurs in Yen +20 %, Yen von 150 auf 180 je Euro, Dollar von 1,00 auf 1,20 je Euro, 3 % Ausschüttung.
        var fund = 100d * 1.2 / (180 / 150d) * 1.2;
        var split = Year(new(Two(100, fund), Two(100, fund * 1.03), Two(1, 1.2), Two(150, 180)));

        split.Total.Should().BeApproximately(3, 0.01, "Kursgewinn und schwacher Yen heben sich auf");
        split.Rate.Should().BeApproximately(-16.67, 0.01, "ein Yen kostet ein Sechstel weniger Euro");
        split.Parts.Select(p => p.Id).Should().Equal("price", "payout", "currency");
        split.Parts.Sum(p => p.Points).Should().BeApproximately(split.Total, 0.02);
        split.Parts[0].Points.Should().BeApproximately(-split.Parts[2].Points, 0.02);
        split.Parts[1].Points.Should().BeApproximately(3, 0.02);
        (split.From, split.To).Should().Be((From, To));
    }

    [Fact]
    public void In_Euro_gehandelte_Maerkte_haben_keinen_Waehrungsanteil()
    {
        // Der Fonds steht in Dollar; steigt nur der Dollarkurs des Euro, hat sich für Anleger in Euro nichts bewegt.
        var split = Year(new(Two(100, 110), Two(100, 110), Two(1, 1.1), Two(1, 1)));
        split.Total.Should().Be(0);
        split.Parts.Should().OnlyContain(p => p.Points == 0);
    }

    [Fact]
    public void Mehrere_Waehrungen_stecken_ausdruecklich_im_Kurs()
    {
        var split = Year(new(Two(100, 120), null, Two(1, 1), []));
        split.Parts.Should().Equal(new ReturnPart("mixed", 20));
        split.Rate.Should().BeNull();
    }

    [Fact]
    public void Bei_den_USA_teilt_sich_der_Kurs_in_Gewinne_und_Bewertung()
    {
        var split = Year(new(Two(100, 121), Two(100, 121), Two(1, 1), Two(1, 1)) { Growth = new Dictionary<string, double> { ["year"] = 10 } });
        split.Parts.Select(p => p.Id).Should().Equal("earnings", "valuation", "payout", "currency");
        split.Parts[0].Points.Should().BeApproximately(split.Parts[1].Points, 0.02);
        split.Parts.Sum(p => p.Points).Should().BeApproximately(21, 0.02);
    }

    [Fact]
    public void Fehlende_oder_alte_Werte_ergeben_keinen_Zeitraum_statt_einer_falschen_Null()
    {
        ReturnSplits.Calculate(new([], null, Two(1, 1), [])).Should().BeEmpty();
        ReturnSplits.Calculate(new(Two(100, 120), null, [], [])).Should().BeEmpty("ohne Wechselkurs gibt es keinen Euro-Wert");
        ReturnSplits.Calculate(new(Two(100, 120), null, Two(1, 1), [])).Select(s => s.Period).Should().Equal(["year"], "vor einem Monat gab es keinen Kurs, der Wert von vor einem Jahr zählt dafür nicht");
        ReturnSplits.Calculate(new(Two(100, 120), null, Two(1, 1), [new(From, 1)])).Should().OnlyContain(s => s.Rate == null, "die Währung endet vor einem Jahr");
    }

    [Fact]
    public void Monatspreise_nehmen_den_Wechselkurs_der_Monatsmitte()
    {
        SeriesPoint[] prices = [new(new(2026, 10, 1), 100), new(new(2026, 11, 1), 110)];
        SeriesPoint[] rates = [new(new(2026, 10, 1), 5), new(new(2026, 10, 15), 1), new(new(2026, 11, 2), 5), new(new(2026, 11, 13), 1.1m)];
        var month = ReturnSplits.Calculate(new(prices, null, rates, rates, Monthly: true)).Single(s => s.Period == "month");
        month.Total.Should().Be(0);
        month.Rate.Should().BeApproximately(-9.09, 0.01);
    }
}
