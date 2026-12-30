namespace KryptoSteuer.Application;

/// <summary>
/// Gleichzeitige Anfragen teilen sich eine laufende Rechnung, statt jede für sich zu beginnen. Fertiges wird nicht behalten: Die nächste Anfrage rechnet neu, und Entschlüsseltes bleibt nicht im Speicher.
/// </summary>
public sealed class SharedRun<T>
{
    private readonly Lock _lock = new();
    private Task<T>? _running;

    /// <param name="work">Muss für sich stehen (eigener Datenbankkontext, kein Abbruch durch eine einzelne Anfrage), denn andere warten womöglich mit.</param>
    public Task<T> Get(Func<Task<T>> work)
    {
        lock (_lock)
        {
            if (_running is { IsCompleted: false }) return _running;
            var run = Task.Run(work);
            _running = run;
            _ = run.ContinueWith(Forget, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return run;
        }
    }

    /// <summary>Etwas wurde gespeichert: Wer ab jetzt fragt, bekommt keine Rechnung mehr, die davor begann.</summary>
    public void Changed()
    {
        lock (_lock) _running = null;
    }

    private void Forget(Task<T> run)
    {
        lock (_lock) if (_running == run) _running = null;
    }
}
