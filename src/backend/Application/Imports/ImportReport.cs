namespace KryptoSteuer.Application.Imports;

/// <summary>Bericht eines Importlaufs (Vorschau oder Ergebnis).</summary>
/// <param name="RowsRead">Gelesene Datenzeilen.</param>
/// <param name="New">Neue Buchungen (bei der Vorschau: würden geschrieben, nach der Bestätigung: geschrieben).</param>
/// <param name="Duplicates">Zeilen, die schon importiert wurden (Quelle + externe ID bzw. Inhalts-Hash) oder doppelt in der Datei stehen.</param>
/// <param name="NeedsReview">Buchungen mit Status NeedsReview (z. B. unbekannter Typ).</param>
/// <param name="Errors">Fehlerhafte Zeilen mit Zeilennummer und Grund; sie werden nicht geschrieben.</param>
/// <param name="UnknownTypes">Unbekannte Transaktionstypen der Quelle.</param>
/// <param name="Warnings">Hinweise ohne Abbruch (Zeitzone, Kontostand-Lücken, Duplikate aus anderer Quelle).</param>
public sealed record ImportReport(
    int RowsRead,
    int New,
    int Duplicates,
    int NeedsReview,
    IReadOnlyList<ImportError> Errors,
    IReadOnlyList<string> UnknownTypes,
    IReadOnlyList<string>? Warnings = null)
{
    public IReadOnlyList<string> Warnings { get; init; } = Warnings ?? [];

    /// <summary>Erste Buchung der Datei bzw. Beginn des abgerufenen Zeitfensters (UTC), auch wenn alle Zeilen schon vorhanden waren.</summary>
    public DateTimeOffset? PeriodFromUtc { get; init; }

    /// <summary>Letzte Buchung der Datei bzw. Ende des abgerufenen Zeitfensters (UTC).</summary>
    public DateTimeOffset? PeriodToUtc { get; init; }

    /// <summary>
    /// <c>true</c>, wenn die Quelle alle Buchungen des Zeitraums garantiert (vollständiger API-Abruf); bei Dateien <c>false</c>,
    /// dort gilt der Zeitraum von der ersten bis zur letzten Buchung.
    /// </summary>
    public bool PeriodComplete { get; init; }

    /// <summary>Teilbereich des Kontos, den die Datei abdeckt (z. B. „Spot“), siehe <see cref="IImporter.SectionOf"/>.</summary>
    public string? Section { get; init; }

    /// <summary><c>true</c>, wenn zu Beginn der Datei schon Bestand da war: Buchungen davor fehlen in dieser Datei.</summary>
    public bool HistoryMissing { get; init; }
}
