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

        var led = Lead.Follow([.. coin.Select(c => Math.Log(c))], Start, coin.Length - 1, 400, 365)!;

        led.Beta.Should().BeApproximately(1.4, 0.02);
        led.Paths.Should().HaveCount(400).And.OnlyContain(p => p.Length == 365);
        led.Middle.Should().HaveCount(365);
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
        outlook.Cycle!.Next.Should().OnlyContain(n => n.P10 <= n.P50 && n.P50 <= n.P90);
        outlook.Boxes.Should().NotBeEmpty("Zeitraum und Chance kommen aus Bitcoins Zyklus und den Verläufen des Coins");
        outlook.Boxes.Should().OnlyContain(b => b.From < b.To && b.Chance >= 0 && b.Chance <= 1);
        outlook.Grind.Should().NotBeNull();
        outlook.Models[0].Drivers.Should().ContainSingle(d => d.Id == OutlookModel.Lead);
        outlook.Models[0].Horizons[0].Checks.Should().BeGreaterThan(10);
        outlook.Comparison!.Cycle.Should().BeEmpty();
        outlook.Comparison.Mix.Should().HaveSameCount(outlook.Comparison.Days);
        outlook.Scenarios.Select(s => s.Id).Should().Equal("weeks", "months", "years");
        outlook.Scenarios.Should().OnlyContain(s => s.Scenarios.Sum(x => x.Chance) + s.Open < 1.0001 && s.Scenarios.Count >= 2);

        PriceOutlook.Calculate(coin, Start, halvings: false, lead: Lead, history: outlook.History).Should().BeEquivalentTo(outlook, o => o.Excluding(x => x.Corrected));
    }

    /// <summary>Bitcoin mit einer Korrektur in jedem Vierteljahr, damit der Bullenmarkt nicht glatt verläuft.</summary>
    private static readonly double[] Bumpy = [.. Bitcoin.Select((b, i) => b * Math.Exp(-0.5 * Math.Max(0, Math.Sin(i / 15d))))];

    /// <summary>Coins, die mit Bitcoin gehen und in jeder Korrektur je Tag zusätzlich verlieren.</summary>
    private static PeerSeries[] Peers(int count, double extra)
    {
        var phases = PhaseTracker.Along([.. Bumpy.Select(b => Math.Log(b))]);
        return [.. Enumerable.Range(0, count).Select(n =>
        {
            var random = new Random(n);
            double own = 0;
            return new PeerSeries(Start, [.. Bumpy.Select((b, i) => 1.2 * Math.Log(b) + (own += 0.01 * (random.NextDouble() - 0.5) + (phases[i].Now == TrendPhase.Correction ? extra : 0)))]);
        })];
    }

    [Fact]
    public void In_Korrekturen_von_Bitcoin_faellt_der_Coin_so_viel_mehr_wie_die_Coins_frueher()
    {
        double[] logs = [.. Bumpy.Select(b => 1.2 * Math.Log(b))];
        BitcoinLead.Led Follow(PeerSeries[] peers) => new BitcoinLead(Bumpy, Start, [], peers).Follow(logs, Start, logs.Length - 1, 400, 365)!;
        var (without, with) = (Follow([]), Follow(Peers(BitcoinLead.MinPeers, -0.01)));

        var inCorrection = new List<double>();
        var otherwise = new List<double>();
        for (var run = 0; run < with.Paths.Length; run++)
        {
            var phases = PhaseTracker.Along([.. Bumpy.Select(b => Math.Log(b)), .. with.Bitcoin[run].Select(b => Math.Log(Bumpy[^1]) + b)]);
            for (var d = 40; d < 365; d++)
            {
                double Step(BitcoinLead.Led led) => led.Paths[run][d] - led.Paths[run][d - 1];
                (phases[Bumpy.Length + d - 1].Now == TrendPhase.Correction ? inCorrection : otherwise).Add(Step(with) - Step(without));
            }
        }

        inCorrection.Average().Should().BeInRange(-0.005, -0.001, "die Hälfte der früheren Wirkung zählt");
        otherwise.Average().Should().BeGreaterThan(inCorrection.Average() + 0.002);
        Follow(Peers(BitcoinLead.MinPeers - 1, -0.01)).Middle.Should().Equal(without.Middle, "aus wenigen Coins folgt keine Regel");
    }
}
