namespace KryptoSteuer.Domain.Ledger;

/// <summary>
/// Ein verbrauchter Abruf bei einer Bank. Er gehört bewusst zu keinem Konto der App: Wer ein Konto trennt, löscht oder neu anlegt, bekommt bei der Bank keine neuen Abrufe.
/// </summary>
public sealed class BankFetch
{
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Für wen er zählt, siehe <c>BankFetchLimit</c>. Enthält nie eine IBAN im Klartext.</summary>
    public required string Key { get; init; }
    public required DateTimeOffset AtUtc { get; init; }
}
