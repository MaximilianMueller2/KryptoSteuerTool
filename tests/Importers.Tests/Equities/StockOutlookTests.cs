using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Equities;

public sealed class StockOutlookTests
{
    private static readonly DateOnly Start = new(2026, 1, 5);

    private static SeriesPoint[] Series(params decimal[] values) => [.. values.Select((v, i) => new SeriesPoint(Start.AddDays(i), v))];

    /// <summary>Jeden Tag abwechselnd ein Prozent hinauf und hinab.</summary>
    private static SeriesPoint[] Wobble(int days, double size = 0.01, bool weekends = true) =>
        [.. Enumerable.Range(0, days).Select(i => new SeriesPoint(Start.AddDays(i), (decimal)(100 * Math.Exp(i % 2 * size)))).Where(p => weekends || p.Day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];

    [Fact]
    public void Die_Spanne_waechst_mit_der_Wurzel_der_Zeit_und_mit_der_Schwankung()
    {
        var closes = Wobble(100);
        var f = StockOutlook.Of(closes, closes[^1].Day)!;

        f.Ranges.Select(r => r.Days).Should().Equal(7, 14, 30, 60);
        var month = f.Ranges[2];
        month.P90.Should().BeApproximately((Math.Exp(1.2816 * 0.01 * Math.Sqrt(30)) - 1) * 100, 0.01);
        (month.P10 < month.P25 && month.P25 < 0 && month.P75 > 0 && month.P75 < month.P90).Should().BeTrue();
        StockOutlook.Of(Wobble(100, 0.03), closes[^1].Day)!.Ranges[2].P90.Should().BeGreaterThan(2.5 * month.P90);
        f.Through.Should().Be(closes[^1].Day);
    }

    [Fact]
    public void Ohne_genug_oder_ohne_frische_Kurse_gibt_es_keine_Spanne()
    {
        StockOutlook.Of([], Start).Should().BeNull();
        var few = Wobble(30);
        StockOutlook.Of(few, few[^1].Day).Should().BeNull();
        var old = Wobble(100);
        StockOutlook.Of(old, old[^1].Day.AddDays(8)).Should().BeNull();
        var holes = Wobble(100).Where((_, i) => i is < 70 or > 80).ToArray();
        StockOutlook.Of(holes, holes[^1].Day).Should().BeNull("über eine Lücke hinweg ist die Schwankung unbekannt");
        StockOutlook.Of(Series([.. Enumerable.Repeat(100m, 90)]), Start.AddDays(89)).Should().BeNull("ein Kurs, der sich nie bewegt, ist kein Kurs");
    }

    [Fact]
    public void Kurse_ohne_Wochenende_ergeben_eine_Spanne_aus_Kalendertagen()
    {
        // Fünf Handelstage liefern in sieben Kalendertagen fünf Bewegungen: weniger Schwankung je Kalendertag.
        var closes = Wobble(101, weekends: false);
        var f = StockOutlook.Of(closes, closes[^1].Day)!;
        f.Ranges[0].P90.Should().BeInRange(1.5, 3.5);
    }

    [Fact]
    public void Gezeigt_wird_nur_was_frueher_traf()
    {
        StockOutlook.Records.Should().OnlyContain(r => r.Outer >= 72 && r.Outer <= 88 && r.Periods >= 4);
    }

    [Fact]
    public void Die_Messung_zaehlt_Treffer_nur_mit_damals_bekannten_Kursen()
    {
        // Zufallsweg mit festem Startwert: Die Spanne muss etwa so oft treffen, wie sie verspricht.
        var random = new Random(7);
        IReadOnlyList<SeriesPoint> Walk()
        {
            var (log, list) = (Math.Log(100), new List<SeriesPoint>());
            for (var i = 0; i < 400; i++)
            {
                log += 0.02 * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
                list.Add(new(Start.AddDays(i), (decimal)Math.Exp(log)));
            }

            return list;
        }

        var (record, cases) = StockOutlook.Measure([.. Enumerable.Range(0, 60).Select(_ => Walk())], [14]).Single();
        cases.Should().BeGreaterThan(15000);
        record.Outer.Should().BeInRange(76, 83);
        record.Inner.Should().BeInRange(46, 53);
        record.Periods.Should().Be(25);
    }

    [Fact]
    public void Ein_Split_bei_starkem_Kurs_ist_kein_Kurssturz()
    {
        var (closes, split) = StockCloses.Unsplit(Series(740, 749.53m, 81.07m, 82));
        split.Should().Be(Start.AddDays(2));
        closes.Select(c => c.Value).Should().Equal(74, 74.953m, 81.07m, 82);
    }

    [Theory]
    [InlineData(0.65)]
    [InlineData(1.45)]
    [InlineData(0.29)]
    public void Ein_echter_Sprung_bleibt_ein_Sprung(double to)
    {
        var points = Series(100, 100, (decimal)(100 * to));
        StockCloses.Unsplit(points).Should().BeEquivalentTo(((IReadOnlyList<SeriesPoint>)points, (DateOnly?)null));
    }

    [Fact]
    public void Nach_einem_unerklaerlichen_Sprung_beginnt_die_Reihe_neu() =>
        StockCloses.Unsplit(Series(2380, 2380.2m, 192.16m, 195)).Closes.Select(c => c.Value).Should().Equal(192.16m, 195);
}
