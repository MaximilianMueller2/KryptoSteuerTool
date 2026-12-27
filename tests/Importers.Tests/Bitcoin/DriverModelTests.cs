using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Einflüsse auf die Prognose: was sich bewährt hat, verschiebt die Spannen, alles andere kaum.</summary>
public class DriverModelTests
{
    private static readonly DateOnly Start = new(2015, 1, 1);
    private const int Days = 4000;

    /// <summary>Der Einfluss wechselt alle 100 Tage zufällig; ist er hoch, steigt der Kurs danach schneller.</summary>
    private static (double[] Closes, double[] Useful, double[] Noise) World(double strength = 0.004)
    {
        var random = new Random(3);
        var (closes, useful, noise) = (new double[Days], new double[Days], new double[Days]);
        closes[0] = 100;
        for (var i = 0; i < Days; i++)
        {
            useful[i] = i % 100 == 0 ? random.NextDouble() * 2 - 1 : useful[i - 1];
            noise[i] = i % 100 == 0 ? random.NextDouble() * 2 - 1 : noise[i - 1];
            if (i > 0) closes[i] = closes[i - 1] * Math.Exp(useful[i - 1] * strength + (random.NextDouble() - 0.5) * 0.06);
        }

        useful[^1] = 1;
        return (closes, useful, noise);
    }

    private static double[] Logs(double[] closes) => [.. closes.Select(c => Math.Log(c))];
    private static double[] Flip(double[] x) => [.. x.Select(v => -v)];

    [Fact]
    public void Bewaehrter_Einfluss_verschiebt_und_verengt_Zufall_kaum()
    {
        var (closes, useful, noise) = World();
        var tilt = new DriverModel(Logs(closes), [new("nützlich", [useful]), new("zufall", [noise])]).At(Days - 1);

        tilt.Push(0, 30).Should().BeInRange(0.02, 0.12, "nach 30 Tagen brachte der höchste Stand etwa 12 %; das Gewicht ist gedämpft");
        Math.Abs(tilt.Push(1, 30)).Should().BeLessThan(tilt.Push(0, 30) / 4);
        tilt.At(30).Scale.Should().BeLessThan(1);
        tilt.At(0).Should().Be((0, 1), "der heutige Kurs steht fest");
    }

    [Fact]
    public void Wirkung_gegen_die_uebliche_Lesart_zaehlt_nicht()
    {
        var (closes, useful, _) = World();
        var tilt = new DriverModel(Logs(closes), [new("verkehrt", [Flip(useful)])]).At(Days - 1);

        tilt.Push(0, 30).Should().Be(0);
        tilt.At(30).Scale.Should().Be(1);
        new DriverModel(Logs(closes), [new("beides", [Flip(useful), useful])]).At(Days - 1).Push(0, 30).Should().BeGreaterThan(0.02, "ohne feste Richtung lernt die Rechnung sie selbst");
    }

    [Fact]
    public void Frueherer_Tag_kennt_nichts_was_danach_kam()
    {
        var (closes, useful, noise) = World();
        const int then = 2500;
        var full = new DriverModel(Logs(closes), [new("a", [useful]), new("b", [noise])]).At(then);
        var cut = new DriverModel(Logs(closes[..(then + 1)]), [new("a", [useful[..(then + 1)]]), new("b", [noise[..(then + 1)]])]).At(then);

        full.Shift.Should().Equal(cut.Shift, (a, b) => Math.Abs(a - b) < 1e-9);
        full.Scale.Should().Equal(cut.Scale, (a, b) => Math.Abs(a - b) < 1e-9);
    }

    [Fact]
    public void Ohne_Einfluss_oder_ohne_heutigen_Wert_bleibt_alles_wie_es_ist()
    {
        var (closes, useful, _) = World();
        useful[^1] = double.NaN;
        var model = new DriverModel(Logs(closes), [new("fehlt", [useful])]);

        model.Drivers.Should().BeEmpty();
        model.At(Days - 1).At(365).Should().Be((0, 1));
    }

    [Fact]
    public void Prognose_nennt_jeden_Einfluss_und_verschiebt_ihre_Mitte()
    {
        var (closes, useful, _) = World();
        var plain = PriceOutlook.Calculate(closes, Start, halvings: false)!;
        var with = PriceOutlook.Calculate(closes, Start, halvings: false, drivers: [new("nützlich", [useful])])!;

        plain.Walk.Drivers.Should().BeEmpty();
        var driver = with.Walk.Drivers.Single();
        driver.Score.Should().Be(1);
        driver.Push.Should().HaveCount(PriceOutlook.HorizonDays.Count);
        (with.Walk.Bands.P50[30] / plain.Walk.Bands.P50[30] - 1).Should().BeApproximately(driver.Push[0], 0.01);
        with.Walk.Horizons[0].Inside80.Should().BeInRange(0.72, 0.88, "die engeren Spannen müssen in der Rückrechnung halten");
    }

    [Fact]
    public void Bekannte_Rueckrechnung_aendert_das_Ergebnis_nicht()
    {
        var (closes, useful, _) = World();
        Driver[] drivers = [new("a", [useful])];
        var first = PriceOutlook.Calculate(closes, Start, halvings: false, drivers: drivers)!;

        PriceOutlook.Calculate(closes, Start, halvings: false, drivers: drivers, history: first.History).Should().BeEquivalentTo(first, o => o.Excluding(x => x.Corrected));
    }

    [Fact]
    public void Einfluesse_auf_Bitcoin_entstehen_auch_ohne_Marktdaten_aus_dem_Kurs()
    {
        double[] closes = [.. Enumerable.Range(0, Days).Select(i => 100 * Math.Exp(i * 0.001 + Math.Sin(i / 150d) * 0.5))];
        var drivers = OutlookDrivers.ForBitcoin(closes, Start, new Dictionary<string, IReadOnlyList<SeriesPoint>>());

        new DriverModel(Logs(closes), drivers).Drivers.Select(d => d.Id).Should().Equal(OutlookDrivers.Valuation, OutlookDrivers.Trend);
    }

    [Fact]
    public void Wachsendes_Interesse_gilt_als_guenstig_und_grosse_Angst_auch()
    {
        double[] closes = [.. Enumerable.Repeat(100d, Days)];
        var series = new Dictionary<string, IReadOnlyList<SeriesPoint>>
        {
            [MarketIds.Attention] = [.. Enumerable.Range(0, Days).Select(i => new SeriesPoint(Start.AddDays(i), i % 50 + (i > Days - 40 ? 3000 : 1000)))],
            [MarketSeries.FearGreed] = [.. Enumerable.Range(0, Days).Select(i => new SeriesPoint(Start.AddDays(i), i > Days - 40 ? 8 : 40 + i % 30))],
        };

        var drivers = OutlookDrivers.ForBitcoin(closes, Start, series).ToDictionary(d => d.Id, d => d.Columns[0][^1]);

        drivers[OutlookDrivers.Attention].Should().BeGreaterThan(1);
        drivers[OutlookDrivers.Mood].Should().BeGreaterThan(1);
    }
}
