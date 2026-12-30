using System.Text;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Importers.Bybit;

/// <summary>
/// Bybit-Zugang verwalten und abrufen. Der erste Abruf holt die letzten zwei Jahre, weitere beginnen eine Woche vor dem letzten Erfolg.
/// Ob der Key zu bybit.eu oder bybit.com gehört, findet die App selbst heraus.
/// </summary>
public sealed class BybitSyncService(
    IExchangeSyncStore store, IImportStore importStore, ImportService imports, ISecretProtector secrets, IBybitClientFactory clients, TimeProvider clock)
    : IKeyConnector
{
    public const string ProviderKey = "bybit";
    private const string Main = "bybit", Funding = "bybit-funding", Convert = "bybit-convert";
    public static readonly TimeSpan Overlap = TimeSpan.FromDays(7);

    public string Provider => ProviderKey;
    public string DisplayName => "Bybit";

    /// <summary>Prüft den Key auf beiden Plattformen und speichert ihn verschlüsselt. Abgelehnte Keys werden nicht gespeichert.</summary>
    public async Task<KeyCheck> ConnectAsync(Guid accountId, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken)
    {
        var key = KeyValues.Of(KeyField.KeyAndSecret, values);
        var credentials = new BybitCredentials(key.ApiKey, key.Secret);
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken))
            throw new ExchangeSyncException("Das Konto existiert nicht.");

        var (site, info) = await FindSiteAsync(credentials, cancellationToken);
        var credential = await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) ?? new ExchangeCredential
        {
            AccountId = accountId, Provider = ProviderKey, CreatedAtUtc = clock.GetUtcNow(), EncryptedApiKey = "", EncryptedSecret = "",
            // Bybit kennt keine Passphrase.
            EncryptedPassphrase = "",
        };
        credential.EncryptedApiKey = secrets.Protect(credentials.ApiKey);
        credential.EncryptedSecret = secrets.Protect(credentials.Secret);
        credential.AccountType = site.Name;
        await RememberAsync(credential, info, cancellationToken);
        return new(site.Name, info.Warnings);
    }

    private async Task<(BybitSite, BybitKeyInfo)> FindSiteAsync(BybitCredentials credentials, CancellationToken cancellationToken)
    {
        BybitApiException? blocked = null;
        foreach (var site in new[] { BybitSite.Eu, BybitSite.Global })
        {
            try
            {
                return (site, await new BybitFetcher(clients.Create(credentials, site)).CheckKeyAsync(clock.GetUtcNow(), cancellationToken));
            }
            catch (BybitApiException ex) when (ex.UnknownKey)
            {
                if (ex.Code == "403") blocked = ex;
            }
            catch (BybitApiException ex)
            {
                // Der Key ist hier bekannt, aber etwas anderes stimmt nicht; die andere Plattform hilft dann nicht weiter.
                throw new ExchangeSyncException($"{site.Name} hat den Key abgelehnt: {Hide(credentials, ex.Message)}");
            }
        }

        throw new ExchangeSyncException(blocked is null
            ? "Weder bybit.eu noch bybit.com kennt diesen Key. Prüfe, ob du ihn vollständig kopiert hast und ob er noch gültig ist."
            : $"Der Key ließ sich nicht prüfen. {blocked.Message}");
    }

    public async Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await RequireCredentialAsync(accountId, cancellationToken);
        var credentials = CredentialsOf(credential);
        var fetcher = new BybitFetcher(clients.Create(credentials, BybitSite.Of(credential.AccountType)));
        var to = clock.GetUtcNow();
        var states = await store.GetSyncStatesAsync(accountId, cancellationToken);
        // Fiel ein Bereich zuletzt aus, holt der nächste erfolgreiche Abruf auch dessen ältere Zeilen nach.
        var full = to - BybitFetcher.MaxHistory;
        DateTimeOffset Since(params string[] sections) => sections.All(states.ContainsKey) ? Max(full, sections.Min(s => states[s]) - Overlap) : full;

        BybitKeyInfo info;
        BybitFetchResult fetched;
        string bundle;
        try
        {
            info = await fetcher.CheckKeyAsync(to, cancellationToken);
            var from = Since(Main);
            fetched = await fetcher.FetchAsync(from, to, cancellationToken);
            var needed = Since([Main, .. fetched.Funding is null ? [] : new[] { Funding }, .. fetched.Converts is null ? [] : new[] { Convert }]);
            if (needed < from) fetched = await fetcher.FetchAsync(from = needed, to, cancellationToken);
            bundle = BybitBundle.Build(from, to, fetched, BybitSite.Of(credential.AccountType));
        }
        catch (Exception ex) when (ex is BybitApiException or FormatException)
        {
            var reason = Hide(credentials, ex.Message);
            await RecordAsync(credential, to, SyncSummary.Failed(reason), cancellationToken);
            throw new ExchangeSyncException($"Bybit-Abruf fehlgeschlagen: {reason}");
        }

        await RememberAsync(credential, info, cancellationToken);
        var committed = await imports.SyncAsync(
            new ImportInput($"bybit-sync-{to:yyyyMMddTHHmmss}.json", Encoding.UTF8.GetBytes(bundle)), accountId, BybitApiImporter.SourceName, cancellationToken);

        var done = new Dictionary<string, DateTimeOffset> { [Main] = to };
        var failed = new List<string>();
        if (fetched.Funding is null) failed.Add(BybitFetcher.FundingSection); else done[Funding] = to;
        if (fetched.Converts is null) failed.Add(BybitFetcher.ConvertSection); else done[Convert] = to;
        await store.SetSyncStatesAsync(accountId, done, cancellationToken);

        IReadOnlyList<BalanceMismatch> mismatches = [];
        string? skipped = null;
        try
        {
            mismatches = BalanceReconciler.Compare((await fetcher.StandingAsync(cancellationToken)).Balances, await store.GetHoldingsAsync(accountId, cancellationToken));
            await store.ApplyBalanceMismatchesAsync(accountId, DisplayName, mismatches, to, cancellationToken);
        }
        catch (BybitApiException ex)
        {
            skipped = $"Saldo-Abgleich übersprungen: {Hide(credentials, ex.Message)}";
        }

        var result = new ExchangeSyncResult(committed.Report, failed, info.Warnings, mismatches, skipped);
        await RecordAsync(credential, to, SyncSummary.Succeeded(result), cancellationToken);
        return result;
    }

    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await GetStandingAsync(accountId, cancellationToken)).Balances;

    public async Task<ExchangeStanding> GetStandingAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await RequireCredentialAsync(accountId, cancellationToken);
        var credentials = CredentialsOf(credential);
        try
        {
            return await new BybitFetcher(clients.Create(credentials, BybitSite.Of(credential.AccountType))).StandingAsync(cancellationToken);
        }
        catch (BybitApiException ex)
        {
            throw new ExchangeSyncException($"Bybit-Zugriff fehlgeschlagen: {Hide(credentials, ex.Message)}");
        }
    }

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

    private async Task<ExchangeCredential> RequireCredentialAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken)
            ?? throw new ExchangeSyncException("Für dieses Konto ist kein Bybit-Key hinterlegt.");

    private BybitCredentials CredentialsOf(ExchangeCredential c) => new(secrets.Unprotect(c.EncryptedApiKey), secrets.Unprotect(c.EncryptedSecret));

    private static string Hide(BybitCredentials c, string message) => new KeyValues(c.ApiKey, c.Secret).Hide(message);

    /// <summary>Hinweise zum Key speichern; die UID wird Kontokennung, wenn noch keine eingetragen ist.</summary>
    private async Task RememberAsync(ExchangeCredential credential, BybitKeyInfo info, CancellationToken cancellationToken)
    {
        credential.PermissionWarnings = info.Warnings.Count == 0 ? null : string.Join("\n", info.Warnings);
        await store.SaveCredentialAsync(credential, cancellationToken);
        if (info.UserId is not null) await store.SetAccountIdentifierIfEmptyAsync(credential.AccountId, $"UID {info.UserId}", cancellationToken);
    }

    private async Task RecordAsync(ExchangeCredential credential, DateTimeOffset at, string summary, CancellationToken cancellationToken)
    {
        credential.LastSyncAtUtc = at;
        credential.LastSyncSummary = summary;
        await store.SaveCredentialAsync(credential, cancellationToken);
    }
}
