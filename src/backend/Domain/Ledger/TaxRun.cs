namespace KryptoSteuer.Domain.Ledger;

/// <summary>Ein Berechnungslauf mit Parametern, Regelsatz, Eingabe-Hash und Ergebnis-Snapshot.</summary>
public sealed class TaxRun
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required DateTimeOffset StartedAtUtc { get; init; }
    public required int TaxYear { get; init; }
    public required string RuleSetVersion { get; init; }
    /// <summary>Parameter als JSON (z. B. Verbrauchsfolge, Reform-Schalter).</summary>
    public required string ParametersJson { get; init; }
    /// <summary>SHA-256 der Eingabedaten; gleiche Eingabe = gleicher Hash = reproduzierbar.</summary>
    public required string InputHash { get; init; }
    public string? ResultSnapshotJson { get; set; }
    /// <summary>Als Steuermeldung gespeichert (Formularstrecke); sonst ein reiner Berechnungslauf.</summary>
    public bool IsFiling { get; init; }
    /// <summary>Bezeichnung der Steuermeldung, z. B. „Steuererklärung 2025“.</summary>
    public string? Label { get; init; }
    /// <summary>Name für das Deckblatt des Berichts.</summary>
    public string? TaxpayerName { get; init; }
}
