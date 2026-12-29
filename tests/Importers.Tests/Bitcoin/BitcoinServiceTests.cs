using KryptoSteuer.Application.Bitcoin;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace KryptoSteuer.Importers.Tests.Bitcoin;

public class BitcoinServiceTests
{
    /// <summary>Quelle und Speicher in einem: Der Abruf endet genau dann, wenn die Seite schon zu lesen begonnen hat.</summary>
    private sealed class Late : IMarketSeriesSource, IMarketSeriesStore, IBitcoinTicker, IOpenInterestSource
    {
        private readonly TaskCompletionSource _reading = new();
        public Func<bool> Running { get; set; } = () => false;

        public string Series => MarketSeries.FedBalance;
        public string Provider => "Test";
        public string Website => "https://a.example/";
        public TimeSpan MaxAge => TimeSpan.FromHours(1);

        public async Task<IReadOnlyList<SeriesPoint>> FetchAsync(DateOnly? lastKnown, CancellationToken cancellationToken)
        {
            await _reading.Task.WaitAsync(cancellationToken);
            return [new(new(2026, 1, 1), 1)];
        }

        public async Task<IReadOnlyList<SeriesPoint>> LoadAsync(string series, CancellationToken cancellationToken)
        {
            _reading.TrySetResult();
            while (Running()) await Task.Delay(5, cancellationToken);
            return [];
        }

        public Task<DateOnly?> LastDayAsync(string series, CancellationToken cancellationToken) => Task.FromResult<DateOnly?>(null);
        public Task<bool> SaveAsync(string series, IReadOnlyList<SeriesPoint> points, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<BitcoinPrice> GetAsync(CancellationToken cancellationToken) => Task.FromResult(new BitcoinPrice(1, null, null, DateTimeOffset.UnixEpoch));
        Task<IReadOnlyList<OpenInterestHour>> IOpenInterestSource.GetAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Endet_der_Abruf_waehrend_die_Seite_rechnet_gilt_ihr_Stand_nicht_als_fertig()
    {
        var late = new Late();
        var services = new ServiceCollection();
        services.AddScoped(sp => new BitcoinService([late], late, late, late, sp.GetRequiredService<BitcoinRefreshState>(), sp.GetRequiredService<BitcoinRefresher>(), TimeProvider.System, NullLogger<BitcoinService>.Instance));
        services.AddSingleton<BitcoinRefreshState>();
        services.AddSingleton(sp => new BitcoinRefresher(sp.GetRequiredService<IServiceScopeFactory>(), NullLogger<BitcoinRefresher>.Instance));
        await using var provider = services.BuildServiceProvider();
        var refresher = provider.GetRequiredService<BitcoinRefresher>();
        late.Running = () => refresher.Running;

        var run = refresher.Start();
        await using var scope = provider.CreateAsyncScope();
        var view = await scope.ServiceProvider.GetRequiredService<BitcoinService>().GetAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

        await run;
        view.Refreshing.Should().BeTrue("die Seite muss den fertigen Stand noch nachholen");
    }
}
