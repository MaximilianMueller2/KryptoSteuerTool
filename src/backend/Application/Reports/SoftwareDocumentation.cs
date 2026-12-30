using System.Reflection;

namespace KryptoSteuer.Application.Reports;

/// <summary>
/// Beschreibung des Programms selbst (P27): Aufbau, Weg der Daten, Schutz vor Änderungen, Kontrollen und Betrieb. Sie steht neben
/// <see cref="ProcedureDocumentation"/>, das für ein Jahr sagt, wie gerechnet wurde. Gegliedert ist sie nach den vier Teilen, die die GoBD für
/// Unternehmen nennen (Rz. 152); für Privatpersonen gelten die GoBD nicht. Jeder Satz muss zum Code passen: Wer etwas davon ändert, ändert ihn mit.
/// </summary>
public static class SoftwareDocumentation
{
    /// <summary>
    /// Kennung des Rechenkerns. Der Compiler bildet sie aus dem Programmcode; eine geänderte Kennung heißt, dass der Kern neu gebaut wurde.
    /// </summary>
    public static string EngineId { get; } = typeof(KryptoSteuer.TaxEngine.TaxEngineAssembly).Assembly.ManifestModule.ModuleVersionId.ToString("N")[..12];

    private static string Runtime { get; } =
        typeof(SoftwareDocumentation).Assembly.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>()?.FrameworkDisplayName ?? ".NET";

