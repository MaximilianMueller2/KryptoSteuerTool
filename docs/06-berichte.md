# Berichte (P25)

Der Jahresbericht liegt in drei Formaten vor. Alle drei werden aus denselben Daten (`TaxReportData`) erzeugt, die `ReportService` zusammenstellt;
die Renderer im Projekt `KryptoSteuer.Reports` formatieren nur.

| Format | Endpunkt | Inhalt |
|---|---|---|
| PDF (A4 quer, QuestPDF) | `GET /api/reports/{jahr}/pdf?name=&reform=&method=` | alle Abschnitte |
| Excel (ClosedXML) | `GET /api/reports/{jahr}/xlsx` | ein Blatt je Abschnitt, Beträge als Zahlen |
| CSV | `GET /api/reports/{jahr}/csv` | Einzelaufstellung, Semikolon, deutsches Zahlenformat, UTF-8 mit BOM |

`name` erscheint auf dem Deckblatt (optional, wird nicht gespeichert).

**Gespeicherte Krypto-Reports** (Formularstrecke) haben eigene Endpunkte, die die gespeicherten Angaben verwenden (Jahr, Verlustvortrag, andere Verkäufe,
Werbungskosten § 22, Reform-Schalter, Name):

| Endpunkt | Zweck |
|---|---|
| `POST /api/tax/preview` | Ergebnis eines Jahres mit Aufschlüsselung je Konto, ohne zu speichern |
| `POST /api/tax/filings` | Krypto-Report speichern (`request`, `label`, `taxpayerName`) |
| `GET /api/tax/filings`, `GET /api/tax/filings/{id}` | Liste bzw. Detail mit gespeichertem Ergebnis und `dataChanged` |
| `GET /api/tax/filings/{id}/pdf`, `.../xlsx`, `.../csv` | Gesamtreport |
| `GET /api/tax/filings/{id}/pdf?account={kontoId}` (ebenso `xlsx`, `csv`) | **Kontonachweis**: nur die Buchungen dieser Börse/Wallet |
| `GET /api/tax/filings/{id}/zip` | **Unterlagenpaket** fürs Finanzamt (siehe unten) |
| `DELETE /api/tax/filings/{id}` | Report löschen (Audit-Eintrag; Buchungen bleiben) |

Ein Krypto-Report speichert Parameter, Eingabe-Hash und Ergebnis-Snapshot. `dataChanged` vergleicht den Hash mit dem aktuellen Datenstand des Jahres; der Bericht wird
immer aus dem aktuellen Datenstand erzeugt, deshalb weist die Oberfläche auf geänderte Daten hin („Neu erstellen“).

## Unterlagenpaket fürs Finanzamt (ZIP)

Ziel: Das Finanzamt kann jede Zahl ohne Rückfrage nachvollziehen – vom Ergebnis über die einzelne Veräußerung bis zur Originalzeile der Börse.

| Datei | Inhalt |
|---|---|
| `01-Anschreiben-{jahr}.pdf` | Begleitschreiben: Ergebnis je Anlage, Konten mit Kennung, Ermittlung in Kürze, Anlagenverzeichnis. Bei offenen Punkten rot als ENTWURF markiert. |
| `02-Steuerreport-{jahr}-Gesamt.pdf` | Gesamtreport mit allen Abschnitten (unten) |
| `03-…`, `04-…` `Kontonachweis-{jahr}-{Konto}.pdf` | ein Nachweis je Konto mit Buchungen im Jahr oder Beitrag zum Ergebnis |
| `…-Verfahrensdokumentation-Software.pdf` | Beschreibung des Programms (P27, unten) |
| `Tabellen/Steuerreport-{jahr}-Gesamt.xlsx`, `Tabellen/Einzelaufstellung-{jahr}-Gesamt.csv` | dieselben Daten als Tabellen |
| `Datenbestand/Datenbestand-{Konto}-bis-{datum}.csv` | je Konto jede Buchung aller Jahre aus Dateien und API-Abrufen, zusammengeführt und ohne Duplikate, mit Herkunft je Zeile (Aufbau: `docs/04-importe.md`, Datenbestand) |
| `Rohdaten/{Konto}/{Datei}` | alle festgeschriebenen Originaldateien der Konten (CSV-Exporte, Bitget-API-Abrufe), byte-gleich |
| `Pruefsummen-SHA256.txt` | SHA-256 jeder Datei im Paket, prüfbar mit `sha256sum -c Pruefsummen-SHA256.txt` |

