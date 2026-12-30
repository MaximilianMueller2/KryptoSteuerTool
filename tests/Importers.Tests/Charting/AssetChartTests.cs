using System.Globalization;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Charting;
using KryptoSteuer.Application.Equities;

namespace KryptoSteuer.Importers.Tests.Charting;

public class AssetChartTests
{
    private static readonly DateTimeOffset Monday = At("2026-12-14T00:00Z");

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Value { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Value;
    }

    /// <summary>Kontrakte rund um die Uhr, auch am Wochenende, wie bei OKX.</summary>
    private sealed class Contracts(TimeProvider clock, DateTimeOffset start) : IContractCandles
    {
        public List<(string Contract, bool Hourly, DateTimeOffset From)> Calls { get; } = [];
        public bool Down { get; set; }
        public Func<Candle, Candle> Change { get; set; } = c => c;

        public Task<IReadOnlyList<Candle>> GetAsync(string contract, bool hourly, DateTimeOffset from, CancellationToken cancellationToken)
        {
            lock (Calls) Calls.Add((contract, hourly, from)); // Stunden und Tage kommen gleichzeitig
            if (Down) throw new HttpRequestException("offline");
            var step = hourly ? TimeSpan.FromHours(1) : TimeSpan.FromDays(1);
            var list = new List<Candle>();
            for (var at = start; at <= clock.GetUtcNow(); at += step)
            {
                var i = (at - start) / step;
                double Price(double n) => 100 * Math.Exp(0.0003 * n + 0.05 * Math.Sin(n / 9));
                if (at >= from) list.Add(Change(new(at, Price(i), Math.Max(Price(i), Price(i + 1)) * 1.003, Math.Min(Price(i), Price(i + 1)) * 0.997, Price(i + 1), 10)));
            }

            return Task.FromResult<IReadOnlyList<Candle>>(list);
        }
    }

    [Fact]
    public void Stundenkerzen_ausserhalb_der_Handelszeit_fallen_weg()
    {
        var hours = AssetFrames.Build(AssetClass.Stocks, Timeframe.Of("1h")!, Hours(Monday, 7 * 24));

        // Fünf Tage zu sieben Stunden; die erste beginnt um 9 Uhr in New York und enthält die Eröffnung um 9.30 Uhr.
        hours.Should().HaveCount(35);
        hours[0].At.Should().Be(At("2026-12-14T14:00Z"));
        hours[6].At.Should().Be(At("2026-12-14T20:00Z"));
        hours[7].At.Should().Be(At("2026-12-15T14:00Z"));
    }

    [Fact]
    public void Ein_Ausreisser_am_Wochenende_oder_Feiertag_kommt_nie_ins_Bild()
    {
        // Von Heiligabend bis zum Montag danach, mit wilden Kursen, während die Börse zu hat.
        var raw = Hours(At("2026-12-24T00:00Z"), 5 * 24).Select(c => TradingHours.IsOpen(AssetClass.Stocks, c.At.AddMinutes(30)) ? c : c with { High = 999, Low = 1, Close = 500 }).ToArray();

        foreach (var frame in new[] { "1h", "4h" })
            AssetFrames.Build(AssetClass.Stocks, Timeframe.Of(frame)!, raw).Should().NotBeEmpty().And.OnlyContain(c => c.High < 200 && c.Low > 50);
        AssetFrames.Build(AssetClass.Stocks, Timeframe.Of("1d")!, Days(At("2026-12-24T00:00Z"), 5)).Select(c => c.At.Day).Should().Equal(24, 28);
    }

    [Fact]
    public void Die_Kursluecke_am_Montag_bleibt_eine_Luecke()
    {
        var days = AssetFrames.Build(AssetClass.Stocks, Timeframe.Of("1d")!, Days(Monday, 8));

        days.Select(c => c.At.DayOfWeek).Should().Equal(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Monday);
        days[5].Open.Should().NotBe(days[4].Close);
    }

    [Fact]
    public void Vier_Stunden_beginnen_mit_der_Sitzung_und_reichen_nie_ueber_Nacht()
    {
        var raw = Hours(Monday, 24);
        var four = AssetFrames.Build(AssetClass.Stocks, Timeframe.Of("4h")!, raw);

        four.Select(c => c.At).Should().Equal(At("2026-12-14T14:00Z"), At("2026-12-14T18:00Z"));
        four[0].Should().Be(new Candle(raw[14].At, raw[14].Open, raw[14..18].Max(c => c.High), raw[14..18].Min(c => c.Low), raw[17].Close, 40));
        four[1].Volume.Should().Be(30);
        // Rohstoffe beginnen am Vorabend um 18 Uhr, die letzte Kerze vor der Pause hat drei Stunden.
        var goods = AssetFrames.Build(AssetClass.Commodities, Timeframe.Of("4h")!, Hours(At("2026-12-13T23:00Z"), 24));
        goods.Select(c => c.Volume).Should().Equal(40, 40, 40, 40, 40, 30);
    }

