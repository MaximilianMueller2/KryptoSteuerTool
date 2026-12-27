using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Andere Coins folgen der Bitcoin-Prognose.</summary>
public class BitcoinLeadTests
{
    private static readonly DateOnly Start = CycleModelTests.Start;
    private static readonly double[] Bitcoin = CycleModelTests.Closes();
    private static readonly BitcoinLead Lead = new(Bitcoin, Start, []);

    [Fact]
    public void Wie_stark_der_Coin_mitgeht_kommt_aus_den_letzten_vier_Jahren()
    {
        double[] coin = [.. Bitcoin.Select((b, i) => 5 * Math.Pow(b, 1.4) * Math.Exp(0.01 * Math.Sin(i)))];

        var (paths, beta, middle) = Lead.Follow([.. coin.Select(c => Math.Log(c))], Start, coin.Length - 1, 400, 365)!.Value;

        beta.Should().BeApproximately(1.4, 0.02);
        paths.Should().HaveCount(400).And.OnlyContain(p => p.Length == 365);
        middle.Should().HaveCount(365);
    }

    [Fact]
    public void Ohne_fruehere_Zyklen_oder_gleichzeitige_Kurse_gibt_es_keinen_Leitkurs()
    {
        double[] logs = [.. Bitcoin.Select(c => Math.Log(c))];

        Lead.Follow(logs, Start, 1000, 100, 30).Should().BeNull("vier Jahre Vorgeschichte fehlen");
        Lead.Follow(logs, Start.AddDays(30), logs.Length - 1, 100, 30).Should().BeNull("Bitcoin endet einen Monat früher");
    }

    [Fact]
    public void Prognose_des_Coins_nennt_die_gefuehrte_Rechnung_zuerst_samt_Rueckrechnung()
    {
        var random = new Random(5);
        double own = 0;
        double[] coin = [.. Bitcoin.Select(b => Math.Pow(b, 1.3) * Math.Exp(own += 0.03 * (random.NextDouble() - 0.5)))];

        var outlook = PriceOutlook.Calculate(coin, Start, halvings: false, lead: Lead)!;

        outlook.Models.Select(m => m.Id).Should().Equal(OutlookModel.Lead, OutlookModel.Walk);
        outlook.Beta.Should().BeApproximately(1.3, 0.1);
        outlook.Cycle.Should().BeNull();
        outlook.Models[0].Drivers.Should().ContainSingle(d => d.Id == OutlookModel.Lead);
        outlook.Models[0].Horizons[0].Checks.Should().BeGreaterThan(10);
        outlook.Comparison!.Cycle.Should().BeEmpty();
        outlook.Comparison.Mix.Should().HaveSameCount(outlook.Comparison.Days);
        outlook.Scenarios.Select(s => s.Id).Should().Equal("weeks", "months", "years");
        outlook.Scenarios.Should().OnlyContain(s => s.Scenarios.Sum(x => x.Chance) + s.Open < 1.0001 && s.Scenarios.Count >= 2);

        PriceOutlook.Calculate(coin, Start, halvings: false, lead: Lead, history: outlook.History).Should().BeEquivalentTo(outlook, o => o.Excluding(x => x.Corrected));
    }
}
