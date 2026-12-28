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
    /// <summary>Klasse des geprüften Werts: crypto, stocks oder commodities.</summary>
    public string Kind { get; init; } = "crypto";
    /// <summary>Kennung des Werts in seiner Klasse.</summary>
    public string Asset { get; init; } = "BTC";
    public required DateTimeOffset CreatedAtUtc { get; init; }
    /// <summary>Modell, das geantwortet hat.</summary>
    public required string Model { get; init; }
    /// <summary>Tag und Kurs, von denen die Analyse ausging: bei Bitcoin in USD, sonst immer 100, weil alle Spannen Veränderungen sind.</summary>
    public required DateOnly Day { get; init; }
    public required double Price { get; init; }
    /// <summary>Antwort als JSON.</summary>
    public required string Report { get; init; }
    /// <summary>Verbrauch laut Preisliste in USD; <c>null</c>, wenn der Preis nicht bekannt ist.</summary>
    public required decimal? CostUsd { get; init; }
}

/// <summary>Wann die App von selbst eine neue Analyse startet. Jede kann beim Anbieter Geld kosten.</summary>
public enum AiRenewal
{
    /// <summary>Nur auf Knopfdruck.</summary>
    Off,
    /// <summary>Beim Öffnen der Prognose, wenn die letzte nicht mehr zählt.</summary>
    Stale,
    /// <summary>Beim Öffnen der Prognose, höchstens einmal am Tag.</summary>
    Daily,
}

/// <summary>Einstellungen für die KI in der Prognose, eine Zeile je Wert. Ohne Zeile läuft sie nur auf Knopfdruck.</summary>
public sealed class AiSettings
{
    /// <summary>Klasse und Kennung wie bei <see cref="AiAnalysis"/>.</summary>
    public string Kind { get; init; } = "crypto";
    public string Asset { get; init; } = "BTC";
    public required AiRenewal Renewal { get; set; }
    public required string Provider { get; set; }
    /// <summary>Leer: das empfohlene Modell des Anbieters.</summary>
    public string? Model { get; set; }
    /// <summary>Beiträge von X mitgeben.</summary>
    public required bool Posts { get; set; }
    /// <summary>Letzter Versuch, von selbst zu erneuern.</summary>
    public DateTimeOffset? TriedAtUtc { get; set; }
}

/// <summary>Gespeicherte Prüfung der Weltlage durch eine KI für das Risiko-Barometer. Nur Anzeige, geht nie in die Steuer ein.</summary>
public sealed class RiskReview
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required string Provider { get; init; }
    /// <summary>Modell, das geantwortet hat.</summary>
    public required string Model { get; init; }
    /// <summary>Chance eines Absturzes laut KI und laut Rechnung der App am selben Tag, als Anteil.</summary>
    public required double Chance { get; init; }
    public required double AppChance { get; init; }
    /// <summary>Kurs des Fonds auf den S&amp;P 500 an diesem Tag; <c>null</c>, wenn er fehlte.</summary>
    public required double? Level { get; init; }
    /// <summary>Antwort als JSON.</summary>
    public required string Report { get; init; }
    /// <summary>Verbrauch laut Preisliste in USD; <c>null</c>, wenn der Preis nicht bekannt ist.</summary>
    public required decimal? CostUsd { get; init; }
}

/// <summary>Eine Zeile mit den Einstellungen für die Prüfung der Weltlage.</summary>
public sealed class RiskSettings
{
    public int Id { get; init; } = 1;
    /// <summary>Jede Woche von selbst erneuern, sobald die Seite geöffnet wird. Das kann beim Anbieter Geld kosten.</summary>
    public required bool Weekly { get; set; }
    public required string Provider { get; set; }
    /// <summary>Leer: das empfohlene Modell des Anbieters.</summary>
    public string? Model { get; set; }
    /// <summary>Letzter Versuch, von selbst zu erneuern.</summary>
    public DateTimeOffset? TriedAtUtc { get; set; }
}
