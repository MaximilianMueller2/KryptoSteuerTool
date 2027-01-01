# 04 – Importe

Stand: P7 (Trade Republic). Es gibt das allgemeine CSV-Format `generic-csv` als Referenz, den Bitget-API-Connector
(`bitget-api`), den Bitget-CSV-Import für Futures und Spot (`bitget-csv`) und den Trade-Republic-CSV-Import (`traderepublic-csv`).
CSV für Bitget-Spot, Ein-/Auszahlungen und Earn folgen.

Code: `Application/Imports` (Schnittstelle, Ablauf, Ports), `Importers/` (ein Ordner je Quelle, `Common/` für
gemeinsame Bausteine), `Infrastructure/Persistence/EfImportStore.cs`, `Api/Endpoints/ImportEndpoints.cs`.

## Ablauf eines Importlaufs

```mermaid
sequenceDiagram
  participant U as Nutzer
  participant A as API
  participant S as ImportService
  participant I as IImporter
  participant DB as PostgreSQL
  U->>A: POST /api/imports (Datei, accountId)
  A->>S: PreviewAsync
  S->>S: SHA-256 der Datei, Importer wählen (CanHandle)
  S->>I: Parse, Normalize
  S->>DB: Duplikate prüfen (nur lesen)
  S->>DB: ImportRun (Pending) mit Rohdatei und Bericht
  A-->>U: 201 mit Vorschau
  U->>A: POST /api/imports/{id}/commit
  S->>I: erneut Parse, Normalize
  S->>DB: Assets, RawRecords, Transactions, Run=Committed (eine Transaktion)
  A-->>U: 200 mit Ergebnis
```

1. **Roh speichern:** Die Datei wird unverändert im `ImportRun` abgelegt (SHA-256). Vorschau schreibt sonst nichts.
2. **Parsen und normalisieren:** `Parse` liefert `RawRecord`s, `Normalize` daraus `Transaction`s. Neue Assets
   werden nur im Speicher angelegt (`AssetCatalog`) und erst beim Festschreiben gespeichert.
3. **Duplikate verwerfen:** über `(Quelle, externe ID)`, ohne externe ID über den Inhalts-Hash der Zeile. Auch
   doppelte Zeilen innerhalb einer Datei zählen als Duplikat. Die Datenbank sichert das zusätzlich über Unique-Indizes ab.
4. **Vorschau:** Der Importbericht zeigt, was passieren würde.
5. **Bestätigen:** Beim Commit wird neu analysiert (andere Läufe könnten dazwischen festgeschrieben haben) und
   dann in einer Transaktion geschrieben.
6. **Löschen:** nur unbestätigte Läufe. Bestätigte Läufe und ihre Rohdaten bleiben ([ADR 0002](adr/0002-rohdaten-unveraenderlich.md)).

## Importbericht

| Feld | Bedeutung |
|---|---|
| `rowsRead` | gelesene Datenzeilen (ohne Kopfzeile) |
| `new` | neue Buchungen |
| `duplicates` | bereits importierte oder doppelte Zeilen |
| `needsReview` | Buchungen mit Status `NeedsReview` |
| `errors` | `lineNumber` und `reason` je fehlerhafter Zeile; diese Zeilen werden nicht geschrieben |
| `unknownTypes` | unbekannte Transaktionstypen der Quelle |
| `warnings` | Hinweise ohne Abbruch: abgeleitete Zeitzone, Lücken im Kontostand, Buchungen, die schon aus einer anderen Quelle vorliegen |
| `periodFromUtc`, `periodToUtc` | Zeitraum der Datei (erste bis letzte Buchung, auch über schon vorhandene Zeilen) bzw. Zeitfenster des API-Abrufs |
| `periodComplete` | `true`, wenn die Quelle alle Buchungen des Zeitraums garantiert (vollständiger API-Abruf ohne ausgefallenen Endpunkt) |

**Unbekannte Typen werden nie stillschweigend verworfen:** Sie werden als `Transaction` mit
`Type = Unknown`, `Status = NeedsReview` und Hinweis im `Note` gespeichert und landen in der Review-Queue.

## API

| Endpunkt | Zweck |
|---|---|
| `POST /api/accounts`, `GET /api/accounts` | Konten anlegen/auflisten (Importe brauchen ein Konto) |
| `POST /api/imports` | Multipart: `file`, `accountId`, optional `source`, optional `timeZone` (Zeitzone der Datei, z. B. `+02:00`); liefert die Vorschau (201) |
| `GET /api/imports/{id}` | Bericht eines Laufs |
| `POST /api/imports/{id}/commit` | festschreiben (409, wenn schon bestätigt) |
| `DELETE /api/imports/{id}` | nur unbestätigte Läufe (409 sonst, 204 bei Erfolg) |
| `POST /api/imports/batch` | Sammel-Upload, Multipart: beliebig viele `files` (CSV, JSON, TXT, ZIP), optional `accountId`; liefert je Datei Quelle, Konto, `accountCreated`, Vorschau (`run`) oder `skipped`/`error` |
| `POST /api/imports/batch/commit` | `{ "runIds": [...] }`: übernimmt nacheinander; liefert `committed` und `unchanged` (Dateien ohne neue Buchungen, verworfen) |
| `GET /api/ledger`, `GET /api/ledger/{kontoId}` | Datenbestand je Konto (siehe unten) |
| `GET /api/ledger/{kontoId}/csv` | fortlaufende CSV eines Kontos |
| `POST /api/ledger/{kontoId}/checked` | bestätigt, dass es seit dem letzten Export nichts Neues gab (204; 404 ohne Konto) |

Fehler: 400 (leere/unbekannte Datei, unbekannte Quelle), 404 (Lauf oder Konto fehlt), 409 (Zustand passt nicht).
Das Upload-Limit ist das Kestrel-Standardlimit (ca. 30 MB).

## Sammel-Upload (mehrere Dateien, Ordner, ZIP)

- ZIP-Archive werden entpackt; berücksichtigt werden `.csv`, `.json` und `.txt`. Ordner `__MACOSX/` und versteckte Dateien werden ignoriert,
  andere Dateitypen und ZIPs im ZIP als übersprungen gemeldet. Grenzen gegen übergroße Archive: 500 Dateien, 100 MB je Datei, 300 MB insgesamt
  (gezählt werden die tatsächlich entpackten Bytes). Ein beschädigtes ZIP wird gemeldet, die übrigen Dateien laufen weiter.
- **Leere Dateien** (nur Kopfzeile) werden als leer übersprungen. Bekannte Dateien ohne eigene Buchungen erklärt der Importer
  (`IImporter.Describe`): Übersichten werden übersprungen, wenn die Datei mit den Buchungen im selben Upload liegt, sonst wird genannt, welche Datei
  fehlt. Bekannte, aber nicht unterstützte Dateien **mit** Zeilen sind Fehler, damit nichts stillschweigend fehlt.
- Dieselbe Datei zweimal im Upload wird einmal verarbeitet; ein hochgeladener Datenbestand-Export dieser App (erste Zelle `Datenbestand`) wird erkannt
  und übersprungen.
- **Zuordnung:** Jeder Importer nennt seine Plattform (`IImporter.Preset`: Bitget, Trade Republic, Scalable Capital, Bitvavo). Gibt es genau ein Konto dieser Plattform,
  landet die Datei dort; gibt es keins, wird es mit Name, Art und Land der Vorgabe angelegt; bei mehreren Konten oder dem allgemeinen CSV muss
  `accountId` gewählt werden.
- Jede Datei wird wie beim Einzelimport als eigene Vorschau gespeichert. Beim Übernehmen wird jede neu gegen den Bestand geprüft, Überschneidungen
  zwischen den Dateien des Uploads zählen also nur einmal. Dateien, deren Vorschau keine neuen Buchungen hat, werden verworfen statt gespeichert.

## Datenbestand je Konto

Alle Buchungen eines Kontos aus allen Dateien und API-Abrufen bilden seinen Datenbestand. `GET /api/ledger` liefert je Konto: Anzahl, erste und
letzte Buchung, `lastUpdatedUtc` (letzter übernommener Import oder Sync), `completeUntilUtc` („lückenlos bis“) mit `basis` (`Api` oder `File`),
`gaps`, `nextSyncDeadlineUtc`, `hints`, die Dateien mit Zeitraum und eine Zusammenfassung der API-Abrufe. `state` ist `Empty`, `Complete`,
`Warning` (Hinweis) oder `Gap` (Lücke).

Regeln (`LedgerCoverage`):

- Ein vollständiger API-Abruf deckt sein Zeitfenster ab (Bitget: höchstens 90 Tage zurück, `IImporter.HistoryLimitDays`). Ist ein Endpunkt
  ausgefallen (`failedSections` im Bündel), gilt der Abruf nur wie eine Datei.
- Eine Datei deckt den Zeitraum von ihrer ersten bis zu ihrer letzten Buchung ab. Das Exportdatum steht nicht in den Dateien, „lückenlos bis“ ist
  deshalb bei Dateien die letzte Buchung (vorsichtig gerechnet).
- **Lücke:** Beginnt ein API-Abruf nach dem Ende der bisherigen Daten, fehlen dazwischen möglicherweise Buchungen (z. B. mehr als 90 Tage ohne Sync).
  Eine später hochgeladene Datei, die den Zeitraum enthält, schließt die Lücke. Zwischen zwei Dateien wird keine Lücke gemeldet (ohne Buchungen in der
  Zwischenzeit ist dort nichts erkennbar).
- Beginnt der Bestand mit einem API-Abruf, weist ein Hinweis darauf hin, einmal den vollständigen CSV-Export hochzuladen.
- **Fehlende ältere Historie:** Beginnt die früheste Datei eines Bereichs (`IImporter.SectionOf`: Bitget Spot, Futures je Coin) mit vorhandenem Bestand
  (`historyMissing` im Bericht), ist der Status mindestens `Warning`, `historyMissingBeforeUtc` nennt den Beginn und ein Hinweis bittet um einen älteren
  Export. Ein später hochgeladener Export, der früher und bei 0 beginnt, erledigt den Hinweis.
- 30 Tage vor Ablauf der 90 Tage erinnert ein Hinweis an den nächsten Sync; danach meldet er, für welchen Zeitraum nur noch ein CSV-Export hilft.
- Läufe von vor dieser Auswertung ohne Zeitraum im Bericht: API-Läufe lesen ihr Zeitfenster aus dem gespeicherten Bündel, Dateien nutzen den Zeitraum
  der gespeicherten Buchungen ihrer Quelle.

**Veraltete Daten:** `checkedAtUtc` (`Account.CheckedAtUtc`) hält fest, wann ein Konto zuletzt als aktuell bestätigt wurde: per Klick oder durch einen Export, der nichts Neues enthielt. Buchungen ändert das nicht.
Die Oberfläche (`stale-accounts.ts`) weist auf ein Konto hin, wenn sein Stand (jüngster aus Import und Bestätigung) älter als 30 Tage ist. Bei angebundenen Börsen zählt stattdessen, ob der Abruf klappt;
bei Banken zusätzlich, ob sie Bewegungen nach dem letzten Export melden.

**Fortlaufende CSV** (`GET /api/ledger/{kontoId}/csv`, `Datenbestand-{Konto}-bis-{datum}.csv`): UTF-8 mit BOM, Semikolon, Dezimalkomma (öffnet
direkt in Excel). Kopfblock mit Konto, Plattform, Kennung, „Zuletzt aktualisiert am“, „Lückenlos bis“, Buchungen (Anzahl, Zeitraum), Quellen,
Hinweisen und Erstellungszeit; darunter je Buchung: Nr, Jahr, Datum und Uhrzeit (deutsche Zeit), Zeitpunkt (UTC), Art, Status, Eingang/Ausgang/Gebühr
(Menge, Asset), Notiz, Herkunft (Datei bzw. API-Abruf), Quelle, externe ID, Buchungs-ID. Werte, die mit `=`, `+`, `@` beginnen, werden mit `'`
entschärft (keine Formeln in Excel). Die Datei wird bei jedem Abruf aus dem Bestand erzeugt; gespeichert sind weiterhin nur die unveränderten
Rohdaten. Sie liegt auch im Unterlagenpaket (`Datenbestand/`).

## Format `generic-csv`

```csv
id,timestamp,type,asset,amount,counter_asset,counter_amount,fee_asset,fee
t-2,2026-01-11T10:00:00+01:00,buy,BTC,0.05,EUR,2500,EUR,2.5
```

- Komma oder Semikolon (aus der Kopfzeile erkannt), Anführungszeichen nach RFC 4180, UTF-8 mit/ohne BOM.
- `timestamp`: ISO 8601; ohne Zeitzone gilt UTC, mit Offset wird nach UTC umgerechnet.
- Zahlen mit Punkt als Dezimaltrenner. `id` ist optional (ohne `id` gilt der Inhalts-Hash der Zeile).
- `type`: Name aus `TransactionType` (Groß-/Kleinschreibung egal, Unterstriche erlaubt, z. B. `transfer_out`).
- Buy, Sell, Trade: `asset/amount` = Erhaltenes, `counter_asset/counter_amount` = Gegebenes.
- Futures-Typen: Vorzeichen von `amount` bestimmt die Richtung (Gewinn = In, Verlust = Out).
- Gebühr: `fee` und `fee_asset` (immer ausgehend).
- `note` (freiwillig): Vermerk zur Buchung. „Airdrop“, „Hard Fork“, „DeFi“ oder „Wrapping“ kennzeichnet den Vorgang im Report. Ältere Dateien ohne diese Spalte bleiben gültig.

Beispieldateien: `tests/fixtures/generic-csv/`.

## Ein Fenster für alle Wege (#188)

Ausdrücklicher Wunsch: Verbinden geht nur über den Knopf oben rechts an der Karte und führt Schritt für Schritt, so wie die Steuererklärung.

