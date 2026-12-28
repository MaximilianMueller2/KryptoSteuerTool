using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Importers.Tests.Risk;

public class EarlyWarningTests
{
    private static readonly DateOnly First = new(1957, 1, 1), Today = new(2026, 12, 28);
    private static readonly string[] Areas = ["credit", "valuation", "stress", "banks", "state", "economy", "world", "investors"];
    private const int Count = (2026 - 1957) * 12 + 12;

    /// <summary>Welt aus den Tests des Tachos, dazu je eine Reihe für Kredit, Bewertung, Stress, Banken und Anleger. <paramref name="stressed"/> sagt je Monat, ob sie anschlagen.</summary>
    private static Dictionary<string, IReadOnlyList<SeriesPoint>> World(Func<int, bool> stressed)
    {
        var data = CrashModelTests.World();
        void Add(string id, double calm, double high) => data[id] = [.. Enumerable.Range(0, Count).Select(i => new SeriesPoint(First.AddMonths(i), (decimal)(stressed(i) ? high : calm)))];
        Add(RiskIds.BondPremium, 0, 1);
        Add(RiskIds.Lending, 0, 50);
        Add(RiskIds.Vix, 15, 40);
        Add(RiskIds.Threats, 80, 300);
        Add(RiskIds.Factories, 10, -40);
        return data;
    }

    private static bool BeforeCrash(int i) => i / 108 is >= 1 and <= 7 && i % 108 is >= 52 and < 64;

    [Fact]
    public void Score_ist_das_Mittel_der_Bereiche_mit_Daten_und_steigt_vor_Abstuerzen()
    {
        var w = CrashModel.Calculate(World(BeforeCrash), Today)!.Warning!;

        w.Value.Should().Be(0);
        w.Level.Should().Be(WarningLevel.Normal);
        w.Areas.Select(a => a.Id).Should().Equal(Areas);
        w.Areas.Single(a => a.Id == "credit").Known.Should().Be(0, "dazu gibt es hier keine Daten");
        w.Areas.Single(a => a.Id == "stress").Should().Be(new WarningArea("stress", 0, 2));
        var critical = w.Steps.Single(s => s.Level == WarningLevel.Critical);
        critical.Share.Should().BeGreaterThan(0.5).And.BeGreaterThan(w.Steps[0].Share!.Value * 5);
        critical.Followed.Should().BeInRange(5, critical.Phases);
        w.Steps.Sum(s => s.Months).Should().BeGreaterThan(700);
        w.History.Days.Should().HaveSameCount(w.History.Chances);
    }

    [Fact]
    public void Heutiger_Stress_hebt_den_Score_und_nennt_was_neu_ist()
    {
        var w = CrashModel.Calculate(World(i => BeforeCrash(i) || i >= Count - 4), Today)!.Warning!;

        w.Level.Should().Be(WarningLevel.Critical);
        w.Earlier.Should().Be(0);
        w.Fresh.Should().Contain("VIX").And.Contain("Bank Lending Standards").And.HaveCount(5);
        w.Gone.Should().BeEmpty();
        w.Today.Signs["vix"].Should().BeTrue();
        w.Today.Signs["gap"].Should().BeNull();
        w.Today.Areas["stress"].Should().Be(1);
        w.Today.Areas["credit"].Should().BeNull();
    }

    [Fact]
    public void Zu_jeder_Krise_steht_der_Stand_24_12_6_und_0_Monate_davor()
    {
        var w = CrashModel.Calculate(World(BeforeCrash), Today)!.Warning!;

        w.Crises.Should().HaveCount(7);
        w.Crises[^1].Moments.Select(m => m.Before).Should().Equal(24, 12, 6, 0);
        w.Crises[^1].Moments.Select(m => m.Signs["vix"]).Should().Equal(false, false, true, true);
        w.Crises[^1].Moments[^1].Score.Should().BeGreaterThan(w.Crises[^1].Moments[0].Score!.Value);
    }

    [Fact]
    public void Kombinationen_brauchen_alle_Seiten_und_tragen_ihre_Bilanz()
    {
        var w = CrashModel.Calculate(World(i => BeforeCrash(i) || i >= Count - 4), Today)!.Warning!;

        w.Combos.Should().HaveCount(11).And.OnlyHaveUniqueItems(c => c.Id).And.OnlyContain(c => c.Sides.Count >= 2);
        var shock = w.Combos.Single(c => c.Id == "shock");
        shock.Active.Should().BeTrue("Kriegsgefahr und knappe Bankkredite treffen zusammen");
        shock.Phases.Should().Be(7);
        shock.Followed.Should().Be(7);
        shock.After.Should().BeGreaterThan(shock.Else!.Value);
        w.Combos.Single(c => c.Id == "swings").Active.Should().BeNull("zu Anleihen fehlen Tageswerte");
    }

