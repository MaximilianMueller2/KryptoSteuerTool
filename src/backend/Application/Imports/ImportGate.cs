namespace KryptoSteuer.Application.Imports;

/// <summary>
/// Es schreibt immer nur ein Import: Zwei gleichzeitige könnten dieselbe Buchung oder denselben Coin doppelt anlegen. Abrufen dürfen die Börsen gleichzeitig,
/// nur das Festschreiben wartet hier.
/// </summary>
public sealed class ImportGate
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<T> RunAsync<T>(Func<Task<T>> write, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await write();
        }
        finally
        {
            _gate.Release();
        }
    }
}
