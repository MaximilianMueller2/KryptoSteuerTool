namespace KryptoSteuer.Domain.Ledger;

/// <summary>
/// Umsatz auf einem Bankkonto. Er steht getrennt von den Buchungen der Steuer: Kartenzahlungen und Miete haben dort nichts zu suchen, und die Bank nennt weder Papier noch Stückzahl.
/// </summary>
public sealed class BankMovement
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid AccountId { get; init; }
    /// <summary>Kennung je Konto; derselbe Umsatz kommt bei jedem Abruf wieder und zählt nur einmal.</summary>
    public required string Key { get; init; }
    public required DateOnly BookedOn { get; init; }
    /// <summary>Negativ: Geld ging ab.</summary>
    public required decimal Amount { get; init; }
    public required string Currency { get; init; }
    /// <summary>Gegenüber und Verwendungszweck, nur verschlüsselt.</summary>
    public required string EncryptedDetails { get; set; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
