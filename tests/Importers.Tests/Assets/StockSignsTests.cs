using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Assets;

public class StockSignsTests
{
    private static readonly DateOnly Start = new(1980, 1, 4);

    /// <summary>Wochenwerte ab <see cref="Start"/>.</summary>
    private static List<SeriesPoint> Weekly(int years, Func<DateOnly, double> value)
    {
        var points = new List<SeriesPoint>();
        for (var day = Start; day < Start.AddYears(years); day = day.AddDays(7)) points.Add(new(day, (decimal)value(day)));
        return points;
    }

    private static List<SeriesPoint> Monthly(int years, Func<int, double> value) => [.. Enumerable.Range(0, years * 12).Select(i => new SeriesPoint(new DateOnly(1980, 1, 1).AddMonths(i), (decimal)value(i)))];

    private static Dictionary<string, IReadOnlyList<SeriesPoint>> Oil(List<SeriesPoint> crude) => new() { [StoryIds.OilStocks] = crude, [StoryIds.DieselStocks] = [.. crude.Select(p => p with { Value = p.Value / 2 })] };

    /// <summary>Volle Lager in jedem dritten Jahr, danach steigt der Preis; nach knappen fällt er.</summary>
    private static Dictionary<string, IReadOnlyList<SeriesPoint>> Lesson(int years = 40, double effect = 0.03)
    {
        static int State(DateOnly day) => (day.Year % 3) - 1;
        var series = Oil(Weekly(years, d => 100 * (1 + 0.3 * State(d))));
        var (random, log) = (new Random(7), 4.0);
        series[FactorIds.WorldBank("oil")] = Monthly(years, i => Math.Exp(log += effect * State(new DateOnly(1980, 1, 1).AddMonths(i)) + 0.02 * (random.NextDouble() - 0.5)));
        return series;
    }

    [Fact]
    public void Vergleicht_mit_derselben_Jahreszeit_der_fuenf_Jahre_davor_und_kennt_den_Stand_erst_nach_der_Veroeffentlichung()
    {
        // Im Winter immer doppelt so voll: Das ist üblich und darf nicht als voll gelten.
        var signs = StockSigns.Of("oil", Oil(Weekly(8, d => d.Month is <= 3 or 12 ? 200 : 100)));

        signs[0].Known.Should().BeOnOrAfter(Start.AddYears(5).AddDays(-7)).And.BeOnOrBefore(Start.AddYears(5).AddDays(13));
        signs.Count(s => s.State == 0).Should().BeGreaterThan(signs.Count * 9 / 10);

        var fuller = StockSigns.Of("oil", Oil(Weekly(7, d => d.Year < 1986 ? 100 : 110)));
        fuller.Last(s => s.Known.Year == 1986 && s.Known.Month < 12).Should().Match<StockSign>(s => s.State == 1 && Math.Abs(s.Percent - 10) < 0.01);
        new StockSign(Start, -5.1).State.Should().Be(-1);
        new StockSign(Start, 5).State.Should().Be(0);
    }

    [Fact]
    public void Gas_nutzt_Wochenwerte_sobald_sie_fuenf_Jahre_zurueckreichen_und_davor_die_laengere_Monatsreihe()
    {
        var weekly = Weekly(12, _ => 100).Where(p => p.Day.Year >= 1985).ToList();
        var signs = StockSigns.Of("gas", new Dictionary<string, IReadOnlyList<SeriesPoint>> { [StoryIds.GasStorage] = Monthly(12, _ => 100), [StoryIds.GasStocks] = weekly });

        signs[0].Known.Should().Be(new DateOnly(1985, 4, 1), "ein Monatswert erscheint zwei Monate später");
        signs.Should().BeInAscendingOrder(s => s.Known);
        signs.Count(s => s.Known.Year == 1988).Should().Be(12);
        signs.Count(s => s.Known.Year == 1991).Should().BeGreaterThan(50);
        StockSigns.Of("gold", Oil(Weekly(8, _ => 100))).Should().BeEmpty();
    }

    [Fact]
    public void Lernt_aus_frueheren_Lagerstaenden_nur_zur_Haelfte_und_erst_ab_sechs_Monaten()
    {
        var effects = StockEffects.Of(Lesson())!;

        effects.ShiftAt(new(2016, 6, 30), 6)!.Value.Should().BeLessThan(0, "2016 waren die Lager knapp, und danach fiel der Preis");
        effects.ShiftAt(new(2017, 6, 30), 6)!.Value.Should().BeInRange(-0.02, 0.02, "übliche Lager sagen nichts");
        effects.ShiftAt(new(2018, 3, 31), 6).Should().BePositive().And.BeLessThan(0.18, "es zählt nur die Hälfte");
        effects.ShiftAt(new(2018, 3, 31), 3).Should().BeNull();
        effects.ShiftAt(new(2018, 3, 31), 36).Should().BeNull();
        effects.ShiftAt(new(2030, 3, 31), 6).Should().BeNull("ein alter Stand sagt nichts mehr");
        effects.Latest(new(2030, 3, 31)).Should().BeNull();
        StockEffects.Of(Oil(Weekly(8, _ => 100))).Should().BeNull("ohne lange Preise gibt es nichts zu lernen");
    }

    [Fact]
    public void Kennt_die_Zukunft_nicht()
    {
        var all = Lesson();
        var day = new DateOnly(2010, 6, 30);
        var cut = all.ToDictionary(s => s.Key, s => (IReadOnlyList<SeriesPoint>)[.. s.Value.Where(p => p.Day <= day)]);

        StockEffects.Of(cut)!.ShiftAt(day, 12).Should().Be(StockEffects.Of(all)!.ShiftAt(day, 12)).And.NotBeNull();
    }

    [Fact]
    public void Verschiebt_nur_die_Mitte_dieses_Werts()
    {
        var series = Lesson();
        var days = Enumerable.Range(0, 7000).Select(i => new DateOnly(1999, 1, 4).AddDays(i)).Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && d < new DateOnly(2018, 3, 30)).ToArray();
        OutlookMarket Market(string id, int seed)
        {
            var (random, log) = (new Random(seed), 0.0);
            return new(id, [.. days.Select(d => new SeriesPoint(d, (decimal)(100 * Math.Exp(log += 0.03 * (random.NextDouble() - 0.5)))))]);
        }

        OutlookMarket[] plain = [Market("oil", 1), Market("gold", 2), Market("gas", 3), Market("silver", 4)];
        OutlookMarket[] with = [plain[0] with { Stocks = StockEffects.Of(series) }, .. plain[1..]];
        var (before, after) = (AssetOutlook.Calculate(plain, OutlookRules.Commodities), AssetOutlook.Calculate(with, OutlookRules.Commodities));

        // Gleich bleibt die Spanne jedes anderen Werts; nur die Trefferquote der Gruppe zählt Öl mit.
        foreach (var months in new[] { 1, 3, 6, 12 }) after["gold"].Corrected(months, 0, 1).Should().Be(before["gold"].Corrected(months, 0, 1));
        after["gold"].Stocks.Should().BeNull();
        before["oil"].Stocks.Should().BeNull();
        var stocks = after["oil"].Stocks!;
        stocks.Percent.Should().BeGreaterThan(5);
        stocks.Shift.Should().BePositive();
        double Mid(IReadOnlyDictionary<string, AssetForecast> all, int months) => all["oil"].Corrected(months, 0, 1)!.Mid;
        (1 + Mid(after, 6)).Should().BeApproximately((1 + Mid(before, 6)) * (1 + stocks.Shift), 2e-3);
        Mid(after, 3).Should().Be(Mid(before, 3));
    }
}
