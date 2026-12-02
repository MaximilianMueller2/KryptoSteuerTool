using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Accounts;

public interface IAccountRepository
{
    Task AddAsync(Account account, CancellationToken cancellationToken);
    Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken);
    /// <summary>Speichert geänderte Stammdaten (Land, Kennung).</summary>
    Task UpdateAsync(Account account, CancellationToken cancellationToken);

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
        CancellationToken cancellationToken, string? identifier = null)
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
            Identifier = Clean(identifier),
        };
        await repository.AddAsync(account, cancellationToken);
        return account;
    }

    public Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken) =>
        repository.ListAsync(cancellationToken);

    /// <summary>Ändert Land und Kennung (Kunden-ID, Depotnummer, Wallet-Adresse). <c>null</c> lässt das Feld unverändert, "" leert es.</summary>
    public async Task<Account?> UpdateDetailsAsync(Guid id, string? country, string? identifier, CancellationToken cancellationToken)
    {
        var account = (await repository.ListAsync(cancellationToken)).FirstOrDefault(a => a.Id == id);
        if (account is null) return null;
        if (country is not null) account.Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim().ToUpperInvariant();
        if (identifier is not null) account.Identifier = Clean(identifier);
        await repository.UpdateAsync(account, cancellationToken);
        return account;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public Task<AccountDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        repository.DeleteAsync(id, cancellationToken);
}
