namespace KryptoSteuer.Domain.Ledger;

/// <summary>
/// Angabe des Nutzers zu einem Wertpapier: Art, Kapitalmaßnahme, fehlender Kauf, Preise eines Fonds. Buchungen und Rohdaten bleiben unverändert,
/// jede Änderung steht im Audit-Log. Je Gegenstand gibt es höchstens eine Angabe.
/// </summary>
public sealed class SecurityDecision
{
    public Guid Id { get; init; } = Guid.NewGuid();
    /// <summary>Wozu die Angabe gehört, z. B. <c>kind:IE00…</c> oder <c>action:&lt;Buchung&gt;</c>.</summary>
    public required string Subject { get; init; }
    public required string ValueJson { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
