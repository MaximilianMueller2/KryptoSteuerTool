using KryptoSteuer.Application.Market;

namespace KryptoSteuer.Importers.Tests.Market;

/// <summary>Um wie viel Altcoins in 90 Tagen besser liefen als Bitcoin.</summary>
public class AltcoinRotationTests
{
    private static readonly DateOnly Start = new(2020, 1, 1);

    private static IEnumerable<AssetDay> Coin(string asset, Func<int, double> cap, int days = 120, int first = 0) => Enumerable.Range(first, days - first).Select(i => new AssetDay(asset, Start.AddDays(i), cap(i), null));

    [Fact]
    public void Vergleicht_den_gemeinsamen_Marktwert_mit_Bitcoin()
    {
        var rows = Coin("btc", i => i < 100 ? 1000 : 1100).Concat(Coin("eth", i => i < 100 ? 200 : 400)).Concat(Coin("ltc", i => i < 100 ? 50 : 100)).Concat(Coin("xrp", i => i < 100 ? 50 : 100));
        var rotation = AltcoinMarket.Rotation(rows, Start.AddDays(95));

        rotation[0].Day.Should().Be(Start.AddDays(95));
        rotation[0].Value.Should().Be(0);
        rotation[^1].Value.Should().BeApproximately(81.8m, 0.1m, "doppelt so viel gegen 10 % mehr");
    }

    [Fact]
    public void Neue_und_wegfallende_Coins_verfaelschen_nichts()
    {
        var rows = Coin("btc", _ => 1000).Concat(Coin("eth", _ => 200)).Concat(Coin("ltc", _ => 50)).Concat(Coin("xrp", _ => 50)).Concat(Coin("ada", _ => 900, first: 60)).Concat(Coin("doge", _ => 700, days: 70));
        AltcoinMarket.Rotation(rows, Start).Should().OnlyContain(p => p.Value == 0).And.HaveCount(30, "erst nach 90 Tagen gibt es einen Vergleich");
    }

    [Fact]
    public void Mit_weniger_als_drei_Coins_gibt_es_keinen_Wert() =>
        AltcoinMarket.Rotation(Coin("btc", _ => 1000).Concat(Coin("eth", _ => 200)), Start).Should().BeEmpty();
}
