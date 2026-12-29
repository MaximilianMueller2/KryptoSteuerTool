using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Banking;

namespace KryptoSteuer.Importers.Scalable;

/// <param name="NewerCount">Käufe und Verkäufe nach der letzten Buchung in der App.</param>
/// <param name="NewestOn">Tag des jüngsten davon.</param>
public sealed record ScalableStatus(bool Configured, DateTimeOffset? LastSyncAtUtc, DateTimeOffset? StandingAtUtc, string? Error, int NewerCount, DateOnly? NewestOn);

/// <summary>
/// Scalable Capital: Ein Skript auf dem Rechner fragt das offizielle Programm des Brokers und übergibt dessen Antworten. Die Anmeldung bleibt dort, weil sie auch Aufträge erlauben könnte;
/// die App kennt sie nicht und kann deshalb nie selbst abrufen. Übernommen werden Depot, Guthaben und Kurse zur Anzeige. Buchungen kommen weiter aus dem Export.
/// </summary>
public sealed class ScalableSyncService(IExchangeSyncStore store, IImportStore importStore, ISecretProtector secrets, TimeProvider clock) : IExchangeConnector
{
    public const string ProviderKey = "scalable";

    private sealed record State(Dictionary<string, decimal> Balances, List<StandingPaper> Papers, DateTimeOffset AtUtc, DateTimeOffset[] Trades);

    public string Provider => ProviderKey;
    public string DisplayName => "Scalable Capital";

    /// <summary>Von selbst fragt die App nie nach; der Stand kommt vom Skript.</summary>
    public ConnectorTraits Traits { get; } = ConnectorTraits.StandingOnly(TimeSpan.FromDays(36500));

    public Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken) =>
        throw new ExchangeSyncException("Scalable ruft das Skript auf deinem Rechner ab, nicht die App. Starte es dort.");

    /// <summary>Übernimmt einen Stand vom Skript.</summary>
    public async Task<ExchangeSyncResult> AcceptAsync(Guid accountId, ScalableReport report, CancellationToken cancellationToken)
    {
        var credential = await FindOrCreateAsync(accountId, cancellationToken);
        var now = clock.GetUtcNow();
        credential.EncryptedPassphrase = secrets.Protect(JsonSerializer.Serialize(new State(new(report.Coins) { ["EUR"] = report.CashEur }, [.. report.Papers], now, [.. report.Trades])));
        var result = new ExchangeSyncResult(new ImportReport(0, 0, 0, 0, [], []), [], [], [], null);
        (credential.LastSyncAtUtc, credential.LastSyncSummary) = (now, SyncSummary.Succeeded(result));
        await store.SaveCredentialAsync(credential, cancellationToken);
        return result;
    }

    /// <summary>Das Skript kam nicht an die Daten; der letzte Stand bleibt.</summary>
    public async Task<ExchangeSyncResult> RejectAsync(Guid accountId, string problem, CancellationToken cancellationToken)
    {
        var credential = await FindOrCreateAsync(accountId, cancellationToken);
        (credential.LastSyncAtUtc, credential.LastSyncSummary) = (clock.GetUtcNow(), SyncSummary.Failed(problem));
        await store.SaveCredentialAsync(credential, cancellationToken);
        throw new ExchangeSyncException(problem);
    }

    public async Task<ScalableStatus> StatusAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is not { } credential) return new(false, null, null, null, 0, null);
        var state = StateOf(credential);
        var last = await store.LastBookingAsync(accountId, cancellationToken);
        // Der gemeldete Zeitpunkt ist das letzte Ereignis und damit oft erst die Abrechnung, Tage nach dem Kauf.
        var newer = last is { } l && state is not null ? state.Trades.Where(t => t > l.AddDays(BankSyncService.BookingDelayDays)).Select(t => DateOnly.FromDateTime(t.UtcDateTime)).ToArray() : [];
        return new(true, credential.LastSyncAtUtc, state?.AtUtc, SyncSummary.ErrorOf(credential.LastSyncSummary), newer.Length, newer.Length == 0 ? null : newer.Max());
    }

    public async Task<ExchangeStanding> GetStandingAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var state = await RequireAsync(accountId, cancellationToken);
        return new(state.Balances, new Dictionary<string, decimal>()) { Papers = state.Papers };
    }

    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken) => (await RequireAsync(accountId, cancellationToken)).Balances;

    public async Task<DateTimeOffset?> BalancesStoredAtAsync(Guid accountId, CancellationToken cancellationToken) => (await RequireAsync(accountId, cancellationToken)).AtUtc;

    private async Task<State> RequireAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is not { } credential ? throw new ExchangeSyncException("Dieses Konto ist noch nicht verbunden.")
            : StateOf(credential) ?? throw new ExchangeSyncException(SyncSummary.ErrorOf(credential.LastSyncSummary) ?? "Der Stand ist noch nicht geladen.");

    private State? StateOf(ExchangeCredential c) => c.EncryptedPassphrase.Length == 0 ? null : JsonSerializer.Deserialize<State>(secrets.Unprotect(c.EncryptedPassphrase));

    private async Task<ExchangeCredential> FindOrCreateAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is { } known) return known;
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken)) throw new ExchangeSyncException("Das Konto existiert nicht.");
        return new ExchangeCredential { AccountId = accountId, Provider = ProviderKey, CreatedAtUtc = clock.GetUtcNow(), EncryptedApiKey = "", EncryptedSecret = "", EncryptedPassphrase = "" };
    }
}
