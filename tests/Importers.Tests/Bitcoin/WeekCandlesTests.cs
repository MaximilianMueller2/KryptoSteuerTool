using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

public class WeekCandlesTests
{
    private static Candle Week(DateOnly monday, double open, double high, double low, double close) => new(new(monday.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), open, high, low, close, 0);

    [Fact]
    public void Kerzen_und_Tageskurse_beginnen_am_selben_Montag_und_die_laufende_Woche_folgt_dem_Kurs()
    {
        var monday = new DateOnly(2026, 1, 5);
        // Kurse ab Samstag davor: Die angebrochene erste Woche fällt weg. Die zweite Woche fehlt in der Quelle.
        double[] closes = [1, 2, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 18, 17, 16, 15, 20, 30];
        var view = WeekCandles.View([Week(monday.AddDays(-7), 1, 2, 1, 2), Week(monday, 9, 17, 8, 16), Week(monday.AddDays(14), 15, 21, 14, 19)], monday.AddDays(-2), closes, "Q", "https://q.example/")!;

        view.Start.Should().Be(monday);
        view.Days.Should().Equal(closes[2..]);
        view.Open.Should().Equal(9, 16, 15);
        view.High.Should().Equal(17, 19, 30);
        view.Low.Should().Equal(8, 15, 14);
        view.Close.Should().Equal(16, 15, 30);
        view.Provider.Should().Be("Q");
    }

    [Fact]
    public void Ohne_Kerzen_im_Zeitraum_der_Kurse_gibt_es_kein_Schaubild() =>
        WeekCandles.View([], new(2026, 1, 5), [1, 2, 3], "Q", "https://q.example/").Should().BeNull();
}
