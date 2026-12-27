using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

/// <summary>Vierjahreszyklus als Rechenmodell und seine Mischung mit der reinen Schwankung.</summary>
public class CycleModelTests
{
    internal static readonly DateOnly Start = new(2011, 6, 8);

    /// <summary>Gerundete Hochs und Tiefs der bisherigen Zyklen, dazwischen gleichmäßig auf logarithmischer Skala.</summary>
    private static readonly (DateOnly Day, double Price)[] Turns =
    [
        (Start, 29), (new(2011, 11, 18), 2.1), (new(2013, 12, 4), 1135), (new(2015, 1, 14), 176), (new(2017, 12, 16), 19_640), (new(2018, 12, 15), 3_185),
        (new(2021, 11, 8), 67_540), (new(2022, 11, 9), 15_760), (new(2025, 10, 6), 124_800), (new(2026, 12, 5), 42_835), (new(2026, 12, 26), 49_500),
    ];

    /// <summary>Der Verlauf bis zu <paramref name="until"/>, zwischen den Wendepunkten mit leichtem Zittern, damit es eine Schwankung gibt.</summary>
    internal static double[] Closes(DateOnly? until = null)
    {
        var random = new Random(5);
        var closes = new List<double> { Turns[0].Price };
        foreach (var (a, b) in Turns.Zip(Turns.Skip(1)))
        {
            var days = b.Day.DayNumber - a.Day.DayNumber;
            for (var d = 1; d <= days; d++) closes.Add(a.Price * Math.Pow(b.Price / a.Price, d / (double)days) * (Math.Min(d, days - d) < 20 ? 1 : Math.Exp((random.NextDouble() - 0.5) * 0.04)));
        }

        return until is { } u ? [.. closes.Take(u.DayNumber - Start.DayNumber + 1)] : [.. closes];
    }

    private static readonly OutlookResult Today = PriceOutlook.Calculate(Closes(), Start)!;

    [Fact]
    public void Rechnet_mit_Mischung_Zyklus_und_reiner_Schwankung()
    {
        Today.Models.Select(m => m.Id).Should().Equal(OutlookModel.Mix, OutlookModel.Cycle, OutlookModel.Walk);
        foreach (var m in Today.Models)
        {
            m.Horizons.Select(h => h.Days).Should().Equal(PriceOutlook.HorizonDays);
            m.Bands.P50.Should().HaveCount(PriceOutlook.Length + 1);
            m.Bands.P10[0].Should().BeApproximately(49_500, 1);
            m.Levels.Should().OnlyContain(l => l.Reached.Zip(l.Reached.Skip(1)).All(p => p.First <= p.Second));
        }

        var end = Today.Models.Select(m => m.Horizons[^2].UpShare).ToArray();
        var half = (end[1] + end[2]) / 2;
        end[0].Should().BeInRange(half - 0.03, half + 0.08, "die Mischung besteht je zur Hälfte aus beiden und ist etwas enger");
    }

    [Fact]
    public void Das_naechste_Hoch_faellt_kleiner_aus_als_das_letzte_Vielfache_und_liegt_gut_ein_Jahr_nach_dem_Halving()
    {
        var cycle = Today.Cycle!;
        cycle.Current.IsTop.Should().BeFalse();
        cycle.Current.Price.Should().Be(42_835);
        cycle.Next.Select(s => s.IsTop).Should().Equal(true, false);

        var top = cycle.Next[0];
        (top.P50 / 42_835).Should().BeInRange(2.5, 5, "vorher waren es das 7,9-, 21- und 112-Fache");
        top.P10.Should().BeLessThan(top.P50);
        top.P90.Should().BeGreaterThan(top.P50);
        top.Middle.Should().BeAfter(new(2029, 5, 1)).And.BeBefore(new(2029, 12, 31));
        top.From.Should().BeAfter(new(2028, 4, 20));

        var low = cycle.Next[1];
        low.P50.Should().BeLessThan(top.P50 * 0.7);
        low.Middle.Should().BeAfter(top.Middle.AddDays(250));
    }

    [Fact]
    public void Nach_dem_Zeitfenster_haelt_das_Tief_im_Zyklusmodell_meist_ohne_Zyklus_seltener()
    {
        var holds = Today.Cycle!.Current.Holds;
        holds.Cycle.Should().BeGreaterThan(0.8, "das Zeitfenster für das Tief ist vorbei");
        holds.Walk.Should().BeLessThan(holds.Cycle);
        holds.Mix.Should().BeInRange(holds.Walk, holds.Cycle + 0.02, "die Mischung ist enger gezogen und unterschreitet das Tief deshalb seltener");
    }

    [Fact]
    public void Verkaufsbereiche_liegen_im_Zeitraum_des_naechsten_Hochs_und_werden_nach_oben_unwahrscheinlicher()
    {
        var top = Today.Cycle!.Next.Single(s => s.IsTop);
        var sells = Today.Boxes.Where(b => b.IsSell).ToArray();
        sells.Select(b => (b.From, b.To)).Should().Equal((top.P10, top.P25), (top.P25, top.P50), (top.P50, top.P75));
        sells.Should().OnlyContain(b => b.Chance > 0 && b.Chance < 1 && b.Touched == null && b.Start == top.Window.Start && b.End == top.Window.End);
        sells.Select(b => b.Chance).Should().BeInDescendingOrder();
        top.Window.Start.Day.Should().Be(1);
        top.Window.End.AddDays(1).Day.Should().Be(1);
        top.Middle.Should().BeAfter(top.Window.Start).And.BeBefore(top.Window.End);
    }

