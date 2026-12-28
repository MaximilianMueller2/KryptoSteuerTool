using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Assets;

public class AssetCatalogTests
{
    private static readonly DateOnly Day = new(2026, 3, 2);

    [Fact]
    public void Es_gibt_42_Aktienmaerkte_und_14_Rohstoffe_mit_eigener_Reihe()
    {
        AssetCatalog.Stocks.Should().HaveCount(42).And.OnlyContain(a => a.Class == AssetClass.Stocks);
        AssetCatalog.Commodities.Should().HaveCount(14).And.OnlyContain(a => a.Class == AssetClass.Commodities);
        AssetCatalog.All.Select(a => a.Id).Should().OnlyHaveUniqueItems();
        AssetCatalog.All.Select(a => a.Series).Should().OnlyHaveUniqueItems();
        AssetCatalog.All.Where(a => a.Live is not null).Select(a => a.Live).Should().OnlyHaveUniqueItems("jeder Kontrakt gehört zu genau einem Wert");
        AssetCatalog.Stocks.Select(a => a.Group).Distinct().Should().Equal("Nordamerika", "Europa", "Asien und Pazifik", "Schwellenländer", "Weltweit");
        AssetCatalog.Commodities.Select(a => a.Group).Distinct().Should().Equal("Edelmetalle", "Energie", "Industriemetalle", "Landwirtschaft");
    }

    [Fact]
    public void Bekannte_Indizes_stehen_mit_ihrem_Namen_da_und_zaehlen_nicht_doppelt()
    {
        AssetCatalog.Stocks.Select(a => a.Name).Should().Contain(["S&P 500", "Nasdaq 100", "Dow Jones", "Russell 2000", "DAX", "MDAX", "TecDAX", "EURO STOXX 50", "STOXX Europe 600", "FTSE 100", "Nikkei 225"]);
        AssetCatalog.Stocks.Where(a => !a.Extra).Should().HaveCount(24, "gemeinsame Trefferquoten in der Doku sind an diesen Märkten gemessen");
        foreach (var name in new[] { "CAC 40", "SMI", "AEX", "FTSE MIB", "IBEX 35", "TOPIX" }) AssetCatalog.Stocks.Should().Contain(a => a.Note.Contains(name), "die Suche soll auch ähnliche Indizes finden");
    }

    [Fact]
    public void Verwechselbare_Kuerzel_sind_fest_zugeordnet()
    {
        AssetCatalog.Find("oil")!.Live.Should().Be("BZ", "CL ist die Sorte WTI, die Tagesreihe ist Brent");
        AssetCatalog.Find("copper")!.Live.Should().Be("XCU", "COP ist ConocoPhillips");
        AssetCatalog.Find("gibt-es-nicht").Should().BeNull();
    }

    [Fact]
    public void Preise_werden_in_uebliche_Einheiten_umgerechnet()
    {
        // Kaffee 319,71 US-Cent je Pfund, Kupfer 5,4766 US-Dollar je Pfund, Gas 2,70 US-Dollar je Million BTU.
        (319.71m * AssetCatalog.Find("coffee")!.Factor!.Value).Should().BeApproximately(7.048m, 0.001m);
        (5.4766m * AssetCatalog.Find("copper")!.LiveFactor).Should().BeApproximately(12073.8m, 1m);
        (2.70m * AssetCatalog.Find("gas")!.Factor!.Value).Should().BeApproximately(9.213m, 0.001m);
        AssetCatalog.Find("gold")!.Factor.Should().BeNull("der Wert eines Fondsanteils ist kein Goldpreis");
    }

    [Fact]
    public void Euro_nimmt_den_letzten_bekannten_Kurs_und_laesst_Tage_davor_weg()
    {
        SeriesPoint[] rates = [new(Day, 1.25m), new(Day.AddDays(3), 2m)];
        SeriesPoint[] dollars = [new(Day.AddDays(-1), 10), new(Day, 10), new(Day.AddDays(2), 20), new(Day.AddDays(3), 20)];

        Euro.From(dollars, rates).Should().Equal(new SeriesPoint(Day, 8), new SeriesPoint(Day.AddDays(2), 16), new SeriesPoint(Day.AddDays(3), 10));
        Euro.From(dollars, []).Should().BeEmpty("ohne Wechselkurs gibt es keinen Euro-Wert");
    }

    [Fact]
    public void Monatswerte_nehmen_den_Kurs_aus_der_Mitte_des_Monats()
    {
        SeriesPoint[] rates = [new(new(2026, 3, 2), 1m), new(new(2026, 3, 13), 2m), new(new(2026, 3, 25), 4m)];
        Euro.From([new(new(2026, 3, 1), 10)], rates, monthly: true).Should().Equal(new SeriesPoint(new(2026, 3, 1), 5));
    }

    [Fact]
    public void Ausschuettungen_zaehlen_mit_und_sehen_nicht_wie_Verluste_aus()
    {
        // Der Fonds zahlt am dritten Tag 10 aus und fällt genau darum; danach steigt er um 10 %.
        FundReturns.Total([new(Day.AddDays(3), 99, 0), new(Day, 80, 0), new(Day.AddDays(1), 100, 0), new(Day.AddDays(2), 90, 10)])
            .Should().Equal(new SeriesPoint(Day, 80), new SeriesPoint(Day.AddDays(1), 100), new SeriesPoint(Day.AddDays(2), 100), new SeriesPoint(Day.AddDays(3), 110));
        FundReturns.Total([]).Should().BeEmpty();
    }
}
