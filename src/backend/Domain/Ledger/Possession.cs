namespace KryptoSteuer.Domain.Ledger;

/// <summary>Bereich im Cockpit. <see cref="Debt"/> zählt negativ.</summary>
public enum WealthClass { Crypto, Securities, Cash, RealEstate, Metals, Other, Debt }

/// <summary>Von Hand eingetragener Besitz (Immobilie, Gold, Bargeld …) oder Schuld. Nur Anzeige im Cockpit, geht nie in die Steuer ein.</summary>
public sealed class Possession
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required WealthClass Class { get; set; }
    /// <summary>Wert in EUR, immer positiv; Schulden zieht das Cockpit ab.</summary>
    public required decimal ValueEur { get; set; }
    /// <summary>Tag, für den der Wert gilt.</summary>
    public required DateOnly ValuedOn { get; set; }
    /// <summary>Konto, zu dem der Betrag gehört, z. B. das Verrechnungskonto eines Brokers.</summary>
    public Guid? AccountId { get; set; }
}

/// <summary>Festgehaltener Wert eines Bereichs an einem Tag, für den Verlauf im Cockpit.</summary>
public sealed class WealthSnapshot
{
    public required DateOnly Day { get; init; }
    public required WealthClass Class { get; init; }
    public decimal ValueEur { get; set; }
}
