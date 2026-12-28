using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Market;

public class MarketWorldTests
{
    private const int Days = 1000;
    private static readonly DateOnly Start = new(2024, 1, 1);
    private static readonly DateOnly Today = Start.AddDays(Days - 1);

    /// <summary>Kurs, der jeden Tag um denselben Anteil steigt oder fällt.</summary>
    private static SeriesPoint[] Steady(double perDay, double first = 100) => [.. Enumerable.Range(0, Days).Select(i => new SeriesPoint(Start.AddDays(i), (decimal)(first * Math.Pow(1 + perDay, i))))];

    private static IReadOnlyList<MarketWorld> Build(double bitcoin, params (string Id, SeriesPoint[] Points)[] series)
    {
        var data = new MarketData(Start, [.. Steady(bitcoin).Select(p => (double)p.Value)], series.ToDictionary(s => s.Id, s => (IReadOnlyList<SeriesPoint>)s.Points), [], null);
        return MarketWorlds.Build(data, MarketSignals.Build(data));
    }

    [Fact]
    public void Es_gibt_immer_dieselben_fuenf_Maerkte_und_ohne_Daten_keine_geratene_Lage()
    {
        var worlds = Build(0.001);
        worlds.Select(w => w.Id).Should().Equal("bitcoin", "og", "alts", "stocks", "commodities");
        worlds[0].Score.Should().BeGreaterThan(0, "der Kurs selbst steigt");
        worlds.Skip(1).Should().OnlyContain(w => w.Score == null && w.Assets.Count == 0, "Umfeld allein sagt nichts über einen Markt ohne Kurs");
    }

    [Fact]
    public void Lage_von_Bitcoin_gewichtet_jeden_Bereich_gleich()
    {
        MarketSignal At(string area, double position) => new("x", area, "x", null, "", 1, new(position, null, null), "", null);
        MarketWorlds.ScoreOf([At("money", 1), At("money", 1), At("money", 1), At("mood", -1)]).Should().Be(0);
        MarketWorlds.ScoreOf([]).Should().BeNull();
    }

    [Fact]
    public void Rohstoffe_zeigen_jeden_Kurs_mit_Trend_und_Veraenderung()
    {
        var world = Build(0, (MarketIds.GoldTrust, Steady(0.001)), (MarketIds.Oil, Steady(-0.001))).Single(w => w.Id == "commodities");

        world.Assets.Select(a => a.Id).Should().Equal("gold", "oil");
        var (gold, oil) = (world.Assets[0], world.Assets[1]);
        gold.Tone.Should().Be(1);
        gold.Scale.Position.Should().BeGreaterThan(1 / 3d);
        gold.Month.Should().BeApproximately((Math.Pow(1.001, 30) - 1) * 100, 0.05);
        gold.Year.Should().BeApproximately((Math.Pow(1.001, 365) - 1) * 100, 0.1);
        gold.Day.Should().Be(Today);
        gold.Spark.Should().HaveCount(53).And.BeInAscendingOrder();
        oil.Tone.Should().Be(-1);
        world.Score.Should().BeApproximately(0, 0.01, "Gold steigt, Öl fällt, sonst ist nichts bekannt");
    }

    [Fact]
    public void Kurze_Geschichte_bekommt_keinen_Trend()
    {
        var world = Build(0, (MarketIds.GoldTrust, Steady(0.001)[^150..])).Single(w => w.Id == "commodities");
        world.Assets.Should().BeEmpty("für den 200-Tage-Schnitt fehlen Tage");
    }

    [Fact]
    public void Haengt_eine_Quelle_hinterher_zaehlt_ihr_letzter_Kurstag()
    {
        // Gold bis heute, Öl drei Tage älter: Beide stiegen je Tag gleich viel, also auch im Jahr.
        var world = Build(0, (MarketIds.GoldTrust, Steady(0.001)), (MarketIds.Oil, Steady(0.001)[..^3])).Single(w => w.Id == "commodities");
        world.Assets[1].Day.Should().Be(Today.AddDays(-3));
        world.Assets[1].Year.Should().Be(world.Assets[0].Year);
        Build(0, (MarketIds.GoldTrust, Steady(0.001)), (MarketIds.Oil, Steady(0.001)[..^60])).Single(w => w.Id == "commodities").Assets.Should().ContainSingle("zwei Monate alte Kurse beschreiben nicht die Lage");
    }

