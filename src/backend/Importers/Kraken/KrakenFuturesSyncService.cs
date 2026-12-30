using System.Globalization;
using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Importers.Common;

namespace KryptoSteuer.Importers.Kraken;

/// <summary>Zugang zu Kraken Futures: Buchungen aus <c>account-log</c>, Guthaben und offene Ergebnisse aus <c>accounts</c>. Annahmen stehen in docs/04-importe.md.</summary>
public sealed class KrakenFuturesSyncService(
    IExchangeSyncStore store, IImportStore importStore, ImportService imports, ISecretProtector secrets, IKrakenFuturesClientFactory clients, TimeProvider clock)
    : KeyConnector(store, importStore, imports, secrets, clock)
{
    public const string ProviderKey = "kraken-futures";
    private const string KeyPath = "/api/auth/v1/api-keys/v3/check", LogPath = "/api/history/v3/account-log", AccountsPath = "/derivatives/api/v3/accounts";
    /// <summary>Kraken zählt nach der verlangten Menge: 1.000 Einträge kosten 3 von 100 Punkten je zehn Minuten, 5.000 kosten 6, bis 25 einen.</summary>
    private const int FirstPage = 1000, FullPage = 5000, LastPage = 25;
    /// <summary>Schutz vor einer Endlosschleife.</summary>
    private const int MaxPages = 1000;

    private static readonly KrakenFuturesImporter Importer = new();

    public override string Provider => ProviderKey;
    public override string DisplayName => "Kraken Futures";
    public override IReadOnlyList<KeyField> Fields { get; } = [new(KeyField.ApiKeyName, "API-Key", Secret: false), new(KeyField.SecretName, "Private Key")];
    protected override string Source => KrakenFuturesImporter.SourceName;
    protected override string Section => "account-log";
    /// <summary>Der Vorgänger Crypto Facilities begann 2015.</summary>
    protected override DateTimeOffset HistoryStart { get; } = new(2015, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected override KeyValues Prepare(KeyValues key) => Convert.TryFromBase64String(key.Secret, new byte[key.Secret.Length], out _)
        ? key : throw new ExchangeSyncException("Der Private Key ist unvollständig oder falsch kopiert.");

    protected override async Task<KeyCheck> CheckAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var info = await clients.Create(key).GetAsync(KeyPath, [], cancellationToken);
        if (!info.TryGetProperty("permissions", out var rights) || rights.ValueKind != JsonValueKind.Object) throw new KrakenFuturesApiException("Die Rechte des Keys haben ein unbekanntes Format.");
        var (general, transfer) = (Text(rights, "general"), Text(rights, "transfer"));
        if (general is not ("READ_ONLY" or "FULL_ACCESS")) throw new KrakenFuturesApiException("Dem Key fehlt das Leserecht. Nötig ist bei „General API“ die Einstellung „Read Only“.");
        IReadOnlyList<string> warnings = general == "FULL_ACCESS" || transfer == "FULL_ACCESS"
            ? ["Dieser Key darf mehr als lesen. Lege einen neuen an: „General API“ auf „Read Only“, „Withdrawal API“ auf „No Access“."] : [];
        return new(null, warnings, Text(info, "accountUid") ?? Text(info, "iiban"));
    }

    protected override async Task<FetchedHistory> FetchAsync(KeyValues key, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var client = clients.Create(key);
        var logs = new SortedDictionary<long, JsonElement>();
        var count = FirstPage;
        for (var page = 0; page < MaxPages; page++)
        {
            List<KeyValuePair<string, string>> query = [new("since", Milliseconds(from)), new("before", Milliseconds(to)), new("sort", "asc"), new("count", Plain(count))];
            if (logs.Count > 0) query.Add(new("from", Plain(logs.Keys.Last() + 1)));
            JsonElement result;
            try
            {
                result = await client.GetAsync(LogPath, query, cancellationToken);
            }
            catch (KrakenFuturesApiException ex) when (ex.Limited && logs.Count > 0)
            {
                // Bis hierhin fehlt nichts; der nächste Abruf macht an dieser Stelle weiter.
                var reached = KrakenFuturesImporter.TimeOf(logs.Values.Last());
                return new(Importer.BuildBundle(from, reached, KrakenFuturesImporter.Group(logs.Values, reached)), reached);
            }

            if (!result.TryGetProperty("logs", out var entries) || entries.ValueKind != JsonValueKind.Array) throw new KrakenFuturesApiException("Das Kontobuch hat ein unbekanntes Format.");
            var (before, received) = (logs.Count, entries.GetArrayLength());
            foreach (var entry in entries.EnumerateArray())
                logs[long.TryParse(Text(entry, "id"), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : throw new KrakenFuturesApiException("Das Kontobuch enthält einen Eintrag ohne Nummer.")] = entry.Clone();
            // Erst eine leere Antwort ist das Ende: Eine kürzere könnte auch an einer Obergrenze liegen, die Kraken nicht nennt.
            if (received == 0) return new(Importer.BuildBundle(from, to, KrakenFuturesImporter.Group(logs.Values, to)), to);
            if (logs.Count == before) break;
            count = received >= count ? FullPage : LastPage;
        }

        throw new KrakenFuturesApiException("Das Kontobuch ließ sich nicht bis zum Ende lesen.");
    }

    protected override async Task<ExchangeStanding> FetchStandingAsync(KeyValues key, CancellationToken cancellationToken)
    {
        var result = await clients.Create(key).GetAsync(AccountsPath, [], cancellationToken);
        if (!result.TryGetProperty("accounts", out var accounts) || accounts.ValueKind != JsonValueKind.Object) throw Unreadable("accounts");
        var (totals, open) = (new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase), new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase));
        foreach (var account in accounts.EnumerateObject())
        {
            if (account.Value.ValueKind != JsonValueKind.Object) throw Unreadable(account.Name);
            // Das gemeinsame Guthaben nennt je Coin eine Menge, die übrigen Guthaben nur eine Zahl.
            var shared = account.Value.TryGetProperty("currencies", out var amounts);
            if (!shared && !account.Value.TryGetProperty("balances", out amounts) || amounts.ValueKind != JsonValueKind.Object) throw Unreadable(account.Name);
            foreach (var asset in amounts.EnumerateObject())
            {
                // „pf_xbtusd“ ist eine Position und kein Guthaben.
                if (asset.Name.Contains('_') || KrakenAssets.IsFeeCredit(asset.Name)) continue;
                var amount = Amount(shared ? Text(asset.Value, "quantity") : asset.Value.ToString(), asset.Name);
                var coin = KrakenAssets.Coin(asset.Name);
                totals[coin] = totals.GetValueOrDefault(coin) + amount;
            }

            if (shared && Text(account.Value, "totalUnrealized") is { } text && Amount(text, "totalUnrealized") is var pending and not 0) open["USD"] = open.GetValueOrDefault("USD") + pending;
        }

        return new(totals, open);
    }

    protected override async Task<IReadOnlyDictionary<string, decimal>> FetchBalancesAsync(KeyValues key, CancellationToken cancellationToken) => (await FetchStandingAsync(key, cancellationToken)).Balances;

    /// <summary>Unlesbares ist ein Fehler, nie 0.</summary>
    private static decimal Amount(string? text, string name) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : throw Unreadable(name);

    private static KrakenFuturesApiException Unreadable(string name) => new($"Der Kontostand enthält keinen lesbaren Wert für {name}.");

    private static string? Text(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : null;
    private static string Milliseconds(DateTimeOffset t) => Plain(t.ToUnixTimeMilliseconds());
    private static string Plain(long v) => v.ToString(CultureInfo.InvariantCulture);
}
