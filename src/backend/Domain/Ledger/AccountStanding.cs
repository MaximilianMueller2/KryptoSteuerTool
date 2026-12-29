namespace KryptoSteuer.Domain.Ledger;

/// <summary>
/// Letzter vom Anbieter bestätigter Stand eines Kontos. Er übersteht Neustart und Störung; nur für die Anzeige unter „Vermögen“, nie für die Steuer
/// und nie anstelle einer Buchung.
/// </summary>
public sealed class AccountStanding
{
    public required Guid AccountId { get; init; }
    /// <summary>Anbindung, von der er stammt, z. B. "bitget".</summary>
    public required string Provider { get; set; }
    public required DateTimeOffset AtUtc { get; set; }
    /// <summary>Mengen als JSON; der Aufbau gehört der Anwendung.</summary>
    public required string Json { get; set; }
}

/// <summary>Ein Abruf bei einem Anbieter: wann, mit welchem Ergebnis. Gleiche Ergebnisse ohne neue Buchungen stehen als eine Zeile. Enthält nie Zugangsdaten.</summary>
public sealed class SyncRun
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid AccountId { get; init; }
    public required string Provider { get; init; }
    public required DateTimeOffset StartedAtUtc { get; init; }
    /// <summary>Beginn des jüngsten Abrufs dieser Zeile.</summary>
    public required DateTimeOffset LastAtUtc { get; set; }
    /// <summary>So viele Abrufe nacheinander endeten gleich.</summary>
    public int Count { get; set; } = 1;
    public int New { get; init; }
    public int Duplicates { get; init; }
    public int Errors { get; init; }
    /// <summary>Verständlicher Grund, wenn der Abruf gescheitert ist.</summary>
    public string? Problem { get; init; }

    public bool SameOutcome(SyncRun next) => New == 0 && next.New == 0 && Errors == next.Errors && Problem == next.Problem;
}
