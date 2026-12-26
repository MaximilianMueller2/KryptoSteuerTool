using KryptoSteuer.Application.Ledger;

namespace KryptoSteuer.Importers.Tests;

/// <summary>Abdeckung des Datenbestands: bis wann ist ein Konto lückenlos, wo fehlen möglicherweise Buchungen?</summary>
public class LedgerCoverageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset D(int year, int month, int day) => new(year, month, day, 0, 0, 0, TimeSpan.Zero);

    private static CoverageInterval File(DateTimeOffset from, DateTimeOffset to) => new(from, to, FromApi: false);
    private static CoverageInterval Api(DateTimeOffset from, DateTimeOffset to) => new(from, to, FromApi: true);

    [Fact]
    public void Ohne_Daten_ist_der_Bestand_leer()
    {
        var result = LedgerCoverage.Compute([], 90, Now);

        result.State.Should().Be(LedgerState.Empty);
        result.CompleteUntilUtc.Should().BeNull();
        result.Hints.Should().BeEmpty();
    }

    [Fact]
    public void Nur_Dateien_sind_bis_zur_letzten_Buchung_vollstaendig()
    {
        var result = LedgerCoverage.Compute([File(D(2023, 1, 5), D(2024, 6, 30)), File(D(2024, 9, 1), D(2026, 11, 30))], null, Now);

        result.State.Should().Be(LedgerState.Complete);
        result.CompleteUntilUtc.Should().Be(D(2026, 11, 30));
        result.Basis.Should().Be(CoverageBasis.File);
        result.Gaps.Should().BeEmpty("zwischen zwei Dateien ohne Buchungen ist keine Lücke erkennbar");
    }

    [Fact]
    public void CSV_plus_regelmaessige_Abrufe_sind_lueckenlos_bis_zum_letzten_Abruf()
    {
        var csv = File(D(2022, 3, 1), D(2026, 10, 1));
        var result = LedgerCoverage.Compute(
            [csv, Api(D(2026, 9, 26), D(2026, 11, 20)), Api(D(2026, 11, 13), D(2026, 12, 24))], 90, Now);

        result.State.Should().Be(LedgerState.Complete);
        result.CompleteUntilUtc.Should().Be(D(2026, 12, 24));
        result.Basis.Should().Be(CoverageBasis.Api);
        result.NextSyncDeadlineUtc.Should().Be(D(2026, 12, 24).AddDays(90));
        result.Hints.Should().BeEmpty();
    }

    [Fact]
    public void Eine_API_mit_voller_Historie_braucht_weder_CSV_noch_Frist()
    {
        var result = LedgerCoverage.Compute([Api(D(2018, 1, 1), D(2026, 6, 1)), Api(D(2026, 5, 25), D(2026, 12, 24))], null, Now);

        result.State.Should().Be(LedgerState.Complete);
        result.CompleteUntilUtc.Should().Be(D(2026, 12, 24));
        result.NextSyncDeadlineUtc.Should().BeNull();
        result.Hints.Should().BeEmpty();
    }

    [Fact]
    public void Ein_Abruf_der_laut_Quelle_weiter_reicht_als_ihre_Grenze_braucht_keine_aeltere_CSV()
    {
        LedgerCoverage.Compute([Api(D(2018, 1, 1), D(2026, 12, 24))], 729, Now).Hints.Should().BeEmpty();
        LedgerCoverage.Compute([Api(D(2024, 12, 25), D(2026, 12, 24))], 729, Now).Hints.Should().ContainSingle().Which.Should().Contain("25.12.2024");
    }

    [Fact]
    public void Mehr_als_90_Tage_zwischen_zwei_Abrufen_ergibt_eine_Luecke()
    {
        var result = LedgerCoverage.Compute(
            [Api(D(2026, 1, 1), D(2026, 4, 1)), Api(D(2026, 9, 1), D(2026, 11, 30))], 90, Now);

        result.State.Should().Be(LedgerState.Gap);
        result.Gaps.Should().ContainSingle().Which.Should().Be(new LedgerGap(D(2026, 4, 1), D(2026, 9, 1)));
        result.CompleteUntilUtc.Should().Be(D(2026, 4, 1));
        result.Hints.Should().Contain(h => h.Contains("01.04.2026") && h.Contains("01.09.2026") && h.Contains("CSV"));
    }

    [Fact]
    public void Eine_spaeter_hochgeladene_CSV_schliesst_die_Luecke()
    {
        var result = LedgerCoverage.Compute(
            [Api(D(2026, 1, 1), D(2026, 4, 1)), Api(D(2026, 9, 1), D(2026, 11, 30)), File(D(2025, 1, 1), D(2026, 10, 15))], 90, Now);

        result.Gaps.Should().BeEmpty();
        result.State.Should().Be(LedgerState.Complete);
        result.CompleteUntilUtc.Should().Be(D(2026, 11, 30));
    }

    [Fact]
    public void CSV_endet_vor_dem_ersten_Abruf_Luecke_bis_zum_Beginn_des_Abrufs()
    {
        var result = LedgerCoverage.Compute([File(D(2024, 1, 1), D(2026, 5, 1)), Api(D(2026, 9, 26), D(2026, 12, 24))], 90, Now);

        result.Gaps.Should().ContainSingle().Which.Should().Be(new LedgerGap(D(2026, 5, 1), D(2026, 9, 26)));
    }

    [Fact]
    public void Nur_API_ohne_CSV_weist_auf_die_fehlende_aeltere_Historie_hin()
    {
        var result = LedgerCoverage.Compute([Api(D(2026, 9, 26), D(2026, 12, 24))], 90, Now);

        result.State.Should().Be(LedgerState.Warning);
        result.CompleteUntilUtc.Should().Be(D(2026, 12, 24));
        result.Hints.Should().ContainSingle(h => h.Contains("26.09.2026") && h.Contains("CSV-Export"));
    }

    [Fact]
    public void Lange_kein_Abruf_warnt_vor_der_90_Tage_Grenze()
    {
        var soon = LedgerCoverage.Compute([File(D(2024, 1, 1), D(2026, 9, 1)), Api(D(2026, 8, 1), D(2026, 10, 10))], 90, Now);
        soon.State.Should().Be(LedgerState.Warning);
        soon.NextSyncDeadlineUtc.Should().Be(D(2027, 1, 8));
        soon.Hints.Should().ContainSingle(h => h.Contains("08.01.2027"));

        var late = LedgerCoverage.Compute([File(D(2024, 1, 1), D(2026, 8, 1)), Api(D(2026, 7, 1), D(2026, 9, 1))], 90, Now);
        late.State.Should().Be(LedgerState.Warning);
        late.Hints.Should().ContainSingle(h => h.Contains("01.09.2026") && h.Contains("CSV"));
    }
}
