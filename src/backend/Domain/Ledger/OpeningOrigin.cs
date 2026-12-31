namespace KryptoSteuer.Domain.Ledger;

/// <summary>Woran die App erkennt, dass Coins da waren, deren Kauf in den Daten fehlt.</summary>
public enum OpeningOrigin
{
    /// <summary>Lag schon vor der ersten Buchung auf dem Konto.</summary>
    BeforeExport,
    /// <summary>Der Bestand steigt zwischen zwei Zeilen der Datei, ohne dass die Datei einen Zugang nennt.</summary>
    MissingRows,
    /// <summary>Kam aus einem Bereich der Plattform (z. B. Earn, Funding), dessen Käufe nicht im Export stehen.</summary>
    OtherArea,
    /// <summary>Zugang einer Buchung, die der Nutzer nur als geprüft bestätigt hat.</summary>
    ReviewedBooking,
    /// <summary>Kein Hinweis in den Daten; der Nutzer hat für den fehlenden Rest eines Abgangs selbst etwas angegeben. Gilt nur, solange der Rest wirklich fehlt.</summary>
    Unexplained,
    /// <summary>Guthaben im Futures-Bereich, das laut Kontostand da war, ohne dass eine Buchung es erklärt.</summary>
    FuturesWallet,
    /// <summary>Abgang (Menge negativ): Was laut Kontostand im Futures-Bereich verschwand, ohne dass eine Buchung es erklärt; meist fehlen Verluste aus der Zeit vor dem Export.</summary>
    FuturesLost,
}
