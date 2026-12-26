namespace KryptoSteuer.Domain.Ledger;

public enum TaxProfileKind { Person, Company }

/// <summary>
/// Wer eine Steuererklärung abgibt: eine Person oder ein Unternehmen mit eigener Steuernummer. Alle Stammdaten (Steuer-ID, Anschrift, IBAN …)
/// liegen nur verschlüsselt in der Datenbank; im Klartext steht allein der Anzeigename.
/// </summary>
public sealed class TaxProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required TaxProfileKind Kind { get; init; }
    public required string DisplayName { get; set; }
    /// <summary>Stammdaten als JSON, verschlüsselt (ASP.NET Data Protection).</summary>
    public required string EncryptedData { get; set; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required DateTimeOffset UpdatedAtUtc { get; set; }
}

/// <summary>Eine Einkommensteuererklärung: höchstens eine je Profil und Jahr. Die Angaben liegen verschlüsselt, das Ergebnis wird immer frisch gerechnet.</summary>
public sealed class TaxReturn
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ProfileId { get; init; }
    public required int TaxYear { get; init; }
    /// <summary>Gewählte Bereiche und Angaben als JSON, verschlüsselt.</summary>
    public required string EncryptedInputs { get; set; }
    /// <summary>Zuletzt erzeugter Krypto-Report mit den Unterlagen fürs Finanzamt.</summary>
    public Guid? FilingId { get; set; }
    /// <summary>Vom Nutzer als abgegeben markiert.</summary>
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required DateTimeOffset UpdatedAtUtc { get; set; }
}
