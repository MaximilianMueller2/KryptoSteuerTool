using System.Globalization;
using System.Text;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bitget;

namespace KryptoSteuer.Importers.Bitvavo;

/// <summary>
/// Bitvavo-Zugang verwalten und abrufen. Der erste Abruf holt die gesamte Historie, weitere beginnen eine Woche vor dem letzten Erfolg.
/// </summary>
public sealed class BitvavoSyncService(
    IExchangeSyncStore store, IImportStore importStore, ImportService imports, ISecretProtector secrets, IBitvavoClientFactory clients, TimeProvider clock)
    : IExchangeConnector
{
    public const string ProviderKey = "bitvavo";
    public const string HistorySection = "account-history";
    public const int PageSize = 100;
    /// <summary>Schutz vor einer Endlosschleife; reicht für 200.000 Buchungen.</summary>
    private const int MaxPages = 2000;
    public static readonly TimeSpan Overlap = TimeSpan.FromDays(7);

    public string Provider => ProviderKey;
    public string DisplayName => "Bitvavo";

    /// <summary>Prüft den Key mit einem lesenden Aufruf und speichert ihn verschlüsselt. Abgelehnte Keys werden nicht gespeichert.</summary>
    public async Task SaveCredentialsAsync(Guid accountId, BitvavoCredentials credentials, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(credentials.ApiKey) || string.IsNullOrWhiteSpace(credentials.Secret))
            throw new ExchangeSyncException("API-Key und Secret sind Pflicht.");
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken))
            throw new ExchangeSyncException("Das Konto existiert nicht.");

        try
        {
            var client = clients.Create(credentials);
            await client.GetAsync("/balance", [], cancellationToken);
            await client.GetAsync("/account/history", [new("page", "1"), new("maxItems", "1")], cancellationToken);
        }
        catch (BitvavoApiException ex)
        {
            throw new ExchangeSyncException($"Bitvavo hat den Key abgelehnt: {ex.Message}");
        }

        var credential = await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) ?? new ExchangeCredential
        {
            AccountId = accountId, Provider = ProviderKey, CreatedAtUtc = clock.GetUtcNow(), EncryptedApiKey = "", EncryptedSecret = "",
            // Bitvavo kennt keine Passphrase.
            EncryptedPassphrase = "",
        };
        credential.EncryptedApiKey = secrets.Protect(credentials.ApiKey);
        credential.EncryptedSecret = secrets.Protect(credentials.Secret);
        await store.SaveCredentialAsync(credential, cancellationToken);
    }

    public async Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await RequireCredentialAsync(accountId, cancellationToken);
        var client = CreateClient(credential);
        var to = clock.GetUtcNow();
        var states = await store.GetSyncStatesAsync(accountId, cancellationToken);
        var from = states.TryGetValue(HistorySection, out var last) ? last - Overlap : BitvavoApiImporter.HistoryStart;

        List<JsonElement> items;
        try
        {
            items = await FetchHistoryAsync(client, from, to, cancellationToken);
        }
        catch (BitvavoApiException ex)
        {
            await RecordAsync(credential, to, SyncSummary.Failed(ex.Message), cancellationToken);
            throw new ExchangeSyncException($"Bitvavo-Abruf fehlgeschlagen: {ex.Message}");
        }

        var run = await imports.PreviewAsync(
            new ImportInput($"bitvavo-sync-{to:yyyyMMddTHHmmss}.json", Encoding.UTF8.GetBytes(BitvavoApiImporter.BuildBundle(from, to, items))),
            accountId, BitvavoApiImporter.SourceName, cancellationToken);
        var committed = await imports.CommitAsync(run.Id, cancellationToken);
        await store.SetSyncStatesAsync(accountId, new Dictionary<string, DateTimeOffset> { [HistorySection] = to }, cancellationToken);

        IReadOnlyList<BalanceMismatch> mismatches = [];
        string? skipped = null;
        try
        {
            mismatches = BalanceReconciler.Compare(await FetchBalancesAsync(client, cancellationToken), await store.GetHoldingsAsync(accountId, cancellationToken));
            await store.ApplyBalanceMismatchesAsync(accountId, DisplayName, mismatches, to, cancellationToken);
        }
        catch (BitvavoApiException ex)
        {
            skipped = $"Saldo-Abgleich übersprungen: {ex.Message}";
        }

        var result = new ExchangeSyncResult(committed.Report, [], [], mismatches, skipped);
        await RecordAsync(credential, to, SyncSummary.Succeeded(result), cancellationToken);
        return result;
    }

    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken)
    {
        try
        {
            return await FetchBalancesAsync(CreateClient(await RequireCredentialAsync(accountId, cancellationToken)), cancellationToken);
        }
        catch (BitvavoApiException ex)
        {
            throw new ExchangeSyncException($"Bitvavo-Zugriff fehlgeschlagen: {ex.Message}");
        }
    }

    private static async Task<List<JsonElement>> FetchHistoryAsync(IBitvavoClient client, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var items = new List<JsonElement>();
        for (var page = 1; page <= MaxPages; page++)
        {
            var response = await client.GetAsync("/account/history",
            [
                new("fromDate", Ms(from)), new("toDate", Ms(to)),
                new("page", page.ToString(CultureInfo.InvariantCulture)), new("maxItems", PageSize.ToString(CultureInfo.InvariantCulture)),
            ], cancellationToken);
            if (response.ValueKind != JsonValueKind.Object || !response.TryGetProperty("items", out var list) || list.ValueKind != JsonValueKind.Array
                || !response.TryGetProperty("totalPages", out var totalPages) || !totalPages.TryGetInt32(out var pages))
                throw new BitvavoApiException("Antwort", "Der Transaktionsverlauf hat ein unbekanntes Format.");
            items.AddRange(list.EnumerateArray().Select(i => i.Clone()));
            if (page >= pages) return items;
        }

        throw new BitvavoApiException("Antwort", "Der Transaktionsverlauf ist zu lang für einen Abruf. Bitte den CSV-Export hochladen.");
    }

    private static async Task<IReadOnlyDictionary<string, decimal>> FetchBalancesAsync(IBitvavoClient client, CancellationToken cancellationToken)
    {
        var response = await client.GetAsync("/balance", [], cancellationToken);
        if (response.ValueKind != JsonValueKind.Array) throw new BitvavoApiException("Antwort", "Der Kontostand hat ein unbekanntes Format.");
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in response.EnumerateArray())
            totals[b.GetProperty("symbol").GetString()!] = Dec(b, "available") + Dec(b, "inOrder");
        return totals;
    }

    /// <summary>Unlesbare Beträge sind ein Fehler, nie 0.</summary>
    private static decimal Dec(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && decimal.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? d : throw new BitvavoApiException("Antwort", $"Der Kontostand enthält keinen lesbaren Wert für '{name}'.");

    private static string Ms(DateTimeOffset t) => t.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

    private async Task<ExchangeCredential> RequireCredentialAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken)
            ?? throw new ExchangeSyncException("Für dieses Konto ist kein Bitvavo-Key hinterlegt.");

    private IBitvavoClient CreateClient(ExchangeCredential c) =>
        clients.Create(new BitvavoCredentials(secrets.Unprotect(c.EncryptedApiKey), secrets.Unprotect(c.EncryptedSecret)));

    private async Task RecordAsync(ExchangeCredential credential, DateTimeOffset at, string summary, CancellationToken cancellationToken)
    {
        credential.LastSyncAtUtc = at;
        credential.LastSyncSummary = summary;
        await store.SaveCredentialAsync(credential, cancellationToken);
    }
}
