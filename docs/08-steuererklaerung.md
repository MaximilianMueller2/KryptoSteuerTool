# 08 – Steuererklärung (Reiter „Steuererklärung“)

Die App bereitet die Einkommensteuererklärung einer Person oder eines Paares vor: Stammdaten einmal im Profil, Krypto und Futures aus der Steuer-Engine, wenige
weitere Zahlen, dann eine Ausfüllhilfe mit den Zeilen der amtlichen Vordrucke. Sie ersetzt keine Steuerberatung; maßgeblich ist der Bescheid.

## Profile

- `TaxProfile`: Person oder Unternehmen, beliebig viele. Alle Stammdaten (Steuer-ID, Steuernummer, Anschrift, IBAN …) liegen als ein JSON
  verschlüsselt über `ISecretProtector`; im Klartext steht nur der Anzeigename. Listen zeigen Steuer-ID und Steuernummer gekürzt.
- Steuer-ID (Prüfziffer ISO 7064 Mod 11,10) und IBAN (Modulo 97) werden auf Tippfehler geprüft.
- Ein Konto gehört zu höchstens einem Profil (`Account.TaxProfileId`). Gibt es nur ein Profil, zählen nicht zugeordnete Konten mit; bei mehreren
  Profilen werden sie gemeldet und nicht gerechnet. `TaxRunRequest.AccountIds` schränkt Berechnung, Report und Unterlagen auf diese Konten ein.
- Für Unternehmen gibt es nur Stammdaten und Kontenzuordnung. Im Betriebsvermögen gelten andere Regeln (keine Haltefrist, Körperschaft- und
  Gewerbesteuer, Bilanz oder Einnahmenüberschuss, Umsatzsteuer); eine Steuererklärung lehnt die API deshalb mit Begründung ab. Das bleibt so:
  Die App ist für eine Person und ihren Haushalt gebaut, und eine halbe Unternehmenssteuer wäre schlechter als keine.

## Ablauf

`TaxReturn` (eine je Profil und Jahr, Angaben verschlüsselt). Schritte: Fragen, Ergebnis, Abgabe. Die Fragen stellt `Interview` einzeln und nur, wenn sie zur Person passen;
Konzept und Regeln stehen in [37](37-einfache-steuererklaerung.md). Antworten (`ReturnInputs.Answers`) steuern nur, was noch gefragt wird, gerechnet wird mit den Beträgen. „Alle Felder auf
einer Seite“ zeigt weiter das ganze Formular. Zum Anfangen genügen Name und Jahr. Bereiche mit Daten sind vorausgewählt;
abgewählte Bereiche mit steuerpflichtigem Ergebnis werden gemeldet, weil alle Einkünfte erklärt werden müssen. Ergebnis und Zeilen werden bei jedem
Aufruf neu gerechnet und nicht gespeichert.

| Endpunkt | Zweck |
|---|---|
| `GET/POST /api/tax-profiles`, `GET/PUT/DELETE /api/tax-profiles/{id}` | Profile |
| `POST /api/tax-returns`, `GET/PUT/DELETE /api/tax-returns/{id}` | Steuererklärung mit Schätzung, Hinweisen und Zeilen |
| `GET /api/tax-returns/{id}/pdf` | Ausfüllhilfe |
| `POST /api/tax-returns/{id}/documents` | Krypto-Unterlagen als Krypto-Report (ZIP über `/api/tax/filings/{id}/zip`) |
| `POST /api/tax-returns/{id}/wage-documents` | Lohnbelege als PDF, Foto oder ZIP hochladen (`files`, optional `password`) |
| `PUT/DELETE /api/tax-returns/{id}/wage-documents/{beleg}`, `GET …/file` | Beträge berichtigen, Beleg entfernen, Datei unverändert herunterladen |
| `POST /api/tax-returns/{id}/submitted` | als abgegeben markieren; hält die eigenen Zahlen fest |
| `PUT/DELETE /api/tax-returns/{id}/notice` | Zahlen des Steuerbescheids eintragen oder entfernen |
| `PUT /api/tax-returns/{id}/transferred` | Formular als übertragen abhaken |
| `POST /api/tax-returns/{id}/reset` | Antworten leeren, solange nichts abgegeben ist; Profil und Belege bleiben |
| `GET/POST /api/tax-returns/{id}/receipts`, `DELETE …/{beleg}`, `GET …/{beleg}/file` | Belege je Frage (`question`, `label`, `files`) |
| `GET /api/tax-returns/{id}/zip` | Ausfüllhilfe, Lohnbelege und Belege eines Jahres |

