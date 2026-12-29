using System.Text;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Bitget;

/// <summary>Erzeugt einen Bitget-Client für Zugangsdaten (in Infrastructure über <c>IHttpClientFactory</c>).</summary>
public interface IBitgetClientFactory
{
    IBitgetClient Create(BitgetCredentials credentials);
}

/// <summary>
/// Zugangsdaten verwalten und synchronisieren. Ablauf je Sync: Rechte prüfen, seit dem letzten Erfolg abrufen (mit Überlappung),
/// das Rohdaten-Bündel durch das Import-Framework schicken und festschreiben, Sync-Zustand je Endpunkt nachziehen,
/// dann Salden mit dem berechneten Bestand abgleichen (Abweichungen in die Review-Queue).
/// </summary>
public sealed class BitgetSyncService(
    IExchangeSyncStore store,
    IImportStore importStore,
    ImportService imports,
    ISecretProtector secrets,
    IBitgetClientFactory clients,
    TimeProvider clock) : IKeyConnector
{
    public const string ProviderKey = "bitget";

    public string Provider => ProviderKey;
    public string DisplayName => "Bitget";
    public IReadOnlyList<KeyField> Fields { get; } = [.. KeyField.KeyAndSecret, new(KeyField.PassphraseName, "Passphrase")];

    /// <summary>Beim inkrementellen Sync wird so weit vor dem letzten Erfolg neu begonnen (ausstehende Ein-/Auszahlungen, späte Buchungen).</summary>
    public static readonly TimeSpan Overlap = TimeSpan.FromDays(7);

    /// <summary>Prüft den Key (Kontotyp, Rechte) und speichert ihn verschlüsselt. Ungültige Keys werden nicht gespeichert.</summary>
    public async Task<KeyCheck> ConnectAsync(Guid accountId, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken)
    {
        var key = KeyValues.Of(Fields, values);
        var credentials = new BitgetCredentials(key.ApiKey, key.Secret, key.Passphrase);
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken))
            throw new ExchangeSyncException("Das Konto existiert nicht.");

        BitgetProbeResult probe;
        try
        {
            probe = await new BitgetFetcher(clients.Create(credentials), clock).ProbeAsync(cancellationToken);
        }
        catch (BitgetApiException ex)
        {
            throw new ExchangeSyncException($"Bitget hat den Key abgelehnt: {key.Hide(ex.Message)}");
        }

        var accountType = probe.AccountType == BitgetAccountType.Unified ? BitgetBundle.UnifiedAccount : BitgetBundle.ClassicAccount;
        var existing = await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken);
        var credential = existing ?? new ExchangeCredential
        {
            AccountId = accountId, Provider = ProviderKey, CreatedAtUtc = clock.GetUtcNow(),
            EncryptedApiKey = "", EncryptedSecret = "", EncryptedPassphrase = "",
        };
        credential.EncryptedApiKey = secrets.Protect(credentials.ApiKey);
        credential.EncryptedSecret = secrets.Protect(credentials.Secret);
        credential.EncryptedPassphrase = secrets.Protect(credentials.Passphrase);
        credential.AccountType = accountType;
        credential.PermissionWarnings = probe.Warnings.Count == 0 ? null : string.Join("\n", probe.Warnings);
        await store.SaveCredentialAsync(credential, cancellationToken);
        await StoreUserIdAsync(accountId, probe, cancellationToken);

        return new KeyCheck(accountType, probe.Warnings);
    }

    public async Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await RequireCredentialAsync(accountId, cancellationToken);
        var key = KeyOf(credential);
        var client = CreateClient(key);
        var fetcher = new BitgetFetcher(client, clock);

        var to = clock.GetUtcNow();
        BitgetProbeResult probe;
        try
        {
            probe = await fetcher.ProbeAsync(cancellationToken);
        }
        catch (BitgetApiException ex)
        {
            await RecordAsync(credential, to, SyncSummary.Failed(key.Hide(ex.Message)), cancellationToken);
            throw new ExchangeSyncException($"Bitget-Zugriff fehlgeschlagen: {key.Hide(ex.Message)}");
        }

        await StoreUserIdAsync(accountId, probe, cancellationToken);

        var states = await store.GetSyncStatesAsync(accountId, cancellationToken);
        var expected = BitgetFetcher.ExpectedSections(probe.AccountType);
        // Fehlt für einen Endpunkt der Zeitpunkt (z. B. weil er zuvor ausgefallen ist), beginnt der Abruf wieder bei 90 Tagen.
        var from = expected.All(states.ContainsKey)
            ? states.Where(kv => expected.Contains(kv.Key)).Min(kv => kv.Value) - Overlap
            : to.AddDays(-BitgetWindows.MaxHistoryDays);

        BitgetFetchResult fetched;
        try
        {
            fetched = await fetcher.FetchAsync(from, to, cancellationToken, probe);
        }
        catch (BitgetApiException ex)
        {
            await RecordAsync(credential, to, SyncSummary.Failed(key.Hide(ex.Message)), cancellationToken);
            throw new ExchangeSyncException($"Bitget-Abruf fehlgeschlagen: {key.Hide(ex.Message)}");
        }

        var committed = await imports.SyncAsync(
            new ImportInput($"bitget-sync-{to:yyyyMMddTHHmmss}.json", Encoding.UTF8.GetBytes(fetched.BundleJson)),
            accountId, BitgetApiImporter.SourceName, cancellationToken);

        // Zeitpunkt nur für Endpunkte nachziehen, die vollständig abgerufen wurden.
        var newStates = fetched.SucceededSections.ToDictionary(kind => kind, _ => to);
        await store.SetSyncStatesAsync(accountId, newStates, cancellationToken);

        var (mismatches, skipped) = await ReconcileAsync(client, probe.AccountType, accountId, to, cancellationToken);

        credential.AccountType = probe.AccountType == BitgetAccountType.Unified ? BitgetBundle.UnifiedAccount : BitgetBundle.ClassicAccount;
        credential.PermissionWarnings = probe.Warnings.Count == 0 ? null : string.Join("\n", probe.Warnings);
        var result = new ExchangeSyncResult(committed.Report, [.. fetched.FailedSections.Select(key.Hide)], probe.Warnings, mismatches, skipped is null ? null : key.Hide(skipped));
        await RecordAsync(credential, to, SyncSummary.Succeeded(result), cancellationToken);
        return result;
    }

    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await GetStandingAsync(accountId, cancellationToken)).Balances;

    public async Task<ExchangeStanding> GetStandingAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var key = KeyOf(await RequireCredentialAsync(accountId, cancellationToken));
        var client = CreateClient(key);
        try
        {
            var probe = await new BitgetFetcher(client, clock).ProbeAsync(cancellationToken);
            return await BitgetBalances.FetchAsync(client, probe.AccountType, cancellationToken);
        }
        catch (BitgetApiException ex)
        {
            throw new ExchangeSyncException($"Bitget-Zugriff fehlgeschlagen: {key.Hide(ex.Message)}");
        }
    }

    private async Task<ExchangeCredential> RequireCredentialAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken)
            ?? throw new ExchangeSyncException("Für dieses Konto ist kein Bitget-Key hinterlegt.");

    private KeyValues KeyOf(ExchangeCredential c) => new(secrets.Unprotect(c.EncryptedApiKey), secrets.Unprotect(c.EncryptedSecret), secrets.Unprotect(c.EncryptedPassphrase));

    private IBitgetClient CreateClient(KeyValues key) => clients.Create(new BitgetCredentials(key.ApiKey, key.Secret, key.Passphrase));

    private async Task<(IReadOnlyList<BalanceMismatch> Mismatches, string? Skipped)> ReconcileAsync(
        IBitgetClient client, BitgetAccountType type, Guid accountId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, decimal> exchange;
        try
        {
            exchange = (await BitgetBalances.FetchAsync(client, type, cancellationToken)).Balances;
        }
        catch (BitgetApiException ex)
        {
            // Ohne vollständige Salden kein Abgleich, damit fehlende Wallets keine falschen Abweichungen erzeugen.
            return ([], $"Saldo-Abgleich übersprungen: {ex.Message}");
        }

        var holdings = await store.GetHoldingsAsync(accountId, cancellationToken);
        var mismatches = BalanceReconciler.Compare(exchange, holdings);
        await store.ApplyBalanceMismatchesAsync(accountId, DisplayName, mismatches, now, cancellationToken);
        return (mismatches, null);
    }

    /// <summary>Die Bitget-UID ist die Kontokennung fürs Finanzamt; eine vorhandene Angabe des Nutzers bleibt.</summary>
    private Task StoreUserIdAsync(Guid accountId, BitgetProbeResult probe, CancellationToken cancellationToken) =>
        probe.UserId is null
            ? Task.CompletedTask
            : store.SetAccountIdentifierIfEmptyAsync(accountId, $"UID {probe.UserId}", cancellationToken);

    private async Task RecordAsync(ExchangeCredential credential, DateTimeOffset at, string summary, CancellationToken cancellationToken)
    {
        credential.LastSyncAtUtc = at;
        credential.LastSyncSummary = summary;
        await store.SaveCredentialAsync(credential, cancellationToken);
    }
}
