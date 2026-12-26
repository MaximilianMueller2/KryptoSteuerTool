namespace KryptoSteuer.Domain.Ledger;

/// <summary>Konto auf X, dessen Beiträge die App abruft. Nur Anzeige und Marktanalyse, geht nie in die Steuer ein.</summary>
public sealed class SocialAccount
{
    /// <summary>Name ohne „@“, in der Schreibweise von X, sobald sie bekannt ist.</summary>
    public required string Handle { get; set; }
    /// <summary>Kennung bei X; <c>null</c>, solange sie noch nicht abgefragt ist.</summary>
    public string? UserId { get; set; }
    public string? Name { get; set; }
    public string? LastPostId { get; set; }
    public DateTimeOffset? CheckedAtUtc { get; set; }
    public string? Error { get; set; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public required DateTimeOffset AddedAtUtc { get; init; }
}

/// <summary>Abgerufener Beitrag; wird nach 30 Tagen gelöscht.</summary>
public sealed class SocialPost
{
    /// <summary>Kennung bei X.</summary>
    public required string Id { get; init; }
    public required Guid AccountId { get; init; }
    public required DateTimeOffset AtUtc { get; init; }
    public required string Text { get; init; }
}

/// <summary>Gelesene Beiträge je Tag, denn X rechnet jeden einzeln ab.</summary>
public sealed class SocialDay
{
    public required DateOnly Day { get; init; }
    public required int Posts { get; set; }
}

/// <summary>Eine Zeile mit den Einstellungen für X.</summary>
public sealed class SocialSettings
{
    public int Id { get; init; } = 1;
    /// <summary>Höchstzahl gelesener Beiträge je Tag.</summary>
    public required int DailyPosts { get; set; }
}
