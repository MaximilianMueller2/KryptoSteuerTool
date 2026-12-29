using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Scalable;
using KryptoSteuer.Importers.Tests.Bitget;
using Microsoft.Extensions.Time.Testing;

namespace KryptoSteuer.Importers.Tests.Scalable;

public class ScalableSyncServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly InMemoryImportStore _imports = new();
    private readonly InMemoryExchangeSyncStore _store;
    private readonly ScalableSyncService _service;

    public ScalableSyncServiceTests()
    {
        _store = new(_imports);
        _service = new(_store, _imports, new FakeSecretProtector(), _clock);
    }

    private static DateTimeOffset Day(int day) => new(2026, 12, day, 9, 0, 0, TimeSpan.Zero);

    private static ScalableReport Report(params int[] trades) =>
        new(50m, [new("IE0000000001", "Welt-ETF", 2m, 100m, Day(29))], new Dictionary<string, decimal>(), [], [.. trades.Select(Day)]);

    [Fact]
    public async Task Kaeufe_nach_dem_letzten_Export_werden_gezaehlt_aber_nicht_importiert()
    {
        _imports.Transactions.Add(new Transaction { Type = TransactionType.Deposit, TimestampUtc = Day(18), AccountId = _imports.AccountId, Source = "test", Legs = [] });
        await _service.AcceptAsync(_imports.AccountId, Report(18, 20, 28), default);

        var status = await _service.StatusAsync(_imports.AccountId, default);
        (status.NewerCount, status.NewestOn).Should().Be((1, new DateOnly(2026, 12, 28)), "der 20.12. kann noch die Abrechnung vom 18.12. sein");
        _imports.Transactions.Should().ContainSingle();
        (await _service.GetStandingAsync(_imports.AccountId, default)).Papers.Should().ContainSingle();
    }

    [Fact]
    public async Task Stoerung_behaelt_den_letzten_Stand_und_die_App_ruft_nie_selbst_ab()
    {
        await _service.AcceptAsync(_imports.AccountId, Report(), default);
        var accepted = _clock.GetUtcNow();
        _clock.Advance(TimeSpan.FromHours(3));

        await FluentActions.Awaiting(() => _service.RejectAsync(_imports.AccountId, "weg", default)).Should().ThrowAsync<ExchangeSyncException>().WithMessage("weg");
        await FluentActions.Awaiting(() => _service.SyncAsync(_imports.AccountId, default)).Should().ThrowAsync<ExchangeSyncException>();
        await FluentActions.Awaiting(() => _service.AcceptAsync(Guid.NewGuid(), Report(), default)).Should().ThrowAsync<ExchangeSyncException>();

        (await _service.StatusAsync(_imports.AccountId, default)).Should().BeEquivalentTo(new { Error = "weg", StandingAtUtc = accepted, LastSyncAtUtc = _clock.GetUtcNow() });
        (await _service.GetBalancesAsync(_imports.AccountId, default))["EUR"].Should().Be(50m);
    }
}
