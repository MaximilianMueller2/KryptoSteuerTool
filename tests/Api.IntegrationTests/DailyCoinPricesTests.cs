using KryptoSteuer.Api.Wealth;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Application.Prices;
using Microsoft.Extensions.Logging.Abstractions;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Frühere Tageskurse für den Verlauf: Reihenfolge der Börsen, Umrechnung, Speicher und Störungen (ohne Netzwerk).</summary>
public class DailyCoinPricesTests
{
    private static readonly DateOnly Yesterday = new(2026, 12, 25);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Store : IMarketSeriesStore
    {
        public Dictionary<string, SortedDictionary<DateOnly, decimal>> Series { get; } = [];
        public Task<IReadOnlyList<SeriesPoint>> LoadAsync(string series, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SeriesPoint>>(Series.GetValueOrDefault(series)?.Select(p => new SeriesPoint(p.Key, p.Value)).ToList() ?? []);
        public Task<DateOnly?> LastDayAsync(string series, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> SaveAsync(string series, IReadOnlyList<SeriesPoint> points, CancellationToken cancellationToken)
        {
            if (!Series.TryGetValue(series, out var s)) Series[series] = s = [];
            foreach (var p in points) s[p.Day] = p.Value;
            return Task.FromResult(true);
        }
    }

    private sealed class Market(string platform, string quote, Dictionary<string, (DateOnly Listed, decimal Price)> coins) : IMarketPriceSource
    {
        public bool Down { get; set; }
        public List<string> Asked { get; } = [];
        public string Platform => platform;
        public string DailyQuote => quote;
        public Task<MarketPrice?> FindAsync(string symbol, DateTimeOffset at, bool nearest, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<DailyClose>> DailyAsync(string symbol, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            lock (Asked) Asked.Add($"{symbol} {from:dd.MM.}-{to:dd.MM.}");
            if (Down) throw new HttpRequestException("gestört");
            var days = new List<DailyClose>();
            if (coins.TryGetValue(symbol, out var c))
                for (var d = from > c.Listed ? from : c.Listed; d <= to; d = d.AddDays(1)) days.Add(new DailyClose(d, c.Price));
            return Task.FromResult<IReadOnlyList<DailyClose>>(days);
        }
    }

    private readonly Clock _clock = new();
    private readonly Store _store = new();
    private readonly DailyPriceState _state = new();
    private readonly Market _bitvavo = new("Bitvavo", "EUR", new() { ["BTC"] = (Yesterday.AddDays(-2), 100m), ["S"] = (DateOnly.MinValue, 7m) });
    private readonly Market _binance = new("Binance", "USDT", new() { ["EUR"] = (DateOnly.MinValue, 1.25m), ["BTC"] = (DateOnly.MinValue, 130m), ["S"] = (DateOnly.MinValue, 1m) });

    private Task<DailyCoinPrices.Result> Get(string platform, params (string Symbol, int Days)[] needs) =>
        new DailyCoinPrices([_bitvavo, _binance], _store, _state, _clock, NullLogger<DailyCoinPrices>.Instance)
            .GetAsync(needs.ToDictionary(n => n.Symbol, n => (Yesterday.AddDays(-n.Days), Yesterday.AddDays(1))), [platform], CancellationToken.None);

    [Fact]
    public async Task Eine_weitere_Boerse_ergaenzt_die_Zeit_davor_und_USDT_wird_umgerechnet()
    {
        var prices = await Get("Trade Republic", ("BTC", 4));

        prices.Failed.Should().BeFalse();
        Enumerable.Range(0, 5).Select(i => prices.Of("BTC", Yesterday.AddDays(-i))).Should().Equal(100m, 100m, 100m, 104m, 104m);
        prices.Of("USDT", Yesterday).Should().Be(0.8m);
        prices.Of("BTC", Yesterday.AddDays(1)).Should().BeNull("der laufende Tag hat noch keinen Schlusskurs");
        _binance.Asked.Should().Equal("EUR 21.12.-25.12.", "BTC 21.12.-22.12.");
    }

    [Fact]
    public async Task Die_eigene_Boerse_geht_vor_weil_Kuerzel_mehrdeutig_sind() => (await Get("Binance", ("S", 1))).Of("S", Yesterday).Should().Be(0.8m);

    [Fact]
    public async Task Gefragt_wird_nur_nach_fehlenden_Tagen()
    {
        await Get("Bitvavo", ("BTC", 1), ("NIX", 1));
        _bitvavo.Asked.Clear();
        await Get("Bitvavo", ("BTC", 1), ("NIX", 1));
        _bitvavo.Asked.Should().BeEmpty("auch unbekannte Coins werden nicht jedes Mal gesucht");

        _clock.Now += TimeSpan.FromDays(1);
        await Get("Bitvavo", ("BTC", 1));
        _bitvavo.Asked.Should().Equal("BTC 26.12.-26.12.");
    }

    [Fact]
    public async Task Eine_Stoerung_wird_gemeldet_und_bald_erneut_versucht()
    {
        _binance.Down = _bitvavo.Down = true;
        (await Get("Bitvavo", ("BTC", 1))).Should().BeEquivalentTo(new { Failed = true });
        _binance.Down = _bitvavo.Down = false;
        _clock.Now += TimeSpan.FromMinutes(6);
        var prices = await Get("Bitvavo", ("BTC", 1));
        (prices.Failed, prices.Of("BTC", Yesterday)).Should().Be((false, 100m));
    }
}
