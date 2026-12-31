using KryptoSteuer.Application.Imports;

namespace KryptoSteuer.Application.Exchanges;

/// <summary>
/// Anbindung einer Börse über ihre API: Buchungen abrufen und den aktuellen Kontostand lesen. Jede angebundene Börse wird beim Start,
/// täglich und beim Öffnen der App automatisch abgerufen. Neue Börse: diese Schnittstelle umsetzen (mit Key: <see cref="IKeyConnector"/>) und registrieren (docs/04-importe.md).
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

    /// <summary>Kontostand samt Gewinn oder Verlust noch offener Futures, den die Börse erst beim Schließen bucht.</summary>
    async Task<ExchangeStanding> GetStandingAsync(Guid accountId, CancellationToken cancellationToken) =>
        new(await GetBalancesAsync(accountId, cancellationToken), new Dictionary<string, decimal>());

    /// <summary>Was dieser Anbieter liefert und wie oft er gefragt werden darf.</summary>
    ConnectorTraits Traits => ConnectorTraits.Exchange;

    /// <summary>Von wann der Kontostand ist, wenn er vom letzten Abruf stammt; <c>null</c>, wenn die Börse ihn bei jeder Nachfrage frisch nennt.</summary>
    Task<DateTimeOffset?> BalancesStoredAtAsync(Guid accountId, CancellationToken cancellationToken) => Task.FromResult<DateTimeOffset?>(null);

    /// <summary>Vorher darf die App diesen Anbieter für das Konto nicht fragen; <c>null</c>, wenn nichts dagegen spricht.</summary>
    Task<DateTimeOffset?> RestsUntilAsync(Guid accountId, CancellationToken cancellationToken) => Task.FromResult<DateTimeOffset?>(null);
}

/// <summary>Was ein Anbieter liefert. Hub und Oberfläche fragen danach, nie nach dem Namen des Anbieters.</summary>
/// <param name="Bookings">Er liefert Buchungen; sonst nur einen Stand.</param>
/// <param name="Live">Er nennt den Kontostand bei jeder Nachfrage frisch. Sonst kommt der Stand mit dem Abruf, liegt verschlüsselt beim Zugang und löst keinen weiteren Abruf aus.</param>
/// <param name="Every">So oft darf die App von selbst abrufen; Banken erlauben nur wenige Abrufe am Tag.</param>
/// <param name="OnlyCash">Der Stand nennt nur das Geld auf dem Verrechnungskonto, nicht Coins und Wertpapiere daneben.</param>
public sealed record ConnectorTraits(bool Bookings, bool Live, TimeSpan Every, bool OnlyCash = false)
{
    public static readonly ConnectorTraits Exchange = new(Bookings: true, Live: true, TimeSpan.FromMinutes(15));

    public static ConnectorTraits StandingOnly(TimeSpan every, bool onlyCash = false) => new(Bookings: false, Live: false, every, onlyCash);
}

/// <param name="Balances">Gebuchtes Guthaben je Coin, einschließlich der Sicherheiten offener Futures. Ändert sich nur mit einer Buchung.</param>
/// <param name="OpenResults">Gewinn oder Verlust offener Futures je Coin; ändert sich mit jedem Kurs.</param>
public sealed record ExchangeStanding(IReadOnlyDictionary<string, decimal> Balances, IReadOnlyDictionary<string, decimal> OpenResults)
{
    /// <summary>Wertpapiere im Depot; <c>null</c>, wenn der Anbieter keine nennt. Eine leere Liste heißt: Das Depot ist leer.</summary>
    public IReadOnlyList<StandingPaper>? Papers { get; init; }

    /// <summary>Coins (Großbuchstaben), für die der Stand verbindlich ist; alle anderen kommen weiter aus den Buchungen. <c>null</c>: Er nennt alles, was auf dem Konto liegt.</summary>
    public IReadOnlySet<string>? Covers { get; init; }

    /// <summary>Offene Futures; <c>null</c>, wenn der Anbieter keine nennt oder sie gerade nicht lesbar sind. Eine leere Liste heißt: Nichts ist offen.</summary>
    public IReadOnlyList<FuturesPosition>? Positions { get; init; }
}

/// <summary>Eine offene Futures-Position, wie die Börse sie nennt.</summary>
/// <param name="Market">Handelspaar, z. B. BTCUSDT.</param>
/// <param name="Coin">Coin, in dem Sicherheit und Ergebnis zählen.</param>
/// <param name="Margin">Hinterlegte Sicherheit; sie gehört weiter zum Guthaben, ist aber nicht frei.</param>
/// <param name="Result">Gewinn oder Verlust bis jetzt, noch nicht gebucht.</param>
public sealed record FuturesPosition(string Market, bool Long, string Coin, decimal? Size, decimal? Margin, decimal? Leverage, decimal? EntryPrice, decimal? MarkPrice, decimal? Result);

/// <summary>Ein Wertpapier im Depot, wie der Anbieter es nennt.</summary>
/// <param name="EurPrice">Kurs je Stück; <c>null</c>, wenn er fehlt oder nicht in Euro ist.</param>
/// <param name="CostPrice">Durchschnittlicher Kaufpreis je Stück laut Anbieter, nur zur Anzeige.</param>
public sealed record StandingPaper(string Isin, string Name, decimal Quantity, decimal? EurPrice = null, DateTimeOffset? PricedAtUtc = null, decimal? CostPrice = null, bool Bond = false);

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
