using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Wealth;
using KryptoSteuer.Domain.Ledger;
using AssetClass = KryptoSteuer.Domain.Ledger.AssetClass;

namespace KryptoSteuer.Importers.Tests.Wealth;

/// <summary>Blick durch die Fonds. Alle Bestände sind erfunden.</summary>
public class DepotLensTests
{
    private static readonly DateOnly Day = new(2026, 12, 24);
    private const string Tech = "Information Technology", Bank = "Financials", Us = "United States", De = "Germany";

    private static FundHolding Row(string name, decimal weight, string sector = Tech, string land = Us) => new(name[..Math.Min(4, name.Length)], name, sector, land, weight, 1);
    private static readonly Dictionary<string, FundReport> Reports = new FundReport[]
    {
        new("urth", Day, [Row("APPLE INC", 40), Row("JPMORGAN CHASE & CO", 30, Bank), Row("SAP", 30, land: De)]),
        new("ivv", Day, [Row("APPLE INC", 60), Row("JPMORGAN CHASE & CO", 40, Bank)]),
        new("acwi", Day, [Row("APPLE INC", 50), Row("SAP", 25, land: De), Row("TAIWAN SEMICONDUCTOR MANUFACTURING", 25, land: "Taiwan")]),
        new("ewg", Day, [Row("SAP", 50, land: De), Row("MERCK", 50, "Health Care", De)]),
    }.ToDictionary(r => r.Fund);

    private static DepotItem Item(string name, decimal? value, AssetClass kind = AssetClass.Etf, string? isin = null) => new(name, isin, kind, value);
    private static DepotView View(params DepotItem[] items) => DepotLens.Look(items, Reports)!;

    [Fact]
    public void Haelt_ein_Produkt_nicht_fuer_eine_Firma_nur_weil_der_Broker_es_Aktie_nennt()
    {
        var view = View(Item("CoinShares Physical XRP", 600, AssetClass.Stock, "GB00BLD4ZN31"), Item("iShares Core DAX UCITS ETF", 100, AssetClass.Stock, "DE0005933931"), Item("Apple", 50, AssetClass.Stock, "US0378331005"));

        view.Firms.Select(f => f.Name).Should().Equal("Apple");
        view.Others.Select(o => (o.Name, o.Why)).Should().Equal(("CoinShares Physical XRP", DepotGap.Coin), ("iShares Core DAX UCITS ETF", DepotGap.NoFile));
    }

    [Theory]
    [InlineData("iShares Core MSCI World UCITS ETF USD (Acc)", "urth", true)]
    [InlineData("MSCI World USD (Dist)", "urth", true)]
    [InlineData("MSCI World Screened USD (Acc)", "urth", false)]
    [InlineData("S&P 500 USD (Acc)", "ivv", true)]
    [InlineData("Vanguard S&amp;P 500 UCITS ETF", "ivv", true)]
    [InlineData("Core S&P 500 EUR Hedged (Acc)", "ivv", true)]
    [InlineData("MSCI USA USD (Acc)", "ivv", false)]
    [InlineData("NASDAQ-100 USD (Acc)", "iqq", true)]
    [InlineData("Nasdaq 100 EUR (Acc)", "iqq", true)]
    [InlineData("FTSE All-World USD (Acc)", "acwi", false)]
    [InlineData("MSCI ACWI USD (Acc)", "acwi", true)]
    [InlineData("Core MSCI EM IMI USD (Acc)", "eem", false)]
    [InlineData("MSCI Emerging Markets USD (Acc)", "eem", true)]
    [InlineData("STOXX Europe 600 EUR (Acc)", "stoxx600", true)]
    [InlineData("Core EURO STOXX 50 EUR (Acc)", "eurostoxx50", true)]
    [InlineData("MSCI EMU EUR (Acc)", "ezu", true)]
    [InlineData("MSCI Europe EUR (Acc)", "stoxx600", false)]
    [InlineData("Core DAX EUR (Acc)", "dax", true)]
    [InlineData("MDAX EUR (Acc)", "mdax", true)]
    [InlineData("TecDAX EUR (Acc)", "tecdax", true)]
    [InlineData("Core FTSE 100 GBP (Dist)", "ftse100", true)]
    [InlineData("Dow Jones Industrial Average USD (Acc)", "dow", true)]
    [InlineData("Nikkei 225 JPY (Acc)", "nikkei", true)]
    [InlineData("S&P MidCap 400 USD (Acc)", "ijh", true)]
    [InlineData("Russell 2000 USD (Acc)", "iwm", true)]
    [InlineData("MSCI Japan USD (Acc)", "ewj", true)]
    [InlineData("MSCI China USD (Acc)", "mchi", true)]
    public void Erkennt_den_Index_am_Namen(string name, string fund, bool exact)
    {
        var match = FundIndexes.Of(name);

        match.Should().NotBeNull(name);
        (match!.Fund, match.Exact).Should().Be((fund, exact), name);
        match.Sector.Should().BeNull();
    }

