using KryptoSteuer.Application.Ai;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Tests.Ai;

/// <summary>Wie viel die Korrektur der KI in der Prognose zählt und wann sie wegfällt.</summary>
public class AiBlendTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);

    /// <summary>App: 80 bis 125 Tsd. mit Mitte 100; KI: Mitte 10 % höher, Spanne halb so breit.</summary>
    private static AiAnalysisView Analysis(double ageDays = 0, string? validUntil = null, int[]? days = null)
    {
        var (created, width) = (Now.AddDays(-ageDays), Math.Sqrt(Math.Sqrt(125d / 80)));
        return new(Guid.Empty, "crypto", "BTC", created, "claude", "m", DateOnly.FromDateTime(created.UtcDateTime), 100_000, null, null,
            new("s", [], [], "", [], [], [], [.. (days ?? AiPrompt.RangeDays).Select(d => new AiRange(d, 110_000 / width, 110_000, 110_000 * width, "r"))], [], [], [], validUntil, "Fed-Sitzung"),
            new(0.3, 0.4, 0.3), [.. AiPrompt.RangeDays.Select(d => new AiRange(d, 80_000, 100_000, 125_000, null))], [], null, [], [], 0);
    }

    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(1, 0.5)]
    [InlineData(4, 0.25)]
    [InlineData(6.4, 0.05)]
    public void Das_Gewicht_sinkt_mit_jedem_Tag(double age, double weight)
    {
        var (state, w) = AiBlend.Judge(Analysis(age), null, 100_000, Now);
        state.Should().Be(AiFreshness.Active);
        w.Should().BeApproximately(weight, 1e-9);
    }

    [Fact]
    public void Veraltete_Analysen_zaehlen_nicht_mehr()
    {
        AiBlend.Judge(Analysis(7), null, 100_000, Now).Should().Be((AiFreshness.Old, 0));
        AiBlend.Judge(Analysis(2, "2027-01-19"), null, 100_000, Now).Should().Be((AiFreshness.Event, 0), "der Termin war gestern");
        AiBlend.Judge(Analysis(2, "2027-01-20"), null, 100_000, Now).State.Should().Be(AiFreshness.Active, "am Tag selbst steht das Ergebnis noch aus");
        AiBlend.Judge(Analysis(2, "2027-01-01"), null, 100_000, Now).State.Should().Be(AiFreshness.Active, "ein Termin vor der Analyse ist ein Irrtum der KI");
        AiBlend.Judge(Analysis(2), null, 79_000, Now).Should().Be((AiFreshness.Moved, 0));
        AiBlend.Judge(Analysis(2), null, 126_000, Now).Should().Be((AiFreshness.Moved, 0));
    }

    [Fact]
    public void Lag_die_KI_bisher_weiter_daneben_zaehlt_nur_die_App()
    {
        AiBlend.Judge(Analysis(), new("claude", 20, 10, 15, 0.11, 0.10), 100_000, Now).Should().Be((AiFreshness.Worse, 0));
        AiBlend.Judge(Analysis(), new("claude", 19, 10, 15, 0.11, 0.10), 100_000, Now).State.Should().Be(AiFreshness.Active, "unter 20 Fällen ist das kein Urteil");
        AiBlend.Judge(Analysis(), new("claude", 40, 10, 15, 0.09, 0.10), 100_000, Now).State.Should().Be(AiFreshness.Active);
    }

    [Fact]
    public void Die_Analyse_endet_am_Termin_oder_nach_einer_Woche()
    {
        AiBlend.EndsAt(Analysis()).Should().Be(Now.AddDays(7));
        AiBlend.EndsAt(Analysis(0, "2027-01-22")).Should().Be(new DateTimeOffset(2027, 1, 23, 0, 0, 0, TimeSpan.Zero));
        AiBlend.EndsAt(Analysis(0, "2027-03-01")).Should().Be(Now.AddDays(7));
        AiBlend.EndsAt(Analysis(0, "Ende Januar")).Should().Be(Now.AddDays(7));
        AiBlend.EndingEvent(Analysis(0, "2027-01-22")).Should().Be("Fed-Sitzung");
        AiBlend.EndingEvent(Analysis(0, "2027-03-01")).Should().BeNull("vorher endet die Woche, der Termin ist dann nicht der Grund");
        AiBlend.EndingEvent(Analysis()).Should().BeNull();
    }

    [Fact]
    public void Die_Korrektur_geht_anteilig_ein_und_laeuft_nach_dem_letzten_Zeitraum_aus()
    {
        var at = AiBlend.Correction(Analysis(), 0.5, Now);
        at(0).Should().Be((0, 1), "heute steht der Kurs fest");
        at(90).Shift.Should().BeApproximately(Math.Log(1.1) / 2, 1e-9);
        at(90).Scale.Should().BeApproximately(0.75, 1e-9, "halb so breit, zur Hälfte gezählt");
        at(3).Shift.Should().BeInRange(0.001, at(7).Shift);
        at(365 + 182).Shift.Should().BeInRange(at(365).Shift * 0.45, at(365).Shift * 0.55);
        at(730).Should().Be((0, 1));
        at(1500).Should().Be((0, 1));
    }

    [Fact]
    public void Kurze_Spannen_verlieren_ihre_Wirkung_waehrend_sie_ablaufen()
    {
        var at = AiBlend.Correction(Analysis(3.5), 0.5, Now);
        at(7).Shift.Should().BeApproximately(Math.Log(1.1) / 4, 1e-9, "die Hälfte der sieben Tage ist vorbei");
        at(365).Shift.Should().BeGreaterThan(at(7).Shift * 1.9);
        AiBlend.Correction(Analysis(0, null, [30]), 0.5, Now)(395).Should().Be((0, 1), "nur ein Zeitraum war brauchbar");
    }

    [Fact]
    public void Eingerechnet_verschiebt_sie_Spannen_und_Chancen_und_laesst_die_Rechnung_der_App_unveraendert()
    {
        var random = new Random(3);
        var closes = new List<double> { 100 };
        for (var i = 0; i < 1700; i++) closes.Add(closes[^1] * Math.Exp((random.NextDouble() - 0.5) * 0.06));
        var outlook = PriceOutlook.Calculate(closes, new(2020, 1, 1), halvings: false)!;
        var app = outlook.Models[0];
        var before = app.Bands.P50[90];

        var ai = outlook.Corrected!(AiBlend.Correction(Analysis(), 0.5, Now));

        ai.Id.Should().Be("ai");
        (ai.Bands.P50[90] / app.Bands.P50[90]).Should().BeApproximately(Math.Sqrt(1.1), 0.003);
        (Math.Log(ai.Bands.P90[90] / ai.Bands.P10[90]) / Math.Log(app.Bands.P90[90] / app.Bands.P10[90])).Should().BeApproximately(0.75, 0.01);
        ai.Bands.P50[1400].Should().BeApproximately(app.Bands.P50[1400], app.Bands.P50[1400] * 0.001);
        ai.Horizons.Single(h => h.Days == 90).UpShare.Should().BeGreaterThan(app.Horizons.Single(h => h.Days == 90).UpShare);
        ai.Drivers.Single(d => d.Id == "ai").Push[2].Should().BeApproximately(Math.Sqrt(1.1) - 1, 1e-9);
        app.Bands.P50[90].Should().Be(before);
    }

    [Fact]
    public void Erneuert_wird_nur_auf_Wunsch_und_mit_Pause_nach_jedem_Versuch()
    {
        AiSettings Settings(AiRenewal renewal, double? triedHours = null) => new() { Renewal = renewal, Provider = "claude", Posts = false, TriedAtUtc = triedHours is { } h ? Now.AddHours(-h) : null };
        bool Due(AiRenewal renewal, AiFreshness state, double ageHours, double? tried = null) => AiBlend.IsDue(Settings(renewal, tried), (state, Now.AddHours(-ageHours)), Now);

        AiBlend.IsDue(Settings(AiRenewal.Off), null, Now).Should().BeFalse();
        AiBlend.IsDue(Settings(AiRenewal.Stale), null, Now).Should().BeTrue("es gibt noch keine");
        Due(AiRenewal.Stale, AiFreshness.Active, 60).Should().BeFalse();
        Due(AiRenewal.Stale, AiFreshness.Event, 60).Should().BeTrue();
        Due(AiRenewal.Stale, AiFreshness.Event, 60, 5).Should().BeFalse("der letzte Versuch ist erst fünf Stunden her");
        Due(AiRenewal.Stale, AiFreshness.Event, 60, 7).Should().BeTrue();
        Due(AiRenewal.Daily, AiFreshness.Active, 19).Should().BeFalse();
        Due(AiRenewal.Daily, AiFreshness.Active, 21).Should().BeTrue();
        Due(AiRenewal.Daily, AiFreshness.Worse, 300).Should().BeFalse("weitere Analysen kosten Geld, zählen aber nicht");
    }
}