    [Fact]
    public void Umfeld_zaehlt_zur_Haelfte_und_spricht_nicht_von_Bitcoin()
    {
        var world = Build(0, (MarketIds.Fund("urth"), Steady(0.001)), (MarketIds.Vix, [new(Today.AddDays(-3), 40)])).Single(w => w.Id == "stocks");

        world.Index!.Id.Should().Be("world");
        world.Assets.Should().BeEmpty("die Kurve des ganzen Markts ist kein einzelner Markt");
        world.Signals.Single().Id.Should().Be("vix");
        world.Signals.Should().OnlyContain(s => s.Evidence == null && s.Area == "stress", "der Rückblick gilt nur für Bitcoin");
        world.Score.Should().BeApproximately((world.Index.Scale.Position + world.Signals[0].Scale!.Position) / 2, 0.001);
    }

    [Fact]
    public void Jede_Gruppe_zaehlt_gleich_viel_egal_wie_viele_Maerkte_sie_hat()
    {
        // Drei steigende Länder in Europa, ein fallendes in Asien, der Weltmarkt seitwärts.
        var world = Build(0, (MarketIds.Fund("urth"), Steady(0)), (MarketIds.Fund("ewg"), Steady(0.01)), (MarketIds.Fund("ewq"), Steady(0.01)), (MarketIds.Fund("ewu"), Steady(0.01)), (MarketIds.Fund("ewj"), Steady(-0.01)))
            .Single(w => w.Id == "stocks");

        world.Assets.Select(a => (a.Id, a.Group)).Should().Equal(("germany", "Europa"), ("france", "Europa"), ("uk", "Europa"), ("japan", "Asien und Pazifik"));
        world.Score.Should().BeApproximately(0, 0.01);
    }

    [Fact]
    public void Sich_ueberschneidende_Indizes_stehen_da_zaehlen_aber_nicht_mit()
    {
        var world = Build(0, (MarketIds.Fund("ewg"), Steady(0.01)), (MarketIds.Fund("ewj"), Steady(-0.01)), (MarketIds.Index("dax"), Steady(0.01)), (MarketIds.Index("nikkei"), Steady(0.01))).Single(w => w.Id == "stocks");

        world.Assets.Where(a => a.Extra).Select(a => a.Id).Should().Equal("dax", "nikkei");
        world.Score.Should().BeApproximately(0, 0.01);
    }

    [Fact]
    public void Monatspreise_vergleichen_sich_mit_dem_Zehn_Monats_Schnitt()
    {
        // 14 Monate zu 100, danach 120; der letzte Monat liegt 60 Tage zurück.
        var months = Enumerable.Range(0, 15).Select(i => new SeriesPoint(new DateOnly(2025, 5, 1).AddMonths(i), i == 14 ? 120 : 100)).ToArray();
        var copper = Build(0, ("fred-PCOPPUSDM", months)).Single(w => w.Id == "commodities").Assets.Single();

        copper.Should().BeEquivalentTo(new { Id = "copper", Monthly = true, Group = "Industriemetalle", Day = new DateOnly(2026, 7, 1), Month = 20d, Quarter = 20d, Year = 20d, Unit = "Tonne", Price = 120d, Currency = "USD" });
        copper.Average.Should().BeApproximately(17.65, 0.01, "120 gegen den Schnitt aus neunmal 100 und einmal 120");
        copper.Spark.Should().HaveCount(13);
        Build(0, ("fred-PCOPPUSDM", months[^9..])).Single(w => w.Id == "commodities").Assets.Should().BeEmpty("für den Schnitt fehlt ein Monat");
    }

    [Fact]
    public void Aktien_und_Rohstoffe_stehen_in_Euro_sobald_der_Wechselkurs_da_ist()
    {
        // Öl bleibt in US-Dollar gleich, der Euro wird jeden Tag 0,1 % teurer: In Euro fällt Öl.
        var world = Build(0, (MarketIds.Oil, Steady(0, 80)), (MarketIds.UsdPerEur, Steady(0.001, 1))).Single(w => w.Id == "commodities");

        var oil = world.Assets.Single();
        oil.Currency.Should().Be("EUR");
        oil.Month.Should().BeApproximately((Math.Pow(1.001, -30) - 1) * 100, 0.05);
        oil.Price.Should().BeApproximately(80 / Math.Pow(1.001, Days - 1), 0.05);
        oil.Unit.Should().Be("Fass");
    }

    [Fact]
    public void Coins_bleiben_in_Dollar_nennen_fuer_den_Vergleich_aber_auch_die_Veraenderung_in_Euro()
    {
        var bitcoin = Build(0, (MarketIds.UsdPerEur, Steady(0.001, 1)))[0].Index!;
        bitcoin.Month.Should().Be(0);
        bitcoin.Currency.Should().Be("USD");
        bitcoin.Euro!.Month.Should().BeApproximately((Math.Pow(1.001, -30) - 1) * 100, 0.05);
        Build(0)[0].Index!.Euro.Should().BeNull("ohne Wechselkurs wird nichts geraten");
    }

