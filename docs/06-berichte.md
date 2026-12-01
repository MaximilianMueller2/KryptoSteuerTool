# Berichte (P25)

Der Jahresbericht liegt in drei Formaten vor. Alle drei werden aus denselben Daten (`TaxReportData`) erzeugt, die `ReportService` zusammenstellt;
die Renderer im Projekt `KryptoSteuer.Reports` formatieren nur.

| Format | Endpunkt | Inhalt |
|---|---|---|
| PDF (A4 quer, QuestPDF) | `GET /api/reports/{jahr}/pdf?name=&reform=&method=` | alle Abschnitte |
| Excel (ClosedXML) | `GET /api/reports/{jahr}/xlsx` | ein Blatt je Abschnitt, Beträge als Zahlen |
| CSV | `GET /api/reports/{jahr}/csv` | Einzelaufstellung, Semikolon, deutsches Zahlenformat, UTF-8 mit BOM |

`name` erscheint auf dem Deckblatt (optional, wird nicht gespeichert).

**Gespeicherte Steuermeldungen** (Formularstrecke) haben eigene Endpunkte, die die gespeicherten Angaben verwenden (Jahr, Verlustvortrag, andere Verkäufe,
Werbungskosten § 22, Reform-Schalter, Name):

| Endpunkt | Zweck |
|---|---|
| `POST /api/tax/preview` | Ergebnis eines Jahres mit Aufschlüsselung je Konto, ohne zu speichern |
| `POST /api/tax/filings` | Steuermeldung speichern (`request`, `label`, `taxpayerName`) |
| `GET /api/tax/filings`, `GET /api/tax/filings/{id}` | Liste bzw. Detail mit gespeichertem Ergebnis und `dataChanged` |
| `GET /api/tax/filings/{id}/pdf`, `.../xlsx`, `.../csv` | Gesamtreport zur Meldung |
| `GET /api/tax/filings/{id}/pdf?account={kontoId}` (ebenso `xlsx`, `csv`) | **Kontonachweis**: nur die Buchungen dieser Börse/Wallet |
| `GET /api/tax/filings/{id}/zip` | alle Dokumente: `Steuerreport-{jahr}-Gesamt.pdf/.xlsx`, `Einzelaufstellung-{jahr}-Gesamt.csv` und `Kontonachweis-{jahr}-{Konto}.pdf` je Konto mit Buchungen |
| `DELETE /api/tax/filings/{id}` | Meldung löschen (Audit-Eintrag; Buchungen bleiben) |

Eine Meldung speichert Parameter, Eingabe-Hash und Ergebnis-Snapshot. `dataChanged` vergleicht den Hash mit dem aktuellen Datenstand des Jahres; der Bericht wird
immer aus dem aktuellen Datenstand erzeugt, deshalb weist die Oberfläche auf geänderte Daten hin („Neu erstellen“).

## Ein Dokument je Börse (Kontonachweis)

Neben dem Gesamtreport gibt es für jedes Konto mit Buchungen im Jahr einen eigenen Nachweis. Er enthält dieselben Abschnitte, gefiltert auf das Konto:
Deckblatt mit Konto, Plattform und Land, **Beitrag dieses Kontos** (§ 23, § 22 Nr. 3, Futures), Einzelaufstellung, Einkünfte, Futures je Monat und je Buchung,
Bestand zum 31.12., offene Befunde dieses Kontos und die importierten Dateien dieses Kontos.

- Freigrenzen, Verlustvortrag und das steuerpflichtige Ergebnis gelten für die **Summe aller Konten** und stehen nur im Gesamtreport; der Nachweis sagt das ausdrücklich.
- Der Gesamtreport enthält die **Aufschlüsselung je Konto** (Verkäufe, Erlös, Kosten, davon Kaufgebühren, Verkaufsgebühren, Gewinn steuerpflichtig/steuerfrei,
  Einkünfte, Futures) mit einer Summenzeile; die Summen der Kontonachweise ergeben den Gesamtreport.
