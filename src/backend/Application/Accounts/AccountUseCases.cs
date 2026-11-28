using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Accounts;

public interface IAccountRepository
{
    Task AddAsync(Account account, CancellationToken cancellationToken);
    Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken);
    /// <summary>Löscht ein Konto, wenn nichts darauf verweist; sonst bleibt es unverändert.</summary>
    Task<AccountDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public enum AccountDeleteResult { Deleted, NotFound, HasTransactions, HasImports, UsedAsTransferTarget }

public sealed class AccountConflictException(string message) : Exception(message);

/// <summary>Konten anlegen und auflisten; Voraussetzung für Importe (jede Buchung gehört zu einem Konto).</summary>
public sealed class AccountUseCases(IAccountRepository repository)
{
    public async Task<Account> CreateAsync(
        string name, AccountType type, string platform, string? country, string? subAccount,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(platform))
            throw new ArgumentException("Name und Plattform sind Pflicht.");

        if ((await repository.ListAsync(cancellationToken)).Any(a => string.Equals(a.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new AccountConflictException($"Ein Konto „{name.Trim()}“ existiert bereits.");

        var account = new Account
        {
            Name = name.Trim(), Type = type, Platform = platform.Trim(),
            Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim().ToUpperInvariant(),
            SubAccount = string.IsNullOrWhiteSpace(subAccount) ? null : subAccount.Trim(),
        };
        await repository.AddAsync(account, cancellationToken);
        return account;
    }

    public Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken) =>
        repository.ListAsync(cancellationToken);

    public Task<AccountDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        repository.DeleteAsync(id, cancellationToken);
}
