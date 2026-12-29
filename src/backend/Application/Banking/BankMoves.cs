namespace KryptoSteuer.Application.Banking;

/// <summary>Betrag und Tag eines Umsatzes; negativ heißt, Geld ging ab.</summary>
public sealed record BankMove(Guid AccountId, DateOnly Day, decimal Amount, string Currency);

/// <param name="Name">Gegenüber: bei Abgängen der Empfänger, bei Eingängen der Absender.</param>
/// <param name="Iban">Konto des Gegenübers.</param>
/// <param name="OwnIban">Eigenes Konto; eine Freigabe kann mehrere enthalten.</param>
/// <param name="Kind">Art laut Bank, z. B. „Kartenzahlung“.</param>
public sealed record BankMoveDetails(string? Name, string? Purpose, string? Iban, string? OwnIban, string? Kind);

/// <param name="Key">Kennung je Konto, siehe <see cref="Domain.Ledger.BankMovement.Key"/>.</param>
public sealed record BankMoveEntry(string Key, BankMove Move, BankMoveDetails Details);

public interface IBankMoveStore
{
    /// <summary>Ergänzt neue Umsätze; bekannte bleiben, wie sie sind. Gelöscht wird nie einer.</summary>
    Task AddAsync(Guid accountId, IReadOnlyList<BankMoveEntry> entries, CancellationToken cancellationToken);

    /// <summary>Nur Beträge und Tage, ohne zu entschlüsseln.</summary>
    Task<IReadOnlyList<BankMove>> AmountsAsync(Guid? accountId, DateOnly from, CancellationToken cancellationToken);

    /// <summary>Umsätze mit Gegenüber und Zweck, neueste zuerst.</summary>
    Task<IReadOnlyList<BankMoveEntry>> ListAsync(Guid? accountId, DateOnly from, int limit, CancellationToken cancellationToken);

    Task<DateOnly?> LastDayAsync(Guid accountId, CancellationToken cancellationToken);
}
