using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Welcher Liquidationsbereich als Nächstes dran sein könnte, je nach Marktphase.</summary>
public class LiquidationTargetTests
{
    private static double[] Path(params (int Days, double Price)[] parts) => [.. parts.SelectMany(p => Enumerable.Repeat(p.Price, p.Days))];

    /// <summary>29 Tage mit rund 0,5 % Schwankung je Stunde um 100.</summary>
    private static readonly OpenInterestHour[] Hours =
        [.. Enumerable.Range(0, 696).Select(i => new OpenInterestHour(DateTimeOffset.UnixEpoch.AddHours(i), 99, 101, i % 2 == 0 ? 100 : 100.7, 1000))];

    private static LiquidationView View(params LiquidationLevel[] levels) => new(100, default, default, levels, []);

    [Fact]
    public void Phase_folgt_aus_den_Durchschnitten_und_dem_letzten_Hoch()
    {
        LiquidationTargets.PhaseOf(Path((250, 100), (10, 80))).Should().Be(MarketPhase.Bear);
        LiquidationTargets.PhaseOf(Path((150, 50), (60, 100), (5, 95))).Should().Be(MarketPhase.Correction, "über dem 200-Day MA, unter dem 50-Day MA");
        LiquidationTargets.PhaseOf(Path((190, 50), (5, 100), (60, 60), (5, 70))).Should().Be(MarketPhase.Correction, "mehr als 12 % unter dem 90-Tage-Hoch");
        LiquidationTargets.PhaseOf(Path((200, 50), (30, 60))).Should().Be(MarketPhase.Bull);
        LiquidationTargets.PhaseOf(Path((199, 50))).Should().BeNull();
    }

    [Fact]
    public void Nimmt_je_Seite_den_groessten_Bereich_in_Reichweite()
    {
        var targets = LiquidationTargets.Calculate(View(new(80, 80.5, 900, 0), new(94, 94.5, 50, 0), new(96, 96.5, 20, 0), new(100.5, 101, 0, 800), new(106, 106.5, 0, 70)), Hours, MarketPhase.Bear);

        targets.Select(t => (t.Shorts, t.From, t.Usd)).Should().Equal([(true, 106d, 70d), (false, 94d, 50d)], "zu nahe und zu weit entfernte zählen nicht");
    }

    [Theory]
    [InlineData(MarketPhase.Bear, true)]
    [InlineData(MarketPhase.Correction, false)]
    [InlineData(MarketPhase.Bull, true)]
    public void Im_Baeren_und_Bullenmarkt_werden_eher_Shorts_geholt_in_der_Korrektur_Longs(MarketPhase phase, bool shorts)
    {
        var targets = LiquidationTargets.Calculate(View(new(93.75, 94.25, 50, 0), new(105.75, 106.25, 0, 50)), Hours, phase).ToDictionary(t => t.Shorts);

        targets[shorts].Chance[^1].Should().BeGreaterThan(targets[!shorts].Chance[^1] + 0.05);
        targets[shorts].Chance[^1].Should().BeGreaterThan(targets[shorts].Usual[^1]);
        targets.Values.Should().OnlyContain(t => t.Chance.SequenceEqual(t.Chance.Order()) && t.Usual.SequenceEqual(t.Usual.Order()), "mehr Zeit heißt nie weniger Chance");
    }

    [Fact]
    public void Weiter_entfernt_heisst_seltener()
    {
        double At(double price) => LiquidationTargets.Calculate(View(new LiquidationLevel(price, price + 0.5, 0, 10)), Hours, MarketPhase.Bull).Single().Usual[0];
        At(103).Should().BeGreaterThan(At(106)).And.BeLessThan(1);
        At(106).Should().BeGreaterThan(At(112)).And.BeGreaterThan(0);
        LiquidationTargets.Calculate(View(new LiquidationLevel(103, 103.5, 0, 10)), Hours[..100], MarketPhase.Bull).Should().BeEmpty("ohne eine Woche Kurse ist die Schwankung nicht bekannt");
    }
}
