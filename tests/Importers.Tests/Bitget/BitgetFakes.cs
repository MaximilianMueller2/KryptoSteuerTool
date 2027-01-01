using KryptoSteuer.Application.Exchanges;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers.Bitget;

namespace KryptoSteuer.Importers.Tests.Bitget;

internal sealed class FakeSecretProtector : ISecretProtector
{
    public string Protect(string plaintext) => "enc(" + new string(plaintext.Reverse().ToArray()) + ")";

    public string Unprotect(string protectedValue) =>
        new(protectedValue["enc(".Length..^1].Reverse().ToArray());
}

internal sealed class FakeBitgetClientFactory(FakeBitgetClient client) : IBitgetClientFactory
{
    public List<BitgetCredentials> Created { get; } = [];

    public IBitgetClient Create(BitgetCredentials credentials)
    {
        Created.Add(credentials);
        return client;
    }
}

/// <summary>Speicher für Zugangsdaten, Sync-Zustand und Review-Einträge im Arbeitsspeicher; Bestände aus dem <see cref="InMemoryImportStore"/>.</summary>
internal sealed class InMemoryExchangeSyncStore(InMemoryImportStore importStore) : IExchangeSyncStore
{
    public Dictionary<Guid, ExchangeCredential> Credentials { get; } = [];
    /// <summary>Noch nicht bestätigte Zugänge liegen getrennt.</summary>
    public Dictionary<Guid, ExchangeCredential> Setups { get; } = [];
    private Dictionary<Guid, ExchangeCredential> Of(string provider) => provider.EndsWith("-setup", StringComparison.Ordinal) ? Setups : Credentials;
    public Dictionary<Guid, Dictionary<string, DateTimeOffset>> States { get; } = [];
    public List<(Guid AccountId, IReadOnlyList<BalanceMismatch> Mismatches)> AppliedMismatches { get; } = [];
    public Dictionary<Guid, string> Identifiers { get; } = [];

    public Task<bool> SetAccountIdentifierIfEmptyAsync(Guid accountId, string identifier, CancellationToken cancellationToken)
    {
        if (Identifiers.ContainsKey(accountId)) return Task.FromResult(false);
        Identifiers[accountId] = identifier;
        return Task.FromResult(true);
    }

    public Task<ExchangeCredential?> GetCredentialAsync(Guid accountId, string provider, CancellationToken cancellationToken) =>
        Task.FromResult(Of(provider).GetValueOrDefault(accountId));

    public Task SaveCredentialAsync(ExchangeCredential credential, CancellationToken cancellationToken)
    {
        Of(credential.Provider)[credential.AccountId] = credential;
        return Task.CompletedTask;
    }

    public Task<bool> DeleteCredentialAsync(Guid accountId, string provider, CancellationToken cancellationToken) =>
        Task.FromResult(Of(provider).Remove(accountId));

    public Task<IReadOnlyList<Guid>> AccountsWithCredentialsAsync(string provider, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>([.. Of(provider).Values.Where(c => c.Provider == provider).Select(c => c.AccountId)]);

    public Task<DateTimeOffset?> LastBookingAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult(importStore.Transactions.Where(t => t.AccountId == accountId).Max(t => (DateTimeOffset?)t.TimestampUtc));

    public Task<IReadOnlyDictionary<string, DateTimeOffset>> GetSyncStatesAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, DateTimeOffset>>(
            new Dictionary<string, DateTimeOffset>(States.GetValueOrDefault(accountId) ?? []));

    public Task SetSyncStatesAsync(Guid accountId, IReadOnlyDictionary<string, DateTimeOffset> states, CancellationToken cancellationToken)
    {
        if (!States.TryGetValue(accountId, out var map)) States[accountId] = map = [];
        foreach (var (k, v) in states) map[k] = v;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<string, decimal>> GetHoldingsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var symbols = importStore.Assets.ToDictionary(a => a.Id, a => a.Symbol);
        var holdings = importStore.Transactions
            .Where(t => t.AccountId == accountId && t.Status != TransactionStatus.Ignored)
            .SelectMany(t => t.Legs)
            .GroupBy(l => symbols[l.AssetId])
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Direction == LegDirection.In ? l.Amount : -l.Amount));
        return Task.FromResult<IReadOnlyDictionary<string, decimal>>(holdings);
    }

    public Task ApplyBalanceMismatchesAsync(
        Guid accountId, string exchangeName, IReadOnlyList<BalanceMismatch> mismatches, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        AppliedMismatches.Add((accountId, mismatches));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ReviewItem>> ListOpenReviewItemsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReviewItem>>([]);
}