    public static IReadOnlyList<ProcedureSection> Build(string ruleSet) =>
    [
        new("1. Allgemeine Beschreibung",
        [
            $"„{ProductName.Full}“ ({ProductName.Short}) ist ein Programm für eine einzelne Person. Es läuft auf deren eigenem Rechner und ist nur dort erreichbar. Es sammelt Buchungen von Börsen, Brokern und Wallets, berechnet daraus die steuerlichen Ergebnisse und erzeugt diese Unterlagen. Es handelt nicht, bewegt kein Geld und übermittelt nichts an das Finanzamt.",
            "Dieses Dokument beschreibt das Programm. Wie die Zahlen eines Jahres ermittelt wurden, steht im Steuerreport im Abschnitt „Verfahrensdokumentation“.",
            "Die GoBD richten sich in erster Linie an Unternehmen; für Kryptowerte im Privatvermögen ist eine Verfahrensdokumentation nicht vorgeschrieben. Die Gliederung folgt trotzdem den dort genannten vier Teilen, damit Prüfende sie wiedererkennen. Das Programm ist weder zertifiziert noch amtlich geprüft.",
        ]),
        new("2. Anwendung: der Weg einer Buchung",
        [
            "Erfassen: Buchungen kommen aus den Exportdateien der Anbieter oder über deren Schnittstelle mit reinem Leserecht. Vor der Übernahme zeigt das Programm bei Dateien eine Vorschau mit Zahl der Zeilen, Doppelten und Fehlern.",
            "Zuordnen: Jede Zeile wird nach festen Regeln je Anbieter in eine Buchung übersetzt. Zeilen, die das Programm nicht sicher deuten kann, werden als Buchung zur Prüfung geführt oder im Importbericht genannt.",
            "Klären: Was für die Berechnung fehlt, etwa ein Kurs, ein Kaufbeleg oder das Gegenstück einer Überweisung, erscheint als offener Befund. Darüber entscheidet der Nutzer; das Programm setzt nie von sich aus 0 EUR an.",
            "Rechnen und ausgeben: Der Rechenkern ermittelt das Ergebnis des Jahres. Report, Tabellen und Kontonachweise entstehen aus demselben Ergebnis. Solange Befunde offen sind, tragen sie den Vermerk „Entwurf“.",
        ]),
        new("3. Technik: Aufbau",
        [
            $"Das Programm besteht aus einer Oberfläche im Browser, einem Dienst ({Runtime}) und einer Datenbank (PostgreSQL). Alle Teile laufen in Containern auf dem Rechner des Nutzers.",
            "Der Rechenkern ist vom Rest getrennt: Er kennt weder Datenbank noch Internet noch Uhrzeit. Er erhält Buchungen, Kurse und Einstellungen und gibt das Ergebnis zurück. Gleiche Eingaben führen deshalb immer zum gleichen Ergebnis.",
            $"Steuerliche Werte und Fristen stehen in einem Regelsatz mit Versionsnummer. Für diese Unterlagen galt {ruleSet}, Kennung des Rechenkerns {EngineId}. Eine andere Kennung bedeutet, dass der Rechenkern neu gebaut wurde.",
            "Beträge und Mengen werden als Dezimalzahlen gerechnet, nicht als Gleitkommazahlen. Zeitpunkte sind in UTC gespeichert; Steuertage gelten nach deutscher Zeit.",
        ]),
        new("4. Technik: Unveränderbarkeit und Nachvollziehbarkeit",
        [
            "Originaldatei: Jede übernommene Datei und jede übernommene Antwort einer Schnittstelle bleibt unverändert gespeichert, mit SHA-256-Prüfsumme und Zeitpunkt der Übernahme. Übernommene Importe lassen sich nicht einzeln löschen, Konten mit Buchungen ebenfalls nicht.",
            "Rohzeile: Jede Buchung verweist auf ihre ursprüngliche Zeile. Das Programm verweigert das Ändern und einzelne Löschen von Rohzeilen.",
            "Entscheidungen: Angaben des Nutzers sind eigene Einträge neben den Rohdaten. Jede Entscheidung und jede Rücknahme steht mit Zeitpunkt, Begründung sowie Stand davor und danach in einem Protokoll; der Report führt sie auf.",
            "Berechnungen: Zu jeder gespeicherten Berechnung hält das Programm Einstellungen, Regelsatz, Prüfsumme der Eingaben und das Ergebnis fest. Haben sich die Daten seither geändert, weist es darauf hin.",
            "Grenzen: Der Nutzer kann seinen gesamten Datenbestand löschen (Recht an den eigenen Daten). Als Betreiber hat er außerdem Zugriff auf die Datenbank selbst. Das Programm verhindert also versehentliche Änderungen, es ist kein versiegelter Speicher. Belegkraft haben die Originaldateien der Anbieter und ihre Prüfsummen.",
        ]),
        new("5. Kontrollen im Programm",
        [
            "Doppelte Buchungen: Erkannt über die Nummer des Anbieters, sonst über den Inhalt der Zeile. Liefern Datei und Schnittstelle dieselbe Buchung, zählt sie einmal.",
            "Vollständigkeit: Das Programm zeigt je Konto, bis wann Buchungen vorliegen, und meldet Lücken. Bei Dateien von Bitget vergleicht es zusätzlich die dort genannten Kontostände mit den errechneten.",
            "Fehlbestände: Wird mehr veräußert, als angeschafft wurde, entsteht ein Befund statt eines Gewinns mit Anschaffungskosten 0 EUR.",
            "Überweisungen: Auszahlung und Eingang müssen in Coin, Menge und Zeitraum zusammenpassen. Was übrig bleibt, wird nicht als Verkauf oder Einnahme unterstellt, sondern gefragt.",
            "Kurse: Jeder verwendete Kurs steht mit Quelle und Zeitpunkt im Kursnachweis.",
        ]),
        new("6. Prüfung und Änderung des Programms",
        [
            "Der Rechenkern wird mit festen Beispielfällen geprüft, deren Ergebnis von Hand nachgerechnet ist, dazu mit Regeln, die für beliebige Buchungen gelten müssen (zum Beispiel: Es wird nie mehr verbraucht, als vorhanden ist). Vor jeder neuen Fassung laufen alle Prüfungen automatisch; schlägt eine fehl, wird die Fassung nicht übernommen.",
            "Alle Änderungen am Programm sind mit Zeitpunkt und Beschreibung in einer Versionsverwaltung festgehalten. Eine geänderte Steuerregel wird in Beschreibung, Programm und Beispielfällen gemeinsam geändert.",
            "Nicht jede Anbindung wurde mit einem echten Konto geprüft. Ob die Buchungen vollständig übernommen sind, zeigt der Vergleich der Bestandsentwicklung mit dem Kontostand des Anbieters.",
        ]),
        new("7. Betrieb, Sicherung und Zugriff",
        [
            "Zugriff: Das Programm nimmt nur Verbindungen vom eigenen Rechner an; andere Webseiten im Browser können es nicht ansprechen. Eine eigene Anmeldung hat es nicht, es schützt die Anmeldung am Rechner.",
            "Zugangsdaten zu Börsen sind verschlüsselt gespeichert, brauchen nur Leserechte und erscheinen in keiner Ausgabe.",
            "Sicherung: Für Datenbank und Schlüssel liegen Skripte zum Sichern und Wiederherstellen bei. Ausführen und Aufbewahren ist Sache des Nutzers.",
            "Aufbewahrung: Das Unterlagenpaket enthält alles, um das Ergebnis ohne das Programm nachzuvollziehen, in üblichen Formaten (PDF, Excel, CSV, Originaldateien). Die Prüfsummen zeigen, ob eine Datei später verändert wurde.",
        ]),
    ];
}
