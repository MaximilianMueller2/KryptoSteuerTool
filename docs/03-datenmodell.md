# 03 – Datenmodell

Stand: P2. Das Ledger ist unveränderlich und nachvollziehbar: Rohdaten bleiben unangetastet,
Korrekturen sind eigene Overrides mit Audit-Log (siehe [ADR 0002](adr/0002-rohdaten-unveraenderlich.md)).

Code: `src/backend/Domain/Ledger` (Entitäten, Invarianten), `src/backend/Infrastructure/Persistence`
(EF-Core-Konfiguration).

```mermaid
erDiagram
  Account ||--o{ Transaction : bucht
  Transaction ||--|{ TransactionLeg : "hat Beine"
  Asset ||--o{ TransactionLeg : betrifft
  Transaction }o--o{ RawRecord : "stammt aus (RawRecordIds)"
  Transaction ||--o| TransferLink : "TransferOut"
  Transaction ||--o| TransferLink : "TransferIn"
  Asset ||--o{ Price : "EUR-Kurs"
  Asset ||--o{ Lot : "Anschaffung"
  Account ||--o{ Lot : "liegt in"
  Transaction ||--o{ Lot : "Herkunft"
  TaxRun ||--o{ Disposal : "ergibt"
  Lot ||--o{ Disposal : "verbraucht"
  Transaction ||--o{ Disposal : "Veräußerung"
  AuditLogEntry
```

## Entitäten

| Entität | Zweck |
|---|---|
| `Account` | Wallet, Börsenkonto oder Depot (Name, Typ, Plattform, Land, Teilkonto, Kennung wie Kunden-ID oder Wallet-Adresse fürs Kontenverzeichnis; `CheckedAtUtc`: zuletzt als aktuell bestätigt) |
| `Asset` | Symbol, Klasse, ISIN, Contract/Chain, `IsTauschkryptowert` (Reform), `IsWrappedOf` |
| `RawRecord` | unveränderte Rohzeile/Roh-JSON, Quelle, Datei-Hash (SHA-256), Importlauf, Zeitstempel |
| `Transaction` | normalisierte Buchung mit Typ, Zeitpunkt UTC, Konto, Beinen, Verweisen auf Rohdaten, Status |
| `TransactionLeg` | Asset, Menge (immer > 0), Richtung In/Out, Gebührenflag |
| `TransferLink` | verbindet `TransferOut` und `TransferIn` eigener Konten (steuerneutral) |
| `Price` | EUR-Kurs je Asset und Zeitpunkt mit Quelle |
| `Lot` | Anschaffungslos (von der Engine befüllt): Restmenge, Kosten, Regime Alt/Neu |
| `Disposal` | Veräußerung je verbrauchtem Lot: Erlös, AK, Gebührenanteil, Gewinn, Haltetage, steuerpflichtig, Regelsatz-Version |
| `TaxRun` | Berechnungslauf: Parameter, Regelsatz, Hash der Eingabedaten, Ergebnis-Snapshot |
| `AuditLogEntry` | manuelle Änderung mit Vorher/Nachher und Begründung |
| `ImportRun` | Importlauf mit roher Quelldatei (SHA-256), Status Pending/Committed und Bericht (P4) |
| `ExchangeCredential` | Börsen-Zugang je Konto; Key, Secret und Passphrase nur verschlüsselt (P5). Bei Bank, Scalable und Wallet steht dort der zuletzt gemeldete Stand, ebenfalls verschlüsselt, bei Wallets samt den öffentlichen Adressen |
| `SyncState` | letzter erfolgreicher Zeitpunkt je Konto und Endpunkt (P5) |
| `OpeningBalanceDecision` | Angabe zum Kauf von Coins ohne Kaufbeleg je Konto, Coin und Zeitpunkt (Datum, Betrag oder keines von beiden = Kurs dieses Tags) mit Menge; `Unexplained` kennzeichnet Coins, die keine Quelle nennt |
| `SecurityDecision` | Angabe zu einem Wertpapier (Art, Kapitalmaßnahme, fehlender Kauf, Kurse eines Fonds), ein Eintrag je Gegenstand (`Subject`), jede Änderung im Audit-Log, siehe [36](36-wertpapiere.md) |
| `StoredFundReport` | Bestandsliste je iShares-Fonds (Firma, Branche, Land, Gewicht) mit Stichtag; nur der letzte Stand, nur Anzeige |
| `EquityDocument` | Zwischenspeicher des Aktien-Checks (Firmenliste, Zahlen je Unternehmen, Tageskurse), siehe [24](24-aktien-check.md); nur Anzeige |
| `SourceCheckpoint` | Wann eine öffentliche Marktquelle zuletzt gefragt wurde, mit Fehler und Zahl der Fehlversuche; ohne Bezug zum Nutzer, bleibt beim Löschen |
| `StoredCalculation` | Rückrechnung der Kursprognose je Coin mit der Kennung ihrer Angaben (Tabelle `Calculations`); nur öffentliche Marktdaten, ohne Bezug zum Nutzer, bleibt beim Löschen |
| `MarketSeriesPoint` | Tageswert einer Marktreihe für den Bitcoin-Bereich und eigene Kurse von Wertpapieren, frühere Coin-Kurse (`eur-day:`), Kurse von Edelmetall (`metal:`) und eigene Einträge (`manual:`) im Cockpit; nur Anzeige |
| `Possession` | von Hand eingetragener Besitz oder Schuld im Cockpit (Bereich, Wert, Tag; bei Edelmetall Art, Gewicht, Einheit und Feingehalt, bei Krediten Zins und Rate); nur Anzeige |
| `WealthSnapshot` | Stand je Bereich und Tag für den Verlauf im Cockpit |
| `ServiceSecret` | Schlüssel für Gemini (`gemini`) und X (`x`), nur verschlüsselt; ein alter `anthropic` wird nicht mehr benutzt und lässt sich entfernen |
| `AiAnalysis` | gespeicherte Prüfung der Prognose durch eine KI je Klasse und Wert (`Kind`, `Asset`; Einträge vor dem 28.12.2026 gelten als Bitcoin; Antwort, damalige Rechnung der App, Modell, Kurs, Kosten; `CostUsd` leer, wenn unbekannt); nur Anzeige |
| `AiSettings` | eine Zeile je Klasse und Wert: wann die App die KI-Analyse von selbst erneuert, mit welchem Anbieter und Modell, letzter Versuch |
| `RiskReview` | Prüfung der Weltlage durch eine KI für das Black-Swan-Barometer (Antwort, Chance laut KI und App, Stand des S&P 500, Kosten); nur Anzeige |
| `RiskSettings` | eine Zeile: wöchentliche Prüfung der Weltlage, Anbieter, Modell, letzter Versuch |
| `SocialAccount`, `SocialPost` | verfolgte Konten auf X und Kanäle auf Telegram (`Platform`) und ihre Beiträge (30 Tage); daraus je Tag eine Zahl in der Reihe `news-balance` |
| `SocialDay`, `SocialSettings` | gelesene Beiträge von X je Tag und Tagesgrenze, weil X jeden Beitrag abrechnet |
| `AccountStanding` | Letzter vom Anbieter bestätigter Stand je Konto, nur für „Vermögen“ |
| `SyncRun` | Protokoll der Abrufe je Konto |
| `BankMovement` | Umsatz eines Bankkontos: Tag und Betrag, Gegenüber und Zweck verschlüsselt; `Key` je Konto eindeutig. Getrennt von `Transaction`, geht nie in die Steuer ein |
| `BankFetch` | Verbrauchter Abruf bei einer Bank mit Zeitpunkt, für die acht Stunden Pause und die Grenze von vier am Tag. Bewusst ohne Verweis auf ein Konto, damit Löschen und Neuverbinden sie nicht umgeht; Zeilen älter als zwei Tage fallen weg |
| `ReviewItem` | Eintrag der Review-Queue, z. B. Saldo-Abweichung; Ausbau in P11 (P5) |