    [Theory]
    [InlineData("MSCI World Information Technology USD (Acc)", "urth", "Information Technology")]
    [InlineData("S&P 500 Health Care Sector USD (Acc)", "ivv", "Health Care")]
    public void Branchenfonds_sind_ein_Teil_des_Index(string name, string fund, string sector) =>
        FundIndexes.Of(name).Should().Be(new IndexMatch(fund, name.StartsWith("MSCI") ? "MSCI World" : "S&P 500", false, sector));

    [Theory]
    [InlineData("MSCI World Momentum Factor USD (Acc)")]
    [InlineData("S&P 500 2x Leveraged Daily")]
    [InlineData("ShortDAX Daily")]
    [InlineData("S&P 500 Equal Weight USD (Acc)")]
    [InlineData("MSCI World Small Cap USD (Acc)")]
    [InlineData("MSCI World ex USA USD (Acc)")]
    [InlineData("MSCI World SRI EUR (Acc)")]
    [InlineData("MSCI Emerging Markets ex China USD (Acc)")]
    [InlineData("Nasdaq 100 Covered Call")]
    [InlineData("Global Clean Energy USD (Dist)")]
    [InlineData("Euro Government Bond EUR (Acc)")]
    [InlineData("Rheinmetall")]
    [InlineData("")]
    public void Raet_nicht_wenn_der_Fonds_anders_gewichtet(string name) => FundIndexes.Of(name).Should().BeNull(name);

    [Fact]
    public void Rechnet_dieselbe_Firma_ueber_Fonds_und_Einzelaktie_zusammen()
    {
        var view = View(Item("MSCI World USD (Acc)", 1000), Item("S&P 500 USD (Acc)", 500), Item("Apple", 100, AssetClass.Stock, "US0378331005"));

        view.AnalysedEur.Should().Be(1600);
        var apple = view.Firms[0];
        apple.Name.Should().Be("Apple");
        apple.ValueEur.Should().Be(800, "400 über die Welt, 300 über den S&P 500, 100 direkt");
        apple.Weight.Should().Be(50);
        apple.Via.Select(v => (v.Name, v.ValueEur)).Should().Equal(("MSCI World USD (Acc)", 400m), ("S&P 500 USD (Acc)", 300m), ("Apple", 100m));
        view.Countries.Select(c => (c.Name, c.Weight)).Should().Equal(("USA", 81.2), ("Deutschland", 18.8));
        view.Sectors.First().Name.Should().Be("Technologie");
        view.Count.Should().Be(3);
        view.Effective.Should().BeInRange(2.5, 2.7);
    }

    [Fact]
    public void Nennt_wie_aehnlich_sich_zwei_Fonds_sind()
    {
        var view = View(Item("MSCI World USD (Acc)", 1000), Item("Core MSCI World EUR (Acc)", 10), Item("S&P 500 USD (Acc)", 500));

        view.Overlaps.Select(o => o.Percent).Should().Equal(100, 70, 70);
        view.Overlaps[0].First.Should().Be("MSCI World USD (Acc)");
    }