    [Fact]
    public void Fehlende_Maerkte_und_der_Abstand_vom_Jahreshoch_stehen_dabei()
    {
        var world = Build(0, (MarketIds.GoldTrust, Steady(-0.001))).Single(w => w.Id == "commodities");
        world.Missing.Should().HaveCount(14).And.StartWith(["Rohstoffe gesamt", "Silber"]).And.NotContain("Gold");
        world.Assets.Single().High.Should().BeApproximately((Math.Pow(0.999, 364) - 1) * 100, 0.05);
        Build(0, (MarketIds.GoldTrust, Steady(0.001))).Single(w => w.Id == "commodities").Assets.Single().High.Should().Be(0);
        Build(0, (MarketIds.GoldTrust, Steady(0.001)[^300..])).Single(w => w.Id == "commodities").Assets.Single().High.Should().BeNull("300 Tage sind kein Jahr");
        Build(0)[1].Missing.Should().BeEmpty("Coins nennt die App hier nicht einzeln");
    }

    [Fact]
    public void Indexpunkte_werden_nicht_in_Euro_umgerechnet_die_Veraenderung_schon()
    {
        var nasdaq = Build(0, (MarketIds.Nasdaq100, Steady(0, 20_000)), (MarketIds.UsdPerEur, Steady(0.001, 1))).Single(w => w.Id == "stocks").Assets.Single();
        nasdaq.Price.Should().Be(20_000);
        nasdaq.Unit.Should().Be("Punkte");
        nasdaq.Month.Should().BeLessThan(-2);
    }

    [Fact]
    public void OG_Coins_vergleichen_sich_mit_Bitcoin_und_zaehlen_ihre_Mitlaeufer()
    {
        var world = Build(0.001, (MarketIds.OgReturn, Steady(0, 0.3)), (MarketIds.CoinPrice("eth"), Steady(0.002)), (MarketIds.CoinPrice("xrp"), Steady(0.002)), (MarketIds.CoinPrice("ltc"), Steady(-0.002))).Single(w => w.Id == "og");

        world.Index!.Month.Should().BeApproximately((Math.Pow(1.003, 30) - 1) * 100, 0.05, "0,3 % am Tag, aneinandergereiht");
        world.Assets.Select(a => a.Symbol).Should().Equal("ETH", "XRP", "LTC");
        world.Signals.Single(s => s.Id == "ahead").Tone.Should().Be(1);
        world.Signals.Single(s => s.Id == "breadth").Reading.Should().Be("2 von 3 Coins liegen über ihrem Durchschnitt der letzten 200 Tage.");
        world.Signals.Single(s => s.Id == "bitcoin").Tone.Should().Be(1);
    }

    [Fact]
    public void Korb_gewichtet_nach_Groesse_vom_Vortag_und_uebergeht_unglaubwuerdige_Spruenge()
    {
        AssetDay[] rows =
        [
            new("btc", Start, 1000, 100), new("btc", Start.AddDays(1), 1000, 100), new("btc", Start.AddDays(2), 1000, 100),
            new("eth", Start, 300, 10), new("eth", Start.AddDays(1), 330, 11), new("eth", Start.AddDays(2), 330, 11),
            new("ltc", Start, 100, 1), new("ltc", Start.AddDays(1), 90, 0.9), new("ltc", Start.AddDays(2), 90, 0.9),
            new("sol", Start, 100, 1), new("sol", Start.AddDays(1), 1000, 10), new("sol", Start.AddDays(2), 100, 1),
            new("bnb", Start, 100, 1), new("bnb", Start.AddDays(1), 102, 1.02), new("bnb", Start.AddDays(2), 102, 1.02),
            new("usdt", Start, 5000, 1), new("usdt", Start.AddDays(1), 9000, 1), new("usdt", Start.AddDays(2), 9000, 1),
        ];

        var result = AltcoinMarket.Calculate(rows, Start);

        ((double)result[MarketIds.OgReturn][0].Value).Should().BeApproximately((300 * 0.1 - 100 * 0.1) / 400 * 100, 0.001);
        ((double)result[MarketIds.AltReturn][0].Value).Should().BeApproximately(2, 0.001, "der Zehnfachsprung von SOL ist ein Datenfehler, Stablecoins zählen nicht");
        result[MarketIds.AltReturn][1].Value.Should().Be(0, "auch der Rücksprung zählt nicht als Verlust");
    }

    [Fact]
    public void Tagesveraenderungen_werden_zur_Kurve_mit_Beginn_bei_100() =>
        MarketWorlds.Chain([new(Start, 10), new(Start.AddDays(1), -50)]).Should().Equal(new SeriesPoint(Start.AddDays(-1), 100), new SeriesPoint(Start, 110), new SeriesPoint(Start.AddDays(1), 55));
}
