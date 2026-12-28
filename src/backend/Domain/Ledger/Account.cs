namespace KryptoSteuer.Domain.Ledger;

/// <summary>Eine Wallet, ein Börsenkonto oder ein Depot.</summary>
public sealed class Account
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required AccountType Type { get; set; }
    /// <summary>z. B. Bitget, TradeRepublic.</summary>
    public required string Platform { get; set; }
    /// <summary>ISO-3166-Ländercode der Plattform, z. B. "DE", "SC".</summary>
    public string? Country { get; set; }
    /// <summary>Teilkonto, z. B. "Spot", "Futures", "Earn".</summary>
    public string? SubAccount { get; set; }

    /// <summary>
    /// Kennung, mit der das Konto dem Steuerpflichtigen zugeordnet werden kann (Kunden-ID/UID der Börse, Depotnummer, Wallet-Adresse).
    /// Erscheint im Kontenverzeichnis des Steuerreports.
    /// </summary>
    public string? Identifier { get; set; }

    /// <summary>Steuerprofil (Person oder Unternehmen), dem das Konto gehört; <c>null</c> = noch nicht zugeordnet.</summary>
    public Guid? TaxProfileId { get; set; }

    /// <summary>Wann zuletzt feststand, dass es keine neuen Buchungen gibt (Export ohne Neues oder Angabe der Person). Nur für den Hinweis auf veraltete Daten.</summary>
    public DateTimeOffset? CheckedAtUtc { get; set; }
}
