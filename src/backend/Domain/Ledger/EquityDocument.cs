namespace KryptoSteuer.Domain.Ledger;

/// <summary>Zwischengespeicherte Angaben zum Aktien-Check: Firmenliste, Zahlen je Unternehmen, Kursreihen und Tagesschlüsse der Fondsdateien. Reine Anzeige, geht nicht in die Steuer ein.</summary>
public sealed class EquityDocument
{
    public required string Key { get; init; }
    public required DateTimeOffset AtUtc { get; set; }
    public required string Json { get; set; }
}
