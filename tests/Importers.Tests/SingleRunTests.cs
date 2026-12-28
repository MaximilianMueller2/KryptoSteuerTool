using KryptoSteuer.Application;

namespace KryptoSteuer.Importers.Tests;

public class SingleRunTests
{
    [Fact]
    public async Task Laeuft_nur_einmal_zugleich_und_wartet_hoechstens_kurz()
    {
        var (run, gate, calls) = (new SingleRun(), new TaskCompletionSource(), 0);
        Task Work() { Interlocked.Increment(ref calls); return gate.Task; }

        var first = run.Start(Work);
        run.Start(Work).Should().BeSameAs(first);
        (await SingleRun.WithinAsync(first, TimeSpan.FromMilliseconds(20), default)).Should().BeFalse("die Quelle antwortet nicht");
        run.Running.Should().BeTrue();

        gate.SetResult();
        (await SingleRun.WithinAsync(first, TimeSpan.FromSeconds(5), default)).Should().BeTrue();
        run.Running.Should().BeFalse();
        calls.Should().Be(1);
        await run.Start(Work);
        calls.Should().Be(2);
    }

    [Fact]
    public async Task Reicht_Fehler_weiter()
    {
        var failed = new SingleRun().Start(() => throw new TimeoutException("Quelle"));
        await FluentActions.Awaiting(() => SingleRun.WithinAsync(failed, TimeSpan.FromSeconds(5), default)).Should().ThrowAsync<TimeoutException>().WithMessage("Quelle");
    }

    [Fact]
    public async Task Fertig_im_Moment_des_Zeitlimits_gilt_nie_als_Fehler()
    {
        await Parallel.ForEachAsync(Enumerable.Range(0, 3000), async (_, ct) =>
        {
            var work = Task.Delay(TimeSpan.FromMilliseconds(2), ct);
            await FluentActions.Awaiting(() => SingleRun.WithinAsync(work, TimeSpan.FromMilliseconds(2), ct)).Should().NotThrowAsync();
        });
    }
}
