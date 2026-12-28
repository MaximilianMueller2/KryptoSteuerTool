using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Assets;

public class AssetStoryTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static FundHolding Row(string name, string sector, decimal weight, string location = "Germany") => new("X", name, sector, location, weight, 10);

    [Fact]
    public void Zusammensetzung_fasst_Aktiengattungen_eines_Unternehmens_zusammen()
    {
        var result = Compositions.Of(new("iev", Today, [Row("ALPHABET INC CLASS A", "Communication", 30, "United States"), Row("SAP", "Information Technology", 30), Row("ALPHABET INC CLASS C", "Communication", 20, "United States"), Row("ENEL", "Utilities", 20, "Italy")]))!;

        result.Largest.Should().Equal(new Share("Alphabet", 50), new Share("SAP", 30), new Share("ENEL", 20));
        result.Count.Should().Be(3);
        result.Effective.Should().Be(2.6, "1 geteilt durch 0,25 + 0,09 + 0,04");
        result.Top.Should().Be(100);
        result.Sectors.Should().Equal(new Share("Medien und Telefon", 50), new Share("Technologie", 30), new Share("Strom und Wasser", 20));
        result.Countries.Select(c => c.Name).Should().Equal("USA", "Deutschland", "Italien");
    }

    [Fact]
    public void Anteile_beziehen_sich_nur_auf_die_Aktien_und_einzelne_Auslaender_machen_noch_kein_zweites_Land()
    {
        var result = Compositions.Of(new("ewg", Today, [Row("A AG", "Industrials", 48), Row("B AG", "Unbekannt", 47), Row("C NV", "Industrials", 1, "Netherlands")]))!;
        result.Largest[0].Weight.Should().Be(50, "ohne die 4 % Bargeld");
        result.Sectors.Should().Contain(s => s.Name == "Sonstiges");
        result.Countries.Should().BeEmpty();
        Compositions.Of(null).Should().BeNull();
        Compositions.Of(new("ewg", Today, [])).Should().BeNull();
    }

    [Theory]
    [InlineData("SIEMENS N AG", "Siemens")]
    [InlineData("BANK OF AMERICA CORP", "Bank of America")]
    [InlineData("LVMH", "LVMH")]
    [InlineData("BMW AG", "BMW")]
    [InlineData("META PLATFORMS INC CLASS A", "Meta Platforms")]
    [InlineData("AMAZON.COM INC", "Amazon.com")]
    [InlineData("THE KROGER", "The Kroger")]
    [InlineData("ROCHE HOLDING PS PAR AG", "Roche Holding")]
    [InlineData("SAMSUNG ELECTRONICS LTD", "Samsung Electronics")]
    public void Namen_werden_lesbar(string raw, string expected) => CompanyNames.Nice(CompanyNames.Issuer(raw)).Should().Be(expected);

    [Fact]
    public void Lager_vergleicht_sich_mit_derselben_Jahreszeit()
    {
        // Jedes Jahr voll im November, leer im März; dieses Jahr ein Zehntel weniger.
        var first = new DateOnly(2020, 1, 3);
        var points = Enumerable.Range(0, 364).Select(i => first.AddDays(7 * i)).Where(d => d <= Today)
            .Select(d => new SeriesPoint(d, (decimal)(3000 + 500 * Math.Cos((d.DayOfYear - 320) / 365.25 * 2 * Math.PI)) * (d.Year == 2026 ? 0.9m : 1))).ToArray();
        var level = StockLevels.Weekly(points, Today)!;
        level.Percent.Should().BeApproximately(-10, 0.3);
        level.Years.Should().Be(5);

        StockLevels.Weekly(points, Today.AddDays(60)).Should().BeNull("ein alter Stand ist kein heutiger");
        StockLevels.Weekly(points[^150..], Today).Should().BeNull("ohne fünf Jahre gibt es kein Üblich");
    }

    [Fact]
    public void Vorrat_vergleicht_sich_mit_den_zehn_Ernten_davor()
    {
        var points = Enumerable.Range(2010, 17).Select(y => new SeriesPoint(new(y, 1, 1), y == 2026 ? 24 : y < 2016 ? 99 : 30)).ToArray();
        StockLevels.Yearly(points, Today).Should().BeEquivalentTo(new { Value = 24d, Average = 30d, Percent = -20d, Years = 10 });
        StockLevels.Yearly(points[..5], Today).Should().BeNull();
        StockLevels.Yearly(points, Today.AddYears(2)).Should().BeNull();
    }

    [Fact]
    public void Gleichlauf_vergleicht_Wochen_und_braucht_genug_davon()
    {
        var random = new Random(3);
        var world = new List<SeriesPoint>();
        var (same, reverse) = (new List<SeriesPoint>(), new List<SeriesPoint>());
        var level = 100d;
        for (var d = Today.AddYears(-3); d <= Today; d = d.AddDays(1))
        {
            level *= 1 + (random.NextDouble() - 0.5) / 50;
            world.Add(new(d, (decimal)level));
            same.Add(new(d, (decimal)(level * 2)));
            reverse.Add(new(d, (decimal)(10000 / level)));
        }

        AssetStoryService.TieOf(same, world).Should().Be(1);
        AssetStoryService.TieOf(reverse, world).Should().Be(-1);
        AssetStoryService.TieOf(same[^200..], world).Should().BeNull();
        AssetStoryService.TieOf([], world).Should().BeNull();
    }

    [Fact]
    public void Jeder_Aktienmarkt_hat_ein_Land_oder_bewusst_keins()
    {
        AssetCatalog.Stocks.Where(a => Countries.Of(a.Id).Currency is null).Select(a => a.Id).Should().BeEquivalentTo("europe", "stoxx600", "emerging", "acwi");
        AssetCatalog.Stocks.Where(a => Countries.Of(a.Id).Code is null).Select(a => a.Id).Should().BeEquivalentTo("emerging", "taiwan", "hongkong", "singapore", "saudi", "acwi");
        Countries.EcbCurrencies.Should().OnlyHaveUniqueItems().And.NotContain(["USD", "EUR", "TWD", "SAR"]);
        AssetCatalog.Commodities.Where(a => StoryIds.Stocks(a.Id) is not null).Select(a => a.Id).Should().BeEquivalentTo("oil", "gas", "wheat", "corn", "soy", "coffee", "sugar");
    }
}
