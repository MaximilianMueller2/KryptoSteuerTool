using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Market;
using KryptoSteuer.Application.Risk;

namespace KryptoSteuer.Importers.Tests.Risk;

public class CrashModelTests
{
    private static readonly DateOnly First = new(1957, 1, 1), Today = new(2026, 12, 28);
    private const int Count = (2026 - 1957) * 12 + 12;

    /// <summary>Alle neun Jahre fällt der Markt in sechs Monaten um die Hälfte; vorher kehrt sich die Zinskurve um und die Baugenehmigungen brechen ein, wenn <paramref name="warned"/>.</summary>
    internal static Dictionary<string, IReadOnlyList<SeriesPoint>> World(bool warned = true, int crashes = 7, double curveNow = 1.5)
    {
        double[] price = new double[Count], curve = new double[Count], permits = new double[Count];
        var level = 100.0;
        for (var i = 0; i < Count; i++)
        {
            var (cycle, phase) = (i / 108, i % 108);
            var crash = cycle >= 1 && cycle <= crashes;
            level *= crash && phase is >= 60 and < 66 ? 0.89 : crash && phase is >= 66 and < 78 ? 1.05 : 1.006;
            price[i] = level;
            curve[i] = warned && crash && phase is >= 50 and < 60 ? -0.4 : 1.5;
            permits[i] = warned && crash && phase is >= 56 and < 66 ? 1000 : 1500;
        }

        curve[^1] = curveNow;
        IReadOnlyList<SeriesPoint> Of(double[] values, int until = Count) => [.. values.Take(until).Select((v, i) => new SeriesPoint(First.AddMonths(i), (decimal)v))];
        return new()
        {
            [RiskIds.Shares] = Of(price, Count - 1), [RiskIds.Yield10] = Of([.. curve.Select(c => c + 4)]), [RiskIds.Bill] = Of([.. curve.Select(_ => 4.0)]), [RiskIds.Permits] = Of(permits, Count - 1), [RiskIds.Oil] = Of([.. curve.Select(_ => 60.0)], Count - 1),
        };
    }

    [Fact]
    public void Mehr_Zeichen_bedeuten_eine_hoehere_Chance_und_heute_ist_es_ruhig()
    {
        var r = CrashModel.Calculate(World(), Today)!;

        r.Day.Should().Be(new DateOnly(2026, 11, 1), "der Aktienindex reicht nur bis November");
        r.Usual.Should().BeInRange(0.05, 0.25);
        r.Signs.Should().HaveCount(4).And.OnlyContain(s => s.Active == false);
        r.Active.Should().Be(0);
        r.Chance.Should().BeLessThan(r.Usual);
        r.Steps.Should().HaveCount(5);
        r.Steps[2].Share.Should().BeGreaterThan(r.Steps[0].Share!.Value);
        r.Steps.Sum(s => s.Months).Should().Be(r.Record.Months);
        r.Steps.Select(s => s.Chance).Should().BeInAscendingOrder("mehr Zeichen dürfen nie weniger Gefahr ergeben");
    }

    [Fact]
    public void Findet_jeden_Absturz_und_nennt_den_Stand_davor()
    {
        var r = CrashModel.Calculate(World(), Today)!;

        r.Crashes.Should().HaveCount(7).And.OnlyContain(c => c.Depth < -0.4 && c.Depth > -0.6);
        r.Crashes[0].Peak.Should().Be(new DateOnly(1970, 12, 1));
        r.Crashes[0].Before.Should().Be(2);
        r.Record.Skill.Should().BePositive("die Zeichen kamen hier immer vorher");
        r.Record.Alarms.Should().Be(7);
        r.Record.AlarmsRight.Should().Be(7);
    }

    [Fact]
    public void Ohne_Vorwarnung_ist_die_Rechnung_nicht_besser_als_der_Durchschnitt()
    {
        var r = CrashModel.Calculate(World(warned: false), Today)!;

        r.Crashes.Should().HaveCount(7).And.OnlyContain(c => c.Before == 0);
        r.Record.Skill.Should().BeLessThan(CrashModel.Calculate(World(), Today)!.Record.Skill / 3);
    }