Eine neue Tabelle immer in `PersonalTables` als eigen oder öffentlich eintragen, sonst fehlt sie in Export und Löschung (Test).

`TaxProfile` (Person oder Unternehmen, Stammdaten verschlüsselt) und `TaxReturn` (eine je Profil und Jahr, Angaben verschlüsselt) gehören zur
Steuererklärung, siehe `docs/08-steuererklaerung.md`. `WageDocument` hält Gehaltsabrechnungen und Lohnsteuerbescheinigungen eines Profils (Datei, Name und Beträge verschlüsselt). `TaxReceipt` hält Belege zu den Ausgaben einer Steuererklärung, je Frage (Datei, Name und Frage verschlüsselt). `Account.TaxProfileId` ordnet ein Konto einem Profil zu; beim Löschen des Profils wird nur die Zuordnung gelöst.

## Regeln

- Mengen und Kurse `decimal(38,18)` (Kurse wie der von SHIB haben viele Nachkommastellen), EUR-Beträge `decimal(28,8)`; Rundung erst im Report.
- Zeitstempel sind UTC (`Offset = 0`); `Transaction.Validate()` prüft das.
- **Idempotenz:** `(Quelle, externe ID)` ist eindeutig; ohne externe ID gilt der Hash des Rohinhalts
  (`IdempotencyKey`). Die Datenbank erzwingt das über partielle Unique-Indizes.
- **Rohdaten sind unveränderlich:** `AppDbContext` verweigert Ändern und Löschen von `RawRecord`
  beim Speichern.
- Fehlende Daten (Kurs, Kostenbasis) werden nicht als 0 angenommen, sondern: `Status = NeedsReview`.

## Invarianten der Beine (`Transaction.Validate`)

| Typ | Beine (ohne Gebühr) |
|---|---|
| Buy, Sell, Trade | genau 1 In und 1 Out |
| Deposit, TransferIn, Staking, Lending, Airdrop, Mining, Bonus, Interest, Dividend, GiftIn | genau 1 In |
| Withdrawal, TransferOut, Fee, Spend, GiftOut | genau 1 Out |
| FuturesPnL, FundingFee, Liquidation, Tax | genau 1 Bein (Gewinn/Erstattung = In, Verlust/einbehaltene Steuer = Out) |

Zusätzlich: Menge > 0, höchstens ein Gebührenbein, Gebührenbeine sind ausgehend.

## Migrationen

Die Migration `Initial` liegt in `src/backend/Infrastructure/Persistence/Migrations`. Neue Migrationen:

```bash
dotnet tool restore                       # installiert dotnet-ef aus dotnet-tools.json
ASPNETCORE_ENVIRONMENT=Development dotnet dotnet-ef migrations add <Name> \
  -p src/backend/Infrastructure -s src/backend/Api -o Persistence/Migrations
```

Die API wendet Migrationen beim Start an, wenn `Database:MigrateOnStartup` auf `true` steht (in
`docker-compose.yml` gesetzt, sonst aus). Integrationstests (`LedgerPersistenceTests`) prüfen Migration,
Idempotenz-Indizes, Genauigkeit der Mengen und die Unveränderlichkeit der Rohdaten gegen echtes PostgreSQL.