    [Fact]
    public void Ohne_die_neuen_Reihen_bleibt_der_Tacho_und_der_Score_fehlt()
    {
        var r = CrashModel.Calculate(CrashModelTests.World(), Today)!;

        r.Chance.Should().BeApproximately(CrashModel.Calculate(World(BeforeCrash), Today)!.Chance, 1e-9, "der Score ändert den Tacho nicht");
        r.Warning.Should().BeNull("mit wenigen Bereichen wäre er kein Überblick");
    }

    [Fact]
    public void Jedes_Zeichen_gehoert_zu_einem_Bereich()
    {
        var r = CrashModel.Calculate(World(BeforeCrash), Today)!;

        r.Warning!.Today.Signs.Should().HaveCountGreaterThan(30);
        r.Signs.Concat(r.Context).Should().OnlyContain(s => Areas.Contains(s.Area)).And.OnlyHaveUniqueItems(s => s.Id);
        (r.Signs.Count + r.Context.Count + r.Missing.Count).Should().Be(r.Warning.Today.Signs.Count);
    }

    [Fact]
    public void Stresstest_zeigt_je_Absturz_was_mit_anderen_Anlagen_geschah()
    {
        var data = CrashModelTests.World();
        // Gold steigt jeden Monat um ein Prozent.
        data[RiskIds.Gold] = [.. Enumerable.Range(0, Count).Select(i => new SeriesPoint(First.AddMonths(i), (decimal)(35 * Math.Pow(1.01, i))))];

        var cases = CrashModel.Calculate(data, Today)!.Stress;

        cases.Should().HaveCount(8);
        var worst = cases[^1];
        worst.Peak.Should().BeNull();
        worst.Shares.Should().BeApproximately(cases.Take(7).Min(c => c.Shares), 1e-9);
        cases[0].Peak.Should().Be(new DateOnly(1970, 12, 1));
        cases[0].Gold.Should().BeNull("bis 1971 war der Goldpreis festgelegt");
        cases[1].Fall.Should().Be(6);
        cases[1].Gold.Should().BeApproximately(Math.Pow(1.01, 6) - 1, 1e-6);
        cases[1].Oil.Should().Be(0);
        cases[1].Bonds.Should().NotBeNull();
        cases[1].Recovery.Should().BeGreaterThan(6);
        worst.Recovery.Should().Be(cases.Take(7).Max(c => c.Recovery));
    }

    [Fact]
    public void Der_gedachte_Schock_kennt_auch_schlechte_Zeiten_ohne_Aktienabsturz()
    {
        var data = CrashModelTests.World();
        // Gold halbiert sich 2012, mitten in einer guten Zeit für Aktien.
        data[RiskIds.Gold] = [.. Enumerable.Range(0, Count).Select(i => new SeriesPoint(First.AddMonths(i), i < 667 ? 100 : 50))];

        var cases = CrashModel.Calculate(data, Today)!.Stress;

        cases.Take(7).Should().OnlyContain(c => c.Gold == null || c.Gold == 0);
        cases[^1].Gold.Should().Be(-0.5);
    }
}

public class CreditCycleTests
{
    [Fact]
    public void Auf_einer_Geraden_ist_die_Luecke_null_und_nach_einem_Sprung_positiv()
    {
        double[] line = [.. Enumerable.Range(0, 120).Select(i => 50 + i * 0.5)];

        var gap = CreditCycle.Gap(line);
        gap.Take(39).Should().OnlyContain(g => g == null);
        gap[^1].Should().BeApproximately(0, 1e-4);
        CreditCycle.Gap([.. line, 125])[^1].Should().BeInRange(10, 15);
    }

    [Fact]
    public void Schuldendienst_folgt_der_Formel_der_BIZ()
    {
        // 150 % Schulden zu 5 % über 18 Jahre: 150 · 0,05 / (1 − 1,05^−18).
        CreditCycle.Service(150, 0.05).Should().BeApproximately(12.832, 0.001);
        CreditCycle.Service(180, 0).Should().Be(10);
    }
}