Die **Kennung** je Konto (Kunden-ID/UID, Depotnummer, Wallet-Adresse) pflegt man im Schritt „Zusatzangaben“ von „Krypto prüfen“
(`PATCH /api/accounts/{id}` mit `identifier`, `country`, außerdem `name`, `type`, `subAccount`; Seite „Konten“). Sie steht im Kontenverzeichnis, im Anschreiben und auf dem Deckblatt des Kontonachweises.

## Verfahrensdokumentation der Software (P27)

Der Report sagt, wie die Zahlen eines Jahres entstanden (`ProcedureDocumentation`). Das eigene PDF beschreibt das Programm (`SoftwareDocumentation`, `SoftwareDocumentationRenderer`):
Zweck, Weg einer Buchung, Aufbau, Unveränderbarkeit, Kontrollen, Prüfung und Änderung, Betrieb und Sicherung. Entschieden am 30.12.2026:

- **Gliederung nach den GoBD** (Rz. 152: allgemeine Beschreibung, Anwendung, Technik, Betrieb), weil Prüfende sie kennen. Pflicht ist das für Privatvermögen nicht, und das Dokument sagt es.
- **Grenzen stehen darin:** keine Zertifizierung, keine amtliche Prüfung, kein versiegelter Speicher, weil der Nutzer selbst Betreiber der Datenbank ist. Belegkraft haben die Originaldateien.
- **Kennung des Rechenkerns:** zwölf Zeichen, die der Compiler aus dem Programmcode bildet, dazu Regelsatz und Version. Eine andere Kennung heißt, dass der Kern neu gebaut wurde.
- **Jeder Satz muss zum Code passen.** Wer Import, Rohdaten, Protokoll oder Betrieb ändert, liest den Text mit.

## Ein Dokument je Börse (Kontonachweis)

Neben dem Gesamtreport gibt es für jedes Konto mit Buchungen im Jahr einen eigenen Nachweis. Er enthält dieselben Abschnitte, gefiltert auf das Konto:
Deckblatt mit Konto, Plattform und Land, **Beitrag dieses Kontos** (§ 23, § 22 Nr. 3, Futures), Einzelaufstellung, Einkünfte, Futures je Monat und je Buchung,
Bestand zum 31.12., offene Befunde dieses Kontos und die importierten Dateien dieses Kontos.

- Freigrenzen, Verlustvortrag und das steuerpflichtige Ergebnis gelten für die **Summe aller Konten** und stehen nur im Gesamtreport; der Nachweis sagt das ausdrücklich.
- Der Gesamtreport enthält die **Aufschlüsselung je Konto** (Verkäufe, Erlös, Kosten, davon Kaufgebühren, Verkaufsgebühren, Gewinn steuerpflichtig/steuerfrei,
  Einkünfte, Futures) mit einer Summenzeile; die Summen der Kontonachweise ergeben den Gesamtreport.
- Manuelle Korrekturen (Audit-Log) stehen nur im Gesamtreport, weil Entscheidungen oft zwei Konten betreffen (Transfers).
- Der Status Entwurf/final des Nachweises ist der Status des ganzen Reports.

## Gebühren

Gebühren werden **nicht mitbesteuert**: Kaufgebühren erhöhen die Anschaffungskosten, Verkaufsgebühren mindern den Erlös (siehe `docs/05-steuerregeln.md`).
Damit das nachvollziehbar ist, weist die Einzelaufstellung (PDF, Excel, CSV) je Veräußerung **„davon Kaufgebühren“** (in den Anschaffungskosten enthalten)
und **„Verkaufsgebühren“** aus; die Zusammenfassung zeigt beide Summen für § 23.

