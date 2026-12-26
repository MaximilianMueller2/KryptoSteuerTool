namespace KryptoSteuer.Domain.Ledger;

/// <summary>Zugangsschlüssel eines Dienstes außerhalb der Börsen, nur verschlüsselt gespeichert.</summary>
public sealed class ServiceSecret
{
    public required string Name { get; init; }
    public required string EncryptedValue { get; set; }
    public required DateTimeOffset UpdatedAtUtc { get; set; }
}

/// <summary>Gespeicherte Marktanalyse einer KI. Nur Anzeige, geht nie in die Steuer ein.</summary>
public sealed class AiAnalysis
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required DateTimeOffset CreatedAtUtc { get; init; }
    /// <summary>Modell, das geantwortet hat.</summary>
    public required string Model { get; init; }
    /// <summary>Tag und Bitcoin-Kurs in USD, von denen die Analyse ausging.</summary>
    public required DateOnly Day { get; init; }
    public required double Price { get; init; }
    /// <summary>Antwort als JSON.</summary>
    public required string Report { get; init; }
    /// <summary>Verbrauch laut Preisliste in USD; <c>null</c>, wenn der Preis nicht bekannt ist.</summary>
    public required decimal? CostUsd { get; init; }
}
