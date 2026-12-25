# 08 – Steuererklärung (Reiter „Steuererklärung“)

Die App bereitet die Einkommensteuererklärung einer Person vor: Stammdaten einmal im Profil, Krypto und Futures aus der Steuer-Engine, wenige
weitere Zahlen, dann eine Ausfüllhilfe mit den Zeilen der amtlichen Vordrucke. Sie ersetzt keine Steuerberatung; maßgeblich ist der Bescheid.

## Profile

- `TaxProfile`: Person oder Unternehmen, beliebig viele. Alle Stammdaten (Steuer-ID, Steuernummer, Anschrift, IBAN …) liegen als ein JSON
  verschlüsselt über `ISecretProtector`; im Klartext steht nur der Anzeigename. Listen zeigen Steuer-ID und Steuernummer gekürzt.
- Steuer-ID (Prüfziffer ISO 7064 Mod 11,10) und IBAN (Modulo 97) werden auf Tippfehler geprüft.
- Ein Konto gehört zu höchstens einem Profil (`Account.TaxProfileId`). Gibt es nur ein Profil, zählen nicht zugeordnete Konten mit; bei mehreren
  Profilen werden sie gemeldet und nicht gerechnet. `TaxRunRequest.AccountIds` schränkt Berechnung, Report und Unterlagen auf diese Konten ein.
- Für Unternehmen gibt es nur Stammdaten und Kontenzuordnung. Im Betriebsvermögen gelten andere Regeln (keine Haltefrist, Körperschaft- und
  Gewerbesteuer); eine Steuererklärung lehnt die API deshalb mit Begründung ab.

## Ablauf

`TaxReturn` (eine je Profil und Jahr, Angaben verschlüsselt). Schritte: Auswahl, Angaben, Ergebnis, Abgabe. Bereiche mit Daten sind vorausgewählt;
abgewählte Bereiche mit steuerpflichtigem Ergebnis werden gemeldet, weil alle Einkünfte erklärt werden müssen. Ergebnis und Zeilen werden bei jedem
Aufruf neu gerechnet und nicht gespeichert.

| Endpunkt | Zweck |
|---|---|
| `GET/POST /api/tax-profiles`, `GET/PUT/DELETE /api/tax-profiles/{id}` | Profile |
| `POST /api/tax-returns`, `GET/PUT/DELETE /api/tax-returns/{id}` | Steuererklärung mit Schätzung, Hinweisen und Zeilen |
| `GET /api/tax-returns/{id}/pdf` | Ausfüllhilfe |
| `POST /api/tax-returns/{id}/documents` | Krypto-Unterlagen als Steuermeldung (ZIP über `/api/tax/filings/{id}/zip`) |
| `POST /api/tax-returns/{id}/submitted` | als abgegeben markieren |

## Zeilen der Vordrucke (`ElsterForms`)

Abgeglichen mit den amtlichen Vordrucken und Anleitungen **2025** (www.formulare-bfinv.de). Zeilen ändern sich jedes Jahr; für andere Jahre zeigt die
App nur Feldnamen, bis `ElsterForms.LinesVerified` nach einem Abgleich erweitert wird.

- Anlage SO: erster Verkauf einzeln (Z. 45–51, 58), weitere als Summe (Z. 59) mit Einzelaufstellung im Report; Staking u. a. Z. 14–20.
  Unter der Freigrenze (§ 23: unter 1.000 EUR, § 22 Nr. 3: unter 256 EUR) entfällt die Eintragung, Verluste werden immer eingetragen.
- Anlage KAP: Futures netto in Z. 19, Verlust-Positionen zusätzlich in Z. 22; Steuerbescheinigung Z. 7–17 und 37–41; Z. 4 nur, wenn die
  Günstigerprüfung laut Schätzung etwas bringt, sonst Z. 5. Fonds im Auslandsdepot in Anlage KAP-INV vor Teilfreistellung.
- Volle Euro werden zugunsten gerundet (Einnahmen ab, Kosten auf), Steuerbeträge behalten Cent.
- Werbungskosten erscheinen nur, wenn sie über dem Pauschbetrag von 1.230 EUR liegen.

## Schätzung (`TaxEngine/IncomeTax`)

Reine Funktion mit Jahreswerten für 2024 bis 2026: Tarif § 32a EStG, Soli mit Milderungszone, Kirchensteuer, Vorsorge, Sonderausgaben,
Krankheitskosten, § 35a, Härteausgleich, Verlustverrechnung bei Kapitalerträgen (Aktienverluste nur mit Aktiengewinnen) und Günstigerprüfung.
„Das nutzt die App für dich“ ist jeweils der Unterschied zur selben Rechnung ohne den Punkt.

Nicht enthalten: Zusammenveranlagung (dann keine Schätzung), Kinder, Progressionsvorbehalt, weitere Einkunftsarten, Verlustvorträge bei Kapitalerträgen.
Prüfstand: Tarif 2025 und 2026 gegen Sekundärquellen (NWB, buzer.de, finanz-tools.de); 2024 sowie die Höchstbeträge der Altersvorsorge sind nicht
gegen eine Quelle geprüft. Ein Test prüft für alle Jahre, dass die Tarifzonen ohne Sprung ineinander übergehen.

## Direkt ans Finanzamt senden

Nicht möglich, solange die App nicht als Steuersoftware registriert ist: Nötig sind eine Registrierung als Hersteller bei ELSTER, die Bibliothek ERiC
und eine Hersteller-ID (<https://www.elster.de/eportal/infoseite/entwickler>), dazu gelten Pflichten aus § 87c AO
(<https://www.elster.de/eportal/infoseite/rechtliches>). Bis dahin werden die Werte in Mein ELSTER übertragen und dort abgesendet.

## Fristen

Pflichtabgabe bis 31. Juli des Folgejahres (am Wochenende der nächste Werktag; bis 2023 verlängert), freiwillig bis 31.12. des vierten Folgejahres.
Als Pflicht gewertet: mehr als 410 EUR Einkünfte neben dem Lohn, Kapitalerträge ohne Steuerabzug über dem Pauschbetrag, festgestellter Verlustvortrag.
Andere Gründe (z. B. zwei Arbeitgeber, Elterngeld) kennt die App nicht.