## Steuerbescheid und Belege

- **Vergleich** (`AssessmentNotices`): zu versteuerndes Einkommen, Einkommensteuer (samt Steuer auf Kapitalerträge), Soli, Kirchensteuer, Ergebnis. Verglichen wird mit den Zahlen bei der Abgabe, nicht mit späteren
  Änderungen; gab es dort keine Schätzung, mit der heutigen. Nicht Eingetragenes wird nicht verglichen und zählt nie als 0. Für ein Paar mit gemeinsamer Erklärung steht der Bescheid bei beiden Personen.
- **Einspruchsfrist:** ein Monat (§ 355 AO) ab Bekanntgabe. Ein Bescheid per Post gilt am vierten Tag nach der Aufgabe zur Post als bekannt gegeben, bis Ende 2024 am dritten (§ 122 Abs. 2 AO). Beide Enden rücken vom
  Wochenende auf den nächsten Werktag (§ 108 Abs. 3 AO). Feiertage kennt die App nicht, die wirkliche Frist ist dann länger, nie kürzer. Gerechnet wird ab dem Datum auf dem Bescheid. Gelesen in
  Fachveröffentlichungen (Haufe, DATEV-Magazin, Deubner), nicht im Gesetzestext. Es gilt die Rechtsbehelfsbelehrung.
- **Belege** liegen in `TaxReceipts`, Datei, Name und Frage verschlüsselt, höchstens 20 MB je Datei und 500 je Jahr. Sie gehören zur Steuererklärung und verschwinden mit ihr. PDF, JPG, PNG, TIFF, WebP und HEIC, erkannt am
  Inhalt. Seit 2017 werden Belege nur auf Nachfrage eingereicht; Spendenbescheinigungen sind bis ein Jahr nach Bekanntgabe des Bescheids aufzuheben (§ 50 Abs. 8 EStDV, in einem Fachlexikon gelesen).

## Lohnbelege (`Application/TaxReturns/Wages`)

Aus Gehaltsabrechnungen und Lohnsteuerbescheinigungen kommen Bruttolohn, Lohnsteuer, Soli, Kirchensteuer und die eigenen Beiträge zu Renten-, Kranken-,
Pflege- und Arbeitslosenversicherung, von der Bescheinigung zusätzlich Nr. 15, 17, 18, 22 a, 24 a und 24 c. Der Text wird im eigenen Prozess gelesen
(PdfPig, Apache-2.0, `PdfPigTextReader`); nichts verlässt den Rechner.

- **Speicherung:** `WageDocument` am Steuerprofil. Datei, Dateiname und Beträge liegen verschlüsselt über `ISecretProtector`, im Klartext nur der SHA-256 der
  Datei (gegen doppeltes Hochladen) und der Zeitpunkt. Ein Passwort öffnet die PDF-Datei und wird nicht gespeichert. Mit dem Profil verschwinden die Belege,
  mit der Steuererklärung nicht.
- **Monatsabrechnung (`PayslipParser`):** eigenes Verfahren für das DATEV-Formular (Beträge ohne Komma, Jahreswerte im Block „Verdienstbescheinigung“), sonst
  ein allgemeines: Bezeichnung und Betrag in einer Zeile oder untereinander, Spalten für Jahreswerte und Arbeitgeberanteile am Kopf erkannt.
- **Lohnsteuerbescheinigung (`CertificateParser`):** über die amtlichen Nummern; ein Betrag zählt nur, wenn auch die Bezeichnung passt. Beträge, die die App nicht
  verrechnet (z. B. Nr. 10 Abfindung, Nr. 20 Verpflegung), nennt sie als Hinweis.
- **Gegenprobe:** Gesamtbrutto minus Abzüge muss das Netto ergeben. Sonst, oder bei unmöglichen Verhältnissen, steht am Beleg „Prüfen“. Mehrdeutiges wird nicht
  geraten, sondern als „Nicht erkannt“ gemeldet; es zählt nie als 0. Fehlen Soli oder Kirchensteuer auf einer Abrechnung mit erkannter Lohnsteuer, gelten sie als 0,
  weil dort jeder Abzug stehen muss.
