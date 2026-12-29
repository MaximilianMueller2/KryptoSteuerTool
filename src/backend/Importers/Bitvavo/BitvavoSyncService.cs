using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Bitvavo;

/// <summary>Bitvavo-Zugang verwalten und abrufen; der Ablauf steht in <see cref="KeyConnector"/>.</summary>
public sealed class BitvavoSyncService(
    IExchangeSyncStore store, IImportStore importStore, ImportService imports, ISecretProtector secrets, IBitvavoClientFactory clients, TimeProvider clock)
    : KeyConnector(store, importStore, imports, secrets, clock)
{
    public const string ProviderKey = "bitvavo";
    public const int PageSize = 100;
    /// <summary>Schutz vor einer Endlosschleife; reicht für 200.000 Buchungen.</summary>
    private const int MaxPages = 2000;

    public override string Provider => ProviderKey;
    public override string DisplayName => "Bitvavo";
    protected override string Source => BitvavoApiImporter.SourceName;
    protected override string Section => "account-history";
    protected override DateTimeOffset HistoryStart => BitvavoApiImporter.HistoryStart;

    protected override async Task<KeyCheck> CheckAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var client = Client(key);
        await client.GetAsync("/balance", [], cancellationToken);
        await client.GetAsync("/account/history", [new("page", "1"), new("maxItems", "1")], cancellationToken);
        return new(null, []);
    }

    protected override async Task<FetchedHistory> FetchAsync(KeyValues key, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var client = Client(key);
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
            if (page >= pages) return new(BitvavoApiImporter.BuildBundle(from, to, items), to);
        }

        throw new BitvavoApiException("Antwort", "Der Transaktionsverlauf ist zu lang für einen Abruf. Bitte den CSV-Export hochladen.");
    }

    protected override async Task<IReadOnlyDictionary<string, decimal>> FetchBalancesAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var response = await Client(key).GetAsync("/balance", [], cancellationToken);
        if (response.ValueKind != JsonValueKind.Array) throw new BitvavoApiException("Antwort", "Der Kontostand hat ein unbekanntes Format.");
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in response.EnumerateArray())
            totals[b.GetProperty("symbol").GetString()!] = Dec(b, "available") + Dec(b, "inOrder");
        return totals;
    }

    private IBitvavoClient Client(KeyValues key) => clients.Create(new BitvavoCredentials(key.ApiKey, key.Secret));

    /// <summary>Unlesbare Beträge sind ein Fehler, nie 0.</summary>
    private static decimal Dec(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && decimal.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? d : throw new BitvavoApiException("Antwort", $"Der Kontostand enthält keinen lesbaren Wert für '{name}'.");

    private static string Ms(DateTimeOffset t) => t.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
}
