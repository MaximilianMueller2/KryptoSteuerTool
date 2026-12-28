namespace KryptoSteuer.Domain.Ledger;

/// <summary>Letzte bekannte Zusammensetzung eines Fonds für die Anzeige. Geht nicht in die Steuer ein.</summary>
public sealed class StoredFundReport
{
    public required string Fund { get; init; }
    public required DateOnly Day { get; set; }

    /// <summary>Alle Aktien mit Anteil, als JSON.</summary>
    public required string Holdings { get; set; }
}