- **Zusammenführung (`WageYear`):** Die Bescheinigung geht vor. Sonst zählen die Jahreswerte der neuesten Abrechnung je Personalnummer und die Monate danach
  einzeln. Kein Monat zählt doppelt. Fehlende Monate eines abgelaufenen Jahres sind ein Fehler, bis ein Beleg da ist oder der Monat als „kein Job“ markiert wird;
  im laufenden Jahr fehlen nur vergangene Monate.
- **Vorrang:** Eigene Eintragungen gehen vor und bleiben getrennt gespeichert (`inputs`), die Werte der Belege stehen in `wages`. Leere Angaben im Profil
  (Steuer-ID, Geburtsdatum, Konfession) werden ergänzt; ein Beleg mit einer anderen Steuer-ID wird abgelehnt.

Prüfstand: gegen eine veröffentlichte DATEV-Probeabrechnung mit fünf Blättern (alle gelesen, Gegenprobe geht jedes Mal auf). Der Aufbau „Monat/Jahressumme“ ist einem veröffentlichten
Entgeltnachweis nachgebaut, dessen Text selbst nicht lesbar ist; die Lohnsteuerbescheinigung ist dem amtlichen Muster nachgebaut. Andere Programme können anders
aussehen.

### Fotos und Scans (`Importers/Scans`, `ScanReading`)

- **Texterkennung auf dem eigenen Rechner:** Tesseract (Apache-2.0, deutsches Sprachpaket) als eigenes Programm im Container. PDF-Seiten, die nur ein Bild enthalten (weniger als
  20 Wörter in der Datei), zeichnet vorher `pdftoppm` (Poppler, GPL-2.0, ebenfalls als eigenes Programm). Bilder gehen über die Eingabe hinein; die App legt keine Datei unverschlüsselt ab.
- **Dieselbe Auswertung wie bei PDF:** `HocrPage` richtet gedrehte Seiten auf, zieht schief Fotografiertes gerade und rechnet in Punkte einer A4-Seite um. Danach lesen `PayslipParser` und
  `CertificateParser` wie immer.
- **Zwei Lesungen je Bild** mit verschiedener Schwelle für Hell und Dunkel: eine verträgt Schatten auf Fotos, die andere liest saubere Scans vollständiger. Was eine übersieht, ergänzt die
  andere. Widersprechen sie sich, gilt der Betrag als „nicht erkannt“. An Ziffern wird nie etwas berichtigt.
- **Immer bestätigen:** Ein Beleg aus einem Bild ist so lange ein offener Punkt der Steuererklärung, bis der Nutzer die Beträge verglichen und gespeichert hat; das Foto steht dabei daneben.
  Geburtsdatum und Konfession übernimmt die App aus Bildern nicht, die Steuer-ID nur mit gültiger Prüfziffer.
- **Auf der Lohnsteuerbescheinigung** ergänzt die App übersehene Nummern aus der Bezeichnung; ein Betrag ohne Cent gilt als nicht gelesen.
- **Grenzen:** JPG, PNG, TIFF und WebP bis 20 MB, eingescannte PDF bis 30 Seiten und ohne Passwort. HEIC liest Tesseract nicht; beim Auswählen auf dem iPhone wandelt es das Gerät in der Regel in JPG um.

Gemessen an drei erfundenen Belegen in je vier Fassungen (Scan mit 200 und 300 dpi, nachgestelltes Foto mit Schatten, Unschärfe und 1,7° Neigung, dasselbe quer): in keiner Fassung ein
falscher Betrag. Die beiden Monatsabrechnungen waren immer vollständig, auf der Bescheinigung fehlten bis zu zwei Beträge und standen dann als „nicht erkannt“ da. Dauer etwa zwei bis vier Sekunden je
Seite. Echte Fotos und echte Belege sind nicht geprüft; geknicktes Papier oder schräg aufgenommene Seiten werden schlechter gelesen.

## Paare (Zusammenveranlagung)

