namespace KryptoSteuer.Domain.Ledger;

/// <summary>Bereich im Cockpit. <see cref="Debt"/> zählt negativ.</summary>
public enum WealthClass { Crypto, Securities, Cash, RealEstate, Metals, Other, Debt }

public enum Metal { Gold, Silver, Platinum, Palladium }

public enum WeightUnit { Gram, Ounce }

/// <summary>Von Hand eingetragener Besitz (Immobilie, Gold, Bargeld …) oder Schuld. Nur Anzeige im Cockpit, geht nie in die Steuer ein.</summary>
public sealed class Possession
{
    /// <summary>Eine Feinunze in Gramm.</summary>
    public const decimal GramsPerOunce = 31.1034768m;

    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required WealthClass Class { get; set; }
    /// <summary>Wert in EUR, immer positiv; Schulden zieht das Cockpit ab. Ohne Bedeutung, wenn <see cref="Metal"/> gesetzt ist: Dann folgt der Wert dem Kurs.</summary>
    public required decimal ValueEur { get; set; }
    /// <summary>Tag, für den der Wert gilt.</summary>
    public required DateOnly ValuedOn { get; set; }
    /// <summary>Konto, zu dem der Betrag gehört, z. B. das Verrechnungskonto eines Brokers.</summary>
    public Guid? AccountId { get; set; }

    /// <summary>Edelmetall nach Gewicht; dazu gehören <see cref="Weight"/>, <see cref="Unit"/> und <see cref="Fineness"/>.</summary>
    public Metal? Metal { get; set; }
    /// <summary>Gewicht in <see cref="Unit"/>, so wie eingegeben.</summary>
    public decimal? Weight { get; set; }
    public WeightUnit? Unit { get; set; }
    /// <summary>Feingehalt in Tausendsteln, z. B. 999,9 oder 585.</summary>
    public decimal? Fineness { get; set; }

    /// <summary>Sollzins eines Kredits in Prozent im Jahr; mit <see cref="LoanPayment"/> rechnet die App die Restschuld ab <see cref="ValuedOn"/> weiter.</summary>
    public decimal? LoanRate { get; set; }
    /// <summary>Rate je Monat in Euro, Zins und Tilgung zusammen.</summary>
    public decimal? LoanPayment { get; set; }

    /// <summary>Reines Edelmetall in Gramm; <c>null</c>, wenn kein Gewicht eingetragen ist.</summary>
    public decimal? FineGrams() => Metal is null ? null : Weight * (Unit == WeightUnit.Ounce ? GramsPerOunce : 1m) * Fineness / 1000m;
}

/// <summary>Festgehaltener Wert eines Bereichs an einem Tag, für den Verlauf im Cockpit.</summary>
public sealed class WealthSnapshot
{
    public required DateOnly Day { get; init; }
    public required WealthClass Class { get; init; }
    public decimal ValueEur { get; set; }
}