## Abschnitte

1. **Deckblatt:** Name, Steuerjahr, Erstellungsdatum, Regelsatz-Version, Verbrauchsfolge, Kursquellen, Status Entwurf oder final, Hash der Eingabedaten.
   Offene Befunde machen den Bericht zum **Entwurf**; erst ohne offene Befunde steht dort „final“.
2. **Zusammenfassung zum Eintragen:** Anlage SO (§ 23 und § 22 Nr. 3) mit Hinweis zur Freigrenze, Anlage KAP (Futures) und ein Hinweis zu Wertpapieren.
   Danach die **Aufschlüsselung je Konto** (nur Gesamtreport).
   Außerdem das **Kontenverzeichnis**: Konto, Plattform, Land, Art, Kennung, Zeitraum der Daten, Buchungen im Jahr, Datenquellen.
3. **Einzelaufstellung** aller Veräußerungen des Jahres mit Kauf- und Verkaufsgebühren, Behandlung im Klartext, Verkaufs-ID und **Anschaffung (ID)**
   (die Buchung, mit der das verbrauchte Lot angeschafft wurde; bei Transfers die ursprüngliche Anschaffung).
4. **Laufende Einkünfte** je Zufluss mit Kurs und Quelle.
4a. **Futures je Monat** (realisiert, Funding, Gebühren, Liquidationen, netto) und im Excel zusätzlich jede einzelne Futures-Buchung.
5. **Bestand zum 31.12.** je Konto mit Lots, Restkosten, Regime Alt/Neu und „steuerfrei ab“.
5a. **Transfers zwischen eigenen Konten:** Datum, Coin, von/nach, gesendet/angekommen, Netzwerkgebühr, Zuordnung (automatisch mit Konfidenz oder Entscheidung
   mit Begründung) und die IDs beider Seiten.
5b. **Bestandsentwicklung** je Konto und Coin aus den Buchungen: Anfang 01.01. + Käufe/Tausch + Zuflüsse + Einzahlungen − Verkäufe/Tausch − Auszahlungen − Gebühren
   ± Futures = Ende 31.12., daneben der Bestand laut Berechnung (Lots). Abweichungen werden mit Hinweis markiert (z. B. Eingang ohne Gegenstück). Hinweise zu Futures, die nichts aufhalten, stehen getrennt von den offenen Befunden unter „Hinweise zu den Daten“.
   Eingänge aus Entscheidungen „Transfer auf eigenes Konto“ zählen im Zielkonto als Einzahlung. Ohne Fiat und Wertpapiere.
5b2. **Bestände ohne Kaufbeleg:** Coins, die vor dem ersten Export schon da waren oder später ohne Kauf auftauchten, mit Menge, Herkunft laut Datei, Zeitpunkt, angesetztem
   Kaufdatum und Betrag und der Grundlage (EZB-Kurs, Schätzung, eigene Angabe oder 0 € als ungünstigste Annahme). Sie zählen in der Bestandsentwicklung als eigener Posten.
5c. **Nicht-Krypto-Buchungen (nicht Teil dieser Berechnung):** je Konto und Bereich (Wertpapiere: Käufe und Verkäufe; Wertpapiere: Ein- und
   Ausbuchungen, Prämien; Dividenden; Zinsen; Steuern; Euro-Ein- und Auszahlungen; Gebühren; zur Prüfung; ignoriert, z. B. Kartenzahlungen; Sonstige)
   die Anzahl und die Summen der Euro-Beine (`NonCryptoSummary`). Nicht-Krypto ist eine Buchung ohne Krypto- oder Stablecoin-Bein. Sie dient der
   Übersicht und Vollständigkeit; Wertpapiere und Kapitalerträge gehören in die Anlage KAP (Jahressteuerbescheinigung des Brokers).