    [Fact]
    public void Eine_eben_umgekehrte_Zinskurve_schlaegt_an()
    {
        var data = World(curveNow: -0.1);
        data[RiskIds.Shares] = [.. data[RiskIds.Shares], new(new(2026, 12, 1), data[RiskIds.Shares][^1].Value * 1.01m)];

        var r = CrashModel.Calculate(data, Today)!;

        r.Signs.Single(s => s.Id == "curve").Active.Should().BeTrue();
        r.Active.Should().Be(1);
    }

    [Fact]
    public void Ein_laufender_Fonds_setzt_den_Aktienindex_bis_heute_fort()
    {
        var data = World();
        // Der Fonds verliert im Dezember 15 Prozent.
        data[MarketIds.LargeCapEtf] = [.. Enumerable.Range(0, 45).Select(i => new DateOnly(2026, 11, 2).AddDays(i)).Select(d => new SeriesPoint(d, d.Month == 11 ? 600 : 510))];

        var r = CrashModel.Calculate(data, Today)!;

        r.Day.Should().Be(new DateOnly(2026, 12, 1));
        r.Signs.Single(s => s.Id == "trend").Active.Should().BeTrue();
    }

    [Fact]
    public void Ohne_eines_der_vier_Zeichen_gibt_es_keine_Zahl()
    {
        var data = World();
        data[RiskIds.Permits] = [];

        CrashModel.Calculate(data, Today).Should().BeNull();
        CrashModel.Calculate(new Dictionary<string, IReadOnlyList<SeriesPoint>>(), Today).Should().BeNull();
    }

    [Fact]
    public void Veraltete_Werte_gelten_nicht_als_heutiger_Stand()
    {
        var data = World();
        data[RiskIds.Permits] = [.. data[RiskIds.Permits].Where(p => p.Day.Year < 2026)];

        CrashModel.Calculate(data, Today).Should().BeNull();
    }

    [Fact]
    public void Weitere_Anzeichen_tragen_ihre_Bilanz_und_zaehlen_nicht_mit()
    {
        var data = World();
        // Die Inflation springt vor jedem Absturz und ist heute hoch.
        double level = 100;
        data[RiskIds.Prices] = [.. Enumerable.Range(0, Count - 1).Select(i => new SeriesPoint(First.AddMonths(i), (decimal)(level *= i % 108 is >= 46 and < 60 || i > Count - 14 ? 1.01 : 1.001)))];

        var r = CrashModel.Calculate(data, Today)!;

        var inflation = r.Context.Single(s => s.Id == "inflation");
        inflation.Active.Should().BeTrue();
        inflation.Record!.After.Should().BeGreaterThan(inflation.Record.Else);
        r.Active.Should().Be(0);
        r.Context.Should().NotContain(s => s.Id == "sahm", "ohne Daten fehlt das Anzeichen");
        r.Missing.Should().Contain("Sahm Rule");
    }

    [Fact]
    public void Ein_Sprung_des_Oelpreises_zaehlt_mit()
    {
        var data = World();
        data[RiskIds.Oil] = [.. data[RiskIds.Oil].Select(p => p.Day >= new DateOnly(2026, 9, 1) ? p with { Value = 95 } : p)];

        var r = CrashModel.Calculate(data, Today)!;

        r.Signs.Single(s => s.Id == "oil").Should().BeEquivalentTo(new { Active = true, Value = "+58,3 %" });
        r.Active.Should().Be(1);
    }

    [Theory]
    [InlineData(0.02, RiskLevel.Calm)]
    [InlineData(0.064, RiskLevel.Usual)]
    [InlineData(0.15, RiskLevel.Raised)]
    [InlineData(0.25, RiskLevel.High)]
    public void Stufen_richten_sich_nach_dem_Ueblichen(double chance, RiskLevel level) => CrashModel.LevelOf(chance, 0.064).Should().Be(level);
}