    [Fact]
    public void Wochen_bestehen_nur_aus_Handelstagen()
    {
        var raw = Days(Monday, 14);
        var weeks = AssetFrames.Build(AssetClass.Commodities, Timeframe.Of("1w")!, raw);

        weeks.Select(c => (c.At, c.Volume)).Should().Equal((Monday, 50), (Monday.AddDays(7), 40));
        weeks[0].Close.Should().Be(raw[4].Close);
    }

    [Fact]
    public void Splits_gelten_fuer_die_ganze_Kerze()
    {
        Candle[] raw = [new(Monday, 400, 410, 390, 402, 10), new(Monday.AddDays(1), 402, 408, 398, 400, 10), new(Monday.AddDays(2), 101, 103, 99, 102, 40)];

        StockCloses.Unsplit(raw).Should().Equal(new Candle(Monday, 100, 102.5, 97.5, 100.5, 40), new Candle(Monday.AddDays(1), 100.5, 102, 99.5, 100, 40), raw[2]);
    }

    [Fact]
    public void Ein_unerklaerter_Sprung_schneidet_alles_davor_ab()
    {
        Candle[] raw = [new(Monday, 2380, 2390, 2370, 2380, 1), new(Monday.AddDays(1), 192, 194, 190, 193, 1), new(Monday.AddDays(2), 193, 195, 192, 194, 1)];
        StockCloses.Unsplit(raw).Should().Equal(raw[1..]);
    }

    [Fact]
    public async Task Gold_steht_in_Euro_je_Unze_und_Muster_bleiben_dieselben()
    {
        var (service, _, _) = Setup(At("2025-06-02T00:00Z"));
        var gold = AssetCatalog.Find("gold")!;
        var usd = (await service.GetAsync(ChartValue.Of(gold)!, "4h", null, default)).View!;
        var eur = (await Setup(At("2025-06-02T00:00Z")).Service.GetAsync(ChartValue.Of(gold)!, "4h", 1.25m, default)).View!;

        (usd.Unit, eur.Unit, eur.Per, eur.Sessions).Should().Be(("usd", "eur", "Unze", true));
        eur.Price.Should().BeApproximately(usd.Price / 1.25, 1e-9);
        eur.Patterns.Select(p => (p.Id, p.Start, p.State)).Should().Equal(usd.Patterns.Select(p => (p.Id, p.Start, p.State)));
        var index = (await service.GetAsync(ChartValue.Of(AssetCatalog.Find("us")!)!, "4h", 1.25m, default)).View!;
        (index.Unit, index.Per).Should().Be(("points", null));
    }

    [Fact]
    public async Task Fehlende_Zeitebenen_nennen_wie_viele_Kerzen_es_gibt()
    {
        var (service, _, _) = Setup(At("2026-03-02T00:00Z"));
        var chart = await service.GetAsync(ChartValue.Of(AssetCatalog.Find("us")!)!, "1w", null, default);

        chart.View.Should().BeNull();
        chart.Gap.Should().Be(ChartGap.TooFew);
        chart.Candles.Should().BeInRange(35, 45);
        chart.Needed.Should().Be(ChartAnalysis.MinCandles);
        var all = await service.SummaryAsync(ChartValue.Of(AssetCatalog.Find("us")!)!, null, default);
        all.Frames.Select(f => f.Timeframe).Should().Equal("1h", "4h", "1d");
        all.Missing.Select(m => m.Timeframe).Should().Equal("1w");
    }

    [Fact]
    public async Task Alle_Zeitebenen_teilen_sich_zwei_Abrufe_und_danach_kommt_nur_das_Neue()
    {
        var (service, source, clock) = Setup(At("2025-06-02T00:00Z"));
        var value = ChartValue.Of(AssetCatalog.Find("gold")!)!;
        await service.SummaryAsync(value, null, default);
        await service.GetAsync(value, "1h", null, default);
        source.Calls.Should().HaveCount(2).And.OnlyContain(c => c.Contract == "XAU");

        clock.Value = clock.Value.AddMinutes(5);
        await service.GetAsync(value, "1h", null, default);
        // Ist schon ein Stand da, wartet der Dienst nur kurz und lädt sonst dahinter weiter.
        for (var i = 0; i < 500 && source.Calls.Count < 3; i++) await Task.Delay(10);
        source.Calls.Should().HaveCount(3);
        source.Calls[^1].From.Should().BeAfter(clock.Value.AddHours(-3));
    }