5c2. **Besondere Vorgänge** (nur wenn es welche gibt, `SpecialEvents`): Airdrops, Hard Forks, DeFi, Umstellungen und Wrapping mit der angewendeten Behandlung. Erkannt an
   Buchungsart und Vermerk der Quelle; in der CSV-Vorlage dient dafür die Spalte `note`. Staking und Lending stehen unter „Laufende Einkünfte“.
5c3. **Abgleich mit Meldungen der Anbieter** (erst ab 2026, `ReportedTotals`): siehe „Abgleich mit den Meldungen der Börsen“.
5d. **Kursnachweis** (nur Gesamtreport): jeder verwendete EUR-Kurs mit Kursdatum, Quelle, Anzahl und Zeitraum der Verwendung
   (die Engine zeichnet jede Kursabfrage über `RecordingPriceBook` auf).
6. **Manuelle Korrekturen** aus dem Audit-Log (Entscheidungen der Review-Queue) mit Begründung.
7. **Quellen:** festgeschriebene Importdateien mit SHA-256 und Zeitraum der Buchungen.
8. **Verfahrensdokumentation:** wie Daten erfasst und Ergebnisse ermittelt wurden (Datenerfassung und Unveränderbarkeit, Zeitpunkte und Haltefrist,
   Verbrauchsfolge, Tausch, Gebühren, Transfers, Einkünfte, Futures, Kurse, Freigrenzen, Vollständigkeit, Rechenweise). Der Text folgt den tatsächlichen
   Einstellungen der Berechnung (`ProcedureDocumentation`). Im Excel als Blatt „Verfahren“.

Excel-Blätter: Deckblatt, Zusammenfassung, Kontenverzeichnis, Konten (nur gesamt), Veräußerungen, Laufende Einkünfte, Futures je Monat, Futures, Transfers,
Bestandsentwicklung, Bestände ohne Kaufbeleg, Bestand 31.12., Besondere Vorgänge, Abgleich Meldungen, Nicht-Krypto, Kurse (nur gesamt), Korrekturen, Quellen, Verfahren. Datenblätter sind reine Tabellen ohne Erläuterungszeilen.
Arten (Einkünfte, Futures) und Behandlung stehen auf Deutsch im Klartext.

## Abgleich mit den Meldungen der Börsen (DAC8, KStTG)

Ab dem Meldezeitraum 2026 melden Anbieter von Kryptowerte-Dienstleistungen Jahressummen je Coin an das Bundeszentralamt für Steuern (BGBl. 2025 I Nr. 352), die ersten bis
31.07.2027. `ReportedTotals` rechnet aus den eigenen Buchungen dieselben Gruppen nach, damit ein Unterschied auffällt, bevor das Finanzamt fragt:

| Gruppe | Buchungen | Betrag |
|---|---|---|
| Gekauft, verkauft gegen Euro oder andere Währung | Kauf, Verkauf | gezahlter oder erhaltener Betrag |
| Im Tausch erhalten, gegeben | Tausch, auch gegen Stablecoins | Marktwert des Coins, ersatzweise der Gegenseite |
| Eingezahlt; Staking, Zinsen, Boni; Airdrop; ausgezahlt oder bezahlt | Übertragungen, nach Art getrennt | Marktwert |

- Je Gruppe Anzahl, Menge und Summe in Euro, ohne Gebühren. Fehlt ein Kurs, steht dort „unbekannt“, nie 0.
- Nur Börsen und Broker, keine eigenen Wallets, keine Futures, keine reinen Euro-Bewegungen. Das Jahr zählt nach deutscher Zeit.
- Zu sehen im gespeicherten Krypto-Report („Das melden deine Börsen“, `GET /api/tax/filings/{id}/reported`), im PDF und im Excel-Blatt „Abgleich Meldungen“.
- Reiner Vergleich, geht nie in die Steuer ein. **Nicht geprüft:** Eine echte Meldung hat noch niemand gesehen, die ersten kommen 2027. Wie einzelne Anbieter Gebühren, Kurse und
  Stablecoins zählen, ist offen (§ 11 KStTG nennt den „Gesamtbruttobetrag“ und sagt nichts zu Gebühren); darum nennt die App kleine Unterschiede üblich.

