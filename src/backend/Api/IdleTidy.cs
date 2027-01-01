using System.Runtime;

namespace KryptoSteuer.Api;

/// <summary>
/// Gibt nach Gebrauch Arbeitsspeicher zurück. Berichte und große Auswertungen brauchen kurz ein Mehrfaches dessen, was bleibt, und die Laufzeitumgebung behält den Rest für später (gemessen rund 200 MB).
/// Kehrt Ruhe ein, räumt die App einmal auf. Solange jemand arbeitet, geschieht nichts.
/// </summary>
public sealed class IdleTidy(TimeProvider clock) : BackgroundService
{
    private const long Mb = 1024 * 1024;
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(1);

    /// <summary>Weniger neuer Speicher je Minute heißt Ruhe; laufende Kurse auf einer offenen Seite brauchen nur wenige Megabyte.</summary>
    private const long Quiet = 40 * Mb;

    /// <summary>Erst ab so viel Zuwachs lohnt es sich. Gemessen wird ab dem letzten Aufräumen: Was danach noch belegt ist, wird gebraucht, und die App versucht es nicht jede Minute vergeblich.</summary>
    private const long Worth = 100 * Mb;

    private static long _after;

    /// <param name="lastMinute">In der letzten Minute angeforderter Speicher.</param>
    /// <param name="held">Was die App jetzt vom Betriebssystem hat.</param>
    /// <param name="after">Was sie nach dem letzten Aufräumen hatte.</param>
    public static bool IsDue(long lastMinute, long held, long after) => lastMinute < Quiet && held - after >= Worth;

    public static void Tidy()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        Volatile.Write(ref _after, GC.GetGCMemoryInfo().TotalCommittedBytes);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var last = GC.GetTotalAllocatedBytes();
        using var timer = new PeriodicTimer(Every, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = GC.GetTotalAllocatedBytes();
            if (IsDue(now - last, GC.GetGCMemoryInfo().TotalCommittedBytes, Volatile.Read(ref _after))) Tidy();
            last = now;
        }
    }
}
