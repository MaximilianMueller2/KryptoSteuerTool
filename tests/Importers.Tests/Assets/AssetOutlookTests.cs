using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Importers.Tests.Assets;

public class AssetOutlookTests
{
    private static readonly DateOnly Start = new(1999, 1, 4);

    /// <summary>Zufälliger Verlauf an Werktagen mit fester Schwankung und festem Anstieg im Jahr.</summary>
    private static OutlookMarket Market(string id, int seed, double growth = 0.06, double swing = 0.2, int years = 25)
    {
        var random = new Random(seed);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        var (points, log) = (new List<SeriesPoint>(), 0.0);
        for (var day = Start; day < Start.AddYears(years); day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            log += growth / 260 + swing / Math.Sqrt(260) * Normal();
            points.Add(new(day, (decimal)(100 * Math.Exp(log))));
        }

        return new(id, points);
    }

    private static OutlookMarket[] Many(double growth = 0.06, int years = 25) => [.. Enumerable.Range(1, 12).Select(i => Market($"m{i}", i, growth, 0.12 + 0.02 * i, years))];

    [Fact]
    public void Zusaetzliche_Werte_bekommen_eine_Prognose_ohne_die_der_anderen_zu_aendern()
    {
        var plain = AssetOutlook.Calculate(Many(), OutlookRules.Stocks);
        var with = AssetOutlook.Calculate([.. Many(), Market("dax", 99, 0.2, 0.5) with { Extra = true }], OutlookRules.Stocks);

        foreach (var (id, forecast) in plain) with[id].Should().BeEquivalentTo(forecast, o => o.Excluding(f => f.Reach).Excluding(f => f.Corrected));
        with["dax"].Horizons.Single(h => h.Months == 12).Record!.Inside.Should().BeInRange(0.4, 1);
        with["dax"].Growth.Should().Be(plain["m1"].Growth);
        with["dax"].Dips.Should().NotBeEmpty();
    }

    [Fact]
    public void Eine_Korrektur_verschiebt_Mitte_Breite_und_Chancen_derselben_Verteilung()
    {
        var forecast = AssetOutlook.Calculate(Many(), OutlookRules.Stocks)["m3"];
        var plain = forecast.Horizons.First(h => h.Range is not null);
        var app = plain.Range!;

        forecast.Corrected(plain.Months, 0, 1).Should().Be(app);
        var ai = forecast.Corrected(plain.Months, Math.Log(1.02), 0.5)!;
        (1 + ai.Mid).Should().BeApproximately((1 + app.Mid) * 1.02, 2e-4);
        Math.Log((1 + ai.High) / (1 + ai.Low)).Should().BeApproximately(Math.Log((1 + app.High) / (1 + app.Low)) / 2, 5e-4);
        ai.Up.Should().BeGreaterThan(app.Up);
        forecast.Corrected(7, 0, 1).Should().BeNull("diesen Zeitraum rechnet die App nicht");
    }

    [Fact]
    public void Trifft_bei_Zufallsverlaeufen_rund_achtzig_Prozent()
    {
        var all = AssetOutlook.Calculate(Many(), OutlookRules.Stocks);

        foreach (var months in new[] { 1, 3, 6, 12 })
        {
            var record = all["m1"].Horizons.Single(h => h.Months == months).Record!;
            record.InsideAll.Should().BeInRange(0.74, 0.86);
            record.From.Should().BeInRange(2001, 2004);
        }

        var year = all["m1"].Horizons.Single(h => h.Months == 12);
        if (year.Range is { } r)
        {
            r.Low.Should().BeLessThan(r.LowMid);
            r.LowMid.Should().BeLessThan(r.Mid);
            r.Mid.Should().BeLessThan(r.HighMid);
            r.HighMid.Should().BeLessThan(r.High);
        }
    }

    [Fact]
    public void Ruhige_Maerkte_bekommen_engere_Spannen_und_laengere_Zeitraeume_breitere()
    {
        var all = AssetOutlook.Calculate(Many(), OutlookRules.Stocks);

        double Width(string id, int months) => all[id].Horizons.Single(h => h.Months == months).Record!.Width;
        Width("m1", 3).Should().BeLessThan(Width("m12", 3));
        Width("m1", 1).Should().BeLessThan(Width("m1", 6));
    }

