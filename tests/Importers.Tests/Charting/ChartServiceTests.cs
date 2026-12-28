using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Importers.Tests.Charting;

public class ChartServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 30, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Value { get; set; } = Now;
        public override DateTimeOffset GetUtcNow() => Value;
    }

    /// <summary>Gleichmäßige Wellen mit leichtem Anstieg; die letzte Kerze läuft noch.</summary>
    private sealed class Waves : ICandleSource
    {
        public int Calls { get; private set; }
        public bool Down { get; set; }
        public TaskCompletionSource? Slow { get; set; }

        public async Task<IReadOnlyList<Candle>> GetAsync(string symbol, Timeframe timeframe, DateTimeOffset from, CancellationToken cancellationToken)
        {
            Calls++;
            if (Slow is { } sign) await sign.Task;
            if (Down) throw new HttpRequestException("offline");
            var count = (int)((Now - from) / timeframe.Length) + 1;
            double Price(int i) => 100 * Math.Exp(0.001 * i + 0.06 * Math.Sin(i / 6d));
            return [.. Enumerable.Range(0, count).Select(i => new Candle(from + timeframe.Length * i, Price(i), Price(i + 1) * 1.004, Price(i) * 0.996, Price(i + 1), 10))];
        }
    }

    private readonly Waves _source = new();
    private readonly Clock _clock = new();
    private readonly ChartCache _cache = new();
    private ChartService Service => new(_source, _cache, _clock);

    [Fact]
    public async Task Die_laufende_Kerze_wird_gezeigt_aber_nicht_ausgewertet()
    {
        var view = (await Service.GetAsync("btc", "1h", default))!;

        view.Symbol.Should().Be("BTC");
        view.Candles.Close.Should().HaveCount(ChartService.Shown);
        var last = ChartService.Shown - 2;
        view.Swings.Should().NotBeEmpty().And.OnlyContain(s => s.Index <= last);
        view.Signals.Should().OnlyContain(s => s.At <= last);
        view.Patterns.Should().OnlyContain(p => p.Known <= last && (p.Entry == null || p.Entry <= last));
        view.Trend.State.Should().Be(TrendState.Up);
        view.Trend.BreakAt.Should().BeLessThan(view.Price);
        // Kurse kommen in Dollar zurück, nicht logarithmisch.
        view.Swings.Should().OnlyContain(s => s.Price > 50);
    }

    /// <summary>Der Abruf läuft im Hintergrund weiter; auf einem ausgelasteten Rechner dauert er länger, als eine Seite wartet.</summary>
    private async Task UntilLoaded(DateTimeOffset at)
    {
        for (var i = 0; i < 200 && (await Service.GetAsync("BTC", "1d", default))!.LoadedAt != at; i++) await Task.Delay(50);
        (await Service.GetAsync("BTC", "1d", default))!.LoadedAt.Should().Be(at);
    }

    [Fact]
    public async Task Kurz_hintereinander_wird_nur_einmal_geladen()
    {
        await Service.GetAsync("BTC", "1d", default);
        await Service.GetAsync("BTC", "1d", default);
        _source.Calls.Should().Be(1);

        _clock.Value = Now.AddMinutes(1);
        await Service.GetAsync("BTC", "1d", default);
        await UntilLoaded(Now.AddMinutes(1));
        _source.Calls.Should().Be(2);
    }

    [Fact]
    public async Task Eine_langsame_Boerse_haelt_den_vorigen_Stand_nicht_auf()
    {
        var first = await Service.GetAsync("BTC", "1d", default);
        (_source.Slow, _clock.Value) = (new(), Now.AddMinutes(1));
        (await Service.GetAsync("BTC", "1d", default)).Should().BeSameAs(first);

        _source.Slow.SetResult();
        await UntilLoaded(Now.AddMinutes(1));
        _source.Calls.Should().Be(2);
    }

    [Fact]
    public async Task Ohne_jeden_Stand_meldet_sie_nach_kurzer_Zeit_eine_Stoerung_und_laedt_weiter()
    {
        _source.Slow = new();
        await FluentActions.Awaiting(() => Service.GetAsync("BTC", "1d", default)).Should().ThrowAsync<HttpRequestException>();

        _source.Slow.SetResult();
        await Task.Delay(300);
        (await Service.GetAsync("BTC", "1d", default)).Should().NotBeNull();
        _source.Calls.Should().Be(1, "der erste Abruf lief weiter");
    }

    [Fact]
    public async Task Bei_Ausfall_gilt_der_letzte_Stand_mit_seinem_Zeitpunkt()
    {
        await Service.GetAsync("BTC", "4h", default);
        (_source.Down, _clock.Value) = (true, Now.AddHours(1));

        (await Service.GetAsync("BTC", "4h", default))!.LoadedAt.Should().Be(Now);
        await Service.Invoking(s => s.GetAsync("ETH", "4h", default)).Should().ThrowAsync<HttpRequestException>();
    }

    [Theory]
    [InlineData("XYZ", "1h")]
    [InlineData("BTC", "5m")]
    [InlineData("BTC&symbol=ETH", "1h")]
    public async Task Unbekannte_Angaben_gehen_nicht_an_die_Boerse(string symbol, string timeframe)
    {
        (await Service.GetAsync(symbol, timeframe, default)).Should().BeNull();
        _source.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Kurzfassung_nennt_jede_Zeitebene_und_nur_was_gerade_gilt()
    {
        var all = await Service.SummaryAsync("BTC", default);

        all.Select(s => s.Timeframe).Should().Equal("1h", "4h", "1d", "1w");
        all.Should().OnlyContain(s => s.Patterns.All(p => p.State == PatternState.Forming || p.State == PatternState.Active));
        all.Should().OnlyContain(s => (s.Support ?? 0) < s.Price && (s.Resistance ?? double.MaxValue) > s.Price);
    }

    [Fact]
    public void Mitgelieferte_Studie_ist_lesbar_und_vollstaendig()
    {
        var study = ChartStudy.Current;

        study.Coins.Should().HaveCount(10).And.BeSubsetOf(ChartService.Coins.Select(c => c.Symbol));
        study.Rows.Select(r => r.Timeframe).Distinct().Should().Equal(Timeframe.All.Select(t => t.Id));
        study.Rows.Should().OnlyContain(r => r.Right <= r.Cases && r.Usual >= 0 && r.Usual <= 1);
        study.Zones.Should().HaveCount(8);
        study.Of("4h", PatternId.DoubleBottom, true)!.Cases.Should().BeGreaterThan(100);
    }

    [Theory]
    [InlineData(29, 9, true, "few")]
    [InlineData(200, 1.9, true, "chance")]
    [InlineData(200, 2.4, true, "hint")]
    [InlineData(200, 3.1, true, "better")]
    [InlineData(200, 5, false, "chance")]
    [InlineData(200, -3.1, true, "worse")]
    [InlineData(200, -2.4, true, "chance")]
    public void Urteil_verlangt_Faelle_Abstand_und_Bestaendigkeit(int cases, double score, bool steady, string verdict) =>
        new StudyRow("1d", PatternId.DoubleTop, false, cases, 1, 0.5, 0, score, steady, 0, null).Verdict.Should().Be(verdict);

    [Fact]
    public void Zehn_gleich_laufende_Coins_machen_Zufall_nicht_sicher()
    {
        // Ohne Bündelung nach Zeitraum wüchse der Abstand zum Zufall hier auf das 3,2-Fache.
        var rows = Enumerable.Range(1, 4).SelectMany(seed =>
        {
            var candles = ChartTests.Noise(6000, seed);
            return ChartStudy.Run([.. Enumerable.Range(0, 10).Select(i => ($"C{i}", Timeframe.Of("1h")!, (IReadOnlyList<Candle>)candles))]).Rows;
        }).Where(r => r.Cases >= 30).ToArray();

        rows.Should().HaveCountGreaterThan(100);
        rows.Count(r => r.Verdict is "better" or "worse").Should().BeLessThanOrEqualTo(2);
    }
}