    [Fact]
    public void Zeigt_was_sich_nicht_aufschluesseln_laesst_mit_Grund()
    {
        var view = View(Item("S&P 500 USD (Acc)", 100), Item("Physical Gold USD (Acc)", 50, AssetClass.Etn), Item("CoinShares Physical XRP", 40, AssetClass.Etn), Item("Global Clean Energy", 30),
            Item("Euro Government Bond", 20), Item("Unbekannte AG", 10, AssetClass.Stock, "XX0000000001"), Item("MSCI World USD (Acc)", null), Item("Knock-Out Long", 5, AssetClass.Derivative));

        view.AnalysedEur.Should().Be(110, "die unbekannte Aktie zählt als Firma mit");
        view.Others.Select(o => (o.Name, o.Why)).Should().Equal(
            ("MSCI World USD (Acc)", DepotGap.NoPrice), ("Physical Gold USD (Acc)", DepotGap.Metal), ("CoinShares Physical XRP", DepotGap.Coin), ("Global Clean Energy", DepotGap.UnknownIndex), ("Euro Government Bond", DepotGap.Bond),
            ("Knock-Out Long", DepotGap.Derivative));
        view.Countries.Should().Contain(c => c.Name == "Unbekannt");
        view.Sectors.Should().Contain(s => s.Name == "Unbekannt");
    }

    [Fact]
    public void Fehlt_die_Fondsdatei_wird_das_gesagt_statt_geraten()
    {
        var view = View(Item("Apple", 10, AssetClass.Stock), Item("NASDAQ-100 USD (Acc)", 90));

        view.Others.Should().ContainSingle().Which.Why.Should().Be(DepotGap.NoFile);
        view.AnalysedEur.Should().Be(10);
    }

    [Fact]
    public void Gleiche_Namen_in_verschiedenen_Laendern_bleiben_getrennt()
    {
        var reports = new Dictionary<string, FundReport>(Reports) { ["ivv"] = new("ivv", Day, [Row("MERCK & CO INC", 100, "Health Care")]) };

        var view = DepotLens.Look([Item("MSCI Germany EUR (Acc)", 100), Item("S&P 500 USD (Acc)", 100), Item("Merck KGaA", 10, AssetClass.Stock, "DE0006599905"), Item("Merck & Co.", 20, AssetClass.Stock, "US58933Y1055")], reports)!;

        view.Firms.Select(f => (f.Country, f.ValueEur)).Should().Equal(("USA", 120m), ("Deutschland", 60m), ("Deutschland", 50m));
    }

    [Fact]
    public void Einzelaktien_finden_ihre_Branche_auch_bei_anderer_Schreibweise()
    {
        var view = View(Item("Taiwan Semiconductor Manufacturing (ADR)", 10, AssetClass.Stock, "US8740391003"), Item("JPMorgan Chase", 10, AssetClass.Stock, "US46625H1005"));

        view.Firms.Select(f => (f.Name, f.Country, f.Sector)).Should().BeEquivalentTo([("TSMC", "Taiwan", "Technologie"), ("JPMorgan Chase", "USA", "Banken und Versicherer")]);
    }

    [Fact]
    public void Vergleicht_mit_dem_Weltmarkt_samt_Schwellenlaendern()
    {
        var world = View(Item("S&P 500 USD (Acc)", 100)).World!;

        world.Countries.Select(c => (c.Name, c.Weight)).Should().Equal(("USA", 50), ("Deutschland", 25), ("Taiwan", 25));
        world.Effective.Should().BeApproximately(2.7, 0.05);
    }

    [Fact]
    public void Derselbe_Fonds_in_zwei_Depots_zaehlt_als_eine_Position()
    {
        var view = View(Item("S&P 500 USD (Acc)", 100, isin: "IE00B5BMR087"), Item("S&P 500 USD (Acc)", 50, isin: "IE00B5BMR087"));

        view.Overlaps.Should().BeEmpty();
        view.Firms[0].Via.Should().ContainSingle().Which.ValueEur.Should().Be(90);
        view.Funds.Should().ContainSingle();
    }

    [Fact]
    public void Ohne_Wertpapiere_gibt_es_nichts_zu_zeigen() => DepotLens.Look([], Reports).Should().BeNull();
}