    [Fact]
    public void Das_Zeitfenster_des_laufenden_Tiefs_haengt_nur_am_vorigen_Hoch()
    {
        var closes = Closes();
        var current = Today.Cycle!.Current;
        current.Window.Start.Should().BeAfter(new(2026, 7, 1)).And.BeBefore(new(2026, 10, 15));
        current.Window.End.Should().Be(new(2026, 12, 31), "das Tief liegt etwa ein Jahr nach dem Hoch vom Oktober 2025");
        PriceOutlook.Calculate(closes[..^60], Start)!.Cycle!.Current.Due.Should().Be(current.Due, "der Verlauf seit dem Hoch ändert die Erwartung nicht");
    }

    [Fact]
    public void Vor_einem_Hoch_liegen_die_Kaufbereiche_im_Zeitraum_des_folgenden_Tiefs()
    {
        var closes = Closes();
        var outlook = PriceOutlook.Calculate(closes[..(new DateOnly(2025, 3, 1).DayNumber - Start.DayNumber)], Start)!;
        outlook.Cycle!.Current.IsTop.Should().BeTrue();
        var boxes = outlook.Boxes;
        boxes.Select(b => b.IsSell).Should().Equal(false, false, false, true, true, true);
        boxes.Take(3).Should().OnlyContain(b => b.Start > boxes[3].Start && b.Year == null && b.Touched == null);
        boxes.Take(3).Select(b => b.To).Should().BeInDescendingOrder();
        boxes[0].Chance.Should().BeGreaterThan(boxes[2].Chance);
        outlook.Cycle.Current.Window.Start.Should().BeBefore(new(2025, 10, 6));
        outlook.Cycle.Current.Window.End.Should().BeAfter(new(2025, 10, 6), "dort lag das Hoch");
    }

    [Fact]
    public void Kaufbereiche_liegen_im_Zeitraum_des_laufenden_Tiefs_auch_wenn_er_schon_begonnen_hat()
    {
        var closes = Closes();
        var (due, window) = (Today.Cycle!.Current.Due, Today.Cycle.Current.Window);
        var buys = Today.Boxes.Take(3).ToArray();
        buys.Select(b => (b.From, b.To)).Should().Equal((due.P75, due.P90), (due.P50, due.P75), (due.P25, due.P50));
        buys.Should().OnlyContain(b => !b.IsSell && b.Start == window.Start && b.End == window.End && b.Start < Today.Day);

        var reached = buys.Where(b => b.To >= 42_835).ToArray();
        reached.Should().NotBeEmpty().And.OnlyContain(b => b.Chance == 1 && b.Year == null && b.Touched >= window.Start && b.Touched <= new DateOnly(2026, 12, 5));
        var first = reached[^1].Touched!.Value.DayNumber - Start.DayNumber;
        closes[first].Should().BeLessThanOrEqualTo(reached[^1].To);
        closes[first - 1].Should().BeGreaterThan(reached[^1].To);

        buys[2].Touched.Should().BeNull("so tief war der Kurs nicht");
        buys[2].Chance.Should().BeLessThan(buys[2].Year!.Value, "bis zum Ende des Zeitraums bleiben nur Tage");
    }

    [Fact]
    public void Mitten_im_Aufschwung_steht_das_Hoch_noch_bevor()
    {
        var result = PriceOutlook.Calculate(Closes(new(2024, 6, 1)), Start)!;
        result.Cycle!.Current.IsTop.Should().BeTrue();
        result.Cycle.Current.Ahead!.P50.Should().BeGreaterThan(result.Price);
        result.Cycle.Next[0].IsTop.Should().BeFalse();
        // Das bestätigte Tief von 2022 ist kein Ziel mehr, danach folgt wieder ein Hoch.
        result.Cycle.Next[1].IsTop.Should().BeTrue();
    }

    [Fact]
    public void Die_Regel_wird_an_frueheren_Hochs_und_Tiefs_geprueft_nur_mit_damals_bekannten_Werten()
    {
        var checks = Today.Cycle!.Checks;
        checks.Select(c => (c.IsTop, c.Day.Year)).Should().Equal((false, 2018), (true, 2021), (false, 2022), (true, 2025), (false, 2026));

        // Vielfache 540 und 112: Die Größe auf logarithmischer Skala schrumpfte auf 75 %. Danach wäre das nächste Hoch das 34-Fache des Tiefs gewesen.
        checks[1].Expected.Should().BeApproximately(3_185 * 34.1, 3_185 * 1.5);
        checks[1].Actual.Should().Be(67_540);
        checks[^1].Open.Should().BeTrue("das letzte Tief kann noch unterboten werden");
        checks[^2].Open.Should().BeFalse("der Kurs fiel danach um zwei Drittel");
    }

    [Fact]
    public void Ohne_genug_Zyklen_bleibt_nur_die_reine_Schwankung()
    {
        var result = PriceOutlook.Calculate(Closes(new(2017, 6, 1)), Start)!;
        result.Cycle.Should().BeNull();
        result.Models.Select(m => m.Id).Should().Equal(OutlookModel.Walk);
    }

    [Fact]
    public void Der_Rueckblick_vergleicht_alle_Rechnungen_an_denselben_Tagen()
    {
        var comparison = Today.Comparison!;
        comparison.From.Should().BeAfter(new(2017, 12, 16));
        comparison.Days.Should().Equal(365, 730);
        new[] { comparison.Mix, comparison.Cycle, comparison.Walk }.Should().OnlyContain(m => m.Count == 2 && m.All(v => v > 0));
    }
}
