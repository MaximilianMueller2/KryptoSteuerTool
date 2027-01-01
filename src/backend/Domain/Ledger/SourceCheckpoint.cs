namespace KryptoSteuer.Domain.Ledger;

/// <summary>Wann eine öffentliche Marktquelle zuletzt gefragt wurde. So lädt ein Neustart nicht alles noch einmal. Sagt nichts über den Nutzer.</summary>
public sealed class SourceCheckpoint
{
    public required string Source { get; init; }

    /// <summary>Kennung der Reihen, die die Quelle damals lieferte; kommt eine dazu, wird neu geladen.</summary>
    public required string Series { get; set; }

    public required DateTimeOffset CheckedAtUtc { get; set; }
    public DateTimeOffset? WorkedAtUtc { get; set; }
    public string? Error { get; set; }

    /// <summary>Fehlversuche hintereinander.</summary>
    public int Failures { get; set; }
}
