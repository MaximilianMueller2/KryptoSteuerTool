using System.Data.Common;
using KryptoSteuer.Application.Assets;
using KryptoSteuer.Application.Bitcoin;
using KryptoSteuer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Testcontainers.PostgreSql;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Reihen bleiben im Speicher, solange sie sich nicht ändern; Gespeichertes ist sofort sichtbar.</summary>
public sealed class SeriesCacheTests : IAsyncLifetime
{
    private sealed class Counter : DbCommandInterceptor
    {
        public int Reads;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Reads);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly SeriesCache _cache = new();
    private readonly Counter _counter = new();
    private static readonly DateOnly Day = new(2026, 12, 1);

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = Db();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).AddInterceptors(_counter).Options);

    private async Task<T> With<T>(Func<IMarketSeriesStore, Task<T>> work)
    {
        await using var db = Db();
        return await work(new EfMarketSeriesStore(db, _cache));
    }

    private Task Save(string series, params SeriesPoint[] points) => With(async s => { await s.SaveAsync(series, points, default); return 0; });
    private Task<IReadOnlyList<SeriesPoint>> Load(string series) => With(s => s.LoadAsync(series, default));

    [Fact]
    public async Task Viele_Reihen_kommen_mit_einer_Abfrage_und_danach_aus_dem_Speicher()
    {
        await Save("a", new(Day.AddDays(1), 2), new(Day, 1));
        await Save("b", new SeriesPoint(Day, 0.123456789012m));
        _counter.Reads = 0;

        await With(async s => { await s.PreloadAsync(["a", "b", "fehlt", "a"], default); return 0; });
        _counter.Reads.Should().Be(1);
        (await With(s => s.LastDaysAsync(["b", "a", "fehlt", "a"], default))).Should().Equal(new Dictionary<string, DateOnly> { ["a"] = Day.AddDays(1), ["b"] = Day });
        _counter.Reads = 1;
        (await Load("a")).Should().Equal(new SeriesPoint(Day, 1), new SeriesPoint(Day.AddDays(1), 2));
        (await Load("b")).Should().Equal(new SeriesPoint(Day, 0.123456789012m));
        (await Load("fehlt")).Should().BeEmpty();
        (await With(s => s.LastDayAsync("a", default))).Should().Be(Day.AddDays(1));
        (await With(s => s.LastDayAsync("fehlt", default))).Should().BeNull();
        await With(async s => { await s.PreloadAsync(["a", "b"], default); return 0; });
        _counter.Reads.Should().Be(1);
    }

    [Fact]
    public async Task Gespeichertes_ist_sofort_sichtbar()
    {
        (await Load("a")).Should().BeEmpty();
        await Save("a", new SeriesPoint(Day, 1));
        (await Load("a")).Should().Equal(new SeriesPoint(Day, 1));
        await Save("a", new(Day, 5), new(Day.AddDays(1), 6));
        (await Load("a")).Should().Equal(new SeriesPoint(Day, 5), new SeriesPoint(Day.AddDays(1), 6));
    }

    [Fact]
    public async Task Eine_Rechnung_gilt_bis_sich_eine_gelesene_Reihe_wirklich_aendert()
    {
        await Save("a", new SeriesPoint(Day, 1));
        await Save("b", new SeriesPoint(Day, 1));
        var (all, onlyB) = await With(async s =>
        {
            await s.LoadAsync("a", default);
            await s.LoadAsync("b", default);
            await s.LoadAsync("fehlt", default);
            return (s.Unchanged(), s.Unchanged(["b"]));
        });

        (await With(s => s.SaveAsync("a", [new(Day, 1)], default))).Should().BeFalse("das war schon gespeichert");
        await Save("c", new SeriesPoint(Day, 1));
        (all(), onlyB()).Should().Be((true, true), "nichts Gelesenes hat sich geändert");

        (await With(s => s.SaveAsync("a", [new(Day, 2)], default))).Should().BeTrue();
        (all(), onlyB()).Should().Be((false, true));
        await Save("b", new SeriesPoint(Day.AddDays(1), 1));
        onlyB().Should().BeFalse();
    }

    [Fact]
    public async Task Aendert_sich_eine_Reihe_waehrend_der_Rechnung_gilt_sie_nicht()
    {
        await Save("a", new SeriesPoint(Day, 1));
        var current = await With(async s =>
        {
            await s.LoadAsync("a", default);
            await Save("a", new SeriesPoint(Day, 2));
            await s.LoadAsync("a", default); // Noch einmal gelesen: Der erste, alte Stand steckt trotzdem in der Rechnung.
            return s.Unchanged();
        });
        current().Should().BeFalse();
    }

    [Fact]
    public async Task Auch_eine_Reihe_die_erst_spaeter_kommt_beendet_die_Rechnung()
    {
        var current = await With(async s =>
        {
            await s.LoadAsync("spaeter", default);
            return s.Unchanged();
        });
        current().Should().BeTrue();
        await Save("spaeter", new SeriesPoint(Day, 1));
        current().Should().BeFalse();
    }

    [Fact]
    public void Eine_langsame_Abfrage_ueberschreibt_nichts_Neueres()
    {
        var before = _cache.Version("a");
        _cache.Drop("a"); // Inzwischen wurde gespeichert.
        _cache.Keep("a", [new(Day, 1)], before);
        _cache.Of("a").Should().BeNull();
        _cache.Keep("a", [new(Day, 2)], _cache.Version("a"));
        _cache.Of("a").Should().Equal(new SeriesPoint(Day, 2));
    }

    [Fact]
    public async Task Fonds_kommen_mit_einer_Abfrage_und_ein_neuer_Stand_gilt_sofort()
    {
        var cache = new FundReportCache();
        async Task<IReadOnlyList<FundReport>> Reports(params string[] funds)
        {
            await using var db = Db();
            return await new EfFundReportStore(db, cache).LoadAsync(funds, default);
        }

        async Task Keep(string fund, DateOnly day)
        {
            await using var db = Db();
            await new EfFundReportStore(db, cache).SaveAsync(new(fund, day, [new("MSTR", "Muster", "Energy", "United States", 5.5m, null)]), default);
        }

        await Keep("a", Day);
        await Keep("b", Day);
        _counter.Reads = 0;
        (await Reports("b", "fehlt", "a")).Select(r => r.Fund).Should().Equal("b", "a");
        (await Reports("a", "fehlt")).Single().Holdings.Should().Equal(new FundHolding("MSTR", "Muster", "Energy", "United States", 5.5m, null));
        _counter.Reads.Should().Be(1);

        await Keep("a", Day.AddDays(1));
        (await Reports("a")).Single().Day.Should().Be(Day.AddDays(1));
        await Keep("fehlt", Day);
        (await Reports("fehlt")).Should().ContainSingle();
    }
}
