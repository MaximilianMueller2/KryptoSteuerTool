using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Coinbase;

/// <summary>Coinbase-Zugang: Jeder Coin hat dort ein eigenes Konto mit eigenen Buchungen. Annahmen stehen in docs/04-importe.md.</summary>
public sealed class CoinbaseSyncService(
    IExchangeSyncStore store, IImportStore importStore, ImportService imports, ISecretProtector secrets, ICoinbaseClientFactory clients, TimeProvider clock)
    : KeyConnector(store, importStore, imports, secrets, clock)
{
    public const string ProviderKey = "coinbase";
    /// <summary>Schutz vor einer Endlosschleife; reicht je Coin für 100.000 Buchungen.</summary>
    private const int MaxPages = 1000;
    /// <summary>Was länger offen ist, hält den Abruf nicht mehr auf.</summary>
    private static readonly TimeSpan OpenFor = TimeSpan.FromDays(30);

    private static readonly CoinbaseApiImporter Importer = new();

    public override string Provider => ProviderKey;
    public override string DisplayName => "Coinbase";
    public override IReadOnlyList<KeyField> Fields { get; } = [new(KeyField.ApiKeyName, "Name des API-Keys", Secret: false), new(KeyField.SecretName, "Privater Schlüssel", Lines: true)];
    protected override string Source => CoinbaseApiImporter.SourceName;
    protected override string Section => "transactions";
    /// <summary>Coinbase gibt es seit 2012.</summary>
    protected override DateTimeOffset HistoryStart { get; } = new(2012, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected override KeyValues Prepare(KeyValues key)
    {
        var clean = key with { ApiKey = key.ApiKey.Trim('"'), Secret = CoinbaseKey.Clean(key.Secret) };
        CoinbaseKey.Read(clean.Secret).Dispose();
        return clean;
    }

    protected override async Task<KeyCheck> CheckAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var client = clients.Create(key);
        await client.GetAsync("/v2/accounts?limit=1", cancellationToken);
        JsonElement rights;
        try
        {
            rights = await client.GetAsync("/api/v3/brokerage/key_permissions", cancellationToken);
        }
        catch (CoinbaseApiException)
        {
            return new(null, ["Ob dieser Key nur lesen darf, ließ sich nicht prüfen. Sieh in Coinbase nach, dass nur „View“ angehakt ist."]);
        }

        bool Can(string name) => rights.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
        return new(null, Can("can_trade") || Can("can_transfer") ? ["Dieser Key darf mehr als lesen. Lege einen neuen an, bei dem nur „View“ angehakt ist."] : []);
    }

    protected override async Task<FetchedHistory> FetchAsync(KeyValues key, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var client = clients.Create(key);
        var entries = new List<JsonElement>();
        await foreach (var account in PagesAsync(client, "/v2/accounts?limit=100", cancellationToken))
        {
            var id = account.TryGetProperty("id", out var v) ? v.ToString() : throw new CoinbaseApiException("Antwort", "Ein Konto hat keine Nummer.");
            // Neueste zuerst: Ab der ersten älteren Buchung ist alles bekannt.
            await foreach (var entry in PagesAsync(client, $"/v2/accounts/{Uri.EscapeDataString(id)}/transactions?limit=100", cancellationToken))
            {
                if (CoinbaseApiImporter.TimeOf(entry) is not { } at) throw new CoinbaseApiException("Antwort", "Eine Buchung hat keinen lesbaren Zeitpunkt.");
                if (at < from) break;
                entries.Add(entry);
            }
        }

        // Eine offene Buchung wird später fertig und behält ihr Datum. Der nächste Abruf muss deshalb bis zu ihr zurückreichen.
        var reached = entries.Where(CoinbaseApiImporter.IsOpen).Select(e => CoinbaseApiImporter.TimeOf(e)!.Value).Where(t => t > to - OpenFor).Append(to).Min();
        return new(Importer.BuildBundle(from, reached, CoinbaseApiImporter.Group(entries, to)), reached);
    }

    protected override async Task<IReadOnlyDictionary<string, decimal>> FetchBalancesAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        await foreach (var account in PagesAsync(clients.Create(key), "/v2/accounts?limit=100", cancellationToken))
        {
            // Unlesbares ist ein Fehler, nie 0.
            if (!account.TryGetProperty("balance", out var balance) || balance.ValueKind != JsonValueKind.Object || !balance.TryGetProperty("currency", out var coin)
                || !balance.TryGetProperty("amount", out var text) || !decimal.TryParse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
                throw new CoinbaseApiException("Antwort", "Der Kontostand hat ein unbekanntes Format.");
            totals[coin.ToString()] = totals.GetValueOrDefault(coin.ToString()) + amount;
        }

        return totals;
    }

    private static async IAsyncEnumerable<JsonElement> PagesAsync(ICoinbaseClient client, string target, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var page = 0; page < MaxPages; page++)
        {
            var answer = await client.GetAsync(target, cancellationToken);
            if (!answer.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) throw new CoinbaseApiException("Antwort", "Coinbase antwortet in einem unbekannten Format.");
            foreach (var item in data.EnumerateArray()) yield return item;
            if (!answer.TryGetProperty("pagination", out var pages) || pages.ValueKind != JsonValueKind.Object || !pages.TryGetProperty("next_uri", out var next)
                || next.ValueKind != JsonValueKind.String || next.GetString() is not { Length: > 0 } following) yield break;
            target = following;
        }

        throw new CoinbaseApiException("Antwort", "Der Verlauf ist zu lang für einen Abruf.");
    }
}