- **`connect-window`** legt an, verbindet, nimmt Dateien an und ändert Angaben. Öffnen darf es nur die Seite „Konten“ (`openConnect`); andere Seiten verweisen mit `?neu=ja`, `?anbieter=`, `?art=bank` oder `?konto=…&verbinden=ja` dorthin.
- **Reihenfolge:** Anbieter, Art (nur bei unbekannten Namen), Angaben, Weg (nur wenn es mehr als einen gibt), dann die Schritte des Wegs. Welche Wege es gibt und wie viele Schritte, steht in `ways.ts`.
- **Ein neuer Weg** ist eine Komponente, die `Way` erweitert und `ks-step-frame` nutzt. Ein neuer Anbieter mit Key braucht keine.
- **Auf der Karte** steht, was ist: Art mit Zeichen, Stand, Datenbestand und was fehlt. Erklärungen stehen nur in der Hilfe (`/konten/hilfe`), auf der Karte klappen höchstens Buchungen auf.

## Anbieter-Katalog der Oberfläche

`src/frontend/src/app/pages/accounts/provider-list.ts` beschreibt 52 Börsen, Broker und Wallets: Art, Land, Logo, andere Schreibweisen, Fundort der Kennung,
Weg zum Export, offizielle Hilfeseite und ob die App den Anbieter selbst abrufen (`api`) oder dessen Datei direkt lesen kann (`export.direct`).
Suche und Zuordnung stehen in `account-catalog.ts`; ein Konto gehört zum Anbieter, wenn Plattform, Name oder eine Schreibweise übereinstimmt („ByBit“ = Bybit).

- **Quellen:** Hilfeseiten der Anbieter und Anleitungen von Steuerprogrammen (Blockpit, CoinTracking, Koinly, Waltio), Stand Dezember 2026, gelesen über Suchergebnisse. Kein Weg wurde in einem echten Konto nachgeklickt.
  Ist kein Weg belegt, bleibt `steps` leer und die Oberfläche nennt nur Suchbegriffe.
- **Land:** Sitz der Gesellschaft für Kunden in Deutschland, soweit bekannt; sonst `null`, dann fragt die Oberfläche. Einmal im Jahr prüfen.
- **Logos:** `public/logos`, mit der App ausgeliefert, damit kein Anbieter und kein Dritter vom Besuch erfährt. Quellen und Lizenzen in `public/logos/LICENSE.txt`. Ohne Logo erscheinen Anfangsbuchstaben.
- **Vorlage:** `public/vorlagen/buchungen.csv` enthält nur die Kopfzeile von `generic-csv`. Die Beispielzeilen stehen in der Oberfläche und werden in `ImportServiceTests` eingelesen.

Welcher Anbieter zu einer Person passt, beantwortet der Finder unter `/konten/finden`; siehe `docs/16-boersen-finder.md`.

Neuer Anbieter: Eintrag in `provider-list.ts`, Logo als quadratisches SVG in `public/logos`. `api` oder `direct` nur setzen, wenn es den Importer wirklich gibt.

## Wie füge ich einen neuen Broker hinzu?

1. **Fixture anlegen:** **erfundene** Beispieldatei unter `tests/fixtures/<quelle>/`, auch mit Sonderfällen
   (unbekannter Typ, kaputte Zeile, Duplikat). Aus einem echten Export wird nur der Aufbau übernommen (Spalten, Buchungsarten,
   Vorzeichen, Zahlenformat), nie ein Betrag, Zeitpunkt, Wertpapier oder eine Kennung. Namen und Kennungen zu entfernen reicht nicht.
   Vor dem Commit `node scripts/echte-daten-suchen.mjs` ausführen (siehe [07-betrieb.md](07-betrieb.md)).
2. **Tests zuerst:** in `tests/Importers.Tests` ein Test, der die Datei über `ImportService` mit `InMemoryImportStore`
   einliest und erwartete Buchungen, Fehlerzeilen und `NeedsReview`-Fälle prüft.
3. **Importer schreiben:** Ordner `src/backend/Importers/<Quelle>/` mit einer Klasse, die `IImporter` implementiert:
   - `Source`: eindeutiger Name (z. B. `bitget-csv`).
   - `CanHandle`: erkennt die Datei an Kopfzeile/Struktur, ohne Seiteneffekte.
   - `Parse`: liefert je Datenzeile ein `RawRecord` mit `Payload` (Originaltext), `ContentHash`
     (`IdempotencyKey.Sha256Hex(payload)`), `ExternalId` (falls die Quelle eine liefert), `LineNumber`,
     `FileHash`, `ImportRunId`, `ImportedAtUtc` aus dem `ImportContext`. Unlesbare Zeilen mit
     `context.AddError(zeile, grund)` melden, `context.RowsRead` hochzählen.
   - `Normalize`: baut aus dem `RawRecord` die `Transaction`(s). Assets über `context.Assets.Resolve(symbol)`.
     Jede Buchung muss `Transaction.Validate()` bestehen (siehe [03-datenmodell.md](03-datenmodell.md)).
     Nicht normalisierbar: `ImportRowException` mit lesbarem Grund. Unbekannter Typ: `Type = Unknown`,
     `Status = NeedsReview`, `context.AddUnknownType(name)`.
   - Hat die Quelle mehrere Buchungen je Zeile, müssen `ExternalId`/`ContentHash` je Buchung eindeutig sein.
4. **Registrieren:** eine Zeile in `ImportersAssembly.AddImporters` (`services.AddSingleton<IImporter, ...>()`).
5. **Zeitstempel in UTC**, Mengen als `decimal`, Rundung erst im Report; Fehlendes (Kurs, Kosten) nie als 0 annehmen.
6. Nennt die Quelle den Bestand nach jeder Buchung, zusätzlich `IOpeningBalanceReader` implementieren und registrieren (Beispiel `BitgetOpeningBalances`); dann erkennt
   die App Anfangsbestände selbst.
7. `docs/04-importe.md` (Format der Quelle) und `CHANGELOG.md` ergänzen.

Die Abhängigkeitsregeln prüft der Architekturtest: `Importers` kennt weder `Infrastructure` noch `Api` noch `TaxEngine`.

## Angebundene Börsen: automatischer Abruf und Live-Kontostände

