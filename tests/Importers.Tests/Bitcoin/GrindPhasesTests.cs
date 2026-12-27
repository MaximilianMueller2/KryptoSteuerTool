using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Zermürbende Phasen: Bitcoin korrigiert im Bullenmarkt, der Coin fällt tiefer und braucht länger.</summary>
public class GrindPhasesTests
{
    private static readonly DateOnly Start = new(2020, 1, 1);
    private static double[] Logs(params double[] closes) => [.. closes.Select(c => Math.Log(c))];
    private static TrendPhase[] Phases(params double[] closes) => [.. PhaseTracker.Along(Logs(closes)).Select(p => p.Now)];

    /// <summary>Kurs, der in gleichen Schritten von Stützstelle zu Stützstelle läuft.</summary>
    private static double[] Path(params (int Days, double Price)[] legs)
    {
        var closes = new List<double> { legs[0].Price };
        foreach (var (days, price) in legs.Skip(1))
            for (int i = 1, from = closes.Count - 1; i <= days; i++) closes.Add(closes[from] + (price - closes[from]) * i / days);
        return [.. closes];
    }

    [Fact]
    public void Phase_wechselt_bei_15_und_45_Prozent_und_endet_am_neuen_Hoch_oder_nach_der_Erholung()
    {
        Phases(100, 86, 84, 99, 101).Should().Equal(TrendPhase.Rise, TrendPhase.Rise, TrendPhase.Correction, TrendPhase.Correction, TrendPhase.Rise);
        Phases(100, 54, 40, 59, 61, 53, 51).Should().Equal(TrendPhase.Rise, TrendPhase.Bear, TrendPhase.Bear, TrendPhase.Bear, TrendPhase.Rise, TrendPhase.Rise, TrendPhase.Correction);
    }

    [Fact]
    public void Kurze_Ruecksetzer_und_Korrekturen_vor_einem_Baerenmarkt_zaehlen_nicht()
    {
        // Zehn Tage Rücksetzer, dann 60 Tage Korrektur, am Ende ein Absturz.
        var phases = PhaseTracker.Along(Logs(Path((0, 100), (5, 80), (5, 101), (10, 200), (30, 150), (30, 210), (40, 100))));

        GrindPhases.Find(phases).Should().ContainSingle().Which.Should().Be(new GrindPhases.Spell(20, 75, false));
        GrindPhases.Find(PhaseTracker.Along(Logs(Path((0, 100), (40, 80))))).Should().ContainSingle(s => s.Open, "die laufende Korrektur gehört dazu");
    }

    [Fact]
    public void Vergleicht_Tiefe_und_Stand_des_Coins_mit_Bitcoin()
    {
        var bitcoin = Path((0, 100), (1500, 200), (30, 150), (40, 201), (20, 210));
        var coin = Path((0, 10), (1500, 20), (30, 10), (40, 15), (20, 16));
        var lead = new BitcoinLead(bitcoin, Start, []);

        var view = GrindPhases.Build(Logs(coin), Start, lead, new([], 1.5, [], [], bitcoin.Length - 1))!;

        view.Phase.Should().Be(TrendPhase.Rise);
        view.FromHigh.Should().BeApproximately(0, 1e-9);
        view.Next.Should().BeNull("ohne Verläufe gibt es nichts zu zählen");
        var spell = view.Past.Should().ContainSingle().Subject;
        spell.From.Should().Be(Start.AddDays(1500));
        spell.Bitcoin.Should().BeApproximately(-0.25, 1e-9);
        spell.Coin.Should().BeApproximately(-0.5, 1e-9);
        spell.CoinAfter.Should().BeApproximately(-0.25, 0.01);
    }

    [Fact]
    public void Naechste_Phase_zaehlt_nur_neue_Korrekturen_die_mindestens_einen_Monat_dauern()
    {
        static float[] Moves(double[] closes) => [.. closes.Skip(1).Select(c => (float)Math.Log(c / closes[0]))];
        var grind = Moves(Path((0, 100), (10, 120), (20, 90), (30, 125), (300, 130)));
        var calm = Moves(Path((0, 100), (360, 130)));
        var coin = Moves(Path((0, 10), (10, 12), (20, 6), (30, 9), (300, 9)));
        var led = new BitcoinLead.Led([coin, coin, coin, coin], 1, [], [grind, calm, grind, calm], 0);
        var phase = new PhaseTracker();
        phase.Add(Math.Log(100));

        var next = GrindPhases.Ahead(led, phase, Math.Log(100))!;

        next.Chance.Should().Be(0.5);
        next.Coin.Should().OnlyContain(c => Math.Abs(c + 0.5) < 1e-6);
        next.Days.Should().OnlyContain(d => d > 40 && d < 50);
    }
}
