namespace KryptoSteuer.Application.Privacy;

/// <summary>Womit eine Art von Angaben zu tun hat; die Oberfläche fasst danach zusammen.</summary>
public enum DataGroup { Accounts, Files, Bookings, Bank, Tax, Finance, Wealth, Access, Ai, Posts, Log }

/// <param name="Count">Einträge in der Datenbank.</param>
/// <param name="Encrypted">Der persönliche Inhalt liegt zusätzlich verschlüsselt in der Datenbank.</param>
public sealed record StoredGroup(DataGroup Group, int Count, bool Encrypted);

/// <summary>Ein hinterlegter Zugang eines Kontos, ohne den Schlüssel selbst.</summary>
public sealed record StoredAccess(Guid AccountId, string Account, string Provider, DateTimeOffset SinceUtc, DateTimeOffset? LastUsedUtc);

/// <summary>Alles, was die App über den Nutzer gespeichert hat: aufzählen, herausgeben, löschen (Art. 15, 17 und 20 DSGVO).</summary>
public interface IPersonalDataStore
{
    Task<IReadOnlyList<StoredGroup>> CountAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredAccess>> AccessesAsync(CancellationToken cancellationToken);

    /// <summary>Schreibt alle eigenen Angaben entschlüsselt in ein ZIP: je Tabelle eine JSON-Datei, dazu die hochgeladenen Dateien. Schlüssel und Passwörter fehlen.</summary>
    Task ExportAsync(Stream target, CancellationToken cancellationToken);

    /// <summary>
    /// Löscht alle eigenen Angaben. Es bleiben öffentliche Marktdaten und die Zählung der Bankabrufe: Die Grenze der Bank gilt weiter, auch für ein neu angelegtes Konto.
    /// </summary>
    Task EraseAsync(CancellationToken cancellationToken);
}
