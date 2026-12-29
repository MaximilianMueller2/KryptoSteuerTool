using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Kraken;

/// <summary>Kraken-Zugang: Buchungen aus dem Kontobuch (<c>Ledgers</c>), Kontostand aus <c>BalanceEx</c>. Annahmen stehen in docs/04-importe.md.</summary>
public sealed class KrakenSyncService(
    IExchangeSyncStore store, IImportStore importStore, ImportService imports, ISecretProtector secrets, IKrakenClientFactory clients, TimeProvider clock)
    : KeyConnector(store, importStore, imports, secrets, clock)
{
    public const string ProviderKey = "kraken";
    /// <summary>Schutz vor einer Endlosschleife; reicht für 200.000 Einträge.</summary>
    private const int MaxPages = 4000;

    private static readonly KrakenApiImporter Importer = new();

    public override string Provider => ProviderKey;
    public override string DisplayName => "Kraken";
    public override IReadOnlyList<KeyField> Fields { get; } = [new(KeyField.ApiKeyName, "API-Key", Secret: false), new(KeyField.SecretName, "Private Key")];
    protected override string Source => KrakenApiImporter.SourceName;
    protected override string Section => "ledgers";
    /// <summary>Kraken wurde 2011 gegründet.</summary>
    protected override DateTimeOffset HistoryStart { get; } = new(2011, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected override KeyValues Prepare(KeyValues key)
    {
        // Geprüft vor dem ersten Aufruf: Mehrere falsche Versuche sperren die Adresse.
        if (!Convert.TryFromBase64String(key.Secret, new byte[key.Secret.Length], out _))
            throw new ExchangeSyncException("Der Private Key ist unvollständig oder falsch kopiert.");
        return key;
    }

    protected override async Task<KeyCheck> CheckAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var client = clients.Create(key);
        var info = await client.QueryAsync("GetApiKeyInfo", [], cancellationToken);
        string[] rights = info.TryGetProperty("permissions", out var list) && list.ValueKind == JsonValueKind.Array ? [.. list.EnumerateArray().Select(p => p.ToString())] : [];
        string[] missing = [.. new[] { ("query-funds", "„Query Funds“"), ("query-ledger", "„Query ledger entries“") }.Where(r => !rights.Contains(r.Item1)).Select(r => r.Item2)];
        if (missing.Length > 0) throw new KrakenApiException("Rechte", $"Dem Key fehlt {string.Join(" und ", missing)}.");

        var warnings = new List<string>();
        if (rights.Any(r => r is "add-funds" or "withdraw-funds" or "earn-funds" or "modify-trades" or "close-trades" or "add-withdraw-address" or "update-withdraw-address"))
            warnings.Add("Dieser Key darf mehr als lesen. Lege einen neuen an, der nur „Query Funds“ und „Query ledger entries“ darf.");
        if (Moment(info, "query_from") is { } from) warnings.Add($"Dieser Key zeigt nur Buchungen ab {from:dd.MM.yyyy}. Für ältere brauchst du einen Key ohne Startdatum.");
        if (Moment(info, "query_to") is { } to) warnings.Add($"Dieser Key zeigt nur Buchungen bis {to:dd.MM.yyyy}.");
        if (Moment(info, "valid_until") is { } until) warnings.Add($"Dieser Key läuft am {until:dd.MM.yyyy} ab.");
        return new(null, warnings, info.TryGetProperty("iban", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null);
    }

    protected override async Task<FetchedHistory> FetchAsync(KeyValues key, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var client = clients.Create(key);
        var entries = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        string? cursor = null;
        for (var page = 0; page < MaxPages; page++)
        {
            List<KeyValuePair<string, string>> values = [new("with_cursor", "true"), new("start", Unix(from)), new("end", Unix(to))];
            if (cursor is not null) values.Add(new("cursor", cursor));
            var result = await client.QueryAsync("Ledgers", values, cancellationToken);
            if (!result.TryGetProperty("ledger", out var ledger) || ledger.ValueKind != JsonValueKind.Object) throw new KrakenApiException("Antwort", "Das Kontobuch hat ein unbekanntes Format.");
            var count = 0;
            foreach (var entry in ledger.EnumerateObject())
            {
                count++;
                entries[entry.Name] = entry.Value.Clone();
            }

            var known = result.TryGetProperty("cursor", out var next);
            cursor = known && next.ValueKind == JsonValueKind.Object && next.TryGetProperty("next", out var token) && token.ValueKind == JsonValueKind.String ? token.GetString() : null;
            if (!string.IsNullOrEmpty(cursor)) continue;
            return new(Importer.BuildBundle(from, to, KrakenApiImporter.Group(entries, to)), to);
        }

        throw new KrakenApiException("Antwort", "Das Kontobuch ist zu lang für einen Abruf.");
    }

    protected override async Task<IReadOnlyDictionary<string, decimal>> FetchBalancesAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var result = await clients.Create(key).QueryAsync("BalanceEx", [], cancellationToken);
        if (result.ValueKind != JsonValueKind.Object) throw new KrakenApiException("Antwort", "Der Kontostand hat ein unbekanntes Format.");
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var asset in result.EnumerateObject())
        {
            if (KrakenAssets.IsFeeCredit(asset.Name)) continue;
            // Unlesbares ist ein Fehler, nie 0.
            if (asset.Value.ValueKind != JsonValueKind.Object || !asset.Value.TryGetProperty("balance", out var text)
                || !decimal.TryParse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
                throw new KrakenApiException("Antwort", $"Der Kontostand enthält keinen lesbaren Wert für {asset.Name}.");
            var coin = KrakenAssets.Coin(asset.Name);
            totals[coin] = totals.GetValueOrDefault(coin) + amount;
        }

        return totals;
    }

    private static string Unix(DateTimeOffset t) => t.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    private static DateTimeOffset? Moment(JsonElement info, string name) =>
        info.TryGetProperty(name, out var v) && long.TryParse(v.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var s) && s > 0 ? DateTimeOffset.FromUnixTimeSeconds(s) : null;
}
