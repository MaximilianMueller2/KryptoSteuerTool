using System.Text;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Common;

/// <param name="Bundle">Die Antworten der Börse, wie sie der Importer liest.</param>
/// <param name="Reached">Bis hierhin fehlt nichts; der nächste Abruf beginnt eine Woche davor.</param>
public sealed record FetchedHistory(string Bundle, DateTimeOffset Reached);

/// <summary>
/// Gemeinsamer Ablauf für Börsen, die ihre ganze Historie an einer Stelle nennen: Key prüfen und verschlüsselt speichern, Buchungen abrufen und importieren, Kontostand
/// abgleichen. Der erste Abruf holt alles, weitere beginnen eine Woche vor dem letzten Erfolg. Die Börse selbst nennt nur noch, wie man sie fragt.
/// </summary>
public abstract class KeyConnector(IExchangeSyncStore store, IImportStore importStore, ImportService imports, ISecretProtector secrets, TimeProvider clock) : IKeyConnector
{
    public static readonly TimeSpan Overlap = TimeSpan.FromDays(7);

    public abstract string Provider { get; }
    public abstract string DisplayName { get; }
    public virtual IReadOnlyList<KeyField> Fields => KeyField.KeyAndSecret;

    protected abstract string Source { get; }
    /// <summary>Unter diesem Namen merkt sich die App, bis wohin sie abgerufen hat.</summary>
    protected abstract string Section { get; }
    protected abstract DateTimeOffset HistoryStart { get; }

    protected abstract Task<KeyCheck> CheckAsync(KeyValues key, CancellationToken cancellationToken);
    protected abstract Task<FetchedHistory> FetchAsync(KeyValues key, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);
    protected abstract Task<IReadOnlyDictionary<string, decimal>> FetchBalancesAsync(KeyValues key, CancellationToken cancellationToken);

    /// <summary>Kontostand samt offener Futures; nur nötig, wo die Börse welche nennt.</summary>
    protected virtual async Task<ExchangeStanding> FetchStandingAsync(KeyValues key, CancellationToken cancellationToken) =>
        new(await FetchBalancesAsync(key, cancellationToken), new Dictionary<string, decimal>());

    /// <summary>Bringt die Angaben in die Form, die die Börse erwartet.</summary>
    protected virtual KeyValues Prepare(KeyValues key) => key;

    public async Task<KeyCheck> ConnectAsync(Guid accountId, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken)
    {
        var key = Prepare(KeyValues.Of(Fields, values));
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken))
            throw new ExchangeSyncException("Das Konto existiert nicht.");

        KeyCheck check;
        try
        {
            check = await CheckAsync(key, cancellationToken);
        }
        catch (ExchangeApiException ex)
        {
            throw new ExchangeSyncException($"{DisplayName} hat den Key abgelehnt: {key.Hide(ex.Message)}");
        }

        var credential = await store.GetCredentialAsync(accountId, Provider, cancellationToken) ?? new ExchangeCredential
        {
            AccountId = accountId, Provider = Provider, CreatedAtUtc = clock.GetUtcNow(), EncryptedApiKey = "", EncryptedSecret = "", EncryptedPassphrase = "",
        };
        credential.EncryptedApiKey = secrets.Protect(key.ApiKey);
        credential.EncryptedSecret = secrets.Protect(key.Secret);
        credential.EncryptedPassphrase = key.Passphrase.Length == 0 ? "" : secrets.Protect(key.Passphrase);
        credential.AccountType = check.AccountType;
        credential.PermissionWarnings = check.Warnings.Count == 0 ? null : string.Join("\n", check.Warnings);
        await store.SaveCredentialAsync(credential, cancellationToken);
        if (check.Identifier is { Length: > 0 } identifier) await store.SetAccountIdentifierIfEmptyAsync(accountId, identifier, cancellationToken);
        return check;
    }

    public async Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await RequireAsync(accountId, cancellationToken);
        var key = KeyOf(credential);
        var to = clock.GetUtcNow();
        var states = await store.GetSyncStatesAsync(accountId, cancellationToken);
        var from = states.TryGetValue(Section, out var last) ? last - Overlap : HistoryStart;

        FetchedHistory fetched;
        try
        {
            fetched = await FetchAsync(key, from, to, cancellationToken);
        }
        catch (ExchangeApiException ex)
        {
            await RecordAsync(credential, to, SyncSummary.Failed(key.Hide(ex.Message)), cancellationToken);
            throw new ExchangeSyncException($"{DisplayName}-Abruf fehlgeschlagen: {key.Hide(ex.Message)}");
        }

        var committed = await imports.SyncAsync(
            new ImportInput($"{Provider}-sync-{to:yyyyMMddTHHmmss}.json", Encoding.UTF8.GetBytes(fetched.Bundle)), accountId, Source, cancellationToken);
        await store.SetSyncStatesAsync(accountId, new Dictionary<string, DateTimeOffset> { [Section] = fetched.Reached }, cancellationToken);

        IReadOnlyList<BalanceMismatch> mismatches = [];
        string? skipped = null;
        try
        {
            // Fehlen noch Buchungen, wäre jeder Unterschied zum Kontostand falscher Alarm.
            if (fetched.Reached < to) skipped = $"{DisplayName} hat noch nicht alle Buchungen geliefert. Der nächste Abruf macht dort weiter, danach folgt der Abgleich mit dem Kontostand.";
            else
            {
                mismatches = BalanceReconciler.Compare(await FetchBalancesAsync(key, cancellationToken), await store.GetHoldingsAsync(accountId, cancellationToken));
                await store.ApplyBalanceMismatchesAsync(accountId, DisplayName, mismatches, to, cancellationToken);
            }
        }
        catch (ExchangeApiException ex)
        {
            skipped = $"Saldo-Abgleich übersprungen: {key.Hide(ex.Message)}";
        }

        var result = new ExchangeSyncResult(committed.Report, [], [], mismatches, skipped);
        await RecordAsync(credential, to, SyncSummary.Succeeded(result), cancellationToken);
        return result;
    }

    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await GetStandingAsync(accountId, cancellationToken)).Balances;

    public async Task<ExchangeStanding> GetStandingAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var key = KeyOf(await RequireAsync(accountId, cancellationToken));
        try
        {
            return await FetchStandingAsync(key, cancellationToken);
        }
        catch (ExchangeApiException ex)
        {
            throw new ExchangeSyncException($"{DisplayName}-Zugriff fehlgeschlagen: {key.Hide(ex.Message)}");
        }
    }

    private async Task<ExchangeCredential> RequireAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.GetCredentialAsync(accountId, Provider, cancellationToken)
            ?? throw new ExchangeSyncException($"Für dieses Konto ist kein {DisplayName}-Key hinterlegt.");

    private KeyValues KeyOf(ExchangeCredential c) =>
        new(secrets.Unprotect(c.EncryptedApiKey), secrets.Unprotect(c.EncryptedSecret), c.EncryptedPassphrase.Length == 0 ? "" : secrets.Unprotect(c.EncryptedPassphrase));

    private async Task RecordAsync(ExchangeCredential credential, DateTimeOffset at, string summary, CancellationToken cancellationToken)
    {
        credential.LastSyncAtUtc = at;
        credential.LastSyncSummary = summary;
        await store.SaveCredentialAsync(credential, cancellationToken);
    }
}