- **Zwei Profile, eine Verbindung.** Jede Person hat ihr eigenes Profil mit Konten, Lohnbelegen und Krypto-Report. `ProfileData.PartnerId` verbindet beide;
  der Dienst trägt die Verbindung samt Hochzeitstag immer auf beiden Seiten ein und löst sie beim Löschen. Eine dritte Person gibt es nicht.
- **Ab wann.** Gemeinsam geht ab dem Jahr der Hochzeit (§ 26 Abs. 1 EStG), nicht mehr bei dauernd Getrennten. Fehlt der Tag, sagt die App das und rechnet gemeinsam.
- **Gemeinsam oder einzeln.** Vorgabe ist gemeinsam (§ 26 Abs. 3 EStG). Die Wahl gilt immer für beide, weil eine einzelne Erklärung schon zur Einzelveranlagung
  führt. Im Schritt „Ergebnis“ stehen beide Beträge nebeneinander, ohne Rat. Fehlen die Angaben der zweiten Person, gibt es keinen gemeinsamen Betrag, nie eine 0.
- **Rechnung** (`IncomeTaxEstimator.EstimateJoint`), dieselbe Funktion wie für eine Person:

| Je Person | Gemeinsam |
| --- | --- |
| Werbungskosten samt Pauschbetrag | Tarif: das Doppelte der Steuer auf die Hälfte (§ 32a Abs. 5 EStG), auch beim Progressionsvorbehalt |
| Freigrenzen § 23 (1.000 EUR) und § 22 Nr. 3 (256 EUR); so steht es auch in der Anleitung zur Anlage SO | Höchstbeträge der Vorsorge, Sonderausgaben-Pauschbetrag, Sparer-Pauschbetrag und Freigrenze des Soli: doppelt |
| Kirchensteuersatz; gehört nur eine Person einer Kirche an, zählt ihr Anteil nach dem Grundtarif | Höchstbeträge § 35a und Härteausgleich: einfach |
| Abgeltungsteuer | Verluste bei Kapitalerträgen auch übergreifend (§ 20 Abs. 6 EStG, seit 2022), Aktienverluste weiter nur gegen Aktiengewinne |
| Freibetrag für ein gemeinsames Kind: je die Hälfte | Freibetrag für ein gemeinsames Kind: ganz |
| | Zumutbare Belastung ohne Kinder: 4, 5 und 6 statt 5, 6 und 7 % |

- **Verlust aus privaten Verkäufen** (§ 23) mindert den steuerpflichtigen Gewinn der anderen Person im selben Jahr (BMF 05.10.2000, Rz. 41, nur in Auszügen gelesen).
  Bleibt deren Gewinn unter der Freigrenze, wird nichts verrechnet.
- **Vordrucke.** Anlage N, KAP und KAP-INV gibt es je Person; Hauptvordruck, Vorsorgeaufwand, SO, Sonderausgaben und die übrigen füllt das Paar gemeinsam aus, mit einer
  Spalte je Person. In der Anlage SO ist nur Platz für einen einzelnen Verkauf, die der zweiten Person stehen deshalb als Summe in Z. 59.
- **Person A** ist bei Mann und Frau der Ehemann, sonst entscheiden Nachname, Vorname und Alter (Anleitung zum Hauptvordruck 2025). Weil die App das Geschlecht nicht
  kennt, nimmt sie das Alphabet; „Im Vordruck zuerst“ im Profil ändert es.
- **Nicht enthalten:** Verlustvorträge der einen Person gegen Gewinne der anderen, das besondere Kirchgeld (die App weist darauf hin), das Sondersplitting im Todesjahr.
  Kosten für ein gemeinsames Kind zählen bei der Einzelveranlagung nur bei der Person, die sie eingetragen hat. Bei der Einzelveranlagung rechnet die App die Höchstbeträge nach § 35a je Person voll, sie gelten aber nur einmal je Haushalt.

## Zeilen der Vordrucke (`ElsterForms`)

Abgeglichen mit den amtlichen Vordrucken und Anleitungen **2025** (www.formulare-bfinv.de). Zeilen ändern sich jedes Jahr; für andere Jahre zeigt die
App nur Feldnamen, bis `ElsterForms.LinesVerified` nach einem Abgleich erweitert wird.