## Was das BMF-Schreiben vom 06.03.2025 verlangt und wo es steht

Grundlage sind Auszüge und Fachartikel; das Schreiben selbst war beim Bauen nicht erreichbar (Fehler 503). Vor der Abnahme durch eine Steuerberatung mit dem Volltext abgleichen.

| Anforderung | Im Report |
|---|---|
| Zeitpunkt jeder Anschaffung und Veräußerung | Einzelaufstellung, Haltetage in deutscher Zeit |
| Kurse und ihre Quelle | Kursnachweis, Spalte „Kursquelle“ |
| Bezug zu Wallet oder Börse | Kontenverzeichnis mit Kennung, Kontonachweis je Konto |
| Trennung eigener Überträge | Transfers zwischen eigenen Konten mit Zuordnung und IDs |
| Verbrauchsfolge | Verfahrensdokumentation; FIFO je Konto als Vorgabe |
| Haltefrist ein Jahr, Freigrenzen 1.000 und 256 EUR | Einzelaufstellung, Zusammenfassung |
| Staking, Lending | Laufende Einkünfte mit Kurs bei Zufluss |
| Airdrops, Hard Forks, DeFi | Besondere Vorgänge |
| von Hand geänderte Angaben | Manuelle Korrekturen und Entscheidungen |
| Rohdaten auf Nachfrage | Ordner „Rohdaten“ und „Datenbestand“ mit Prüfsummen |

**Betriebsvermögen:** Die Rechnung gilt für Privatvermögen; Verfahrensdokumentation und Unternehmensprofil sagen das. Im Betrieb gibt es weder Haltefrist noch Freigrenze, und die
Aufzeichnungspflichten sind strenger (GoBD). Excel, CSV und Originaldateien taugen als Belege für eine Buchführung, die App ersetzt sie nicht.

## Regeln

- **Berechnung bis Jahresende:** Der Bericht rechnet nur mit Buchungen bis zum 31.12. (Europe/Berlin) des Jahres. Dadurch entspricht der Bestand dem 31.12., und
  Befunde aus späteren Jahren machen den Bericht nicht zum Entwurf. Berechnungsläufe und Krypto-Reports rechnen ebenso, daher stimmen die Hashes überein.
- **Anlage SO § 23:** Veräußerungspreis, Anschaffungskosten, Gebühren und Gewinn sind die Summen der **steuerpflichtigen** Zeilen der Einzelaufstellung (gerundet);
  steuerfreie Veräußerungen nach Ablauf der Frist erscheinen nur in der Einzelaufstellung.
- **Rundung:** kaufmännisch auf den Cent, erst in der Ausgabe. Die Summen sind die Summen der gerundeten Zeilen und stimmen daher auf den Cent mit der
  Einzelaufstellung überein (Integrationstest vergleicht Excel, CSV und API).
- **Lizenz:** QuestPDF wird mit der Community-Lizenz genutzt (kostenlos für Privatpersonen und kleine Unternehmen).
- Die App ersetzt keine Steuerberatung; jede Seite des PDFs trägt diesen Hinweis.

## Noch offen

- Wertpapiere: nur ein Hinweistext; ausgewertet werden sie auf der Seite „Aktien und Fonds“ mit eigener CSV-Datei (`docs/36-wertpapiere.md`). Reform-Abschnitt (Neu-Krypto) fehlt im Bericht, solange der Regelsatz aus ist.
- Wallet-Adressen einzelner Auszahlungen stehen nur in den Rohdaten (z. B. Bitvavo-Spalte „Address“), nicht in einer eigenen Spalte.
- Die Ausfüllhilfe mit Zeilennummern und Kopier-Knopf (P26) gehört zur Steuererklärung, siehe `docs/08-steuererklaerung.md`.
