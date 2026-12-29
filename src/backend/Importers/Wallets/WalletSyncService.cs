using System.Text.Json;
using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Imports;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bitget;

namespace KryptoSteuer.Importers.Wallets;

/// <param name="IsKey">Kontoschlüssel (xpub) statt einer einzelnen Adresse.</param>
public sealed record WalletEntryView(WalletNetwork Network, string Address, bool IsKey, IReadOnlyDictionary<string, decimal> Balances, int Unknown, string? Warning);

/// <param name="Differences">Coins, bei denen Blockchain und Buchungen auseinanderliegen; nur ein Hinweis, geändert wird nichts.</param>
public sealed record WalletStatus(bool Configured, IReadOnlyList<WalletEntryView> Addresses, DateTimeOffset? LastSyncAtUtc, DateTimeOffset? StandingAtUtc, string? Error, IReadOnlyList<BalanceMismatch> Differences);

/// <summary>
/// Wallets über ihre öffentlichen Adressen: nur der Stand zur Anzeige. Buchungen entstehen daraus nie, weil die Blockchain nicht sagt, ob eine Bewegung Kauf, Geschenk oder eigener Übertrag war; für die Steuer zählen weiter Export und Überweisungen.
/// </summary>
public sealed class WalletSyncService(IExchangeSyncStore store, IImportStore importStore, ISecretProtector secrets, WalletReader reader, TimeProvider clock) : IExchangeConnector
{
    public const string ProviderKey = "wallet";
    private const int MaxEntries = 10;
    /// <summary>Darunter ist es meist nur eine Netzgebühr, die in keiner Buchung steht.</summary>
    private const decimal DifferenceTolerance = 0.01m;

    private sealed record Entry(WalletAddress Address, WalletReading Reading);
    private sealed record State(List<Entry> Entries, DateTimeOffset AtUtc);

    public string Provider => ProviderKey;
    public string DisplayName => "Der Blockchain-Dienst";

    /// <summary>Die Dienste sind kostenlos und für alle da; öfter wäre unhöflich und führt zu Sperren.</summary>
    public ConnectorTraits Traits { get; } = ConnectorTraits.StandingOnly(TimeSpan.FromMinutes(30));

    /// <summary>Prüft die Eingabe, bevor irgendetwas abgefragt oder gespeichert wird.</summary>
    public async Task<IReadOnlyList<WalletAddress>> CheckAsync(Guid accountId, IReadOnlyList<string> addresses, CancellationToken cancellationToken)
    {
        if (!await importStore.AccountExistsAsync(accountId, cancellationToken)) throw new ExchangeSyncException("Das Konto existiert nicht.");
        var wanted = addresses.Select(WalletAddress.Parse).DistinctBy(Key).ToList();
        if (wanted.Count == 0) throw new ExchangeSyncException("Bitte eine öffentliche Adresse angeben.");
        if (wanted.Count > MaxEntries) throw new ExchangeSyncException($"Mehr als {MaxEntries} Adressen je Konto gehen nicht. Bei Bitcoin genügt der Kontoschlüssel (xpub) für alle Adressen.");
        foreach (var other in (await store.AccountsWithCredentialsAsync(ProviderKey, cancellationToken)).Where(id => id != accountId))
            if (await StateAsync(other, cancellationToken) is { } state && state.Entries.Any(e => wanted.Any(w => Key(w) == Key(e.Address))))
                throw new ExchangeSyncException("Diese Adresse gehört schon zu einem anderen Konto. Beides zusammen zählte doppelt.");
        return wanted;
    }

