namespace KryptoSteuer.Domain.Ledger;

/// <summary>Eigene Angaben zum Finanzplan (Zuordnungen, Ziele, Entscheidungen), je Art ein Eintrag. Händler und Beträge sind persönlich, deshalb nur verschlüsselt.</summary>
public sealed class FinanceDocument
{
    public required string Kind { get; init; }
    public required string EncryptedData { get; set; }
    public required DateTimeOffset UpdatedAtUtc { get; set; }
}
