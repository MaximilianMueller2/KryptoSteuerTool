using KryptoSteuer.Domain.Ledger;

namespace KryptoSteuer.Application.Accounts;

public interface IAccountRepository
{
    Task AddAsync(Account account, CancellationToken cancellationToken);
    Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken);
    /// <summary>Speichert geänderte Stammdaten (Name, Art, Land, Unterkonto, Kennung).</summary>
    Task UpdateAsync(Account account, CancellationToken cancellationToken);

    /// <summary>Löscht ein Konto, wenn nichts darauf verweist; sonst bleibt es unverändert.</summary>
    Task<AccountDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Änderungen an den Stammdaten eines Kontos; <c>null</c> heißt unverändert.</summary>
public sealed record AccountChanges(string? Name, AccountType? Type, string? Country, string? SubAccount, string? Identifier);

public enum AccountDeleteResult { Deleted, NotFound, HasTransactions, HasImports, UsedAsTransferTarget }

public sealed class AccountConflictException(string message) : Exception(message);

/// <summary>Konten anlegen und auflisten; Voraussetzung für Importe (jede Buchung gehört zu einem Konto).</summary>
public sealed class AccountUseCases(IAccountRepository repository, TimeProvider clock)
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
    public Task<Account?> UpdateDetailsAsync(Guid id, string? country, string? identifier, CancellationToken cancellationToken) =>
        UpdateAsync(id, new AccountChanges(null, null, country, null, identifier), cancellationToken);

    /// <summary>
    /// Ändert die Stammdaten. <c>null</c> lässt ein Feld unverändert, "" leert Land, Unterkonto und Kennung. Der Name bleibt eindeutig
    /// (ohne Beachtung der Groß-/Kleinschreibung); die Plattform ist fest, weil Importe und die Bitget-Anbindung an ihr hängen.
    /// </summary>
    public async Task<Account?> UpdateAsync(Guid id, AccountChanges changes, CancellationToken cancellationToken)
    {
        var all = await repository.ListAsync(cancellationToken);
        var account = all.FirstOrDefault(a => a.Id == id);
        if (account is null) return null;
        if (changes.Name is not null)
        {
            var name = changes.Name.Trim();
            if (name.Length == 0) throw new ArgumentException("Der Name darf nicht leer sein.");
            if (all.Any(a => a.Id != id && string.Equals(a.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                throw new AccountConflictException($"Ein Konto „{name}“ existiert bereits.");
            account.Name = name;
        }

        if (changes.Type is { } type) account.Type = type;
        if (changes.Country is not null) account.Country = string.IsNullOrWhiteSpace(changes.Country) ? null : changes.Country.Trim().ToUpperInvariant();
        if (changes.SubAccount is not null) account.SubAccount = Clean(changes.SubAccount);
        if (changes.Identifier is not null) account.Identifier = Clean(changes.Identifier);
        await repository.UpdateAsync(account, cancellationToken);
        return account;
    }

    /// <summary>Merkt sich, dass es bei diesem Konto gerade nichts Neues gibt; der Hinweis auf veraltete Daten beginnt von vorn.</summary>
    public async Task<bool> ConfirmUpToDateAsync(Guid id, CancellationToken cancellationToken)
    {
        if ((await repository.ListAsync(cancellationToken)).FirstOrDefault(a => a.Id == id) is not { } account) return false;
        account.CheckedAtUtc = clock.GetUtcNow();
        await repository.UpdateAsync(account, cancellationToken);
        return true;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public Task<AccountDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        repository.DeleteAsync(id, cancellationToken);
}
