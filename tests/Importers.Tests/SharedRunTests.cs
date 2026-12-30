using KryptoSteuer.Application;

namespace KryptoSteuer.Importers.Tests;

public class SharedRunTests
{
    [Fact]
    public async Task Gleichzeitige_teilen_sich_eine_Rechnung_und_Fertiges_wird_nicht_behalten()
    {
        var (shared, open, runs) = (new SharedRun<int>(), new TaskCompletionSource(), 0);
        async Task<int> Work()
        {
            var mine = Interlocked.Increment(ref runs);
            await open.Task;
            return mine;
        }

        var (first, second) = (shared.Get(Work), shared.Get(Work));
        open.SetResult();
        (await first, await second, runs).Should().Be((1, 1, 1));
        (await shared.Get(Work)).Should().Be(2);
    }

    [Fact]
    public async Task Nach_dem_Speichern_beginnt_eine_neue_Rechnung()
    {
        var (shared, open) = (new SharedRun<string>(), new TaskCompletionSource());
        var before = shared.Get(async () => { await open.Task; return "vorher"; });
        shared.Changed();
        var after = shared.Get(async () => { await open.Task; return "nachher"; });
        var joined = shared.Get(() => Task.FromResult("nie"));
        open.SetResult();
        (await before, await after, await joined).Should().Be(("vorher", "nachher", "nachher"));
    }

    [Fact]
    public async Task Ein_Fehler_gilt_nur_fuer_die_die_gerade_warten()
    {
        var shared = new SharedRun<int>();
        await FluentActions.Awaiting(() => shared.Get(() => throw new InvalidOperationException("kaputt"))).Should().ThrowAsync<InvalidOperationException>();
        (await shared.Get(() => Task.FromResult(3))).Should().Be(3);
    }
}