- Hauptvordruck: Z. 18 (verheiratet seit), 19 (Veranlagungsart), 20 bis 24 (zweite Person), 30 (IBAN).
- Anlage SO: erster Verkauf einzeln (Z. 45–51, 58), weitere als Summe (Z. 59) mit Einzelaufstellung im Report; Staking u. a. Z. 14–20.
  Andere private Verkäufe (Gold, Papiere mit Lieferanspruch) stehen als Summe in Z. 59; dafür nennt die App dem Nutzer die nötige eigene Aufstellung (bis #164 fehlten sie im Formular).
  Unter der Freigrenze (§ 23: unter 1.000 EUR, § 22 Nr. 3: unter 256 EUR) entfällt die Eintragung, Verluste werden immer eingetragen.
- Anlage KAP: Futures netto in Z. 19, Verlust-Positionen zusätzlich in Z. 22; Steuerbescheinigung Z. 7–17 und 37–41; Z. 4 nur, wenn die
  Günstigerprüfung laut Schätzung etwas bringt, sonst Z. 5. Fonds im Auslandsdepot in Anlage KAP-INV vor Teilfreistellung, je Fondsart.
- Depots ohne deutschen Steuerabzug füllt die App aus den Buchungen (`SecurityFacts`, [36](36-wertpapiere.md)). Eigene Eintragungen gehen vor. Papiere mit Lieferanspruch zählen als andere private Verkäufe,
  aber nur in der Steuererklärung. Die Frage nach anderen Verkäufen meint nur, was außerhalb der Konten in der App liegt, und kommt hinzu (bis #164 ersetzte sie den Betrag aus den Depots, das war falsch); ein davon getrennt gespeicherter Krypto-Report kennt sie nur, wenn man sie dort selbst angibt.
- Lohn: Anlage N Z. 5–8, 20 (Kurzarbeitergeld), 51 (Fahrtkostenzuschüsse); Anlage Vorsorgeaufwand Z. 4, 9 (Arbeitgeberanteil), 11, 13, 34, 36 (Zuschüsse), 43.
- Werbungskosten: Anlage N Z. 29 (Tage zur Arbeit), 30 (Kilometer), 31 (davon Pkw) oder 33 (andere Verkehrsmittel), 62 (Sonstiges). Bis #157 stand hier alles in Z. 27, das war falsch.
- Lohnersatz, Rente, Versicherungen (#159): Hauptvordruck Z. 34 (Sparzulage) und 35 (Einkommensersatzleistungen); Anlage R Z. 4 bis 6; Vorsorgeaufwand Z. 8 (Rürup), 16, 18, 21 (selbst gezahlt, Zuschuss),
  22 oder 27 (Zusatz), 23, 24, 35 (privat), 45 (Berufsunfähigkeit), 46 (Haftpflicht, Unfall, Risikoleben).
- Anlage Kind, je Kind ein Vordruck: Z. 4 bis 6 (Steuer-ID, Name, Geburtstag, Anspruch auf Kindergeld), 10, 11 oder 14, 16, 45 bis 48 (Alleinerziehende), 52, 56, 59 bis 61, 64, 65, 67. Was die App nicht fragt
  (Zeiträume, Name des anderen Elternteils), nennt sie als „eintragen“.
- Außergewöhnliche Belastungen: Behinderung Z. 4 bis 6 und 7 bis 9 (zweite Person), Pflege 11, 15, 18, Fahrtkostenpauschale 21 oder 22, Krankheit 24 und 25, Pflegekosten 27, Bestattung 33, Sonstiges 37.
- Volle Euro werden zugunsten gerundet (Einnahmen ab, Kosten auf), Steuerbeträge behalten Cent.
- Werbungskosten erscheinen nur, wenn sie über dem Pauschbetrag von 1.230 EUR liegen.

## Schätzung (`TaxEngine/IncomeTax`)

Reine Funktion mit Jahreswerten für 2024 bis 2026: Tarif § 32a EStG, Soli mit Milderungszone, Kirchensteuer, Vorsorge, Sonderausgaben,
Krankheitskosten, § 35a, Progressionsvorbehalt für Kurzarbeitergeld (§ 32b EStG, Steuersatz auf vier Dezimalstellen), Härteausgleich, Verlustverrechnung bei Kapitalerträgen (Aktienverluste nur mit Aktiengewinnen) und Günstigerprüfung.
„In der Rechnung berücksichtigt“ (früher „Das nutzt die App für dich“) ist jeweils der Unterschied zur selben Rechnung ohne den Punkt. Titel und Texte nennen Tatsachen und allgemeine Regeln, nie einen Rat („nutzen“, „sichern“, „lohnt sich“); siehe `docs/32-konformitaet.md`, Abschnitt 2.

### Familie, Rente, Versicherungen (#159)

| Punkt | Regel |
| --- | --- |
| Kinder (§§ 31, 32 Abs. 6 EStG) | Je Kind, beginnend beim ältesten: Bringt der Freibetrag (2025: 4.800 € je Elternteil samt 1.464 € für Betreuung und Ausbildung) mehr als das Kindergeld, zählt er, und das Kindergeld wird der Steuer hinzugerechnet. Soli und Kirchensteuer rechnen immer mit den Freibeträgen (§ 51a EStG) |
| Monate mit Anspruch | Bis 18 jeder Monat ab der Geburt, danach bis 25 so viele Monate in Ausbildung, wie eingetragen sind. Behinderte Kinder über 25 und Arbeitssuchende bis 21 kennt die App nicht |
| Betreuung, Schulgeld (§ 10 Abs. 1 Nr. 5 und 9) | 80 % bis 4.800 € je Kind (2024: zwei Drittel bis 4.000 €); 30 % bis 5.000 €. Bei zwei getrennten Eltern gilt je der halbe Höchstbetrag |
| Alleinerziehende (§ 24b) | 4.260 € und 240 € je weiterem Kind, nach Monaten; nie bei Verheirateten |
| Kind auswärts in Ausbildung (§ 33a Abs. 2) | 100 € je Monat, bei getrennten Eltern die Hälfte |
| Gesetzliche Rente (§ 22 Nr. 1) | Anteil nach dem Jahr des Beginns (`PensionShare`), der Rentenanpassungsbetrag zählt ganz, minus 102 € |
| Altersentlastungsbetrag (§ 24a) | ab dem Jahr nach dem 64. Geburtstag auf Lohn und andere Einkünfte ohne Rente, aus dem Geburtstag im Profil |
| Versicherungen (§ 10 Abs. 1 Nr. 3, 3a) | Basisbeiträge zählen immer ganz; Haftpflicht, Berufsunfähigkeit, Zusatz nur bis 1.900 € je Person zusammen mit ihnen. Rürup zählt mit der gesetzlichen Rente bis zum Höchstbetrag |
| Lohnersatz (§ 32b) | Elterngeld, Krankengeld, Arbeitslosengeld erhöhen nur den Steuersatz |
| Behinderung, Pflege (§ 33b) | Pauschbeträge ohne zumutbare Belastung; die Fahrtkostenpauschale (§ 33 Abs. 2a) erst darüber |
| Zumutbare Belastung (§ 33 Abs. 3) | mit ein oder zwei Kindern 2, 3 und 4 %, ab drei Kindern 1, 1 und 2 % |

Nicht enthalten: Vermietung, Selbstständigkeit, private Renten und Versorgungsbezüge, Riester, Unterhalt an Angehörige, doppelte Haushaltsführung, Hinterbliebenen-Pauschbetrag, Beiträge zur Kranken- und
Pflegeversicherung des Kindes, die Höhe der Arbeitnehmer-Sparzulage, Verlustvorträge bei Kapitalerträgen.
Prüfstand: Tarif 2025 und 2026 gegen Sekundärquellen (NWB, buzer.de, finanz-tools.de); 2024 sowie die Höchstbeträge der Altersvorsorge sind nicht
gegen eine Quelle geprüft. Ein Test prüft für alle Jahre, dass die Tarifzonen ohne Sprung ineinander übergehen.

## Direkt ans Finanzamt senden

**Darf die App das einfach so? Nein.** Der Ablauf ist gebaut, der Knopf bleibt gesperrt und nennt den Grund (#192, ausdrücklicher Wunsch). Stand der Prüfung: 01.01.2027.

| Was nötig ist | Woher |
| --- | --- |
| Zugang zum Entwicklerbereich von ELSTER. Das Bayerische Landesamt für Steuern prüft, ob wirklich Software entwickelt werden soll. Einen Anspruch darauf gibt es nicht; das Formular verlangt Firma und Begründung | <https://www.elster.de/eportal/infoseite/entwickler>, <https://www.elster.de/elsterweb/registrierung-entwickler> |
| Die amtliche Bibliothek ERiC. Sie ist kostenlos, prüft die Erklärung, verschlüsselt und sendet | ebenda |
| Eine eigene Hersteller-ID, ohne die der Server nichts annimmt | ebenda |
| Pflichten des Herstellers: richtig und vollständig verarbeiten, Haftung bei Verstößen | § 87c AO (<https://www.buzer.de/87c_AO.htm>) |
| Identität des Absenders sichern, bei Übermittlung für andere | § 72a, § 87d AO (<https://lexmea.de/de/gesetz/ao/72a>) |

**Nicht gefunden:** ob Privatpersonen zugelassen werden, wie lange es dauert, ob ERiC einem öffentlichen Repository beiliegen darf (bis zur Klärung: nein). Den Antrag kann nur der Herausgeber der App stellen.

**Was schon steht** (`DirectSending.cs`):

- `IReturnSender` ist die eine Stelle für den Anschluss. Heute antwortet dort `NotYetRegistered` mit dem Grund, den die Seite „Abgabe“ zeigt.
- `TaxReturnService.SendAsync` (`POST /api/tax-returns/{id}/send`) prüft vorher: noch nicht abgegeben, Ergebnis vorhanden, kein roter Punkt offen. Nach dem Senden hält es Zeitpunkt, Transferticket und die eigenen Zahlen fest.
- Gesendetes lässt sich nicht zurücknehmen, dafür gibt es die berichtigte Erklärung.

**Was nach der Zulassung noch fehlt:** ein `IReturnSender` mit ERiC, der aus den Formularen den amtlichen Datensatz baut; die Anmeldung mit dem ELSTER-Zertifikat des Nutzers (Datei und PIN nur für diesen Vorgang, nie gespeichert); eine Sperre gegen zwei gleichzeitige Klicks über mehrere Fenster; Tests gegen den Testserver. Geprüft ist der Ablauf nur mit einem nachgestellten Sender.

## Fristen

Pflichtabgabe bis 31. Juli des Folgejahres (am Wochenende der nächste Werktag; bis 2023 verlängert), freiwillig bis 31.12. des vierten Folgejahres.
Als Pflicht gewertet: mehr als 410 EUR Einkünfte neben dem Lohn, Kapitalerträge ohne Steuerabzug über dem Pauschbetrag, festgestellter Verlustvortrag,
mehr als 410 EUR Lohnersatz (Kurzarbeitergeld, Elterngeld, Krankengeld u. Ä.), laut Belegen zwei Jobs zur selben Zeit, eine Rente über 410 EUR neben dem Lohn oder ohne Lohn über dem Grundfreibetrag.

## Freigrenze nach § 23: worauf die Aussage beruht (#165)

Die Freigrenze gilt je Person für alle privaten Verkäufe zusammen, also Coins, Gold und Papiere mit Lieferanspruch. Aktien, Fonds, Zinsen und Futures fallen unter § 20 EStG und können sie nicht aufbrauchen.
Die App zählt alle Konten des Profils von selbst zusammen. Von einem Verkauf auf einem unbekannten Konto kann sie nichts wissen. Deshalb nennt „In der Rechnung berücksichtigt“ immer Betrag, Grenze, Teile und Zahl der gezählten Konten (`Section23Basis`, `ReturnEstimate.BelowLimit`).

„Bleibt steuerfrei“ steht dort nur, wenn nichts mehr offen ist. Sonst heißt es „liegt bisher unter der Freigrenze“, mit dem Grund:

- Das Jahr läuft noch, oder in den Krypto-Daten oder bei den Wertpapieren ist etwas ungeklärt.
- Bei einem Konto reichen die Buchungen nicht bis Silvester, oder sie haben im Jahr eine Lücke. Ein Abruf, eine Datei oder „nichts Neues“ nach Silvester genügt. Das steht auch unter „Noch zu klären“, mit Namen und Verweis auf die Konten.
- Die Frage nach Verkäufen außerhalb der App ist nicht beantwortet; ein Knopf führt dorthin.

Konten ohne eine einzige Buchung (etwa eine Wallet, von der nur der Stand bekannt ist) werden genannt, ändern den Titel aber nicht.
