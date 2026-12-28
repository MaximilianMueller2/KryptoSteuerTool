namespace KryptoSteuer.Application;

/// <summary>Hintergrundarbeit, die nur einmal zugleich läuft. Wer sie anstößt, wartet höchstens kurz und zeigt sonst den bisherigen Stand.</summary>
public sealed class SingleRun
{
    private readonly Lock _lock = new();
    private Task _running = Task.CompletedTask;

    public bool Running
    {
        get { lock (_lock) return !_running.IsCompleted; }
    }

    /// <summary>Startet die Arbeit; läuft sie schon, gibt es dieselbe Aufgabe zurück.</summary>
    public Task Start(Func<Task> work)
    {
        lock (_lock)
        {
            if (_running.IsCompleted) _running = Task.Run(work);
            return _running;
        }
    }

    /// <summary>Wartet höchstens <paramref name="patience"/>; <c>false</c>, wenn die Arbeit dann noch läuft. Einen Fehler der Arbeit reicht es weiter.</summary>
    public static async Task<bool> WithinAsync(Task work, TimeSpan patience, CancellationToken cancellationToken)
    {
        // Kein WaitAsync mit Zeitlimit: Wird die Arbeit genau dabei fertig, sähe dessen Abbruch wie ein Fehler der Arbeit aus.
        await Task.WhenAny(work, Task.Delay(patience, cancellationToken));
        if (work.IsCompleted)
        {
            await work;
            return true;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return false;
    }
}