| Anbieter | Automatisch | Warum |
|---|---|---|
| Bitget | ja, über die offizielle API | siehe unten |
| Bitvavo | ja, über die offizielle API | siehe [Bitvavo-API](#bitvavo-api-bitvavo-api) |
| Bybit | ja, über die offizielle API | siehe [Bybit-API](#bybit-api-bybit-api) |
| Kraken | ja, über die offizielle API | siehe [Kraken-API](#kraken-api-kraken-api) |
| Kraken Futures | ja, über die offizielle API | eigenes Konto mit eigenem Key, siehe [Kraken Futures](#kraken-futures-kraken-futures-api) |
| Coinbase | ja, über die offizielle API | siehe [Coinbase-API](#coinbase-api-coinbase-api) |
| Scalable Capital | Depot, Guthaben und Kurse ja, Buchungen nein | Ein Skript auf dem Rechner fragt das offizielle Programm des Brokers, siehe [Scalable verbinden](#scalable-verbinden-scalable). Buchungen kommen aus dem Export |
| Wallets | Stand ja, Buchungen nein | Über die öffentliche Adresse aus der Blockchain (Bitcoin, Ethereum, Solana), siehe [Wallets](#wallets-über-die-blockchain-wallet) |
| Trade Republic | Guthaben ja, Depot nein | Über die gesetzliche Kontoschnittstelle, siehe [unten](#trade-republic-verbinden-bank). Käufe, Verkäufe und Depotbestand gibt es dort nicht, sie kommen aus dem Export. Inoffizielle Programme geben sich als App von Trade Republic aus und brauchen Telefonnummer und PIN; das verbietet die Kundenvereinbarung, die App baut es nicht ein |

- **Wann:** beim Start der App, beim Öffnen der Oberfläche bzw. bei der Rückkehr zu ihr (`POST /api/connections/refresh`) und täglich um 03:30 UTC
  (`ExchangeRefreshService`). Automatisch wird ein Konto höchstens alle 15 Minuten abgerufen, „Jetzt abrufen“ geht immer, außer bei [Banken](#bankabruf-nur-alle-acht-stunden). Verschiedene Anbieter werden gleichzeitig abgerufen
  (`ExchangeHub`), ein Fehler betrifft nur sein Konto und steht dort im Klartext. Abschaltbar mit `Exchanges:AutoRefresh:Enabled=false`.
- **Laufend:** Die geöffnete App prüft alle 10 Sekunden die Kontostände (`POST /api/connections/watch`, antwortet sofort), im Hintergrund prüft sie der Server alle 5 Minuten. Ändert sich
  einer, holt die App gleich die Buchungen dazu, höchstens einmal je Minute und bis zu dreimal, weil manche Börse eine Buchung etwas später nennt als den neuen Kontostand. Ein Handel, der den
  Kontostand nicht ändert, kommt mit dem nächsten regulären Abruf. „Live“ heißt also: Sekunden, nicht Echtzeit.
- **Belege:** Ein Abruf ohne eine einzige neue Buchung bleibt höchstens alle 20 Stunden als Beleg gespeichert (`ImportService.SyncAsync`), sonst füllten Tausende gleiche Dateien das Unterlagenpaket. Jeder Abruf mit neuen
  Buchungen bleibt immer.
- **Kein Passwort:** Die App fragt nie nach Benutzername, Passwort, PIN oder Bestätigungscode einer Börse. Ein Key mit Leserecht genügt; er kann weder handeln noch auszahlen und lässt sich jederzeit löschen.
- **Protokoll:** `GET /api/connections/{id}/runs` nennt die letzten Abrufe eines Kontos (`SyncRuns`, höchstens 100 Zeilen je Konto). Gleiche Ergebnisse ohne neue Buchungen nacheinander sind eine Zeile mit Anzahl, sonst verdrängten sie jede Störung. Zugangsdaten stehen nie darin.
- **Stand:** `GET /api/connections` (läuft gerade etwas, letzter Abruf, Fehler).
- **Kontostand:** `GET /api/connections/balances` fragt die Börsen direkt ab. Den letzten bestätigten Stand je Konto hält `AccountStandings` fest (bei einer Änderung, sonst alle 5 Minuten): Er gilt unter „Vermögen“ nach einem Neustart und bei einer Störung weiter, mit seiner Uhrzeit, nie für die Steuer. Wird der Zugang entfernt oder ersetzt, verschwindet er. Antwortet eine langsam, steht der letzte Kontostand mit seiner Uhrzeit da und der neue folgt. Den ungefähren Euro-Wert liefert der öffentliche Ticker von Bitvavo
  (`GET /v2/ticker/price`, ohne Anmeldung und ohne Angaben zum Nutzer). Er dient nur der Anzeige, **nie der Steuer**. Coins ohne Kurs werden genannt und nicht als 0 gezählt.
  Gleiche Kürzel für verschiedene Coins sind möglich, deshalb „ca.“. Der offene Gewinn oder Verlust von Futures steht bei Bitget, Bybit und Kraken Futures getrennt daneben (`GetStandingAsync`, `openResults`).
- **Offene Positionen** (`ExchangeStanding.Positions`): Bitget nennt sie über `/api/v2/mix/position/all-position` (klassisch) und `/api/v3/position/current-position` (Unified), Bybit über `/v5/position/list`. Gefragt wird nur, wenn das Konto Sicherheiten oder ein offenes Ergebnis nennt. `null` heißt unbekannt, eine
  leere Liste heißt, dass nichts offen ist; scheitert nur dieser Abruf, gilt der Kontostand trotzdem. Kraken Futures nennt die App noch nicht einzeln. Felder nach den Typen der npm-Pakete, nur mit nachgestellten Antworten geprüft.
- **Bitget-Futures:** Guthaben = `accountEquity` minus `unrealizedPL`, sonst `available` + `locked` + `isolatedMargin`. `available` allein lässt die Sicherheiten einzeln besicherter Positionen aus; bis Dezember 2026 zeigte die App
  deshalb zu wenig Guthaben und meldete eine Saldo-Abweichung. Verglichen wird nur das gebuchte Guthaben, sonst löste jede Kursbewegung einen Abruf aus.
- **Gleichzeitig abrufen, nacheinander speichern:** Je Anbieter und je Konto läuft ein Abruf, verschiedene Anbieter warten nicht aufeinander. Festgeschrieben wird immer nur
  ein Import (`ImportGate`), sonst könnte derselbe Coin doppelt entstehen. Ein Abruf läuft weiter, wenn der Nutzer die Seite schließt.
- **Neue Börse:** ein Ordner in `Importers` und je eine Zeile in `AddExchanges` und `provider-list.ts` (`api` mit den Schritten zum Key).
  - `KeyConnector` bringt den Ablauf mit: Key prüfen und verschlüsseln, abrufen ab einer Woche vor dem letzten Erfolg, importieren, Kontostand abgleichen. Die Börse nennt nur, wie man sie
    fragt. Wer mehrere Teilbereiche mit eigenem Stand hat (Bitget, Bybit), setzt `IKeyConnector` selbst um.
  - `Fields` nennt die Angaben beim Verbinden; Endpunkt (`/api/accounts/{id}/{provider}`) und Formular entstehen daraus. `Traits` sagt, ob Buchungen kommen, ob der Kontostand laufend
    abgefragt werden darf und wie oft. Hub und Oberfläche fragen danach, nie nach dem Namen.
  - `HttpRetry` wiederholt bei Störungen nach der Regel der Börse (`RetryRule`). Fehler sind immer `ExchangeApiException`; `KeyValues.Hide` streicht Schlüssel aus jeder Meldung.
  - Der gemeinsame Prüfsatz `ExchangeContract` (Tests) ist Pflicht: Dubletten, abgelaufener Zugang, Teilausfall, kurze Störung, nur lesende Aufrufe, kein Geheimnis in Meldungen.

### Banken und Trade Republic verbinden (`bank`)

Code: `Importers/Banking` (`BankClient`, `BankSyncService`), `Application/Banking` (`IBankMoveStore`), Tabelle `BankMovements`, Endpunkte `/api/accounts/{id}/bank` (Stand, `start`, `login` zum Abbrechen, `confirm`, `sync`, `moves`, Trennen) und `/api/bank/return`, Oberfläche `connect-window/bank-way` und `bank-return` (`/zurueck`).

- **Bankkonto (`AccountType.Bank`):** jede Bank, die Enable Banking in Deutschland anbietet. Passt der Name auf mehrere („Sparkasse“) oder keine, nennt `start` die Liste und der Nutzer wählt; geraten wird nie. Ob eine Bank dabei ist, zeigt erst diese Liste.
- **Ein Schlüssel für alle:** Der Schlüssel gehört zur Anwendung bei Enable Banking. Er liegt seit #185 einmal verschlüsselt unter den Dienstschlüsseln (`enable-banking`) und bleibt nach Abbrechen und Trennen, damit ihn niemand zweimal heraussuchen muss; „Deine Daten“ löscht ihn. Ist er bekannt (`KeyKnown`), entfällt die Schlüsseldatei.
- **Leere Kontenliste:** Im privaten Zugang entfernt der Dienst jedes nicht verknüpfte Konto aus der Antwort und meldet [keinen Fehler](https://enablebanking.com/docs/faq/). Die App merkt sich das (`BankStatus.Unlinked`, `BankOutcome.Unlinked`) und nennt genau den fehlenden Schritt; die Anmeldung muss danach neu beginnen, weil der Code nur einmal gilt.
- **Zwei Anmeldungen, die gleich aussehen:** „Link accounts“ im Portal von Enable Banking gibt ein Konto frei, die Anmeldung aus der App holt den Zugang. Beide zeigen dieselben Seiten der Bank. Die Freigabe geht [nur im Portal](https://enablebanking.com/docs/api/linked-accounts/); eine Schnittstelle oder einen Direktlink dafür gibt es nicht, deshalb kann die App sie nicht abnehmen. Nur ein eigener Vertrag mit Enable Banking hebt das auf.
- **Beliebig viele Banken:** Jede Anmeldung hat ihr eigenes `state`. `ReturnAsync` sucht darüber unter allen offenen Anmeldungen das richtige Konto, es dürfen also mehrere zugleich offen sein (Test).
- **Umsätze** liegen in `BankMovements`, getrennt von den Buchungen der Steuer: Betrag und Tag im Klartext, Gegenüber, Zweck und IBAN verschlüsselt. Sie gehen nie in Steuer oder Report ein und nie einzeln an eine KI; gerundete Summen nur nach Einwilligung ([28](28-finanzplan.md#9-eigene-frage-an-eine-ki)). Nur Gebuchtes zählt (`BOOK`), Vorgemerktes nicht.
- **Dubletten:** Der Schlüssel ist ein Hash aus Konto und `entry_reference`; fehlt diese, aus Tag, Betrag, Währung und laufender Nummer. Jeder Abruf fragt 14 Tage zurück, weil Banken nachtragen. Der erste Abruf nach der Anmeldung holt mit `strategy=longest`, was die Bank hergibt,
  lehnt sie ab, 90 Tage. Bei Trade Republic genügen immer 90 Tage.
- **Kredite** (`LOAN`) zählen nicht als Guthaben und gehören unter „Vermögen“ zu den Schulden. Ein überzogenes Konto mindert das Vermögen. Fremdwährung erscheint ohne Kurs.
- **Bankkonten fehlen bewusst** bei Steuerprofilen, beim Hochladen und unter „Krypto prüfen“, weil es dort keine Buchungen gibt.

Für Trade Republic gilt außerdem:

- **Weg:** Trade Republic ist eine Bank und muss zugelassenen Diensten Konto und Umsätze zeigen (PSD2). Den Zugang vermittelt [Enable Banking](https://enablebanking.com/docs/); für eigene Konten und private Zwecke geht das
  [ohne Vertrag](https://enablebanking.com/docs/api/linked-accounts/). Die Anmeldung läuft auf der Seite der Bank, die App sieht weder Telefonnummer noch PIN. Es sind nur Leserechte angefragt.
- **Warum nicht direkt:** Die [Kundenvereinbarung](https://assets.traderepublic.com/assets/files/CA_DE-de.pdf) (Ziffer 1.3) untersagt Zugänge über fremde Programme und droht mit Kündigung; ausgenommen sind Dritte über die dafür vorgesehene Schnittstelle.
- **Was ankommt:** Guthaben, dazu Betrag und Tag der Umsätze ([Stand August 2026](https://enablebanking.com/docs/markets/de/)). Ohne Art, Papier und Stückzahl lässt sich daraus keine Buchung machen, deshalb **importiert die App nichts**. Sie zeigt das Guthaben (Konten, Vermögen) und zählt
  Umsätze, die mehr als drei Tage nach der letzten Buchung liegen: „seit deinem letzten Export“. Bis zu drei Tage Abstand können dieselbe Buchung sein (Handelstag und Wertstellung).
- **Takt:** von selbst alle acht Stunden und [nie öfter](#bankabruf-nur-alle-acht-stunden). Die Freigabe gilt höchstens 90 Tage; ab 14 Tagen vorher steht „Verbindung erneuern“ vorn.
- **Rücksprung (#185):** Enable Banking verlangt eine https-Adresse, die App selbst läuft ohne. Der kleine Dienst `zurueck` (`src/return`, nur `127.0.0.1:443`) nimmt `https://localhost/zurueck` an und leitet an die App weiter (`/zurueck`), die Code und `state` sofort aus der Adresszeile nimmt und die Verbindung abschließt.
  Das Zertifikat erzeugt die API selbst (`ReturnCertificate`, nur für „localhost“, kann keine weiteren ausstellen); es liegt in einem eigenen Volume, damit die Warnung des Browsers nicht nach jedem Update wiederkommt. Der Dienst schreibt kein Protokoll, weil der Code in der Adresse steht.
  Steht bei der Anwendung eine eigene https-Adresse, die auf `/zurueck` endet, nimmt die App diese. Läuft der Dienst nicht (Port belegt, API aus der IDE gestartet), bleibt das Einfügen der Adresse als Ausweg.
- **Schlüssel:** Kennung, privater Schlüssel, Sitzung und letzter Stand liegen nur verschlüsselt (`ISecretProtector`) in der Datenbank. „Trennen“ beendet die Freigabe und löscht sie. Meldungen des Dienstes werden nie angezeigt, weil Kontodaten darin stehen können.
- **Im Vermögen:** Ein von Hand eingetragenes Bargeld desselben Kontos wird durch das Guthaben ersetzt. Coins und Wertpapiere kommen weiter aus den Buchungen (`CashOnly`).
- **Lücke zwischen zwei Exporten** (`PendingMoves`): siehe [10](10-cockpit.md#lücke-zwischen-zwei-exporten).
- **Geprüft** mit nachgestellten Antworten nach der Doku. Am 29.12.2026 wurde erstmals eine echte Bank verbunden; der erste Abruf gelang und lieferte Umsätze mit Händler und Zweck. Trade Republic wurde nie mit einem echten Konto ausgeführt.

#### Bankabruf nur alle acht Stunden

Ausdrücklicher Wunsch: Zwischen zwei Abrufen liegen immer acht Stunden, und niemand kann dazwischen von Hand abrufen. Die App darf nie öfter fragen, als Banken erlauben, sonst droht eine Sperre. Viele Banken lassen [vier Abrufe am Tag](https://enablebanking.com/docs/faq/) zu, wenn der Kunde nicht am Bildschirm sitzt.

- **Eine Stelle für alle Wege:** `BankSyncService.SyncAsync` verbraucht über `IBankFetchStore.TryTakeAsync` einen Abruf, **bevor** die Bank gefragt wird (Tabelle `BankFetches`). So zählen auch Fehlversuche, Netzfehler, Abstürze, Neustarts und gleichzeitige Aufrufe. Wer Kontodaten auf einem neuen Weg holt, muss dieselbe Stelle benutzen.
- **Was zählt:** je Verbindung und je echtem Bankkonto (Hash aus der Kennung der Bank oder der IBAN). Trennen, Löschen, Neuverbinden oder dasselbe Konto zweimal zu verbinden bringt keine neuen Abrufe.
- **Je Bank, nicht über alle Banken zusammen:** Die Grenze setzt nach der [Doku von Enable Banking](https://enablebanking.com/docs/faq/) die Bank selbst („target ASPSP“); eine eigene Grenze des Dienstes steht dort nicht. Mehrere Banken nehmen sich also nichts weg. Grundlage ist
  Artikel 36 Absatz 5 der [Verordnung (EU) 2018/389](https://eur-lex.europa.eu/eli/reg_del/2018/389/oj/eng): viermal in 24 Stunden, wenn der Kunde nicht selbst fragt. Worauf genau eine Bank zählt (Freigabe, Konto oder Art der Abfrage), ist je Bank verschieden. Verordnung und Angaben der Banken nur in
  Suchauszügen gelesen (30.12.2026). Zwei getrennte Freigaben bei derselben Bank zählt die App einzeln.
- **Zweite Sicherung:** höchstens vier in 25 Stunden (`BankFetchLimit.PerDay`), falls ein Abruf doppelt zählt. Gleitend, weil keine Bank sagt, wann ihr Tag beginnt, und der Tag der Zeitumstellung 25 Stunden hat.
- **Kein Knopf „Jetzt abrufen“:** Die Karte nennt stattdessen den nächsten Abruf (`NextFetchAtUtc`), der automatische wartet bis dahin (`RestsUntilAsync`), auch nach einem Netzfehler. Nur nach dem ersten Verbinden fragt die App sofort. Wer trennt und in den acht Stunden neu verbindet, wartet auf den Kontostand.
- **Sagt die Bank selbst, dass Schluss ist** (`ASPSP_RATE_LIMIT_EXCEEDED` oder 429), ruht die Verbindung 25 Stunden. Der Dienst rät zu sechs, hier geht Vorsicht vor.
- **Ein Abruf** fragt je Konto einmal nach dem Stand und einmal nach den Umsätzen. Lehnt die Bank beim allerersten Mal die ganze Geschichte ab, kostet der zweite Versuch einen weiteren. Er gehört zum selben Abruf und wartet keine Pause ab (`sameFetch`).
- **Was der Dienst offenlässt:** ob Banken Stand und Umsätze einzeln zählen und ob Folgeseiten langer Umsatzlisten mitzählen. Angenommen ist das Übliche: jede Art für sich, Folgeseiten nicht. Viele Folgeseiten gibt es nur beim ersten Abruf, danach fragt die App 14 Tage zurück.
- **Kopfzeilen für „Nutzer ist anwesend“** (`Psu-Ip-Address` und andere) höben die Grenze auf. Die App kennt die öffentliche Adresse des Nutzers nicht und erfindet keine.
- **Nach dem Erneuern** gilt der letzte Kontostand weiter, bis der nächste Abruf erlaubt ist.

### Export-Ordner

`core/inbox/export-folder.ts`, Oberfläche `core/upload/folder-watch`. Einmal einen Ordner wählen, z. B. einen, den OneDrive mit dem Handy abgleicht; danach liest die offene App neue Exporte selbst ein (beim Start und alle 30 Sekunden).

- Gelesen werden CSV-Dateien und ZIP-Dateien, deren Name nach einem Export klingt, nur direkt im Ordner, bis 100 MB. Sie laufen durch denselben Sammel-Upload (`/api/imports/batch`), Duplikate erkennt der Server.
- **Ohne Rückfrage** übernimmt die App nur fehlerfrei gelesene Dateien. Fehlerhafte Zeilen, unbekannte Buchungsarten und fremde Formate werden verworfen und mit Namen genannt.
- Welche Dateien schon gelesen sind, merkt sich der Browser (IndexedDB) an Name, Größe und Änderungszeit, und erst, wenn der Server sie angenommen hat.
- Nur Chrome und Edge am Rechner können das. Nach einem Neustart fragt der Browser je nach Einstellung einmal nach.

## Bitget-API (P5)

Code: `Importers/Bitget` (Signatur, HTTP-Client, Abruf, Importer, Salden, Sync-Dienst), `Api/Bitget` (Client-Fabrik, Tagesjob),
`Infrastructure/Persistence/EfBitgetSyncStore.cs`, `Api/Endpoints/BitgetEndpoints.cs`.

### Geprüfte Endpunkte (Stand 20.10.2026)

> **Wichtig zur Prüfung:** Die Bitget-Dokumentation (`bitget.com/api-doc`) war in der Entwicklungsumgebung nicht erreichbar.
> Die Endpunkte, Parameter und Antwortfelder stammen aus dem typisierten, öffentlich gepflegten npm-Paket
> [`bitget-api`](https://www.npmjs.com/package/bitget-api) 3.2.6 (Signatur und Header aus dessen Quelltext, V2 und V3).
> Das ist eine Sekundärquelle. **Bitte vor dem produktiven Einsatz gegen die offizielle Doku gegenprüfen**; insbesondere die
> Annahmen weiter unten.

Bitget kennt zwei Kontotypen mit unterschiedlichen Endpunkten. Die App erkennt den Typ selbst: Antworten
`/api/v3/account/info` **und** `/api/v3/account/settings`, ist es ein **UTA** (Unified Trading Account, V3); sonst ein
**klassisches Konto** (V2), geprüft über `/api/v2/spot/account/info`.

| Zweck | Klassisch (V2) | UTA (V3) |
|---|---|---|
| Serverzeit | `/api/v2/public/time` | (V2-Endpunkt wird mitgenutzt) |
| Rechte/Kontotyp | `/api/v2/spot/account/info` (`authorities`) | `/api/v3/account/info` (`permissions`, `permType`), `/api/v3/account/settings` |
| Symbole (Basis-/Quote-Coin) | `/api/v2/spot/public/symbols` | `/api/v3/market/instruments?category=SPOT` |
| Spot-Fills | `/api/v2/spot/trade/history-orders` und die Spot-Bills (Symbole finden), `/api/v2/spot/trade/fills` (je Symbol) | `/api/v3/trade/fills?category=SPOT` |
| Konto-Buchungen (Bills) | `/api/v2/spot/account/bills` | – |
| Ein-/Auszahlungen | `/api/v2/spot/wallet/deposit-records`, `.../withdrawal-records` | `/api/v3/account/deposit-records`, `.../withdrawal-records` |
| Futures: Gewinn, Funding, Gebühren | `/api/v2/mix/account/bill` je `USDT-FUTURES`, `COIN-FUTURES`, `USDC-FUTURES` | `/api/v3/account/financial-records` je Kategorie |
| Convert | `/api/v2/convert/convert-record` | `/api/v3/account/convert-records` |
| Earn (Savings) | `/api/v2/earn/savings/records` (`flexible`, `fixed`) | – |
| Salden (Abgleich) | `/api/v2/spot/account/assets`, `/api/v2/mix/account/accounts`, `/api/v2/earn/account/assets`, `/api/v2/account/funding-assets` | `/api/v3/account/assets`, `/api/v3/account/funding-assets` |

### Authentifizierung

Header `ACCESS-KEY`, `ACCESS-SIGN`, `ACCESS-TIMESTAMP` (Millisekunden), `ACCESS-PASSPHRASE`.
`ACCESS-SIGN = Base64(HMAC-SHA256(secret, timestamp + METHOD + requestPath + "?" + query + body))`.
Die Zeit wird einmal je Client über den Server-Time-Endpunkt abgeglichen. Die App sendet nur GET-Aufrufe.
`BitgetSigner` ist gegen unabhängig berechnete Testwerte geprüft.

### Rechte des Keys

Der Key soll **nur Leserechte** haben. Beim Hinterlegen (`PUT /api/accounts/{id}/bitget`) prüft die App die Rechte und
warnt, wenn Handels-, Auszahlungs- oder Transferrechte aktiv sind (Treffer auf `trade`, `withdraw`, `transfer`, `write`).
Der Key wird dann trotzdem gespeichert; die Warnung steht in der Antwort und im Status (`GET .../bitget`).
Von Bitget abgelehnte Keys werden nicht gespeichert.

### Anleitung: Bitget-API-Key mit Leserechten anlegen

> Die Menüführung ändert sich gelegentlich; sie wurde nicht gegen die aktuelle Oberfläche geprüft.

1. In Bitget einloggen, oben rechts auf das Profil klicken und **API-Schlüssel** (API Keys) öffnen.
2. **API-Schlüssel erstellen** wählen, Typ **System-generiert** (System-generated API Key).
3. **Notiz** vergeben (z. B. „Benouly FA lesen") und eine **Passphrase** festlegen (merken, wird später gebraucht).
4. Berechtigungen: **nur „Nur lesen“ (Read-only)**. Handel, Abhebung, Transfer **nicht** aktivieren.
5. **IP-Whitelist** empfohlen: nur die öffentliche IP des Servers eintragen, auf dem die App läuft.
6. Sicherheitsverifizierung abschließen. **Secret Key sofort kopieren**, er wird nur einmal angezeigt.
7. In der App: `PUT /api/accounts/{kontoId}/bitget` mit `{ "apiKey": "...", "secret": "...", "passphrase": "..." }`.
   Die App meldet Kontotyp und Warnungen. Key, Secret und Passphrase liegen nur verschlüsselt in der Datenbank
   (Schlüsselring außerhalb, siehe [07-betrieb.md](07-betrieb.md)).

### Zeitfenster, Pagination, Rate-Limits

- **Historie nur 90 Tage**, **je Abfrage höchstens 30 Tage**: Der Abruf zerlegt den Zeitraum in 30-Tage-Blöcke (`BitgetWindows`)
  und begrenzt ältere Startzeitpunkte auf 90 Tage. Ältere Daten kommen über den CSV-Import (P6).
- **Cursor-Pagination** mit `limit=100`: V2 über `idLessThan` (ID des letzten Eintrags bzw. `endId`), V3 über `cursor`.
  Gibt ein Endpunkt weder Cursor noch ID her, wird das Zeitfenster halbiert, bis keine Seite mehr voll ist.
- **Rate-Limits:** Bei HTTP 429 und 5xx wiederholt der Client bis zu 5-mal mit exponentiellem Backoff (1 s, 2 s, 4 s, 8 s);
  ein `Retry-After`-Header wird beachtet.

### Inkrementeller Sync

- Je Konto und Endpunkt (Abschnittsart) wird der letzte erfolgreiche Zeitpunkt gespeichert (`SyncState`).
- **Symbole der Spot-Fills:** Die Orderhistorie zählt nach dem Tag des Auftrags. Eine Limit-Order, die erst Wochen später ausgeführt wird, fehlt darin, ihre Ausführung wäre verloren. Deshalb fragt der Abruf zusätzlich jedes Paar, dessen beide Coins laut Spot-Bills (`buy`, `sell`) im Fenster gehandelt wurden.
- **Unlesbare Zeilen** (alle Börsen mit Schnittstelle, `ImportService.KeepUnreadableAsync`): Sie werden einmal als Buchung zur Prüfung gespeichert, mit der Rohzeile und dem Zeitpunkt daraus (`PayloadTime`), und stehen unter „Krypto prüfen“. Ihre Kennung trägt den Vorsatz `fehler:`, die eigene Nummer bleibt frei: Kann eine spätere Fassung oder eine Datei die Buchung lesen, kommt sie noch dazu. Bei Dateien bleibt es beim Zeilenfehler, weil man sie erneut hochladen kann.
- Der nächste Abruf beginnt beim ältesten dieser Zeitpunkte minus **7 Tage Überlappung** (späte Buchungen, zuvor ausstehende
  Ein-/Auszahlungen); Duplikate fängt die Idempotenz des Import-Frameworks ab.
- Fällt ein Endpunkt aus (z. B. Earn nicht freigeschaltet), läuft der Sync für die anderen weiter. Der Ausfall steht im Ergebnis
  (`failedSections`); der Zeitpunkt dieses Endpunkts wird nicht vorgezogen, der nächste Sync holt wieder 90 Tage.
- **Automatisch:** siehe [Angebundene Börsen](#angebundene-börsen-automatischer-abruf-und-live-kontostände).
- **Manuell:** `POST /api/accounts/{kontoId}/bitget/sync` („Jetzt synchronisieren“ auf der Seite Konten).
- Das Bündel enthält `from`, `to` und `failedSections`; daraus berechnet der Datenbestand, bis wann das Konto lückenlos ist.

### Rohdaten

Der Abruf erzeugt ein JSON-Bündel (`bitget-api-bundle/1`) der rohen Antworten und schickt es durch das normale
Import-Framework (Vorschau, Duplikate, Festschreiben). Das Bündel wird als `ImportRun` unverändert gespeichert; **jede
Antwortzeile** wird als `RawRecord` mit ihrem Originaljson abgelegt (`ExternalId = <Abschnittsart>:<ID>`, z. B. `spot-fills:1001`).
Jede Buchung verweist auf ihr `RawRecord`.

### Zuordnung der Buchungsarten

| Quelle | Buchung | Hinweis |
|---|---|---|
| Spot-Fill (buy/sell) | `Buy`/`Sell` mit Basis- und Quote-Bein, Gebührenbein | Gebühren sind bei Bitget negativ und werden als positive Out-Menge gebucht. Mehrere Gebühren-Coins in einer Ausführung: Zeilenfehler |
| Ein-/Auszahlung | `Deposit`/`Withdrawal` (+ Gebühr als Bein) | nur Status `success`; interne Transfers (`internal_transfer`) mit Hinweis |
| Bill `rebate rewards`, `USDT/mix contract rewards` | `Bonus` | |
| Bill `airdrop rewards` | `Airdrop` | |
| Bill `buy`, `sell`, `deposit`, `withdraw`, `deduction of handling fee`, `transfer-in/out`, `system lock`, `user lock` | **nicht gelesen** | schon durch Fills, Ein-/Auszahlungen abgedeckt bzw. nur Sperrzustand; sonst würde doppelt gebucht |
| Futures/UTA: `open_*`, `close_*` | `FuturesPnL` (Betrag mit Vorzeichen) + Gebührenbein; ohne Betrag nur `Fee` | |
| Futures/UTA: `*settle_fee*`, `*funding*` | `FundingFee` | |
| Futures/UTA: `force*`, `burst*`, `liq*` | `Liquidation` | |
| Futures/UTA: `trans*`, `*margin*` | gespeichert mit Status `Ignored` | interne Umbuchung zwischen Bitget-Konten |
| Convert | `Trade` (Erhalten = In, Gegeben = Out) | Convert-Gebühr hat keinen bekannten Coin und wird **nicht gebucht** (steht im Hinweis) |
| Earn: `interest`/`profit`/`reward`/`earn` | `Interest` | |
| Earn: `subscribe`/`redeem` | `Ignored` | Umbuchung Spot ↔ Earn |
| alles andere | `Unknown` mit Status `NeedsReview` und Rohzeile | wird im Bericht als unbekannter Typ gezählt |

**Futures-Fills werden nicht importiert.** Realisierter Gewinn und Gebühren stehen in den Bills; die Fills zusätzlich zu buchen
würde doppelt zählen.

### Annahmen, die geprüft werden müssen

1. Die Werte von `businessType` (Futures-Bills, Earn) sind nur teilweise aus dem Typ-Paket bekannt; die Zuordnung per Stichwort
   (siehe Tabelle) ist eine Annahme. Unbekannte Werte landen sicher in `NeedsReview`.
2. Erkennung des UTA-Kontos über die beiden V3-Konto-Endpunkte und Rückfall auf V2.
3. Die Auszahlungs-`size` enthält die Gebühr **nicht** (Gebühr kommt zusätzlich). Stimmt das nicht, fällt es beim Saldo-Abgleich auf.
4. Rechte-Erkennung per Stichwort in `authorities`/`permissions`.
5. Die Testdaten (`tests/fixtures/bitget/synthetic-*.json`) sind **aus dem Schema abgeleitet, nicht aufgezeichnet**. Liegen
   echte Antworten vor, wird nur ihr Aufbau übernommen, nie ihr Inhalt.

### Saldo-Abgleich

Nach jedem Sync werden die aktuellen Salden aller Wallets (Spot, Futures, Earn, Funding bzw. Unified + Funding) je Coin
summiert und mit dem Bestand aus den Buchungen des Kontos verglichen (In minus Out, ohne `Ignored`).
Toleranz: `max(1e-8, 1e-6 · Saldo)`. Abweichungen werden als `ReviewItem` (Art `BalanceMismatch`) angelegt, bei erneutem
Auftreten aktualisiert und bei Behebung geschlossen (`GET /api/review-items`). Fällt ein Wallet-Endpunkt aus, wird der
Abgleich übersprungen (`balanceCheckSkipped`), damit keine falschen Abweichungen entstehen. Abweichungen sind vor allem zu
erwarten, wenn Daten älter als 90 Tage fehlen (dann zuerst den CSV-Import nutzen).

Die Oberfläche (`accounts/sync-result.ts`) zeigt Abweichungen je Coin als Tabelle „Bei Bitget / In der App / Unterschied“ in Worten
(„10 USDT fehlen in der App“) und nennt den häufigsten Grund: ältere Buchungen fehlen, weil die API nur 90 Tage zurückreicht.

### API

| Endpunkt | Zweck |
|---|---|
| `PUT /api/accounts/{id}/bitget` | Key prüfen und verschlüsselt speichern; Antwort: Kontotyp und Warnungen |
| `GET /api/accounts/{id}/bitget` | Status (konfiguriert, Kontotyp, Warnungen, letzter Sync) |
| `DELETE /api/accounts/{id}/bitget` | Key und Sync-Zustand entfernen; importierte Buchungen bleiben |
| `POST /api/accounts/{id}/bitget/sync` | jetzt synchronisieren |
| `GET /api/review-items` | offene Einträge der Review-Queue |

**Kontokennung:** Liefert die Kontoabfrage (`/api/v3/account/info` bzw. `/api/v2/spot/account/info`) ein Feld `userId`, setzt die App beim Hinterlegen
des Keys und bei jedem Sync die Kennung des Kontos auf „UID <userId>“ – nur wenn noch keine eingetragen ist. Die CSV-Exporte (Bitget-Futures,
Trade Republic, Scalable, Bitvavo) enthalten keine eigene Konto- oder Kundennummer; dort bleibt die Kennung leer, bis sie von Hand eingetragen wird.

## Bitget-CSV: Sammelexport (ZIP) und Spot-Verlauf

Code: `BitgetSpotCsv.cs`, `BitgetOrderId.cs`, `BitgetExportFiles.cs` in `Importers/Bitget/`. Geprüft mit einem echten
Sammelexport: keine Fehler, nichts zur Prüfung; Bestand je Coin gleich der Summe der Dateien, Trades und Schließungen gleich den
Orderdetails, Transfers Spot→Futures auf beiden Seiten gleich. Die Testdaten im Repository sind synthetisch.

| Datei im ZIP | Behandlung |
|---|---|
| `Export spot transactions`, `Exported … Futures transactions` | Buchungen, werden importiert |
| Spot- und Futures-Orderverlauf, Orderdetails, Positionen | Übersicht derselben Trades, wird übersprungen |
| `deposit/withdrawal records` | übersprungen, wenn alle Zeilen das Spot-Konto betreffen (stehen dort als `Deposit`), sonst Fehler |
| Margin, Kleinstbeträge, Onchain, Earn, Unified Account | leer: übersprungen; mit Zeilen: Fehler „kann die App noch nicht auswerten“ (Format der Zeilen lag nie vor; im echten Export waren diese Dateien leer, geraten wird nicht) |

- **Zeitraum:** Der Sammelexport begann genau zwei Jahre vor dem Exporttag und endete am Vortag. Ältere Käufe fehlen darin; jüngste Buchungen kommen über die API
  oder den nächsten Export. Liegt zu Beginn schon Bestand auf dem Konto, nennt der Bericht Coins und Mengen.
- **Anfangsbestand:** je Coin `Available − Amount − Fee` der ersten Zeile über alle Dateien des Kontos (`BitgetSpotCsv.Openings`). Ein älterer Export ersetzt ihn von selbst;
  die Berechnung steht in [05-steuerregeln.md](05-steuerregeln.md#anfangsbestand).
- **Zugänge ohne Kauf:** Springt `Available` zwischen zwei Zeilen eines Coins nach oben, fehlen dort Zeilen. Ein `Transfer in` zählt als Zugang ohne Kauf, soweit er die früheren
  `Transfer out` übersteigt. Beides liefert `Openings` mit eigenem Zeitpunkt.
- **Teilausführungen:** Haben beide Seiten eines Trades verschieden viele Zeilen, werden sie zu einem Trade zusammengefasst.
- **Zeitzone aus der Buchungsnummer:** Die oberen Bits (`Nummer >> 22`) sind Millisekunden seit 2015-07-01T04:45:19,678Z. Das ist nicht dokumentiert, sondern an
  5.353 echten Zeilen nachgewiesen (Abweichung unter 5 Sekunden; die absolute Lage stützt sich auf die Funding-Zeitpunkte). Der Import nutzt es, wenn mindestens
  90 % der Zeilen dieselbe Verschiebung ergeben; sonst gelten Funding-Zeiten bzw. die Option `timeZone`. Die Verschiebung ist innerhalb einer Datei
  fest (Oktober-Export UTC+2, Dezember-Export UTC+1).

Spot-Spalten: `order, Date, Coin, Type, Amount, Fee, Available`, je Coin-Bewegung eine Zeile; `Available` ändert sich um `Amount + Fee` (wird geprüft).

| Type | Buchung |
|---|---|
| `Buy` + `Sell` (gleiche Sekunde, zwei Coins) | ein `Buy` oder `Sell` je Ausführung; Preiswährung in der Reihenfolge EUR, USD, GBP, CHF, USDT, USDC, BTC, ETH, BGB |
| `Fiat` (Abgang, dann Gutschrift, höchstens 10 Minuten) | `Buy`, Zeitpunkt der Belastung |
| `Deduction from balance to buy/sell` + nächste `Deposit`-Gutschrift in USDT/USDC (höchstens 30 Minuten, Kurs 0,6 bis 1,2) | `Buy`, mit Hinweis im Bericht. **Annahme**, die Datei verknüpft die Zeilen nicht |
| `Reduce exchange rate` + `Increase exchange rate` | `Trade` (Token-Umstellung, z. B. FTM→S), wie Wrapping behandelt, mit Hinweis; steuerlich nicht abschließend geklärt |
| `Deposit`, `Deposit credited` / `Withdraw`, `Withdrawal` | `Deposit` / `Withdrawal` (Auszahlungen lagen nie vor) |
| `Airdrop Reward…` / `Rebate Reward…` | `Airdrop` / `Bonus` |
| `Transfer in`, `Transfer out` | `Ignored` (zwischen Bitget-Konten) |
| Zeile ohne eindeutige Gegenbuchung, alles andere | `Unknown`, `NeedsReview` |

Ein- und Auszahlungen aus API und CSV gelten bei gleicher Menge bis zu 2 Stunden Abstand als dieselbe Buchung: Die API nennt den Auftrag, der Export die Gutschrift.

## Bitget-CSV: Futures-Verlauf (P6)

Code: `Importers/Bitget/BitgetCsvImporter.cs`, `ExportTimeZone.cs`, gemeinsame Zuordnung in `BitgetBooking.cs`.
Getestet mit einem echten USDT-M-Futures-Export: alle Zeilen gelesen, keine
Fehler, Zeitzone erkannt, Kontostand lückenlos, Bestand gleich Endkontostand minus Transfers. In `tests/fixtures/bitget/`
liegen 100 erfundene Zeilen mit demselben Aufbau.

### Export im Bitget-Webinterface

Der Export heißt `Exported_USDT-M_Futures_transactions-<Datum>.csv` (englische Oberfläche). Er enthält alle Konto-Buchungen des
Futures-Kontos (Gebühren, Gewinn und Verlust, Funding, Liquidationen, Transfers), nicht nur die Trades. Der Menüpfad kann sich
ändern: Er liegt im Futures-Bereich unter dem Transaktions- bzw. Orderverlauf (Schaltfläche „Export“); bitte in der eigenen
Oberfläche nachsehen. Ein Export deckt einen Zeitraum ab; bei längerer Historie mehrere Zeiträume einzeln exportieren. Wie weit
zurück und wie lang ein Export maximal sein darf, zeigt die Oberfläche (nicht geprüft). Für COIN-M-Futures gilt vermutlich dasselbe
Format; das ist **nicht getestet**.

### Format

Spalten: `Order, Date, Coin, Futures, Margin Mode, Type, Amount, Fee, Wallet balance`.

- Zeilen stehen **neueste zuerst**; die Datei hat BOM und CRLF; die **Order-Nummer beginnt mit einem Tabulator** (wird entfernt).
- `Fee` ist negativ (Gebühr). Der Kontostand ändert sich je Zeile um `Amount + Fee`.
- `Futures` ist das Symbol, bei Transfers `NULL`. `Date` hat das Format `yyyy-MM-dd HH:mm:ss` in der **Zeitzone des Kontos**.
- Die Order-Nummer ist eindeutig; sie bildet die externe ID (`futures:<Order>`).

### Zeitzone

Bitget schreibt die Zeiten in einer festen Zeitzone, ohne Angabe in der Datei. Der Import leitet sie aus den Buchungsnummern ab
(siehe oben), ersatzweise aus den Funding-Zeilen (Bitget rechnet Funding um 00:00, 08:00 und 16:00 UTC ab, 4-Stunden-Verträge auf denselben Zeitpunkten).
Bei der Beispieldatei liegt das Funding das ganze Jahr über um 02, 10 und 18 Uhr: **feste Verschiebung UTC+2, ohne Sommer-/
Winterzeit**. Die abgeleitete Zeitzone steht als Hinweis im Bericht. Mehrdeutigkeit (Vielfache von 8 Stunden) löst der Import
zugunsten des Werts, der Mitteleuropa am nächsten liegt. Wer das ändern will, gibt beim Upload `timeZone` an
(`+02:00`, `UTC+2`, `UTC`, `-05:00`; die Angabe wird beim Festschreiben wiederverwendet). Ohne Funding-Zeilen und ohne Angabe
bricht der Import mit der Frage nach der Zeitzone ab.

### Kontostand-Prüfung

Die Spalte `Wallet balance` wird als Integritätsprüfung genutzt: Chronologisch muss `Kontostand = vorheriger Kontostand + Amount + Fee`
gelten (Ausnahme `adjust_*`, siehe unten). Abweichungen erscheinen als Hinweis mit Zeilennummer, Zeitpunkt, erwartetem und
tatsächlichem Wert: Es fehlen dann vermutlich Zeilen oder ein Zeitraum im Export. Beginnt die Datei nicht bei Kontostand 0,
wird auf einen möglicherweise unvollständigen Export hingewiesen. Der Import läuft in beiden Fällen weiter.

### Zuordnung der Buchungsarten

API (`businessType`) und CSV (`Type`) nutzen dieselbe Zuordnung (`BitgetFuturesMapper`):

| Type | Buchung | Hinweis |
|---|---|---|
| `contract_margin_settle_fee` (API: `contract_settle_fee`) | `FundingFee` | Betrag mit Vorzeichen |
| `open_long`, `open_short` | `Fee` | `Amount` ist 0, nur die Gebühr zählt |
| `close_long`, `close_short` | `FuturesPnL` mit Gebührenbein | realisierter Gewinn/Verlust |
| `burst_close_long`, `burst_close_short` | `Liquidation` mit Gebührenbein | |
| `risk_captital_user_transfer` | `Liquidation` | zusätzlicher Verlust nach einer Liquidation (Schreibweise „captital“ so bei Bitget) |
| `user_grants_issue` | `Bonus` | Gutschrift von Bitget; steuerliche Einordnung prüfen |
| `trans_from_exchange` | gespeichert mit Status `Ignored` | Transfer von Spot nach Futures, steuerneutral |
| `adjust_down_leverage`, `adjust_margin_ifm` | gespeichert mit Status `Ignored` | Margin-Umverteilung; ändert den Kontostand nicht (an den Daten nachgewiesen) |
| alles andere | `Unknown`, Status `NeedsReview` | mit Rohzeile, Typ steht im Bericht |

In der Beispieldatei: 4.288 Funding, 449 Gebühren, 178 Gewinn/Verlust, 55 Liquidationen (30 `burst_close`, 25 Risk-Capital),
38 ignorierte Umbuchungen, 1 Bonus.

### Dieselbe Buchung aus CSV und API nicht doppelt zählen

Beide Quellen enthalten dieselben Futures-Buchungen (API: die letzten 90 Tage, CSV: alles). **Zuerst zählt die Nummer:** `order` im Export und
`billId` der API sind dieselbe (an einem echten Export geprüft, Dezember 2026). `IImporter.TwinsOf` nennt zu `futures-bills:<ID>` die Nummer
`futures:<ID>` und zu `spot-bills:<ID>` die Nummer `spot:<ID>`, in beide Richtungen. Der Inhalt allein reicht nicht: Der Export nennt mehr
Nachkommastellen als die API, dieselbe Buchung sah deshalb verschieden aus und zählte doppelt. Die Migration `BitgetTwins` bereinigt das einmalig:
Die Buchung der API bekommt den Status `Ignored`, die genauere aus dem Export bleibt, jede Korrektur steht im `AuditLog`, Rohdaten bleiben unverändert.

Für alles ohne gemeinsame Nummer vergleicht der Import den Inhalt: **gleiches Konto, gleicher Typ, gleiche Beine
(Richtung, Coin, Menge, Gebühr) und Zeitpunkt auf 1,5 Sekunden genau** (CSV hat Sekunden, API Millisekunden). Eine solche
Buchung aus einer anderen Quelle wird als Duplikat verworfen (Warnung im Bericht); jede bestehende Buchung kann nur einmal
verbraucht werden. Voraussetzung ist die richtige Zeitzone: Stimmt sie nicht, stimmen die Zeitpunkte nicht und es würde doppelt
gezählt. Die Reihenfolge der Importe ist egal. Innerhalb derselben Quelle gilt nur die Order-Nummer, nicht der Inhalt.

Zwei Ausnahmen seit #187, beide in `RemoveCrossSourceDuplicatesAsync`:

- **Buchungen ohne Mengen** (Status `Ignored`, etwa Umbuchungen) werden nie nach dem Inhalt verglichen. Sie sehen alle gleich aus; vorher verwarf der Import die Umbuchung im Spot-Bereich, wenn der Abruf in derselben Sekunde die Ankunft in Futures brachte.
- **Buchungen, deren Nummer die Datei selbst nennt,** sind schon abgeglichen und stehen nicht mehr für andere zur Verfügung. Sonst verschwände eine zweite Ausführung mit gleichem Betrag in derselben Sekunde.

Wer vorher importiert hat, muss nichts tun: Die Bestandsrechnung kommt ohne die verworfenen Umbuchungen aus. Ein erneuter Upload derselben Datei holt sie nach.

### Noch nicht abgedeckt

Bitget-Exporte für **Spot-Orders, Ein-/Auszahlungen, Earn und Convert**, andere Sprachen der Oberfläche und mehrere
Format-Versionen: Dafür liegen keine Beispieldateien vor. Der Importer erkennt Dateien an der Kopfzeile; weitere Formate werden
als eigene Erkennung ergänzt, sobald echte Dateien da sind.

## Trade Republic: Transaktionsexport (P7)

Code: `Importers/TradeRepublic/TradeRepublicCsvImporter.cs`. Getestet mit einem echten Export: alle Zeilen gelesen, keine Fehler; Krypto-Bestände je Coin und Steuersummen stimmen exakt mit der Datei überein.
In `tests/fixtures/traderepublic/` liegen 91 erfundene Zeilen mit demselben Aufbau.

### Export in der Trade-Republic-App

In der App unter **Kontoauszüge → Transaktionsexport** (CSV; laut Katalog seit 15.04.2026 verfügbar, Menünamen ohne Gewähr, bitte in der
eigenen App nachsehen). Der Export enthält Depot- und Kontobuchungen in einer Datei. Eine Datei reicht für die ganze Historie des Kontos
(die Beispieldatei beginnt mit der Kontoeröffnung).

### Format

Spalten: `datetime, date, account_type, category, type, asset_class, name, symbol, shares, price, amount, fee, tax, currency,
original_amount, original_currency, fx_rate, description, transaction_id, counterparty_name, counterparty_iban, payment_reference, mcc_code`.

- Alle Felder stehen in Anführungszeichen, Trennzeichen Komma, UTF-8, LF. `datetime` ist **UTC** (ISO 8601 mit `Z`). Die Zeilen sind nicht
  streng nach Zeit sortiert. `date` ist ein Buchungs-/Handelsdatum, das vom UTC-Tag abweichen kann (bei 19 Zeilen); der Import nutzt immer `datetime`.
- `shares` hat ein Vorzeichen (Kauf positiv, Verkauf negativ). `amount` ist **brutto** (Stückzahl mal Preis); `fee` und `tax` stehen in eigenen
  Spalten (negativ = abgezogen, bei `tax` positiv = erstattet). Das ist an den Daten nachgerechnet (Betrag = Stückzahl · Preis, auf den Cent).
- `symbol`: Krypto-Ticker (BTC, SOL, ...), bei Wertpapieren die ISIN. Manche Coins stehen nur mit Pseudo-ISIN (z. B. `XF0RENDER015`); dann gilt der
  Name als Ticker (`RENDER`).
- `transaction_id` ist eine UUID und bildet die externe ID (`tr:<UUID>`). Mehrere Buchungen aus einer Zeile bekommen Suffixe (`:tax`).
- Alle Beträge in EUR; eine andere Währung ist ein Zeilenfehler.

### Zuordnung

| category / type | Buchung | Hinweis |
|---|---|---|
| `TRADING` / `BUY`, `SELL` (Krypto) | `Buy`/`Sell`: Coin gegen EUR, Gebühr als Gebührenbein | Grundlage der Krypto-Steuerberechnung |
| `TRADING` / `BUY`, `SELL` (Aktie, Fonds, Derivat) | `Buy`/`Sell` mit Wertpapier (ISIN, Klasse Stock/Etf/Derivative) | Auswertung in `docs/36-wertpapiere.md` |
| Steuer in `tax` (Verkauf, Zinsen, Dividende, Steueroptimierung, Vorabpauschale) | zusätzliche `Tax`-Buchung (negativ: einbehalten = Out, positiv: erstattet = In) | für den Abgleich mit der Jahressteuerbescheinigung |
| `DELIVERY` / `FREE_DELIVERY` (Krypto) | `TransferOut` (bzw. `TransferIn`) | Auslieferung an eine eigene Wallet/Börse, **kein Verkauf**; Zuordnung in P10 |
| `CASH` / `INTEREST_PAYMENT` | `Interest` (+ `Tax`) | |
| `CASH` / `DIVIDEND` | `Dividend` (+ `Tax`) | |
| `CASH` / `EARNINGS` | Betrag > 0: `Dividend`; Betrag 0: nur `Tax` (Vorabpauschale) | |
| `CASH` / `TAX_OPTIMIZATION` | `Tax` (Erstattung/Nachbelastung) | |
| `CASH` / `STOCKPERK`, `BENEFITS_SAVEBACK` | `Bonus` (EUR) | die zugehörige Wertpapier-Kauf-Zeile (`BUY`) bildet die Anschaffung; Kosten = gutgeschriebener Betrag |
| `CASH` / `GIFT` | `GiftIn` bzw. `GiftOut` (EUR) | |
| `CASH` / `FEE`, `CARD_ORDERING_FEE` | `Fee` (EUR) | |
| `CASH` / `CUSTOMER_*`, `TRANSFER_*` | `Deposit` (Betrag > 0) bzw. `Withdrawal` (< 0) in EUR | nach Vorzeichen des Betrags |
| `CASH` / `CARD_TRANSACTION*` | gespeichert mit Status `Ignored` | private Kartenzahlungen, steuerlich nicht relevant; Rohdaten bleiben; Anzahl steht als Hinweis im Bericht |
| `CORPORATE_ACTION` (Spin-off, Optionsschein-Ausübung, ...) und `CASH` / `TILG` | `Unknown`, Status `NeedsReview`, mit Stückzahl bzw. Betrag | Kapitalmaßnahmen werden erst im Aktien/ETF-Modul abgebildet |
| alles andere | `Unknown`, Status `NeedsReview` | wird im Bericht als unbekannter Typ gezählt |

Hinweistexte (`Note`) enthalten nur feste Texte, Wertpapiernamen und ISINs, **keine** Namen, IBANs oder Händlernamen. Diese stehen nur in den
unveränderten Rohdaten.

### Annahmen, die geprüft werden müssen

1. `amount` bei Dividenden, Zinsen und Verkäufen ist brutto (bei Käufen und Verkäufen nachgerechnet, bei Zinsen plausibel: 26,375 % von 1,11 EUR
   sind 0,29 EUR). Ob die Bank auf dem Verrechnungskonto den Bruttobetrag minus Steuer oder den Nettobetrag bucht, ist aus der Datei allein nicht
   zu sehen (es gibt keine Kontostand-Spalte, anders als beim Bitget-Export).
2. `TRANSFER_DIRECT_DEBIT_INBOUND` hat in der Beispieldatei negative Beträge; die Zuordnung folgt deshalb dem Vorzeichen (Auszahlung).
3. `STOCKPERK`/`SAVEBACK` werden als Bonus in EUR gebucht, die Anschaffung steckt im folgenden `BUY` mit denselben Kosten.
4. Die Kapitalmaßnahmen der Beispieldatei (Optionsschein-Ausübung mit Tilgung, Spin-off und dessen Storno) sind absichtlich nicht automatisch
   verbucht. Da sie kein Krypto-Bein haben, blockieren sie den Krypto-Report nicht, sondern stehen unter den Nicht-Krypto-Buchungen „zur Prüfung“.

### Noch nicht abgedeckt

- **PDF-Abrechnungen** werden bewusst nicht gelesen (entschieden am 30.12.2026): Der CSV-Export reicht bis zur Kontoeröffnung zurück und enthält jede Buchung mit
  eigener Nummer. PDF hätten diese Nummer nicht, dieselbe Buchung könnte doppelt zählen, und ohne Beispiele wäre der Aufbau geraten. Als Beleg fürs Finanzamt hebt man sie selbst auf.
- Andere Sprachen oder Formatversionen des Exports: nicht bekannt.
- Kontostand-Prüfung wie bei Bitget: Die Datei hat keine Kontostand-Spalte.

## Bitvavo: Transaktionsexport (`bitvavo-csv`)

**Woher:** Bitvavo im Webzugang (nicht in der App): Profil → Transaktionsverlauf → Exportieren → CSV, am besten „Gesamter Verlauf“.

**Format** (erkannt an der Kopfzeile, Komma als Trennzeichen):
`Timezone, Date, Time, Type, Currency, Amount, Quote Currency, Quote Price, Received / Paid Currency, Received / Paid Amount, Fee currency, Fee amount, Status, Transaction ID, Address`.
Quelle für Aufbau und Vorzeichen: die Bitvavo-Beispieldatei des Open-Source-Projekts
[Export-To-Ghostfolio](https://github.com/dickwolff/Export-To-Ghostfolio) (`samples/bitvavo-export.csv`). Die Testdatei `tests/fixtures/bitvavo/bitvavo-sample.csv`
ist synthetisch; **mit einem echten Export noch nicht geprüft**.

| Typ | Buchung |
|---|---|
| `buy` | Kauf: `Currency` +Menge, `Received / Paid Currency` −(bezahlt − Gebühr), Gebühr als eigenes Bein. Gegen Stablecoin/Krypto: Tausch (`Trade`) |
| `sell` | Verkauf: `Currency` −Menge, Erlös +(gutgeschrieben + Gebühr), Gebühr als eigenes Bein. Gegen Stablecoin/Krypto: Tausch |
| `deposit` | Einzahlung (EUR oder Krypto); Krypto wird mit Auszahlungen anderer Konten zu Transfers gepaart |
| `withdrawal` | Auszahlung; Gebühr (in der Coin) als eigenes Bein |
| `staking` | Staking-Zufluss (§ 22 Nr. 3); Euro-Wert aus der Kursliste, fehlt er, entsteht ein Befund |
| andere (z. B. `rebate`, `affiliate`) | zur Prüfung (`NeedsReview`) mit Menge |

**Annahmen**
- Zeiten sind Ortszeit der Zeitzone in `Timezone` (meist Europe/Amsterdam = gleiche Regeln wie Berlin) und werden mit Sommer-/Winterzeit nach UTC umgerechnet. Unbekannte Zeitzone: Zeilenfehler.
- Kauf: `Received / Paid Amount` ist der bezahlte Betrag **inklusive** Gebühr; Verkauf: der Erlös **nach Abzug** der Gebühr (im Beispiel: 0,0053543 ETH × 1.862,80 = 9,974 € + 0,026 € Gebühr = 10,00 €).
  Gebucht wird wie bei Trade Republic: Hauptbein brutto, Gebühr extra.
- Auszahlung: `Amount` ist die Menge **ohne** Gebühr; die Gebühr kommt dazu. Stimmt der Bestand nach einem echten Import nicht, ist das die erste Stelle zum Prüfen.
- Nur Zeilen mit Status `Completed`, `Distributed` oder `Filled` zählen; andere (z. B. `Canceled`) werden mit Status `Ignored` gespeichert.
- Doppelte Zeilen erkennt die `Transaction ID` (`bitvavo:<ID>`), ohne ID der Inhalts-Hash.

- Eine Zeile mit noch offenem Status bekommt eine eigene Kennung, damit die spätere Ausführung nicht als Duplikat gilt.

## Bitvavo-API (`bitvavo-api`)

Quelle für Endpunkte, Signatur und Felder sind die npm-Pakete `bitvavo` 1.5.0 und `ccxt` 4.5.99, weil die Bitvavo-Doku in der Entwicklungsumgebung nicht erreichbar war.
**Nie gegen die echte API ausgeführt**; Testdaten sind synthetisch.

- **Endpunkte (nur lesend):** `GET /v2/time`, `GET /v2/account/history` (Seiten zu 100), `GET /v2/balance`.
- **Signatur:** HMAC-SHA256 (hex) über Zeitstempel, `GET` und Pfad samt Parametern; Zeitstempel nach der Uhr des Servers.
- **Zugang:** `PUT /api/accounts/{kontoId}/bitvavo` mit `{ "apiKey": "...", "secret": "..." }`. Bitvavo kennt keine Passphrase. Welche Rechte ein Key hat, lässt sich nicht abfragen;
  deshalb nur das Leserecht anhaken.
- **Historie:** Der erste Abruf holt alles seit 2018, weitere beginnen 7 Tage vor dem letzten Erfolg. Eine Frist wie bei Bitget gibt es nicht.
- **Zuordnung:** `buy`/`sell` → `Buy`/`Sell` (gegen Coins `Trade`), `deposit`, `withdrawal`, `staking` und `fixed_staking` → `Staking`; alles andere kommt zur Prüfung.
- **Gebühr:** Ob der bezahlte bzw. erhaltene Betrag die Gebühr enthält, ist nicht dokumentiert. Maßgeblich ist, welche Lesart zu Menge mal Kurs passt; passt keine, kommt die Buchung zur Prüfung.
- **Doppelt mit CSV:** erkannt an derselben Transaktions-ID (`IImporter.SameIdsAs`) oder an Zeitpunkt, Art und Mengen. Dass CSV und API dieselben IDs verwenden, ist eine Annahme.

## Bybit-API (`bybit-api`)

Quelle ist die offizielle Dokumentation (`bybit-exchange.github.io/docs/v5`, gelesen am 26.12.2026). **Nie gegen die echte API ausgeführt:** Bybit sperrt das Land der Entwicklungsumgebung,
und es gab keinen Key. Testdaten sind synthetisch und den Beispielen der Doku nachgebildet.

- **Zwei Plattformen:** `api.bybit.eu` (Kunden im EWR) und `api.bybit.com`. Keys gelten nur auf einer. Beim Speichern probiert die App erst bybit.eu, dann bybit.com, und merkt sich den Treffer (`ExchangeCredential.AccountType`).
- **Offene Frage bybit.eu:** Laut Doku unterstützt die EU-Plattform nur Verbindungen mit Drittanbietern. CoinTracking beschreibt für Bybit EU trotzdem selbst erzeugte Lese-Keys („System-generated“, „API Transaction“).
  Blockpit verwendet dagegen einen Key der Seite „Tax API“; ob er auch das Handelsprotokoll lesen darf, ist nicht bekannt.
- **Endpunkte (nur GET):** `/v5/market/time`, `/v5/user/query-api` (Rechte, Ablauf, UID), `/v5/account/transaction-log` (Handelskonto, Fenster 7 Tage), `/v5/asset/fundinghistory` (Funding-Konto, 7 Tage),
  `/v5/asset/deposit/query-record`, `/v5/asset/deposit/query-internal-record`, `/v5/asset/withdraw/query-record` (je unter 30 Tage), `/v5/asset/exchange/query-convert-history`;
  Salden: `/v5/account/wallet-balance`, `/v5/asset/transfer/query-account-coins-balance`, `/v5/earn/position`.
- **Signatur:** HMAC-SHA256 (hex) über Zeitstempel, API-Key, Zeitfenster und Parameter.
- **Historie:** Der erste Abruf holt 729 Tage (das Protokoll reicht zwei Jahre zurück), weitere beginnen 7 Tage vor dem letzten Erfolg. Bei bybit.com weist der Datenbestand auf ältere Buchungen hin; bei bybit.eu nicht, weil es die Plattform
  erst seit Juli 2025 gibt (`BybitSite.Opened`). Alte Konten ohne „Unified Trading Account“ werden abgelehnt.
- **Doppelte Bewegungen:** Eine Einzahlung steht bei Bybit im Einzahlungsverlauf, im Funding-Konto und als Übertrag im Handelskonto. `BybitBundle` ordnet jede Zeile ihrem Gegenstück zu
  (gleicher Coin, gleiche Richtung, gleicher Betrag, höchstens ein Tag Abstand). Zeilen mit Gegenstück werden mit Status `Ignored` gespeichert, der Rest wird gebucht. Ein Übertrag ohne Gegenstück
  gehört vermutlich zu einem Unterkonto und kommt zur Prüfung; ist er jünger als 10 Minuten, wartet er auf den nächsten Abruf.
- **Ausfälle:** Handelsprotokoll, Ein- und Auszahlungen sind Pflicht. Fallen Funding-Konto oder Umtausch aus, nennt die App den Bereich, meldet den Zeitraum nicht als lückenlos und holt ihn später ganz nach.
- **Beträge:** `change` ist die Änderung des Guthabens (`cashFlow + funding - fee`). Zwei Zeilen mit derselben `tradeId` ergeben einen Kauf, Verkauf oder Tausch; weicht ihr Verhältnis mehr als 2 % vom
  gemeldeten Kurs ab, kommt die Buchung zur Prüfung. Das Feld `id` ist in der Doku nicht eindeutig, deshalb bilden mehrere Felder den Schlüssel.

| Bybit | Buchung |
|---|---|
| `TRADE` (Spot) | `Buy`/`Sell` gegen Euro, sonst `Trade` |
| `TRADE`, `DELIVERY`, `ADL` (linear, inverse) | `FuturesPnL` mit Gebühr, ohne Ergebnis `Fee` |
| `LIQUIDATION` | `Liquidation` |
| `SETTLEMENT` | `FundingFee`, bei USDC-Kontrakten zusätzlich `FuturesPnL` |
| `AIRDROP`; `BONUS`, `FEE_REFUND` | `Airdrop`; `Bonus` |
| `INTEREST` (geliehenes Guthaben) | `Fee` |
| Umtausch | `Trade` (gegen Euro `Buy`/`Sell`) |
| Earn: Anlegen und Zurückholen | `Ignored` |
| Funding-Konto: Zinsen; On-Chain-Ertrag; Gutscheine; Euro-Ein- und Auszahlung | `Interest`; `Staking`; `Bonus`; `Deposit`/`Withdrawal` (nach der englischen Beschreibung) |
| Optionen, Kredite, Karte, P2P und alles Unbekannte | zur Prüfung |

- **Offene Futures:** `unrealisedPnl` je Coin aus `wallet-balance` steht getrennt vom Guthaben (`ExchangeStanding.OpenResults`), wie bei Bitget. Der Wert offener Optionen zählt nicht mit.

Offen: Dateien der Tax API; Unterkonten brauchen einen eigenen Key und ein eigenes Konto.

## Bybit: Protokoll des Handelskontos (`bybit-csv`)

Datei `AssetChangeDetails_uta` aus „Transaction Log“, „Export“. **Nie mit einer echten Datei geprüft.** Die Spalten nennt eine Anleitung eines Steuerprogramms, Vorspann und fehlende Spalte `Uid` in älteren
Dateien bestätigen zwei Projekte auf GitHub (gelesen nur als Auszüge aus Suchergebnissen, 30.12.2026).

- **Aufbau:** eine Zeile „UID: …“, dann die Kopfzeile `Uid, Currency, Contract, Type, Direction, Quantity, Position, Filled Price, Funding, Fee Paid, Cash Flow, Change, Wallet Balance, Action, Time(UTC)`. Spalten werden am Namen erkannt.
- **Dieselben Regeln wie beim Abruf:** `BybitCsvImporter` bringt jede Zeile in die Form der Schnittstelle, gebucht wird in `BybitApiImporter`.
- **Was die Datei nicht sagt:** Eine Nummer der Ausführung fehlt. Beide Seiten eines Kaufs finden über Zeitpunkt, Markt und Kurs zusammen; was übrig bleibt, wird geprüft. Ob Spot oder Futures, folgt aus dem Coin: Bei Futures ändert sich nur
  USDT oder USDC, bei „inverse“ nur der Coin selbst.
- **Vorzeichen:** In der Datei ist eine bezahlte Gebühr negativ, bei der Schnittstelle positiv. Es gilt, was mit `Change` aufgeht; geht nichts auf, ist die Zeile ein Fehler.
- **Ein- und Auszahlungen** stehen nicht darin, nur Überträge vom Funding-Konto. Die zählen nicht als Bewegung, der Importbericht weist darauf hin, und Coins ohne Herkunft erfragt der Schritt „Prüfen“.

## Kraken-API (`kraken-api`)

Quelle ist die offizielle Dokumentation (`docs.kraken.com`, gelesen am 29.12.2026), für Kürzel und Fehlertexte ergänzend das npm-Paket `ccxt`. **Nie mit einem echten Konto ausgeführt**; Testdaten sind synthetisch,
die Signatur ist mit dem veröffentlichten Beispiel der Doku geprüft.

- **Endpunkte (nur lesend, alle per `POST`):** `GetApiKeyInfo` (Rechte), `Ledgers` (Kontobuch, Seiten zu 50 über `cursor`), `BalanceEx` (Kontostand).
- **Zugang:** API-Key und Private Key, nur mit „Query Funds“ und „Query ledger entries“. Die App liest die Rechte aus, lehnt einen Key ohne Leserecht ab und warnt bei zu vielen Rechten, bei Start-, End- und Ablaufdatum.
  Die öffentliche Konto-ID wird als Kennung übernommen.
- **Tempo:** Kraken zählt Punkte und baut sie langsam ab. `KrakenPace` bremst vorher selbst, je Seite rund sechs Sekunden: Bei 5.000 Einträgen dauert der erste Abruf etwa zehn Minuten, danach Sekunden. Ein abgelehnter Key wird nie wiederholt,
  weil mehrere Fehlversuche die Adresse sperren.
- **Historie:** alles seit 2011, danach ab 7 Tagen vor dem letzten Erfolg.
- **Kürzel:** `XXBT` = BTC, `ZEUR` = EUR; Endungen wie `.S`, `.M`, `.F` und `DOT28.S` sind gestaktes oder angelegtes Guthaben desselben Coins, `ETH2` zählt als ETH. `KFEE` sind Gebührengutschriften und zählen nicht.

| Kraken | Buchung |
|---|---|
| `trade`, `spend` + `receive`, `conversion` (gleiche `refid`) | `Buy`, `Sell` oder `Trade`, Gebühr getrennt |
| `deposit`, `withdrawal` | `Deposit`, `Withdrawal` |
| `staking`, `earn/reward` | `Staking`, nach Abzug des Anteils von Kraken |
| `staking/airdrop`, `earn/airdrop`, `dividend/airdrop` | `Airdrop` |
| `reward` | `Bonus` |
| `margin`, `rollover`, `interest` | `FuturesPnL` bzw. `Fee` |
| Umbuchung ins Staking und zurück, Betrag 0 | keine Bewegung |
| Übertrag zu Kraken Futures (`spottofutures`) und zurück (`spotfromfutures`) | `Withdrawal`, `Deposit`; die Gegenseite steht im Konto „Kraken Futures“ |
| Übrige Überträge, Karte, Aktien als Token, alles Unbekannte | zur Prüfung |

- **Annahmen:** Margin-Positionen zählen als Termingeschäft. Staking zählt mit dem Betrag, der ankam. Fehlt einem Handel in den ersten fünf Minuten eine Seite, kommt er mit dem nächsten Abruf; danach steht er zur Prüfung an.
- `spotfromfutures` nennt Kraken auch Gutschriften nach einer Abspaltung. Findet sich keine Gegenseite, fragt die Prüfung nach der Herkunft.

## Kraken: Kontobuch (`kraken-csv`)

Export „Ledgers“ unter „Documents“ als CSV. **Nie mit einer echten Datei geprüft**; die Spalten beschreibt die Hilfe von Kraken (als Auszug gelesen, 30.12.2026).

- **Aufbau:** `txid, refid, time, type, subtype, aclass, asset, wallet, amount, fee, balance`; ältere Dateien ohne `wallet`. Zeiten in UTC.
- **Dieselben Buchungen wie beim Abruf:** `KrakenCsvImporter` bringt die Zeilen in die Form der Schnittstelle, gebucht wird in `KrakenApiImporter.Book`. Die Nummern sind gleich, deshalb zählt nichts doppelt, wer beides nutzt.
- **Vorläufige Zeilen:** Eine Ein- oder Auszahlung steht zuerst ohne `txid` da und später noch einmal mit. Ohne abgeschlossenes Gegenstück nennt der Bericht die Zeile, gebucht wird sie nicht.
- **„Trades“:** Diese Datei zeigt nur Käufe und Verkäufe; die App erklärt, dass das Kontobuch nötig ist.

## Kraken Futures (`kraken-futures-api`)

Eigene Plattform mit eigener Adresse (`futures.kraken.com`), eigenem Key und eigener Signatur; in der App deshalb ein eigenes Konto. Quelle ist die offizielle Dokumentation (`docs.kraken.com`, gelesen am 30.12.2026).
**Nie mit einem echten Konto ausgeführt**; Testdaten sind erfunden, und ein Beispiel für die Signatur veröffentlicht Kraken nicht.

- **Endpunkte (nur lesend, `GET`):** `/api/auth/v1/api-keys/v3/check` (Rechte), `/api/history/v3/account-log` (Kontobuch), `/derivatives/api/v3/accounts` (Guthaben und offenes Ergebnis).
- **Signatur:** HMAC-SHA512 über den SHA-256 von Anfrage und Pfad. Beim Handels-Pfad zählt `/derivatives` nicht mit.
- **Zugang:** „General API“ auf „Read Only“, „Withdrawal API“ auf „No Access“. Ohne Leserecht lehnt die App den Key ab, bei zu vielen Rechten warnt sie. Die Kennung des Kontos wird übernommen.
- **Tempo:** Kraken gibt 100 Punkte je zehn Minuten; 1.000 Einträge kosten 3, 5.000 kosten 6. Reichen sie nicht, speichert die App das Gelesene, und der nächste Abruf macht dort weiter. Der Abgleich mit dem Kontostand wartet so lange.
- **Ende des Kontobuchs:** erst eine leere Antwort. Eine kürzere könnte an einer Obergrenze liegen, die Kraken nicht nennt.
- **Betrag:** immer `new_balance − old_balance`, gerundet auf zwölf Stellen. Gebühr und Funding werden daraus getrennt ausgewiesen; der Rest ist das Ergebnis. So stimmt die Summe auch dann, wenn eine Annahme zu den Einzelfeldern falsch wäre.

| Kraken Futures (`info`) | Buchung |
|---|---|
| `futures trade`, `settlement`, `futures assign…`, `futures unwind…` | `FuturesPnL`, Gebühr getrennt, Funding als `FundingFee` |
| `futures liquidation`, `futures partial liquidation`, `covered liquidation` | `Liquidation`, sonst ebenso |
| `funding rate change`, `funding rate payment …` | `FundingFee` |
| `deposit`, `withdrawal`, `cross-exchange transfer` | `Deposit`, `Withdrawal`; Gegenseite ist meist das Konto „Kraken“ |
| `conversion` (gleiche `execution`) | `Buy`, `Sell` oder `Trade` |
| `transfers fee`, `interest payment` (bezahlt) | `Fee` |
| Zinsen und Gutschriften in Coins | `Interest`, `Bonus` |
| Zinsen und Gutschriften in Dollar oder Euro | zur Prüfung, sie gehören nicht in die Krypto-Berechnung |
| Zeile zur Größe der Position, `transfer`, KFEE, Betrag 0 | keine Bewegung |
| Optionen, Margin, Unterkonten, alles Unbekannte | zur Prüfung |

- **Reine Gebühr:** In Dollar zählt sie als Futures-Ergebnis. Als allgemeine Gebühr in einer Landeswährung bliebe sie in der Berechnung außen vor.
- **Kontostand:** alle Guthaben zusammen (`cash`, `flex`, ältere Einzelkonten). Offene Ergebnisse samt Funding nennt `totalUnrealized` in Dollar.
- **Offen:** die Protokolldatei („Product“: „Derivatives“). Ihre Kopfzeile ist nicht belegt; die App rät sie nicht.

## Coinbase-API (`coinbase-api`)

Quelle ist die offizielle Dokumentation (`docs.cdp.coinbase.com`, gelesen am 29.12.2026), ergänzend `ccxt`. **Nie mit einem echten Konto ausgeführt**; Testdaten sind synthetisch.

- **Endpunkte (nur lesend):** `GET /v2/time`, `GET /v2/accounts` (je Coin ein Konto, zugleich der Kontostand), `GET /v2/accounts/{id}/transactions`, `GET /api/v3/brokerage/key_permissions`.
- **Zugang:** Name des Keys und privater Schlüssel aus dem Portal `portal.cdp.coinbase.com`, nur mit „View“. Der Schlüssel muss **ECDSA** sein; „Ed25519“ (dort die Vorgabe) nimmt diese Schnittstelle laut Doku nicht an, die App erklärt das vor dem ersten Aufruf.
  Auch der Text aus der heruntergeladenen JSON-Datei mit `\n` funktioniert.
- **Anmeldung:** je Aufruf ein eigenes Token (JWT, ES256), das zwei Minuten und nur für diesen Pfad gilt. Es geht nur an Coinbase, auch wenn eine Antwort auf eine fremde Folgeseite zeigt.
- **Historie:** alles seit 2012, danach ab 7 Tagen vor dem letzten Erfolg. Offene Buchungen behalten bei Coinbase ihr Datum; deshalb reicht der nächste Abruf bis zur ältesten offenen zurück (höchstens 30 Tage).

| Coinbase | Buchung |
|---|---|
| `buy`, `sell`, `trade` (beide Seiten über die Nummer) | `Buy`, `Sell` oder `Trade`, Betrag samt Gebühr |
| `buy` ohne Gegenseite (Karte, Bankkonto) | `Buy` und eine `Deposit` über denselben Betrag |
| `advanced_trade_fill` | `Buy`, `Sell` oder `Trade` je Ausführung, Gebühr getrennt |
| `send`, `receive`, `fiat_deposit`, `fiat_withdrawal` | `Deposit`, `Withdrawal`, Netzwerkgebühr getrennt |
| `staking_reward`, `inflation_reward` | `Staking` |
| `earn_payout`, `interest` | `Interest` |
| `incentives_rewards_payout`, `subscription_rebate` | `Bonus` |
| `staking_transfer`, `unstaking_transfer`, `transfer`, `vault_withdrawal` | keine Bewegung |
| `pro_…`, `exchange_…`, `intx_…`, `derivatives_…`, `wrap_asset`, `tx`, alles Unbekannte | zur Prüfung |

- **Annahmen:** Ob das Euro-Konto beim Kauf dieselbe Nummer trägt wie das Coin-Konto, ist nicht belegt; stimmt das nicht, steht die Euro-Seite zur Prüfung an. Ob der Betrag einer Ausführung die Gebühr enthält, entscheidet der Vergleich mit Menge mal Kurs.
  Bei Kauf und Verkauf ohne Order nennt Coinbase die Gebühr nicht, sie steckt im Betrag.
- **Offen:** Coinbase Pro, Futures und Wallet.

## Coinbase: Transaktionsbericht (`coinbase-csv`)

Eigener Auszug unter „Statements“ als CSV. **Nie mit einer echten Datei geprüft**; der Aufbau stammt aus Anleitungen und Beispielen, die den Bericht von 2021 bis heute zeigen (30.12.2026).

- **Aufbau:** einige Zeilen mit Titel und Nutzer, dann die Kopfzeile. Ältere Berichte haben keine `ID`, nennen `Spot Price Currency` statt `Price Currency` und jede Menge positiv. Die Richtung folgt deshalb aus der Buchungsart.
- **Betrag und Gebühr:** `Subtotal` ist der Betrag, `Fees and/or Spread` die Gebühr, `Total` muss dazu passen, sonst kommt die Buchung zur Prüfung.
- **Umtausch:** eine Zeile für den abgegebenen Coin, der erhaltene steht nur im Text („Converted 0.02 BTC to 0.4 ETH“). Ist er nicht lesbar, fragt die App.
- **Handel gegen einen anderen Coin:** Preis und Summe stehen in Euro, bezahlt wurde aber etwa mit USDC. Das sagt nur der Text; ob dessen Betrag die Gebühr enthält, ist nicht belegt, deshalb wird immer nachgefragt.
- **Zahlen:** Währungszeichen und Tausenderkommas sind erlaubt, Mehrdeutiges wie `0,01` ist ein Fehler.

| Coinbase | Buchung |
|---|---|
| `Buy`, `Sell`, `Advanced Trade Buy/Sell` | `Buy`, `Sell`, Gebühr getrennt |
| `Convert` | `Trade` |
| `Send`, `Withdrawal`; `Receive`, `Deposit` | `Withdrawal`; `Deposit` |
| `Staking Income`, `Inflation Reward` | `Staking` |
| `Rewards Income`, `Interest` | `Interest` |
| `Learning Reward`, `Coinbase Earn`, `Subscription Rebate` | `Bonus` |
| Umbuchung ins Staking und zurück | keine Bewegung |
| alles Unbekannte | zur Prüfung |

- **Datei und Abruf zusammen:** Die Nummern unterscheiden sich bei Käufen, und die Schnittstelle nennt den Betrag samt Gebühr. Als dieselbe Buchung gilt deshalb schon, wenn innerhalb von zehn Sekunden (Ein- und Auszahlungen: zwei Stunden)
  dieselbe Menge desselben Coins in dieselbe Richtung ging (`IImporter.MatchesByCoin`). Landeswährungen zählen dabei nicht. Es bleibt stehen, was zuerst da war.

## Scalable verbinden (`scalable`)

Scalable bietet ein offizielles, quelloffenes Kommandozeilenprogramm an ([`sc`](https://github.com/ScalableCapital/scalable-cli), unter Windows `scalable-cli.exe`, gelesen: Version 1.5.1). Es kann auch handeln, und ein reines Leserecht
gibt es beim Anbieter nicht. Deshalb hält die App dessen Anmeldung nie selbst:

```
scalable-cli.exe  →  scalable-abruf.ps1 (auf dem Rechner)  →  POST /api/accounts/{id}/scalable
```

- **Skript** (`src/frontend/public/scalable-abruf.ps1`, PowerShell 5.1, UTF-8 mit BOM wegen der Umlaute): fragt nur `whoami`, `broker holdings`, `broker cash-breakdown`, `broker transactions` und `quotes`. Es arbeitet nur mit einer Anmeldung, die mit
  `login --local-read-only` entstand (`data.session.local_read_only`); sonst fragt es nichts ab. Die Schreibsperre wirkt im Programm auf diesem Rechner, nicht beim Anbieter. Die Antworten gehen unverändert an die App, Beträge wandelt das Skript nie um.
  `-Automatisch` legt eine stündliche Aufgabe in der Aufgabenplanung an (Kopie des Skripts unter `%LOCALAPPDATA%\Benouly`), `-Beenden` entfernt sie.
- **Ein Doppelklick statt Befehle** (ausdrücklicher Wunsch, #188): Die App erzeugt `Benouly-Scalable.cmd` (`script-file.ts`) mit ihrer Adresse und der Kennung des Kontos. Die Datei holt das Skript aus der App und startet es. Das Skript sucht das
  Programm neben sich, im eigenen Ordner, im PATH und in den Downloads. Fehlt es, lädt es die neueste Veröffentlichung von Scalable bei GitHub und führt sie nur aus, wenn die dort genannte SHA-256-Prüfsumme passt; sonst nennt es den Weg von Hand.
  Für die wöchentliche Anmeldung klickt man dieselbe Datei noch einmal an. Ist das Konto in der App getrennt oder gelöscht, entfernt der stille Lauf seine Aufgabe selbst.
- **App** (`ScalableCli` liest, `ScalableSyncService` legt den Stand verschlüsselt ab): Depot (`ExchangeStanding.Papers`), Guthaben (`cash_balance`, nie die Kaufkraft) und Kurse in Euro. Fehlt das Guthaben oder ein Kurs, bleibt es offen und wird nie 0.
  Anleihen notieren in Prozent, ihr Wert kommt deshalb aus `valuation`. Coins führt Scalable als Papiere; sie zählen nur einmal.
- **Kurse für alle Papiere:** `GET …/scalable/isins` nennt dem Skript die Papiere im Bestand, auch bei anderen Brokern (höchstens 100). Scalable erfährt so deren ISIN, aber keine Mengen. Die Kurse speichert die App wie einen von Hand eingetragenen Kurs mit Datum.
- **Buchungen** werden nicht übernommen, nur gezählt: `newerCount` nennt Käufe und Verkäufe nach der letzten Buchung in der App, mit demselben Abstand wie bei der Bank, weil Scalable die Abrechnung und nicht den Kauf datiert. Ob sich dieselbe Buchung in Datei und Abruf an ihrer Nummer erkennen lässt, zeigt erst eine echte Ausgabe; bis dahin wären doppelte Buchungen möglich.
- **Störung:** Eine Anmeldung gilt höchstens 7 Tage. Das Skript meldet der App den Grund (`problem`), der letzte Stand bleibt mit seiner Uhrzeit.
- **Nicht enthalten:** Tagesgeld (`sc overnight`), Festgeld und Wertpapierkredit.

**Nie mit einem echten Zugang ausgeführt.** Feldnamen und Fehlercodes stammen aus Quelltext und Doku des Programms, das Skript lief mit einem nachgebauten Programm gegen die echte API der App, die stündliche Aufgabe wurde dabei nicht angelegt. Laden, Prüfsumme, Anmelden, stiller Lauf und Aufräumen liefen in PowerShell 7 unter Linux mit nachgestellter App, Veröffentlichung und Aufgabenplanung; die `.cmd`-Datei, PowerShell 5.1, die Nachfrage von Windows und die Namen der echten Dateien bei GitHub sind nicht geprüft.
Offen ist auch, ob die Bedingungen von Scalable Kurse für Papiere bei anderen Brokern vorsehen; in der Doku steht keine Einschränkung.

## Wallets über die Blockchain (`wallet`)

Der Bestand einer eigenen Wallet ist öffentlich. Die App liest ihn über die Adresse, ohne Anmeldung und nur lesend (`Importers/Wallets`: `WalletAddress`, `WalletReader`, `WalletTokens`, `WalletSyncService`; Oberfläche: `connect-window/wallet-way`).

| Netz | Eingabe | Gezählt | Dienst |
|---|---|---|---|
| Bitcoin | Adresse oder Kontoschlüssel (xpub, ypub, zpub) | bestätigtes und unbestätigtes Guthaben | mempool.space, bei einer Störung blockstream.info |
| Ethereum | Adresse (Hauptnetz) | ETH und 18 Token | PublicNode |
| Solana | Adresse | SOL samt gestaktem SOL und 11 Token | `api.mainnet-beta.solana.com` |

- **Nie Geheimes:** Seed-Phrasen und private Schlüssel (WIF, xprv, 64 Zeichen Hex, Solana mit 64 Byte) erkennt schon die Oberfläche (`core/wallet-secret.ts`) und sendet sie nicht; der Server prüft noch einmal. Die Meldung wiederholt die Eingabe nie.
- **Kontoschlüssel:** Viele Bitcoin-Wallets nehmen für jede Zahlung eine neue Adresse. Aus dem Schlüssel berechnet die App alle Adressen selbst (NBitcoin) und fragt nur nach diesen; der Schlüssel verlässt den Rechner nie. Gesucht wird bis zu 20 leere
  Adressen nach der letzten benutzten, je Kette (Empfang, Wechselgeld) und einmal am Tag. Dazwischen fragt sie nur Adressen mit Guthaben und die nächsten fünf. Ein leeres Konto brauchte im Test 28 Sekunden. Ein `xpub` nennt die Art seiner Adressen nicht,
  dann zählt die Art, die schon benutzt wurde.
- **Token nur mit bekanntem Vertrag:** Jeder kann einen Token mit fremdem Namen verschicken. `WalletTokens` nennt deshalb Vertragsadressen; bei Ethereum mit den Verträgen selbst abgeglichen, bei Solana mit CoinGecko (29.12.2026). Alles andere zählt nicht und steht bei Solana als Anzahl daneben.
- **Nur ein Stand, nie eine Buchung:** Die Blockchain sagt nicht, ob etwas Kauf, Geschenk oder eigener Übertrag war. Für die Steuer zählen weiter Exporte und zugeordnete Überweisungen. Weichen Stand und Buchungen um mehr als 1 % ab, steht das am Konto, ohne etwas zu ändern.
- **Was der Stand abdeckt** (`ExchangeStanding.Covers`): den Coin des Netzes und gefundene Token. Alle anderen Coins des Kontos zählen weiter laut Buchungen, sonst verschwände etwa Cardano aus einer Wallet, von der nur die Bitcoin-Adresse hinterlegt ist.
- **Takt:** alle 30 Minuten, mit 120 ms Abstand zwischen zwei Fragen (`Wallets:Pause`). Die Dienste sind kostenlos und gebremst, mempool.space kündigt bei zu vielen Anfragen Sperren an. Bei einer Störung bleibt der letzte Stand mit seiner Uhrzeit.
- **Datenschutz:** Der Dienst sieht Adressen und Internetadresse und könnte die Adressen eines Kontos einander zuordnen. Gespeichert werden Adressen und Stand verschlüsselt (`ExchangeCredential`). Als Kennung des Kontos im Report dient eine einzelne Adresse, bei einem Kontoschlüssel die erste daraus.
- **Schnittstelle:** `GET`, `PUT`, `DELETE /api/accounts/{id}/wallet` und `POST …/sync`. `PUT` nennt immer alle Adressen (höchstens 10); dieselbe Adresse in zwei Konten weist die App ab, sie zählte doppelt.
- **Nicht enthalten:** andere Netze (auch Arbitrum, Base und andere für Ethereum), direkt gestaktes ETH, Guthaben in Lending und Pools, Wallets mit mehreren Unterschriften, Ordinals und Sammlerstücke.

Mit den echten Diensten an öffentlichen Beispieladressen geprüft, ein Bitcoin-Stand bei beiden Diensten gleich. Nicht geprüft: eine eigene Wallet mit Kontoschlüssel und Guthaben; die Bedingungen der Betreiber von mempool.space, Blockstream und Solana wurden nicht gelesen.

## Scalable Capital: Transaktionsexport (`scalable-csv`)

**Woher:** Scalable im Webzugang, Transaktionen als CSV exportieren.

Spalten: `date;time;status;reference;description;assetType;type;isin;shares;price;amount;fee;tax;currency` (Semikolon, deutsches Zahlenformat, deutsche Zeit).
**Der Aufbau ist nicht mit einer echten Datei geprüft.** Fehlt eine Spalte, wird die Datei nicht erkannt statt falsch gelesen.

| Zeile | Buchung |
|---|---|
| `Security` + `Buy`, `Savings plan`, `Sell` | `Buy`/`Sell`, Gebühr als eigenes Bein, Steuer als eigene Buchung |
| `Distribution` | `Dividend` (+ Steuer) |
| `Cash` + `Deposit`, `Withdrawal`, `Interest`; `Fee` | gleichnamige Buchung |
| Status storniert, abgelehnt, abgelaufen oder offen | `Ignored`; wird ein offener Auftrag später ausgeführt, gilt er nicht als Duplikat |
| alles andere, auch direkter Krypto-Handel | zur Prüfung |

- Der Betrag wird gegen Stückzahl mal Kurs gerechnet (mit und ohne Gebühr und Steuer); passt nichts, kommt die Buchung zur Prüfung.
- ETF und ETC/ETN erkennt die App am Namen, sonst gilt „Aktie“. Wertpapiere fließen nicht in die Krypto-Berechnung ein; ihre Steuer rechnet `docs/36-wertpapiere.md`.
- Börsengehandelte Krypto-Produkte (ETP) sind Wertpapiere und keine Coins; die Vorschau weist darauf hin.
