namespace KryptoSteuer.Application.Secrets;

/// <summary>Port: Zugangsschlüssel von Diensten außerhalb der Börsen, nur verschlüsselt.</summary>
public interface IServiceKeyStore
{
    Task<IReadOnlySet<string>> NamesAsync(CancellationToken cancellationToken);
    Task<string?> EncryptedAsync(string name, CancellationToken cancellationToken);
    /// <param name="encrypted"><c>null</c> löscht den Schlüssel.</param>
    Task SaveAsync(string name, string? encrypted, DateTimeOffset at, CancellationToken cancellationToken);
}