    [Fact]
    public void Zeigt_nur_Zeitraeume_die_frueher_hielten_und_genug_Faelle_haben()
    {
        var all = AssetOutlook.Calculate(Many(), OutlookRules.Stocks);

        foreach (var h in all.Values.SelectMany(f => f.Horizons))
        {
            var reliable = h.Record is { } r && r.Periods >= AssetOutlook.MinPeriods && r.Inside is >= 0.72 and <= 0.88 && r.InsideAll is >= 0.72 and <= 0.88;
            h.State.Should().Be(reliable ? HorizonState.Shown : h.Record is { Periods: >= AssetOutlook.MinPeriods } ? HorizonState.Unsure : HorizonState.Thin);
            (h.Range is not null).Should().Be(reliable);
        }

        // In sieben Jahren passen keine vier getrennten Zeiträume von je drei Jahren.
        AssetOutlook.Calculate(Many(years: 7), OutlookRules.Stocks)["m1"].Horizons.Single(h => h.Months == 36).State.Should().Be(HorizonState.Thin);
    }

    [Fact]
    public void Das_Zeugnis_kennt_nur_damals_bekannte_Kurse()
    {
        // Ein Absturz ganz am Ende darf frühere Prognosen nicht nachträglich breiter machen.
        var calm = Many();
        var crash = calm.Select(m => m with { Points = [.. m.Points.Select(p => p.Day >= new DateOnly(2023, 11, 1) ? p with { Value = p.Value / 2 } : p)] }).ToArray();

        var (before, after) = (AssetOutlook.Backtest(calm, OutlookRules.Stocks, 3), AssetOutlook.Backtest(crash, OutlookRules.Stocks, 3));

        var until = (2023 * 12) + 6;
        after.Where(c => c.Month < until).Should().NotBeEmpty().And.Equal(before.Where(c => c.Month < until));
    }

    [Fact]
    public void Der_Anstieg_kommt_bei_Aktien_aus_allen_Maerkten_und_fehlt_bei_Rohstoffen()
    {
        var markets = Many(0.12);

        var (stocks, goods) = (AssetOutlook.Calculate(markets, OutlookRules.Stocks)["m3"], AssetOutlook.Calculate(markets, OutlookRules.Commodities with { Pull = true })["m3"]);

        stocks.Growth.Should().BeInRange(0.05, 0.2);
        goods.Growth.Should().Be(0);
        stocks.Pull.Should().BeNull();
        goods.Pull.Should().NotBeNull();
        // Der Zug zurück zum Schnitt wirkt nie in die andere Richtung.
        (goods.Pull!.Distance * goods.Pull.Shift).Should().BeLessThanOrEqualTo(0.02);
    }

    [Fact]
    public void Tiefe_Kurse_zwischendurch_werden_etwa_so_oft_erreicht_wie_behauptet()
    {
        var dips = AssetOutlook.Calculate(Many(), OutlookRules.Stocks)["m5"].Dips;

        dips.Select(d => d.Months).Should().Equal(3, 12);
        foreach (var d in dips)
        {
            d.Tenth.Should().BeLessThan(d.Quarter);
            d.Quarter.Should().BeLessThan(d.Half);
            d.Half.Should().BeLessThanOrEqualTo(0);
            d.HitTenth.Should().BeInRange(0.05, 0.17);
            d.HitHalf.Should().BeInRange(0.4, 0.62);
        }
    }

    [Fact]
    public void Ohne_genug_Geschichte_gibt_es_keine_Prognose_statt_einer_geratenen()
    {
        var all = AssetOutlook.Calculate([.. Many(), Market("neu", 99, years: 1)], OutlookRules.Stocks);

        all["neu"].Horizons.Should().OnlyContain(h => h.State == HorizonState.Thin && h.Range == null);
        AssetOutlook.Calculate([new("leer", [])], OutlookRules.Stocks).Should().BeEmpty();
    }

    [Fact]
    public void Rechnet_auch_mit_Monatswerten()
    {
        var months = Many(0).Select(m => m with { Points = [.. m.Points.GroupBy(p => (p.Day.Year, p.Day.Month)).Select(g => new SeriesPoint(new(g.Key.Year, g.Key.Month, 1), g.Average(p => p.Value)))] }).ToArray();

        var view = AssetOutlook.Calculate(months, OutlookRules.MonthlyCommodities)["m1"];

        view.Day.Should().Be(new DateOnly(2024, 1, 1));
        view.Horizons.Single(h => h.Months == 3).Record!.InsideAll.Should().BeInRange(0.72, 0.88);
    }
}
