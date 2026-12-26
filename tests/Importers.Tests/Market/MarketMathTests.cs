using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Market;

/// <summary>Rechenwege des Markt-Bereichs gegen von Hand nachgerechnete Werte.</summary>
public class MarketMathTests
{
    private static readonly DateOnly Start = new(2020, 1, 1);

    [Fact]
    public void Werte_gelten_erst_ab_dem_Tag_der_Veroeffentlichung_und_dann_bis_zum_naechsten()
    {
        var days = MarketMath.Align([new(Start, 5), new(Start.AddDays(3), 7)], Start, 7, lagDays: 2);

        days.Should().Equal(double.NaN, double.NaN, 5, 5, 5, 7, 7);
    }

    [Fact]
    public void Vorjahresvergleich_braucht_denselben_Monat_des_Vorjahrs()
    {
        var points = MarketMath.YearOverYear([new(new(2020, 1, 1), 100), new(new(2020, 2, 1), 200), new(new(2021, 1, 1), 103)]);

        points.Should().Equal(new SeriesPoint(new(2021, 1, 1), 3));
    }

    [Fact]
    public void Abstand_zum_Durchschnitt_ueberspringt_fehlende_Tage_am_Anfang() =>
        // Durchschnitt aus 10, 20, 30 ist 20; 30 liegt 50 % darüber.
        MarketMath.AboveAverage([double.NaN, 10, 20, 30], 3).Should().Equal(double.NaN, double.NaN, double.NaN, 50);

    [Fact]
    public void Gleichlauf_ist_eins_bei_gleicher_und_minus_eins_bei_gespiegelter_Bewegung()
    {
        var a = Enumerable.Range(0, 200).Select(i => Math.Exp(Math.Sin(i / 9d))).ToArray();

        MarketMath.Correlation(a, a.Select(v => v * 3).ToArray(), 90)[^1].Should().BeApproximately(1, 1e-9);
        MarketMath.Correlation(a, a.Select(v => 1 / v).ToArray(), 90)[^1].Should().BeApproximately(-1, 1e-9);
        MarketMath.Correlation(a, a, 90)[95].Should().Be(double.NaN, "die Woche vor dem ersten Kurs fehlt noch");
    }

    [Fact]
    public void Rueckblick_vergleicht_mit_Tagen_in_derselben_Stufe_und_zaehlt_Phasen()
    {
        // Das Merkmal pendelt in 200-Tage-Blöcken zwischen 0 und 1; nach 1 steigt der Kurs, nach 0 fällt er.
        const int count = 2001;
        var feature = Enumerable.Range(0, count).Select(i => (double)(i / 200 % 2)).ToArray();
        var closes = new double[count];
        closes[0] = 100;
        for (var i = 1; i < count; i++) closes[i] = closes[i - 1] * (feature[i - 1] > 0 ? 1.01 : 0.99);

        var low = MarketMath.Look(feature[..2000], closes[..2000].Select(c => c).ToArray(), 1, 0)!;
        low.UpShare.Should().Be(1, "der letzte Block ist einer mit steigendem Kurs");
        low.UsualShare.Should().BeApproximately(0.5, 0.01);
        low.Episodes.Should().Be(5);
        low.Stable.Should().BeTrue();

        MarketMath.Look(feature[..500], closes[..500], 1, 0).Should().BeNull("zu wenig Geschichte für eine Aussage");
    }

    [Fact]
    public void Dominanz_und_Altcoin_Season_folgen_aus_Marktwerten_und_90_Tage_Vergleich()
    {
        var then = Start;
        var now = Start.AddDays(AltcoinMarket.Window);
        // 40 Altcoins, davon laufen 10 besser als Bitcoin (+10 %). Der Stablecoin zählt nur zum Gesamtmarkt.
        var rows = AltcoinMarket.Coins.Where(c => c != "btc").Take(40).SelectMany((c, i) => new AssetDay[] { new(c, then, 5, 1), new(c, now, 5, i < 10 ? 1.2 : 1.05) })
            .Append(new("btc", then, 100, 100)).Append(new("btc", now, 600, 110)).Append(new("usdt", now, 200, 1));

        var result = AltcoinMarket.Calculate(rows, now);

        result[MarketIds.DominanceBitcoin].Should().Equal([new SeriesPoint(now, 60)], "600 von 1.000");
        result[MarketIds.DominanceEther].Should().Equal(new SeriesPoint(now, 0.5m));
        result[MarketIds.DominanceStable].Should().Equal(new SeriesPoint(now, 20));
        result[MarketIds.AltcoinSeason].Should().Equal(new SeriesPoint(now, 25));
    }

    [Fact]
    public void Altcoin_Season_schweigt_bei_zu_wenigen_Coins()
    {
        AssetDay[] rows = [new("btc", Start, 100, 1), new("eth", Start, 50, 1), new("btc", Start.AddDays(90), 100, 1), new("eth", Start.AddDays(90), 50, 2)];

        AltcoinMarket.Calculate(rows, Start)[MarketIds.AltcoinSeason].Should().BeEmpty();
    }

    [Fact]
    public void Coinliste_ist_eindeutig_und_ohne_Stablecoins()
    {
        AltcoinMarket.Coins.Should().OnlyHaveUniqueItems();
        AltcoinMarket.Coins.Should().NotIntersectWith(AltcoinMarket.Stable);
    }
}
