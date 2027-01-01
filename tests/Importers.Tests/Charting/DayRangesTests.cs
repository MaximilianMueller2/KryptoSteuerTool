using KryptoSteuer.Application.Charting;

namespace KryptoSteuer.Importers.Tests.Charting;

public class DayRangesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 30, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Value { get; set; } = Now;
        public override DateTimeOffset GetUtcNow() => Value;
    }

    private sealed class Days : ICandleSource
    {
        public List<DateTimeOffset> Asked { get; } = [];
        public List<Candle> Known { get; } = [];
        public bool Down { get; set; }

        public Task<IReadOnlyList<Candle>> GetAsync(string symbol, Timeframe timeframe, DateTimeOffset from, CancellationToken cancellationToken)
        {
            Asked.Add(from);
            if (Down) throw new HttpRequestException("offline");
            return Task.FromResult<IReadOnlyList<Candle>>([.. Known.Where(c => c.At >= from)]);
        }
    }

    private readonly Days _source = new();
    private readonly Clock _clock = new();
    private readonly DayRangeCache _cache = new();
    private DayRanges Service => new(_source, _cache, _clock);
    private static Candle Of(int day, double high, double low, double close) => new(new(2026, 12, day, 0, 0, 0, TimeSpan.Zero), close, high, low, close, 1);

    [Fact]
    public void Nennt_Ausschlaege_im_Verhaeltnis_zum_Schluss_und_laesst_Luecken_offen()
    {
        var view = DayRanges.View([Of(1, 110, 80, 100), Of(3, 210, 190, 200)])!;

        view.Start.Should().Be(new DateOnly(2026, 12, 1));
        view.High.Should().Equal(1.1, null, 1.05);
        view.Low.Should().Equal(0.8, null, 0.95);
    }

    /// <summary>Auf Neues wartet der Dienst nur kurz und zeigt sonst den bisherigen Stand. Auf einem ausgelasteten Rechner braucht es deshalb einen zweiten Blick.</summary>
    private async Task<DayRangeView> SettledAsync(int days)
    {
        for (var i = 0; ; i++)
        {
            var view = (await Service.GetAsync("BTC", default))!;
            if (view.High.Count == days || i == 100) return view;
            await Task.Delay(50);
        }
    }

    [Fact]
    public async Task Laedt_die_Geschichte_einmal_und_danach_nur_Neues()
    {
        _source.Known.AddRange([Of(24, 11, 9, 10), Of(25, 11, 9, 10)]);
        (await Service.GetAsync("btc", default))!.High.Should().HaveCount(2);
        await Service.GetAsync("BTC", default);
        _source.Asked.Should().HaveCount(1, "innerhalb von zehn Minuten gilt der bekannte Stand");

        _source.Known[1] = Of(25, 12, 9, 10);
        _source.Known.Add(Of(26, 13, 9, 10));
        _clock.Value = Now.AddMinutes(11);
        (await SettledAsync(3)).High.Should().Equal(1.1, 1.2, 1.3);
        _source.Asked[^1].Should().Be(new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Bei_einer_Stoerung_gilt_der_letzte_Stand()
    {
        _source.Known.Add(Of(25, 11, 9, 10));
        await Service.GetAsync("BTC", default);
        _source.Down = true;
        _clock.Value = Now.AddHours(1);

        (await Service.GetAsync("BTC", default))!.High.Should().HaveCount(1);
        await FluentActions.Awaiting(() => Service.GetAsync("ETH", default)).Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Unbekannte_und_nicht_gehandelte_Coins_haben_keine_Ausschlaege()
    {
        (await Service.GetAsync("GIBTSNICHT", default)).Should().BeNull();
        (await Service.GetAsync("BTC", default)).Should().BeNull();
    }
}
