using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Importers.Tests.Market;

public class WorldDriverTests
{
    private static readonly DateOnly Start = new(2024, 1, 1);
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static MarketWorld World(string id, params (string Id, SeriesPoint[] Points)[] series)
    {
        var days = Today.DayNumber - Start.DayNumber + 1;
        SeriesPoint[] flat = [.. Enumerable.Range(0, days).Select(i => new SeriesPoint(Start.AddDays(i), 100))];
        var all = series.Append((MarketIds.Fund("urth"), flat)).Append((AssetCatalog.Goods.Series, flat)).ToDictionary(s => s.Item1, s => (IReadOnlyList<SeriesPoint>)s.Item2);
        var data = new MarketData(Start, [.. Enumerable.Repeat(100d, days)], all, [], null);
        return MarketWorlds.Build(data, MarketSignals.Build(data)).Single(w => w.Id == id);
    }

    private static SeriesPoint[] Months(Func<int, double> value, int count = 24) => [.. Enumerable.Range(0, count).Select(i => new SeriesPoint(new DateOnly(2026, 11, 1).AddMonths(i - count + 1), (decimal)value(i)))];

    [Fact]
    public void Es_sind_immer_vier_Bereiche_und_Fehlendes_wird_genannt()
    {
        var stocks = World("stocks");
        stocks.Drivers.Select(d => d.Name).Should().Equal("Konjunktur", "Geldpolitik", "Bewertung", "Ruhe an den Börsen");
        stocks.Drivers.Should().OnlyContain(d => d.Position == null && d.Signals.Count == 0 && d.Missing.Count >= 3);
        stocks.Score.Should().Be(stocks.Index!.Scale.Position, "ohne Umfeld zählt nur der Kurs");
        World("commodities").Drivers.Select(d => d.Name).Should().Equal("Dollar und Zinsen", "Nachfrage", "Angebot und Lager", "Stimmung");
        World("bitcoin").Drivers.Should().BeEmpty();
    }

    [Fact]
    public void Weltkonjunktur_zaehlt_Laender_mit_steigendem_Fruehindikator()
    {
        var codes = Countries.Codes.Take(10).ToArray();
        var world = World("stocks", [.. codes.Select((c, i) => (StoryIds.Oecd(StoryIds.Leading, c), Months(m => i < 8 ? 100 + m * 0.1 : 100 - m * 0.1)))]);
        var signal = world.Signals.Single(s => s.Id == "cycle-world");
        signal.Reading.Should().StartWith("In 8 von 10");
        signal.Tone.Should().Be(1);
        signal.Area.Should().Be("economy");
        world.Drivers[0].Position.Should().BeApproximately(signal.Scale!.Position, 0.001);

        World("stocks", [.. codes.Take(7).Select(c => (StoryIds.Oecd(StoryIds.Leading, c), Months(m => 100 + m)))]).Signals.Should().BeEmpty("sieben Länder sind nicht die Welt");
    }

    [Fact]
    public void Teure_Aktien_bremsen_und_guenstige_stuetzen()
    {
        // Aktienwert in Mio. Dollar je Quartal, Wirtschaftsleistung in Mrd.; der Anteil wächst über 30 Jahre stetig.
        SeriesPoint[] Quarters(Func<int, double> value) => [.. Enumerable.Range(0, 120).Select(i => new SeriesPoint(new DateOnly(2026, 7, 1).AddMonths(3 * (i - 119)), (decimal)value(i)))];
        var output = (RiskIds.Output, Quarters(_ => 20_000));
        // Der Aktienindex gibt vor, bis zu welchem Monat gerechnet wird.
        var index = (RiskIds.Shares, Months(_ => 100, 400));
        var dear = World("stocks", (RiskIds.Equities, Quarters(i => 10_000_000 + i * 200_000)), output, index).Signals.Single(s => s.Id == "buffett");
        dear.Tone.Should().Be(-1);
        dear.Value.Should().StartWith("168", "33,6 Billionen geteilt durch 20 Billionen; das letzte Quartal ist noch nicht veröffentlicht");
        World("stocks", (RiskIds.Equities, Quarters(i => 40_000_000 - i * 200_000)), output, index).Signals.Single(s => s.Id == "buffett").Tone.Should().Be(1);
    }

    [Fact]
    public void Leere_Lager_stuetzen_Rohstoffpreise()
    {
        SeriesPoint[] Weeks(decimal last) => [.. Enumerable.Range(0, 320).Select(i => new SeriesPoint(Today.AddDays(-3 - 7 * (319 - i)), i == 319 ? last : 400_000))];
        var tight = World("commodities", (StoryIds.OilStocks, Weeks(350_000)));
        tight.Signals.Single(s => s.Id == "stock-oil").Tone.Should().Be(1);
        tight.Drivers.Single(d => d.Id == "supply").Missing.Should().Equal("Gaslager in den USA", "Getreidevorräte");
        World("commodities", (StoryIds.OilStocks, Weeks(450_000))).Signals.Single(s => s.Id == "stock-oil").Tone.Should().Be(-1);
    }

    [Fact]
    public void Jeder_Bereich_zaehlt_gleich_viel()
    {
        // Zwei schlechte Kennzahlen im Bereich Stress, eine gute bei der Konjunktur: Bereiche gleichen sich aus, nicht Kennzahlen.
        var world = World("stocks", (MarketIds.Vix, [new(Today.AddDays(-1), 60)]), (RiskIds.Conditions, [new(Today.AddDays(-3), 3)]), (RiskIds.Industry, Months(i => i < 12 ? 100 : 130)), (RiskIds.Shares, Months(_ => 100)));
        world.Drivers.Single(d => d.Id == "stress").Signals.Should().Equal("vix", "conditions");
        world.Drivers.Single(d => d.Id == "stress").Position.Should().Be(-1);
        world.Drivers.Single(d => d.Id == "economy").Position.Should().Be(1);
        world.Score.Should().BeApproximately(world.Index!.Scale.Position / 2, 0.001);
    }

    [Fact]
    public void Texte_sprechen_nicht_von_Bitcoin()
    {
        var world = World("stocks", (MarketIds.Vix, [new(Today.AddDays(-1), 40)]), (MarketIds.RealYield10, [.. Enumerable.Range(0, 400).Select(i => new SeriesPoint(Today.AddDays(i - 400), 2 + i / 400m))]));
        world.Signals.Should().HaveCountGreaterThan(1).And.OnlyContain(s => s.Evidence == null && !s.Why.Contains("Bitcoin") && !s.Reading.Contains("Bitcoin"));
    }
}
