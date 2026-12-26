using KryptoSteuer.Application.Imports;

namespace KryptoSteuer.Application.Exchanges;

/// <summary>
/// Anbindung einer Börse über ihre API: Buchungen abrufen und den aktuellen Kontostand lesen. Jede angebundene Börse wird beim Start,
/// täglich und beim Öffnen der App automatisch abgerufen. Neue Börse: diese Schnittstelle umsetzen und registrieren (docs/04-importe.md).
/// </summary>
public interface IExchangeConnector
{
    /// <summary>Schlüssel der Zugangsdaten, z. B. "bitget".</summary>
    string Provider { get; }

    /// <summary>Anzeigename, z. B. "Bitget".</summary>
    string DisplayName { get; }

    /// <summary>Ruft neue Buchungen ab, importiert sie und gleicht den Bestand ab.</summary>
    Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Aktueller Kontostand je Coin direkt von der Börse (nur gelesen, nicht gespeichert).</summary>
    Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed record ExchangeSyncResult(
    ImportReport Import,
    IReadOnlyList<string> FailedSections,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<BalanceMismatch> BalanceMismatches,
    string? BalanceCheckSkipped);

/// <summary>Verständliche Meldung für die Oberfläche; enthält nie Zugangsdaten.</summary>
public sealed class ExchangeSyncException(string message) : Exception(message);

/// <summary>Zusammenfassung eines Abrufs in <c>ExchangeCredential.LastSyncSummary</c>.</summary>
public static class SyncSummary
{
    private const string FailedPrefix = "Fehlgeschlagen: ";

    public static string Failed(string reason) => FailedPrefix + reason;

    public static string Succeeded(ExchangeSyncResult r) =>
        $"{r.Import.New} neue Buchungen, {r.Import.Duplicates} Duplikate, {r.Import.Errors.Count} Fehler, " +
        $"{r.FailedSections.Count} Endpunkte ausgefallen, {r.BalanceMismatches.Count} Saldo-Abweichungen";

    /// <summary>Grund des Fehlers, wenn der letzte Abruf gescheitert ist; sonst <c>null</c>.</summary>
    public static string? ErrorOf(string? summary) =>
        summary?.StartsWith(FailedPrefix, StringComparison.Ordinal) == true ? summary[FailedPrefix.Length..] : null;
}
