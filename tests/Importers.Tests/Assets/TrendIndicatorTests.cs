using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Assets;

public class TrendIndicatorTests
{
    private static readonly DateOnly Monday = new(2015, 1, 5);

    /// <summary>Handelstage von Montag bis Freitag.</summary>
    private static SeriesPoint[] Weekdays(int count, Func<int, double> close) =>
        [.. Enumerable.Range(0, count).Select(i => new SeriesPoint(Monday.AddDays(i / 5 * 7 + i % 5), (decimal)close(i)))];

    [Fact]
    public void RsiFollowsWilder()
    {
        // Rechenbeispiel aus der Literatur: 14 Veränderungen, danach geglättet.
        double[] closes = [44.34, 44.09, 44.15, 43.61, 44.33, 44.83, 45.10, 45.42, 45.84, 46.08, 45.89, 46.03, 45.61, 46.28, 46.28, 46.00];
        var rsi = TrendIndicators.Strength(closes, 14);
        rsi[13].Should().BeNull();
        rsi[14].Should().BeApproximately(70.46, 0.05);
        rsi[15].Should().BeApproximately(66.25, 0.05);
        TrendIndicators.Strength([.. Enumerable.Repeat(5d, 20)], 14)[^1].Should().Be(50, "ohne Bewegung gibt es keine Richtung");
    }

    [Fact]
    public void AveragesCountTradingDaysNotCalendarDays()
    {
        var lines = TrendIndicators.Calculate(Weekdays(1100, i => 100 + i), false)!;
        lines.PerWeek.Should().Be(5);
        lines.At(TrendIndicators.Ma200, 198).Should().BeNull();
        lines.At(TrendIndicators.Ma200, 199).Should().BeApproximately(199.5, 1e-6);
        lines.At(TrendIndicators.Week200, 998).Should().BeNull();
        lines.At(TrendIndicators.Week200, 999).Should().BeApproximately(599.5, 1e-6);
        TrendIndicators.Calculate([.. Enumerable.Range(0, 300).Select(i => new SeriesPoint(Monday.AddDays(i), 1 + i))], false)!.PerWeek.Should().Be(7);
    }

    [Fact]
    public void DistanceFromHighNeedsAWholeYear()
    {
        var lines = TrendIndicators.Calculate(Weekdays(400, i => i == 200 ? 200 : 100), false)!;
        var year = Enumerable.Range(0, 400).First(i => lines.At(TrendIndicators.Drawdown, i) is not null);
        lines.Days[year].DayNumber.Should().BeGreaterThanOrEqualTo(Monday.AddDays(364).DayNumber);
        lines.At(TrendIndicators.Drawdown, 399).Should().Be(-50);
        lines.At(TrendIndicators.Momentum, 399).Should().Be(0);
    }

    [Fact]
    public void NothingLooksAhead()
    {
        var all = Weekdays(1300, i => 100 + 20 * Math.Sin(i / 17d) + i / 20d);
        var whole = Weekdays(1300, i => 100 + i / 30d);
        var full = TrendIndicators.Calculate(all, false, whole)!;
        foreach (var known in new[] { 700, 1102, 1203, 1204 })
        {
            var then = TrendIndicators.Calculate(all[..known], false, whole)!;
            foreach (var (id, values) in then.Values)
                (values[^1] ?? -1e9).Should().BeApproximately(full.At(id, known - 1) ?? -1e9, 1e-6, $"{id} am Tag {known}");
        }
    }

    [Fact]
    public void ComparesWithTheWholeMarket()
    {
        var lines = TrendIndicators.Calculate(Weekdays(200, i => i < 150 ? 100 : 121), false, Weekdays(200, i => i < 150 ? 50 : 55))!;
        lines.At(TrendIndicators.Relative, 199).Should().BeApproximately(10, 1e-6);
        TrendIndicators.Calculate(Weekdays(200, _ => 1), false)!.Values.Should().NotContainKey(TrendIndicators.Relative);
    }

    [Fact]
    public void MonthlyPricesGetOnlyWhatMakesSenseForThem()
    {
        var lines = TrendIndicators.Calculate([.. Enumerable.Range(0, 30).Select(i => new SeriesPoint(new DateOnly(2020, 1, 1).AddMonths(i), 100 + i))], true)!;
        lines.Monthly.Should().BeTrue();
        lines.Values.Keys.Should().BeEquivalentTo([TrendIndicators.Drawdown, TrendIndicators.Momentum, TrendIndicators.Month10]);
        lines.At(TrendIndicators.Momentum, 29).Should().BeApproximately((129d / 117 - 1) * 100, 1e-6);
    }

    [Fact]
    public void ARecordComparesWithAnyOtherYearOfTheSameMarket()
    {
        // Ein Markt mit Welle von drei Jahren: Weit unter dem Hoch zu kaufen half, nahe am Hoch schadete.
        TrendLines Wave(int shift) => TrendIndicators.Calculate(Weekdays(260 * 24, i => 100 * Math.Exp(0.6 * Math.Sin((i + shift) * 2 * Math.PI / 780))), false)!;
        TrendLines[] markets = [Wave(0), Wave(10), Wave(20)];
        var records = SignalRecords.Calculate(SignalRecords.Of(AssetClass.Stocks, false), markets, 2027).ToDictionary(r => r.Id);
        var deep = records["deep-drawdown"];
        deep.Verdict.Should().Be(SignalVerdict.Helped);
        deep.Halves.Should().HaveCount(2).And.OnlyContain(h => h.Markets == 3 && h.Better == 3 && h.Gain > 20 && h.Cases >= 3);
        (deep.Halves[0].To, deep.Halves[1].From).Should().Be((2026, 2027));
        records["near-high"].Verdict.Should().Be(SignalVerdict.Useless, "üblich gilt die Nähe zum Hoch als gutes Zeichen, hier folgte darauf ein schlechtes Jahr");
        SignalRecords.Calculate(SignalRecords.Of(AssetClass.Stocks, false), markets[..2], 2027).Should().OnlyContain(r => r.Verdict == SignalVerdict.Thin, "zwei Märkte sind zu wenig");
    }

    [Fact]
    public void AWarningHelpsWhenAWorseYearFollows()
    {
        var falls = new TrendSignal("x", "rsi", false, null, (l, i) => i % 1500 < 100);
        TrendLines Market() => TrendIndicators.Calculate(Weekdays(260 * 40, i => i % 1500 < 500 ? 200 - i % 1500 / 5d : 100 + (i % 1500 - 500) / 10d), false)!;
        SignalRecords.Calculate([falls], [Market(), Market(), Market()], 2035).Single().Verdict.Should().Be(SignalVerdict.Helped);
    }
}