    /// <summary>Liest alle Adressen und speichert sie erst, wenn jede geantwortet hat.</summary>
    public async Task<ExchangeSyncResult> SaveAsync(Guid accountId, IReadOnlyList<WalletAddress> addresses, CancellationToken cancellationToken)
    {
        var known = (await StateAsync(accountId, cancellationToken))?.Entries ?? [];
        var entries = await ReadAsync(addresses, known, cancellationToken);
        var credential = await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken)
            ?? new ExchangeCredential { AccountId = accountId, Provider = ProviderKey, CreatedAtUtc = clock.GetUtcNow(), EncryptedApiKey = "", EncryptedSecret = "", EncryptedPassphrase = "" };
        var result = await KeepAsync(credential, entries, cancellationToken);
        // Der Kontoschlüssel zeigt das ganze Konto; in den Report gehört nur eine einzelne Adresse, hier die erste daraus.
        var first = entries.FirstOrDefault(e => !e.Address.IsKey) ?? entries[0];
        await store.SetAccountIdentifierIfEmptyAsync(accountId, first.Reading.Scan is { } scan ? first.Address.Derive(scan.Type, 0, 0) : first.Address.Text, cancellationToken);
        return result;
    }

    public async Task<ExchangeSyncResult> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var credential = await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) ?? throw new ExchangeSyncException("Für dieses Konto ist keine Adresse hinterlegt.");
        var state = StateOf(credential);
        try
        {
            return await KeepAsync(credential, await ReadAsync([.. state.Entries.Select(e => e.Address)], state.Entries, cancellationToken), cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // Der letzte Stand bleibt; die Meldung sagt, warum er nicht neuer ist.
            const string problem = "Der Blockchain-Dienst ist gerade nicht erreichbar oder gebremst.";
            (credential.LastSyncAtUtc, credential.LastSyncSummary) = (clock.GetUtcNow(), SyncSummary.Failed(problem));
            await store.SaveCredentialAsync(credential, cancellationToken);
            throw new ExchangeSyncException(problem);
        }
    }

    public async Task<WalletStatus> StatusAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is not { } credential) return new(false, [], null, null, null, []);
        var state = StateOf(credential);
        var booked = await store.GetHoldingsAsync(accountId, cancellationToken);
        var standing = StandingOf(state);
        // Ohne Buchungen dient das Konto nur der Übersicht, dann gibt es nichts zu vergleichen.
        var differences = booked.Count == 0 ? [] : BalanceReconciler.Compare(standing.Balances, booked).Where(d => standing.Covers!.Contains(d.Symbol.ToUpperInvariant())
            && Math.Abs(d.ExchangeBalance - d.ComputedHolding) > DifferenceTolerance * Math.Max(d.ExchangeBalance, d.ComputedHolding)).ToList();
        return new(true, [.. state.Entries.Select(e => new WalletEntryView(e.Address.Network, e.Address.Text, e.Address.IsKey, e.Reading.Balances, e.Reading.Unknown, e.Reading.Warning))],
            credential.LastSyncAtUtc, state.AtUtc, SyncSummary.ErrorOf(credential.LastSyncSummary), differences);
    }

    public async Task<ExchangeStanding> GetStandingAsync(Guid accountId, CancellationToken cancellationToken) => StandingOf(await RequireAsync(accountId, cancellationToken));
    public async Task<IReadOnlyDictionary<string, decimal>> GetBalancesAsync(Guid accountId, CancellationToken cancellationToken) => (await GetStandingAsync(accountId, cancellationToken)).Balances;
    public async Task<DateTimeOffset?> BalancesStoredAtAsync(Guid accountId, CancellationToken cancellationToken) => (await RequireAsync(accountId, cancellationToken)).AtUtc;

    /// <summary>
    /// Verbindlich ist der Stand nur für den Coin des Netzes und für gefundene Token. Fehlt ein Token, kann er in einem Netz liegen, das die App nicht abfragt; dann gelten weiter die Buchungen.
    /// </summary>
    private static ExchangeStanding StandingOf(State state)
    {
        var balances = state.Entries.SelectMany(e => e.Reading.Balances).GroupBy(b => b.Key).ToDictionary(g => g.Key, g => g.Sum(b => b.Value));
        return new(balances, new Dictionary<string, decimal>()) { Covers = state.Entries.Select(e => WalletReader.CoinOf(e.Address.Network)).Concat(balances.Where(b => b.Value != 0).Select(b => b.Key)).ToHashSet() };
    }

    private async Task<List<Entry>> ReadAsync(IReadOnlyList<WalletAddress> addresses, List<Entry> known, CancellationToken cancellationToken)
    {
        var entries = new List<Entry>();
        foreach (var address in addresses) entries.Add(new(address, await reader.ReadAsync(address, known.FirstOrDefault(e => e.Address == address)?.Reading.Scan, cancellationToken)));
        return entries;
    }

    private async Task<ExchangeSyncResult> KeepAsync(ExchangeCredential credential, List<Entry> entries, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        credential.EncryptedPassphrase = secrets.Protect(JsonSerializer.Serialize(new State(entries, now)));
        var result = new ExchangeSyncResult(new ImportReport(0, 0, 0, 0, [], []), [], [.. entries.Select(e => e.Reading.Warning).OfType<string>()], [], null);
        (credential.LastSyncAtUtc, credential.LastSyncSummary) = (now, SyncSummary.Succeeded(result));
        await store.SaveCredentialAsync(credential, cancellationToken);
        return result;
    }

    /// <summary>Bei Ethereum zählt Groß- und Kleinschreibung nur zur Kontrolle.</summary>
    private static string Key(WalletAddress a) => a.Network == WalletNetwork.Ethereum ? a.Text.ToLowerInvariant() : a.Text;

    private async Task<State?> StateAsync(Guid accountId, CancellationToken cancellationToken) => await store.GetCredentialAsync(accountId, ProviderKey, cancellationToken) is { } c ? StateOf(c) : null;
    private async Task<State> RequireAsync(Guid accountId, CancellationToken cancellationToken) => await StateAsync(accountId, cancellationToken) ?? throw new ExchangeSyncException("Für dieses Konto ist keine Adresse hinterlegt.");
    private State StateOf(ExchangeCredential c) => JsonSerializer.Deserialize<State>(secrets.Unprotect(c.EncryptedPassphrase))!;
}
