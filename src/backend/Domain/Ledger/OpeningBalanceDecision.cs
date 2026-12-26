namespace KryptoSteuer.Domain.Ledger;

/// <summary>
/// Entscheidung des Nutzers zu Coins, deren Kauf in den Daten fehlt: Sie lagen vor der ersten Buchung schon auf dem Konto oder kamen später ohne Buchung dazu. Ohne Datum und ohne Betrag wird mit dem Kurs
/// des ersten bekannten Tags gerechnet. Menge und Zeitpunkt halten fest, wofür die Entscheidung galt; ändert ein älterer Export den Anfangsbestand, gilt sie nicht mehr.
/// </summary>
public sealed class OpeningBalanceDecision
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid AccountId { get; init; }
    public required Guid AssetId { get; init; }
    public required decimal Quantity { get; init; }
    public required DateTimeOffset HeldAtUtc { get; init; }
    /// <summary>Kaufdatum (deutsche Zeit) laut Nutzer.</summary>
    public DateOnly? AcquiredOn { get; init; }
    /// <summary>Gezahlter Betrag für die gesamte Menge laut Nutzer.</summary>
    public decimal? CostEur { get; init; }
    /// <summary>Für die Coins gibt es keinen Hinweis in den Daten; die Angabe gilt dem fehlenden Rest des Abgangs zu <see cref="HeldAtUtc"/>.</summary>
    public bool Unexplained { get; init; }
    public string? Note { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
