using System.Globalization;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Rules;

namespace KryptoSteuer.Application.Reports;

/// <summary>
/// Verfahrensdokumentation für den Bericht: beschreibt, wie Daten erfasst und Ergebnisse ermittelt wurden. Der Text folgt den
/// tatsächlichen Einstellungen der Berechnung (Verbrauchsfolge, Netzwerkgebühren, Airdrops, Reform-Regelsatz, Freigrenzen).
/// </summary>
public static class ProcedureDocumentation
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public static IReadOnlyList<ProcedureSection> Build(int year, TaxEngineInput input, decimal freigrenze23, decimal freigrenze22)
    {
        var s = input.Settings;
        string Eur(decimal v) => v.ToString("N2", De) + " EUR";
        var method = s.Method == ConsumptionMethod.Fifo
            ? "FIFO (first in, first out) getrennt je Konto: Bei jeder Veräußerung gelten die ältesten noch vorhandenen Bestände dieses Kontos (Börse, Broker, Wallet) als zuerst veräußert."
            : "Durchschnittsmethode getrennt je Konto: Die Anschaffungskosten eines Kontos werden als gleitender Durchschnitt fortgeführt.";

        return
        [
            new("Zweck und Umfang",
            [
                $"Diese Unterlagen dokumentieren die Ermittlung der Einkünfte aus Kryptowerten für das Steuerjahr {year}. Erfasst sind alle Konten des Kontenverzeichnisses.",
                $"Gerechnet wird mit allen Buchungen seit Beginn der Aufzeichnungen bis zum 31.12.{year}. Dadurch sind Anschaffungsdaten und -kosten aus Vorjahren enthalten; Buchungen nach dem Jahresende beeinflussen das Ergebnis nicht.",
            ]),
            new("Datenerfassung und Unveränderbarkeit",
            [
                "Die Buchungen stammen aus den Original-Exportdateien der Plattformen (CSV) bzw. aus deren Programmierschnittstelle. Jede Quelldatei wird unverändert gespeichert und über ihre SHA-256-Prüfsumme identifiziert (Anhang „Importierte Quellen“, Ordner „Rohdaten“).",
                "Jede Rohzeile bleibt erhalten. Doppelt importierte Buchungen werden über die Transaktions-ID der Plattform erkannt und nur einmal gezählt.",
                "Korrekturen verändern keine Rohdaten. Sie werden als eigene Entscheidung mit Datum und Begründung protokolliert (Abschnitt „Manuelle Korrekturen und Entscheidungen“).",
            ]),
            new("Zeitpunkte und Haltefrist (§ 23 Abs. 1 Satz 1 Nr. 2 EStG)",
            [
                "Zeitstempel werden in UTC gespeichert. Kalendertag, Steuerjahr und Haltefrist werden nach deutscher Zeit (Europe/Berlin) bestimmt.",
                "Die Frist beginnt mit der Anschaffung (Vertragsabschluss). Eine Veräußerung ist steuerfrei, wenn zwischen Anschaffung und Veräußerung mehr als ein Jahr liegt; die Einzelaufstellung nennt dazu je Verkauf Anschaffungs- und Veräußerungsdatum sowie die Haltetage.",
            ]),
            new("Verbrauchsfolge",
            [
                method,
                "Die Methode wird in allen Jahren gleich angewendet. Jede Zeile der Einzelaufstellung nennt die Buchung, mit der der verbrauchte Bestand angeschafft wurde (Spalte „Anschaffung (ID)“).",
            ]),
            new("Tausch, Zahlungen und Wrapping",
            [
                "Ein Tausch von Kryptowerten gegeneinander oder gegen Stablecoins, das Bezahlen mit Kryptowerten und Wrapping gelten als Veräußerung des hingegebenen und Anschaffung des erhaltenen Werts.",
                "Veräußerungspreis und neue Anschaffungskosten sind der EUR-Wert zum Zeitpunkt des Tauschs.",
            ]),
            new("Gebühren",
            [
                "Kaufgebühren sind Anschaffungsnebenkosten und in den Anschaffungskosten enthalten (Spalte „davon Kaufgebühren“). Verkaufsgebühren sind Veräußerungskosten und mindern den Gewinn (Spalte „Verkaufsgebühren“). Gebühren werden damit nicht mitbesteuert.",
                "Eine Gebühr im erhaltenen Coin mindert die angeschaffte Menge; eine Gebühr im hingegebenen Coin erhöht die veräußerte Menge. Eine Gebühr in einem dritten Coin ist ein eigener Abgang dieses Coins zum Marktwert. Eine Gebühr auf laufende Einkünfte mindert den Bestand, nicht die Einnahme.",
                s.NetworkFees == NetworkFeeTreatment.NeutralWithoutProceeds
                    ? "Netzwerkgebühren bei Transfers zwischen eigenen Konten werden als Abgang ohne Erlös behandelt (steuerlich neutral)."
                    : "Netzwerkgebühren bei Transfers zwischen eigenen Konten werden als Veräußerung zum Marktwert behandelt.",
            ]),
            new("Transfers zwischen eigenen Konten",
            [
                "Transfers zwischen eigenen Konten sind keine Veräußerung. Anschaffungsdatum und Anschaffungskosten gehen mit auf das Zielkonto über.",
                $"Auszahlung und Eingang werden automatisch zugeordnet, wenn Coin, Menge (abzüglich Netzwerkgebühr, Toleranz {s.TransferAmountTolerance.ToString("P0", De)}) und Zeitraum ({s.TransferWindow.TotalHours.ToString("0", De)} Stunden) passen. Andernfalls entscheidet der Steuerpflichtige im Prüfschritt mit Begründung. Alle Transfers des Jahres stehen im Abschnitt „Transfers zwischen eigenen Konten“.",
            ]),
            new("Bestände ohne Kaufbeleg",
            [
                "Nennt der Export einer Plattform schon vor der ersten Buchung eines Coins einen Bestand, fehlt der Kauf in den Daten. Dasselbe gilt, wenn der Bestand laut Datei später ohne Buchung steigt, wenn Coins aus einem nicht exportierten Bereich der Plattform kommen oder wenn mehr abging, als die Daten erklären. Anschaffungskosten von 0 EUR werden nie automatisch angesetzt, sondern nur, wenn der Steuerpflichtige diese für ihn ungünstigste Annahme ausdrücklich wählt. Alle Fälle stehen einzeln im Abschnitt „Bestände ohne Kaufbeleg“.",
                "USD-Stablecoins werden mit dem Referenzkurs der EZB am Tag der ersten Buchung angesetzt. Bei anderen Coins gelten die Angaben des Steuerpflichtigen zu Kaufdatum und Kaufpreis; sind sie nicht bekannt, wird mit dem Börsenkurs zum Zeitpunkt des ersten Nachweises geschätzt.",
                "Ist das Kaufdatum unbekannt, beginnt die Haltefrist erst an dem Tag, an dem der Bestand nachweislich vorhanden war. Eine Steuerfreiheit wegen längerer Haltedauer wird damit nicht beansprucht, solange sie nicht belegt ist.",
            ]),
            new("Laufende Einkünfte (§ 22 Nr. 3 EStG)",
            [
                "Staking, Lending, Zinsen und vergleichbare Zuflüsse werden mit dem EUR-Marktwert im Zeitpunkt des Zuflusses angesetzt. Dieser Wert ist zugleich die Anschaffung der zugeflossenen Einheiten.",
                s.Airdrops == AirdropTreatment.WithoutConsideration
                    ? "Airdrops ohne Gegenleistung sind keine Einkünfte. Die Einheiten werden mit Anschaffungskosten von 0 EUR geführt, die Haltefrist beginnt mit dem Eingang."
                    : "Airdrops werden als Einkünfte mit Gegenleistung behandelt und mit dem Marktwert bei Zufluss angesetzt.",
                $"Freigrenze: Einkünfte unter {Eur(freigrenze22)} im Jahr bleiben steuerfrei; wird sie erreicht, ist der gesamte Betrag steuerpflichtig.",
            ]),
            new("Airdrops, Hard Forks, DeFi und Umstellungen",
            [
                "Diese Vorgänge stehen einzeln im Abschnitt „Besondere Vorgänge“, jeweils mit der angewendeten Behandlung. Erkannt werden sie an der Buchungsart und am Vermerk der Quelle; was die Plattform nicht als solches bezeichnet, erscheint dort unter seiner allgemeinen Buchungsart.",
                "Bei einem Hard Fork werden die Anschaffungskosten des ursprünglichen Coins nicht automatisch auf den neuen Coin aufgeteilt. Der neue Coin wird wie ein Airdrop geführt; eine abweichende Aufteilung ist gesondert zu erklären.",
                "Vorgänge bei DeFi (zum Beispiel Einlagen in einen Liquiditätspool) werden nach ihrer Buchungsart behandelt: Wird ein Token gegen einen anderen getauscht, ist das eine Veräußerung.",
            ]),
            new("Futures und Termingeschäfte",
            [
                "Das Ergebnis von Futures wird getrennt von privaten Veräußerungsgeschäften ermittelt; eine Haltefrist gibt es dafür nicht. Realisierte Gewinne und Verluste, Funding-Zahlungen, Handelsgebühren und Liquidationen werden je Buchung mit dem EUR-Kurs des Buchungstags umgerechnet und als Einkünfte aus Kapitalvermögen (Anlage KAP) zusammengefasst.",
                "Abgerechnet wird in Coins, meist in USDT. Deshalb verändert das Ergebnis auch den Bestand: Je Konto, Coin und Tag wird die Summe aus Gewinn, Verlust, Gebühren und Funding gebildet. Ein Überschuss ist eine Anschaffung zum Kurs des Tages mit eigener Haltefrist. Ein Fehlbetrag wurde mit vorhandenen Coins bezahlt und ist ein Abgang zum Marktwert (§ 23 EStG); angesetzt wird dort nur der Unterschied zwischen Marktwert und Anschaffungskosten dieser Coins, der Verlust selbst zählt allein in der Anlage KAP.",
                "Diese Behandlung überträgt die Regel für das Bezahlen mit Kryptowerten (BMF-Schreiben vom 06.03.2025) auf Futures. Eine ausdrückliche Aussage der Finanzverwaltung dazu ist nicht bekannt.",
            ]),
            new("EUR-Kurse",
            [
                "Buchungen in EUR werden mit ihrem EUR-Betrag angesetzt. Für andere Währungen und USD-Stablecoins gilt der Referenzkurs der Europäischen Zentralbank des Tages; für andere Werte der Kurs einer Börse zum Zeitpunkt der Buchung, zuerst der Börse, bei der das Konto geführt wird (Minutenkurs, sonst Stunden- oder Tageskurs). Futures, die in einem anderen Coin als einem USD-Stablecoin abgerechnet werden, werden mit dem Tageskurs dieses Coins umgerechnet. Kurse in USDT werden mit dem Referenzkurs der EZB in EUR umgerechnet.",
                "Wurde ein Coin zum Zeitpunkt der Buchung nicht gehandelt, gilt der zeitlich nächste Kurs höchstens drei Tage davor oder danach; die Quelle nennt dann dessen Zeitpunkt. Von Hand eingetragene Kurse sind mit der angegebenen Quelle aufgeführt.",
                "Tageskurse der EZB gelten bis zum nächsten veröffentlichten Kurs, höchstens fünf Tage (Wochenenden und Feiertage); Kurse anderer Werte höchstens eine Stunde. Fehlt ein Kurs, wird nie 0 EUR angenommen; die Buchung bleibt als offener Befund stehen.",
                "Alle verwendeten Kurse stehen mit Quelle und Kursdatum im Kursnachweis.",
            ]),
            new("Freigrenze und Verluste (§ 23 Abs. 3 EStG)",
            [
                $"Beträgt der Gesamtgewinn aus privaten Veräußerungsgeschäften im Jahr weniger als {Eur(freigrenze23)}, bleibt er steuerfrei; sonst ist der gesamte Gewinn steuerpflichtig.",
                "Verluste werden nur mit Gewinnen aus privaten Veräußerungsgeschäften verrechnet. Ein Verlustvortrag aus dem Vorjahr wird nach Angabe des Steuerpflichtigen berücksichtigt.",
            ]),
            new("Vollständigkeit und Abstimmung",
            [
                "Die Bestandsentwicklung zeigt je Konto und Coin: Anfangsbestand + Zugänge − Abgänge = Endbestand zum 31.12. Der Endbestand lässt sich mit dem Kontoauszug der Plattform abgleichen.",
                "Ab dem Jahr 2026 melden Anbieter von Kryptowerte-Dienstleistungen Jahressummen je Coin an die Finanzverwaltung (KStTG). Der Abschnitt „Abgleich mit Meldungen der Anbieter“ stellt die entsprechenden Summen aus den eigenen Buchungen gegenüber; er dient nur dem Vergleich und geht nicht in die Berechnung ein.",
                "Sachverhalte, die nicht sicher berechnet werden können (fehlender Kurs, Ein- oder Auszahlung ohne Gegenstück, unbekannte Buchungsart), werden als offene Befunde aufgeführt. Der Bericht trägt erst ohne offene Befunde den Status „final“.",
            ]),
            new("Privatvermögen",
            [
                "Die Berechnung gilt für Kryptowerte im Privatvermögen. Für Betriebsvermögen gelten andere Regeln (keine Haltefrist, keine Freigrenze) und strengere Aufzeichnungspflichten (GoBD); dafür sind diese Unterlagen keine Gewinnermittlung. Tabellen und Originaldateien können als Belege in eine Buchführung übernommen werden.",
            ]),
            new("Rechenweise und Software",
            [
                "Gerechnet wird mit Dezimalzahlen ohne Zwischenrundung; gerundet wird erst in der Ausgabe kaufmännisch auf den Cent. Summen sind Summen der gerundeten Zeilen und stimmen daher auf den Cent mit der Einzelaufstellung überein.",
                $"Die Berechnung erfolgte mit dem selbst betriebenen Programm „{ProductName.Full}“ ({ProductName.Short}), Regelsatz {input.Law.Id}@{input.Law.Version}. Der Hash der Eingabedaten auf dem Deckblatt kennzeichnet den Datenstand eindeutig.",
                s.ApplyReform2027
                    ? "Der Regelsatz für den Reform-Entwurf (Anschaffungen nach dem 31.12.2026) wurde angewendet."
                    : "Der Reform-Entwurf zur Besteuerung von Kryptowerten ist nicht angewendet; es gilt das geltende Recht.",
            ]),
        ];
    }
}