- Manuelle Korrekturen (Audit-Log) stehen nur im Gesamtreport, weil Entscheidungen oft zwei Konten betreffen (Transfers).
- Der Status Entwurf/final des Nachweises ist der Status der ganzen Meldung.

## Gebühren

Gebühren werden **nicht mitbesteuert**: Kaufgebühren erhöhen die Anschaffungskosten, Verkaufsgebühren mindern den Erlös (siehe `docs/05-steuerregeln.md`).
Damit das nachvollziehbar ist, weist die Einzelaufstellung (PDF, Excel, CSV) je Veräußerung **„davon Kaufgebühren“** (in den Anschaffungskosten enthalten)
und **„Verkaufsgebühren“** aus; die Zusammenfassung zeigt beide Summen für § 23.

## Abschnitte

1. **Deckblatt:** Name, Steuerjahr, Erstellungsdatum, Regelsatz-Version, Verbrauchsfolge, Kursquellen, Status Entwurf oder final, Hash der Eingabedaten.
   Offene Befunde machen den Bericht zum **Entwurf**; erst ohne offene Befunde steht dort „final“.
2. **Zusammenfassung zum Eintragen:** Anlage SO (§ 23 und § 22 Nr. 3) mit Hinweis zur Freigrenze, Anlage KAP (Futures) und ein Hinweis zu Wertpapieren.
   Danach die **Aufschlüsselung je Konto** (nur Gesamtreport).
3. **Einzelaufstellung** aller Veräußerungen des Jahres mit Kauf- und Verkaufsgebühren.
4. **Laufende Einkünfte** je Zufluss mit Kurs und Quelle.
4a. **Futures je Monat** (realisiert, Funding, Gebühren, Liquidationen, netto) und im Excel zusätzlich jede einzelne Futures-Buchung.
5. **Bestand zum 31.12.** je Konto mit Lots, Restkosten, Regime Alt/Neu und „steuerfrei ab“.
6. **Manuelle Korrekturen** aus dem Audit-Log (Entscheidungen der Review-Queue) mit Begründung.
7. **Quellen:** festgeschriebene Importdateien mit SHA-256 und Zeitraum der Buchungen.

## Regeln

- **Berechnung bis Jahresende:** Der Bericht rechnet nur mit Buchungen bis zum 31.12. (Europe/Berlin) des Jahres. Dadurch entspricht der Bestand dem 31.12., und
  Befunde aus späteren Jahren machen den Bericht nicht zum Entwurf. Berechnungsläufe und Steuermeldungen rechnen ebenso, daher stimmen die Hashes überein.
- **Anlage SO § 23:** Veräußerungspreis, Anschaffungskosten, Gebühren und Gewinn sind die Summen der **steuerpflichtigen** Zeilen der Einzelaufstellung (gerundet);
  steuerfreie Veräußerungen nach Ablauf der Frist erscheinen nur in der Einzelaufstellung.
- **Rundung:** kaufmännisch auf den Cent, erst in der Ausgabe. Die Summen sind die Summen der gerundeten Zeilen und stimmen daher auf den Cent mit der
  Einzelaufstellung überein (Integrationstest vergleicht Excel, CSV und API).
- **Lizenz:** QuestPDF wird mit der Community-Lizenz genutzt (kostenlos für Privatpersonen und kleine Unternehmen).
- Die App ersetzt keine Steuerberatung; jede Seite des PDFs trägt diesen Hinweis.

## Noch offen

- Wertpapiere (P20): nur ein Hinweistext, keine Auswertung. Reform-Abschnitt (Neu-Krypto) fehlt im Bericht, solange der Regelsatz aus ist.
- ELSTER-Ausfüllhilfe mit Zeilennummern je Vordruck und Kopier-Knopf (P26) folgt; die Zeilen müssen vorher mit dem amtlichen Vordruck abgeglichen werden.
