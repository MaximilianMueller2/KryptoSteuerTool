namespace KryptoSteuer.Domain.Ledger;

/// <summary><see cref="Feed"/>: amtliche Mitteilungen direkt von der Quelle, etwa einer Notenbank.</summary>
public enum SocialPlatform { X, Telegram, Feed }

/// <summary>Konto auf X, öffentlicher Kanal auf Telegram oder amtliche Quelle, deren Beiträge die App abruft. Nur Anzeige und Marktanalyse, geht nie in die Steuer ein.</summary>
public sealed class SocialAccount
{
    public SocialPlatform Platform { get; init; }
    /// <summary>Name ohne „@“, in der Schreibweise der Plattform, sobald sie bekannt ist.</summary>
    public required string Handle { get; set; }
    /// <summary>Kennung bei X; <c>null</c>, solange sie noch nicht abgefragt ist, und immer bei den anderen.</summary>
    public string? UserId { get; set; }
    public string? Name { get; set; }
    public string? LastPostId { get; set; }
    /// <summary>Telegram hat bestätigt, dass der Kanal dem gehört, dessen Namen er trägt; <c>null</c>, solange unbekannt, und immer bei X und amtlichen Quellen.</summary>
    public bool? Verified { get; set; }
    public DateTimeOffset? CheckedAtUtc { get; set; }
    public string? Error { get; set; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public required DateTimeOffset AddedAtUtc { get; init; }
}

/// <summary>Abgerufener Beitrag; wird nach 30 Tagen gelöscht.</summary>
public sealed class SocialPost
{
    /// <summary>Kennung bei X, bei Telegram Kanal und Nummer: <c>WatcherGuru/16976</c>, sonst Quelle und Prüfsumme der Adresse.</summary>
    public required string Id { get; init; }
    public required Guid AccountId { get; init; }
    public required DateTimeOffset AtUtc { get; init; }
    public required string Text { get; init; }
    /// <summary>Adresse der Mitteilung; <c>null</c> bei X und Telegram, dort ergibt sie sich aus der Kennung.</summary>
    public string? Url { get; init; }
}

/// <summary>Gelesene Beiträge von X je Tag, denn X rechnet jeden einzeln ab.</summary>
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