    [Fact]
    public async Task Bei_Ausfall_gilt_der_letzte_Stand_sonst_ein_Fehler()
    {
        var (service, source, clock) = Setup(At("2025-06-02T00:00Z"));
        var value = ChartValue.Of(AssetCatalog.Find("gold")!)!;
        var before = (await service.GetAsync(value, "1h", null, default)).View!;
        (source.Down, clock.Value) = (true, clock.Value.AddHours(1));

        (await service.GetAsync(value, "1h", null, default)).View!.LoadedAt.Should().Be(before.LoadedAt);
        await service.Invoking(s => s.GetAsync(ChartValue.Of(AssetCatalog.Find("silver")!)!, "1h", null, default)).Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Hat_die_Boerse_zu_ist_die_letzte_Kerze_fertig()
    {
        var (service, _, clock) = Setup(At("2026-03-02T00:00Z"));
        var value = ChartValue.Of(AssetCatalog.Find("us")!)!;
        clock.Value = At("2026-12-26T15:00Z");
        (await service.GetAsync(value, "1h", null, default)).View!.Running.Should().BeFalse();

        clock.Value = At("2026-12-28T15:20Z");
        // Der Dienst wartet nur kurz auf neue Kerzen und zeigt sonst den alten Stand; unter Last kommen sie erst mit der nächsten Frage.
        var running = false;
        for (var i = 0; i < 50 && !running; i++)
        {
            running = (await service.GetAsync(value, "1h", null, default)).View!.Running;
            if (!running) await Task.Delay(100);
        }

        running.Should().BeTrue();
    }

    [Fact]
    public void Kontrakte_gibt_es_nur_aus_der_geprueften_Zuordnung()
    {
        AssetCatalog.Stocks.Select(ChartValue.Of).OfType<ChartValue>().Should().HaveCount(7);
        AssetCatalog.Commodities.Select(ChartValue.Of).OfType<ChartValue>().Should().HaveCount(7).And.NotContain(v => v.Contract == "CL");
        ChartValue.Of(AssetCatalog.Find("dax")!).Should().BeNull();
    }

    [Theory]
    [InlineData(ChartKind.Stocks)]
    [InlineData(ChartKind.Commodities)]
    [InlineData(ChartKind.Equities)]
    public void Jede_Klasse_hat_ihre_eigene_Rueckrechnung(ChartKind kind)
    {
        var study = ChartStudy.Of(kind);

        study.Coins.Should().NotBeEmpty().And.NotIntersectWith(ChartStudy.Current.Coins);
        study.Rows.Should().NotBeEmpty().And.OnlyContain(r => r.Right <= r.Cases);
        study.Rows.Where(r => r.Cases < 30).Should().OnlyContain(r => r.Verdict == "few");
    }

    [Fact]
    public void Kerzen_mit_Pausen_zaehlen_denselben_Kalenderzeitraum_zusammen()
    {
        // Zehn gleiche Reihen mit Pausen: Ohne längere Zeitblöcke sähe Zufall nach Beleg aus.
        var candles = ChartTests.Noise(3000, 7).Select((c, i) => c with { At = Monday.AddDays(i / 7).AddHours(i % 7) }).ToArray();
        var study = ChartStudy.Run([.. Enumerable.Range(0, 10).Select(i => ($"S{i}", Timeframe.Of("1h")!, (IReadOnlyList<Candle>)candles))]);

        study.Rows.Count(r => r.Verdict is "better" or "worse").Should().BeLessThanOrEqualTo(1);
    }

    private static (AssetChartService Service, Contracts Source, Clock Clock) Setup(DateTimeOffset start)
    {
        var clock = new Clock(At("2026-12-16T15:20Z"));
        var source = new Contracts(clock, start);
        return (new(source, new AssetCandleBook(), new ChartCache(), clock), source, clock);
    }

    private static Candle[] Hours(DateTimeOffset from, int count) => Row(from, TimeSpan.FromHours(1), count);
    private static Candle[] Days(DateTimeOffset from, int count) => Row(from, TimeSpan.FromDays(1), count);
    private static Candle[] Row(DateTimeOffset from, TimeSpan step, int count) => [.. Enumerable.Range(0, count).Select(i => new Candle(from + step * i, 100 + i % 5, 107 + i % 3, 96 - i % 4, 101 + i % 6, 10))];
    private static DateTimeOffset At(string at) => DateTimeOffset.Parse(at, CultureInfo.InvariantCulture);
}
