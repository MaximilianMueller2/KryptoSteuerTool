# 07 – Betrieb, CI und Sicherheit

Stand: P3. Deployment (Caddy, GHCR, `docker-compose.prod.yml`) folgt in einem späteren Prompt.

## CI (GitHub Actions)

| Workflow | Inhalt |
|---|---|
| `build-and-test.yml` | Backend bauen und testen (inkl. Testcontainers, Docker-Daemon des Runners), Coverage als Artefakt; Frontend `npm ci`, Lint, Test mit Coverage, Build; gitleaks über die gesamte Historie |
| `codeql.yml` | CodeQL für C# und TypeScript bei Push, PR und wöchentlich |
| `dependabot.yml` | wöchentliche Updates für NuGet, npm, Docker und GitHub Actions |

- **Mindestabdeckung TaxEngine 95 %:** `scripts/check-coverage.py` liest die Cobertura-Berichte. Solange die
  TaxEngine noch keinen Code hat, wird die Prüfung übersprungen.
- **Texterkennung:** Fotos und Scans von Lohnbelegen lesen `tesseract` (mit `deu`) und `pdftoppm`. Der Container der App und die CI bringen beide mit. Wer die Tests
  ohne Container ausführt, braucht sie auf dem Rechner (Debian und Ubuntu: `apt-get install tesseract-ocr tesseract-ocr-deu poppler-utils`), sonst schlagen fünf Tests fehl.
  Fehlen sie im Betrieb, sagt die App das beim Hochladen; alles andere geht weiter.
- Lokal: `dotnet test src/backend/KryptoSteuer.sln`, im Frontend `npm run lint`, `npm test`, `npm run build`
  (Node-Version laut `src/frontend/.nvmrc`). Mit npm 10 bricht `npm install` wegen eines npm-Bugs ab
  (`Cannot read properties of null (reading 'edgesOut')`); Node 24 bringt npm 11 mit, dort läuft es.

## Debuggen

- **Abbrüche.** Ist ein Debugger angehängt, verlängert die App ihre Zeitlimits auf eine Stunde und lässt Anfragen zu Ende laufen, auch wenn der Browser die Seite verlässt
  (`QuietDebugging`, #157). Sonst hielte die IDE ständig bei `OperationCanceledException` an, denn Zeitlimits laufen an einem Haltepunkt weiter. `Debugging:Quiet` schaltet das von Hand
  (`true` oder `false`); ohne Debugger bleibt alles wie im Betrieb.
- **Ohne Hintergrundabrufe.** Das Startprofil „KryptoSteuer.Api (ohne Hintergrundabrufe)“ ruft keine Konten ab und rechnet nichts vor. Praktisch, wenn man nur eine Stelle untersucht.
- **Hält die IDE trotzdem an,** etwa beim Beenden der App: in den Ausnahmeeinstellungen das Anhalten bei `System.OperationCanceledException` und
  `System.Threading.Tasks.TaskCanceledException` ausschalten.

## Programmversionen

Dependabot schlägt wöchentlich Updates vor. Regeln (30.12.2026):

- **.NET und Node** bleiben auf der Fassung mit langer Unterstützung (.NET 10, Node 24). Andere Hauptversionen blendet `dependabot.yml` aus; der Wechsel ist eine eigene Aufgabe.
- **FluentAssertions** bleibt bei 7: Ab 8 ist die Lizenz kostenpflichtig.
- **Pakete im Frontend** erst übernehmen, wenn die Fassung etwa eine Woche alt ist (`npm install --before=JJJJ-MM-TT`), außer sie schließt eine Lücke. Danach soll `npm audit` nichts mehr melden.
- **TypeScript** bleibt bei 6.0, solange Angular 22 nichts Neueres unterstützt.
- **nginx** nach einem Wechsel mit der fertigen Oberfläche und `security-headers.conf` starten und die Kopfzeilen ansehen.

**Browser:** Geprüft wird mit Chromium, am 30.12.2026 auch mit Firefox und WebKit (Safari, alle Browser auf dem iPhone). Beide stecken im Image `mcr.microsoft.com/playwright` mit derselben
Fassung wie das installierte Playwright.

## Branch-Schutz (Empfehlung für `main`)

Zurzeit wird je Aufgabe ein Zweig nach grünen Prüfungen direkt in `main` zusammengeführt (Wunsch des Nutzers, siehe `CLAUDE.md`, Abschnitt 2). Arbeiten einmal mehrere Personen mit, gilt:

Unter Settings → Branches → Branch protection rule:

- Pull Request vor dem Merge verlangen (mindestens die eigene Prüfung des Diffs).
- Status Checks verlangen und aktuell halten: `backend`, `frontend`, `secrets`, `analyze (csharp)`,
  `analyze (javascript-typescript)`.
- Direkte Pushes und Force-Pushes auf `main` verbieten.
- Verlauf linear halten (Squash-Merge).

## Geheimnisse

| Wo | Wie |
|---|---|
| Lokale Entwicklung | .NET User Secrets: `dotnet user-secrets set "Key" "Wert" --project src/backend/Api` |
| Container | Umgebungsvariablen aus `.env` (nie eingecheckt; `.env.example` enthält nur Dev-Defaults) |
| Börsen-API-Keys, Schlüssel für Gemini und X | in der Datenbank nur verschlüsselt, über `ISecretProtector` (ASP.NET Data Protection) |
| Verhinderung von Leaks | gitleaks als Pre-Commit-Hook und als CI-Schritt |

Bitget-Keys nur mit Leserechten anlegen.

### Schlüsselring der Verschlüsselung

Data Protection verschlüsselt mit Schlüsseln, die **nicht** in der Datenbank liegen:

- Im Container: Verzeichnis `/keys` (`DataProtection__KeysPath`), Docker-Volume `dpkeys`.
- Lokal ohne Konfiguration: Standardort des Betriebssystems im Benutzerprofil.
- **Backup:** Datenbank und Schlüsselring getrennt sichern. Ohne den Schlüsselring sind gespeicherte
  Börsen-Keys nicht mehr entschlüsselbar (dann neu eintragen); zusammen mit dem Schlüsselring sind sie lesbar.
  Backups des Schlüsselrings entsprechend schützen.
- Die Schlüssel rotieren automatisch (Standard 90 Tage); alte Schlüssel bleiben zum Entschlüsseln erhalten.

### Zugriff nur vom eigenen Browser

Der Server beantwortet nur Anfragen an `localhost`, `127.0.0.1` und `[::1]` und nimmt Änderungen nur von der eigenen Oberfläche an. Gründe und Einzelheiten in `docs/32-konformitaet.md`, Abschnitt 3.

- Anderer Name, etwa im Heimnetz: `AllowedHosts` als Umgebungsvariable des Dienstes `api` setzen, Namen mit Semikolon trennen. Die App hat keine Anmeldung; vorher muss davor ein Zugangsschutz stehen.
- Neue Datei von einem fremden Server (Bild, Schrift, Skript) blockiert der Browser. Dateien immer mitliefern statt verlinken. Die Regeln stehen in `src/frontend/security-headers.conf`; nginx vererbt sie nicht an Blöcke mit eigenem `add_header`, dort wieder einbinden. `ng serve` setzt sie nicht, geprüft wird also mit dem Container.
- Kritische Stile stehen nicht mehr in `index.html` (`inlineCritical: false`), weil Angular dafür ein Skript in die Seite schreibt, das die Regeln verbieten.

### Rückweg von der Bank (Port 443)

Der Dienst `zurueck` braucht Port 443 auf `127.0.0.1`. Meldet `docker compose up` „port is already allocated“ oder „bind“, nutzt ein anderes Programm den Port (unter Windows oft IIS oder ein VPN). Die App läuft trotzdem, nur die Anmeldung bei einer Bank braucht dann das Einfügen der Adresse.
Der Pfad des Zertifikats steht in `Banking__ReturnCertificatePath`; ist er leer, erwartet die App keinen Rückweg. Zum Erneuern von Hand das Volume `returncert` löschen und die API neu starten.

### Vorwärmen nach dem Start

Nach dem Start rechnet `WarmUp` im Hintergrund vor, was sonst der erste Besuch einer Seite abwarten müsste. Die Bitcoin-Prognose beginnt allein, danach laufen zwei Aufträge zugleich, jeder mit eigenem Datenbankkontext. Bei den übrigen Coins liegt danach nur die Rückrechnung bereit, und sie gilt den ganzen Tag, auch nach einem Neustart (Abschnitt „Neustart, Finanzplan und Speicher“). Das lastet den Rechner kurz stark aus; abschaltbar mit `WarmUp__Enabled=false`. nginx liefert Skripte und Daten gepackt aus (`gzip`); Dateien mit Prüfsumme im Namen behält der Browser.

### Tempo

Drei Regeln halten die Seiten schnell:

1. **Reihen und Fonds bleiben im Speicher** (`SeriesCache`, `FundReportCache`, zusammen etwa 30 MB), bis neue Werte gespeichert werden. Wer viele Reihen braucht, ruft zuerst `PreloadAsync` auf: eine Abfrage statt einer je Reihe. In diese Tabellen darf nur die App selbst schreiben; nach einer Wiederherstellung muss sie neu starten.
2. **Keine Seite wartet lange auf eine fremde Quelle.** Nach kurzer Geduld (0,3 bis 2,5 s) kommt der bekannte Stand, der Abruf läuft weiter. Fehlt noch etwas, steht `refreshing` oder `waiting` in der Antwort und die Oberfläche fragt nach (`core/live/follow-up`). Ein unvollständiger Stand wird nie als Tageswert im Vermögensverlauf gespeichert.
3. **Ausnahme:** Kerzencharts, zu denen noch nie Kerzen geladen wurden. Dort gibt es nichts zu zeigen; nach 6 s erscheint eine Fehlermeldung, der nächste Versuch hat die Kerzen meist schon. Auch ein Coin ohne eigenen Steckbrief wartet beim ersten Mal auf CoinGecko.

Gemessen am 28.12.2026: Release-Build unter Windows mit 24 Kernen, PostgreSQL 17 im Container, Datenbank mit mehreren tausend Buchungen und 1,15 Mio. Werten in Marktreihen. Fremde Quellen waren dabei absichtlich nicht erreichbar, damit nur die App selbst gemessen wird. Auf kleineren Rechnern sind alle Zeiten länger.

| Nach dem Start | vorher | nachher |
|---|---|---|
| Alles vorgerechnet (je drei Läufe) | 26,4–27,0 s | 11,7–14,9 s |
| Rechenzeit dafür, alle Kerne zusammen | 80–87 s | 85–111 s |
| Datenbankabfragen für alle GET-Endpunkte, je dreimal aufgerufen | 1.834 | 401 |

| Endpunkt, erster / zweiter Aufruf ohne Vorwärmen, in ms | vorher | nachher |
|---|---|---|
| `/api/overview` | 622 / 11 | 614 / 15 |
| `/api/wealth` | 137 / 37 | 141 / 38 |
| `/api/wealth/history` | 289 / 117 | 299 / 106 |
| `/api/wealth/depot` | 197 / 105 | 200 / 80 |
| `/api/reports/{Jahr}/pdf` | 421 / 173 | 370 / 163 |
| `/api/market/worlds` | 1.475 / 5 | 1.416 / 5 |
| `/api/market` | 1.250 / 19 | 264 / 20 |
| `/api/market/table` | 1.072 / 3 | 509 / 3 |
| `/api/market/indicators/crypto` | 291 / 3 | 312 / 3 |
| `/api/market/indicators/stocks` | 852 / 3 | 513 / 3 |
| `/api/market/factors/stocks/world` | 2.220 / 7 | 1.786 / 8 |
| `/api/market/outlook/stocks` | 1.835 / 3 | 1.933 / 3 |
| `/api/forecast/BTC` | 3.674 / 10 | 3.212 / 11 |
| `/api/forecast/SOL` | 1.270 / 6 | 869 / 6 |
| `/api/equities/{id}` | 419 / 19 | 415 / 9 |

Alle übrigen GET-Endpunkte brauchten vorher wie nachher unter 0,2 s, die meisten unter 50 ms. Mit leerer Datenbank fiel `/api/market/worlds` von 313 auf 112 ms und `/api/market` von 201 auf 51 ms, der Rest blieb gleich.

| Quelle antwortet nie, erster Aufruf | vorher | nachher |
|---|---|---|
| Vermögen, Depot | über 4 s, Messung abgebrochen | 2,6 s |
| Verlauf des Vermögens | über 4 s | 4,2 s |
| Kontostände, Bitcoin-Kurs, Coin-Check | über 4 s | 1,5 s |
| Laufende Kurse | über 4 s | 3,5 s |
| Prognose Bitcoin / Solana | über 4 s | 3,7 / 1,9 s |
| Kerzencharts ohne gespeicherten Stand | über 4 s (Zeitlimit der Quelle bis 20 s) | 6 s |

Im Browser (Produktions-Build, frischer Browser, vorgerechnet) stand der größte Inhalt vorher nach 0,13 bis 0,28 s da, nachher nach 0,12 bis 0,28 s; gemessen für Überblick, Vermögen, Steuer, Konten, Markt, Marktlage, Prognosen und Indikatoren. Das Startpaket hat 513 kB, gepackt 127 kB; das größte Nachladeteil (Indikatoren) gepackt 45 kB.

**Was nichts brachte:**

- Wer eine Seite in den ersten Sekunden nach dem Start öffnet, wartet weiter etwa so lange wie vorher (Prognose Bitcoin 3,2 statt 3,3 s, Prognose Aktien 3,2 statt 3,0 s, Marktlage 2,3 statt 2,5 s). Gewonnen ist, dass alles andere früher fertig ist.
- Die Aktien-Prognose je Monat auf mehrere Kerne zu verteilen: nicht schneller, wieder entfernt.
- Mehr als zwei Aufträge zugleich beim Vorwärmen: mit sechs 10,8 statt 13,8 s, dafür 156 statt 111 s Rechenzeit.
- Beim Quellenabruf alle Reihen vorauszuladen: machte die Bitcoin-Prognose nach dem Start 1,2 s langsamer; jetzt fragt eine Abfrage nur die letzten Tage.
- Vorübersetzter Code (`PublishReadyToRun`), Server-GC oder `TieredPGO` abschalten: Damals zählte nur die Wartezeit, und die änderte sich kaum. Wegen der Rechenzeit und des Speichers sind alle drei seit dem 29.12.2026 übernommen, siehe unten.

Alle Antworten wurden vorher und nachher verglichen. Steuervorschau, Einzelaufstellung und Bestand sind gleich; die Bitcoin-Prognose unterscheidet sich nur so weit wie zwei Läufe des alten Stands, weil sie von der Uhrzeit abhängt. Beim PDF weichen einzelne Bytes ab, wie bei zwei Läufen des alten Stands.

### Ressourcen

Seit dem 29.12.2026 gilt zusätzlich: **dasselbe Ergebnis mit möglichst wenig Rechenzeit, Speicher und Neuzeichnen.** Was dabei zu beachten ist:

1. **Große Rechnungen verteilen sich auf höchstens vier Kerne** (`Cores`, immer `Cores.Options` oder `.Spread()` statt `AsParallel()`). Auf 16 Kernen war das Vorrechnen gleich schnell fertig, kostete aber über ein Drittel mehr Rechenzeit.
2. **Nur ausrechnen, was gebraucht wird.** Für Mitte und Spannen sucht `Ranks` die nötigen Plätze der Rangfolge, statt alles zu sortieren. Die Reihenfolge von Summen nie ändern: Gleitkommazahlen ergäben sonst andere letzte Stellen.
3. **`SeriesPoint` ist ein Werttyp.** „Nicht gefunden“ ist `default`, nicht `null`; `MaxBy` und `MinBy` auf einer leeren Liste lösen eine Ausnahme aus. Im Speicher bleibt eine Reihe auch dann, wenn dieselben Werte noch einmal gespeichert werden.
4. **Im Browser läuft im Ruhezustand nichts.** Regelmäßiges nur über `poll` oder `whenVisible` (`core/live`), nie über `setInterval`: In einem verborgenen Fenster ruht dann alles, beim Zurückkehren kommt sofort der neue Stand. Endlos-Animationen ändern nur `transform` und `opacity` und liegen nie in einem SVG.
5. **Container:** Prüfungen beim Start alle zwei Sekunden, danach jede Minute (`start_interval`, ab Docker 25); höchstens 30 MB Protokoll je Dienst; Abfragen der Datenbank und Abrufe fremder Quellen stehen nur bei Fehlern im Protokoll.

Gemessen am 29.12.2026 mit einer Kopie echter Buchungen (ohne Zugangsdaten) und 1,2 Mio. Werten in Marktreihen, fremde Quellen gesperrt:

| | vorher | nachher |
|---|---|---|
| Rechenzeit für Start und Vorrechnen | 55 s | 23 s |
| Dauer, bis alles vorgerechnet ist (6 Kerne) | 21 s | 13,5 s |
| Arbeitsspeicher danach / Spitze | 1.105 / 1.446 MB | 337 / 520 MB |
| Aus der Datenbank gelesene Zeilen beim Start | 1.045.000 | 10.000 |
| Rechenzeit nach rund 980 Aufrufen aller Endpunkte, samt Start | 73 s | 35 s |
| Arbeitsspeicher danach | 1.121 MB | 572 MB |
| Prognose Bitcoin, erster Aufruf direkt nach dem Start | 3,8 s | 1,2 s |
| Bilder, die der Browser im Ruhezustand je Sekunde zeichnet (17 Seiten) | 171 | 0 bis 1 |

Alle Antworten von 196 Endpunkten wurden verglichen, darunter die Prognosen aller Coins, Aktienmärkte und Rohstoffe: 187 sind Byte für Byte gleich. Die übrigen neun unterscheiden sich nur in Uhrzeiten, in der KI-Korrektur, die von der Uhrzeit abhängt, und in einzelnen Bytes der PDF-, Excel- und CSV-Dateien; dieselben neun weichen auch zwischen zwei Läufen des alten Stands ab.

Ursache des dauernden Zeichnens war die Autofill-Erkennung von Angular Material: Ihre Animation kann in einem zugeklappten Bereich nie enden (`styles.scss`). Nicht verändert, weil selten gebraucht: der Excel-Report kostet je Aufruf etwa eine Sekunde Rechenzeit.

#### Finanzplan und ruhiger Aufbau (#128)

Der Überblick der Startseite (`/api/finance/hints`) lud Zahlungen viermal und rechnete Ausgaben dreimal, weil Hinweise, freies Geld und Vorschläge je für sich begannen. Jetzt lädt `FinanceService.LoadAsync` alles einmal (`FinanceData`), und wer mehrere Rechnungen braucht, reicht es weiter. Das Zuordnen verglich jede Zahlung mit jedem bekannten Namen; jetzt schlägt `Categorizer` nach dem ersten Wort nach, und `Merchants.Plain` kommt für übliche Namen ohne Zwischenschritte aus.

Gemessen am 29.12.2026 (Release-Build, Kopie echter Buchungen, fremde Quellen gesperrt, Mitte aus zwölf Aufrufen, in ms):

| Endpunkt | vorher | nachher |
|---|---|---|
| `/api/finance/hints` | 264 | 59 |
| `/api/finance/ideas` | 111 | 60 |
| `/api/finance/plan` | 87 | 53 |
| `/api/finance/spending` | 81 | 47 |
| `/api/wealth/cash-flow` | 40 | 24 |

17 Antworten verglichen: gleich bis auf die Uhrzeit in `/api/wealth`. Vom Rest entfallen je knapp 20 ms auf das Entschlüsseln der Bankumsätze und auf die Auswertung. Entschlüsseltes bleibt bewusst nicht im Speicher.

**Nichts springt beim Aufbau.** Der Browser misst, wie weit sich Sichtbares verschiebt (Layout Shift; ab 0,1 gilt es als störend). Startseite und Finanzplan sind „vorher“ schon mit der festen Fußzeile gemessen:

| Seite | Desktop vorher / nachher | Handy vorher / nachher |
|---|---|---|
| Startseite | 0,70 / 0 | 0,92 / 0 |
| Finanzplan | 0,25 / 0 | 0,65 / 0 |
| Vermögen | 0,17 / 0,03 | 0,23 / 0,03 |

- `main` hat eine Mindesthöhe, damit die Fußzeile nie über leerem Inhalt steht.
- Die Kacheln der Startseite erscheinen beim ersten Öffnen zusammen, spätestens nach einer Sekunde (`StartPage.ready`). Beim Zurückkehren steht wie bisher sofort der letzte Stand da.
- Der Finanzplan legt Ansichten erst fest, wenn die Zahlungen da sind; im Überblick erscheinen Hinweise und freies Geld zusammen.

#### Gleichzeitiges Laden teilen (#138)

Der Finanzplan fragt beim Öffnen sechs Auswertungen in zwei Schüben ab. Jede entschlüsselte dafür dieselben Bankumsätze und rechnete dasselbe Vermögen aus. Jetzt entsteht beides einmal für alle, die gerade warten (`PageLoads`, `SharedRun`). „Wie baue ich Vermögen auf?“ liest keine Bankumsätze mehr, weil es nur Buchungen braucht, und behält die Rechnung aus 26 Jahren Geschichte, bis sich eine Reihe ändert oder ein Tag beginnt (`LongRunCache`).

- **Fertiges wird nicht behalten.** Sobald die Rechnung steht, vergisst die App sie; Entschlüsseltes bleibt so weiter nicht im Speicher.
- **Nach dem Speichern sieht niemand den Stand davor.** Jede Anfrage, die etwas ändert, ruft vor ihrer Antwort `PageLoads.Changed()` auf (in `Program.cs` für alle Endpunkte), ebenso jeder Abruf einer Börse oder Bank. Wer danach fragt, bekommt eine neue Rechnung.
- Die geteilte Arbeit hat einen eigenen Datenbankkontext und bricht nicht ab, wenn eine der Seiten geschlossen wird.

Gemessen am 30.12.2026 (Release-Build, Kopie echter Buchungen, fremde Quellen gesperrt, dreimal 20 Seitenaufrufe, Rechenzeit des Servers für alle sechs Antworten zusammen):

| | vorher | nachher |
|---|---|---|
| Rechenzeit je Seitenaufruf | 284 bis 325 ms | 119 bis 197 ms |
| Wartezeit für beide Schübe, samt Start des Messprogramms | 203 bis 209 ms | 158 bis 165 ms |

Der jeweils höchste Wert stammt vom ersten Durchgang. Sieben Antworten verglichen, gleichzeitig abgerufen: Byte für Byte gleich.

#### Nur Geändertes neu rechnen (#131)

Jede Prüfung einer Quelle, auch eine gescheiterte, galt bisher als „neue Daten“. Danach rechnete die App Indikatoren, Fach-Indikatoren, Prognosen, Ländertabelle und Barometer vollständig neu, obwohl fast immer dieselben Werte herauskamen.
Jetzt merkt sich der Speicher der Marktreihen je Reihe einen Stand, der nur steigt, wenn sich ein Wert wirklich ändert. `IMarketSeriesStore.Unchanged()` hält fest, welche Reihen eine Rechnung gelesen hat, und beantwortet später, ob sie noch gilt.

- Was nur an Kursen hängt, braucht keine Ablaufzeit mehr. Was auch am Datum hängt (Fach-Indikatoren, Barometer), merkt sich den Tag dazu.
- Kommt ein Teil aus dem Speicher eines anderen Dienstes, muss er vor dem Rechnen selbst gelesen werden (`IndicatorService.EntriesAsync`), sonst fehlt er in `Unchanged`.
- Der laufende Tag von Bitcoin ändert sich alle halbe Minute; die Rechnung aller Coins gilt deshalb weiter mindestens zehn Minuten.
- Meldungen werden je Text nur einmal eingeordnet (`NewsReader`), und die Seite der Indikatoren fragt einen Wert beim ersten Besuch nur noch einmal statt zweimal ab.

Gemessen am 29.12.2026 (Release-Build, Kopie echter Buchungen, fremde Quellen gesperrt, alt und neu gleichzeitig): 14 Endpunkte der Marktseiten alle zehn Sekunden abgefragt, knapp sieben Minuten lang.

| | vorher | nachher |
|---|---|---|
| Rechenzeit des Servers | 15,5 s | 3,0 s |
| Indikatoren Aktien, Mittel / längste Antwort | 24 / 383 ms | 5 / 63 ms |
| Prognose Aktien, Mittel / längste Antwort | 17 / 259 ms | 5 / 47 ms |
| Ländertabelle, Mittel / längste Antwort | 16 / 214 ms | 5 / 28 ms |

218 Antworten verglichen: 212 Byte für Byte gleich, die übrigen sechs unterscheiden sich nur in Uhrzeiten und in der KI-Korrektur, die mit der Zeit verfällt. Mit erreichbaren Quellen ist der Gewinn nicht gemessen.

**Marktseiten und Verlauf springen nicht mehr** (Layout Shift, Quellen gesperrt, also samt Störungshinweisen):

| Seite | Desktop vorher / nachher | Handy vorher / nachher |
|---|---|---|
| Alle Märkte | 0,04 / 0 | 0,18 / 0 |
| Marktlage Krypto | 0,05 / 0 | 0,21 / 0 |
| Marktlage Aktien | 0,04 / 0 | 0,21 / 0 |
| Indikatoren Krypto | 0,12 / 0 | 0,26 / 0,04 |
| Indikatoren Aktien | 0,09 / 0,02 | 0,26 / 0,04 |
| Aktien-Check | 0,04 / 0 | 0,36 / 0 |
| Vermögen, Verlauf | 0,21 / 0 | 0,09 / 0 |

Ursachen: Die zweite Leiste kannte ihr Ziel erst nach dem Laden der Seite (`App.url` beginnt jetzt mit der Adresse des Browsers), der Hinweis zu FRED und die eigenen Firmen im Aktien-Check kamen nach dem Inhalt darunter, der Weiter-Verweis stand vor dem Inhalt da.

#### Finanzplan, Steuerreport und Speicher (#172)

**Finanzplan: Namen einmal deuten, frühere Monate nicht neu gruppieren.**

- Name, Kennung und Laden einer Zahlung merkt sich die Zahlung selbst (`Payment.Names`), und gleiche Namen einer Rechnung werden einmal gedeutet (`NameBook`). Beides lebt nur so lange wie die Rechnung, denn die Namen sind entschlüsselt. Wer auf Name, Laden oder Kennung schaut, nimmt immer `Merchants.NameOf(p)`, `KeyOf(p)` oder `ShopOf(p)`, nie den Text von vorn.
- Die Vorausschau prüft sich an früheren Monaten. Dafür gruppiert `Recurring.Group` die Zahlungen einmal je Empfänger; `Recurring.Find(payees, …, last)` schneidet nur noch ab, was damals niemand wusste.
- Was in jeder Zahlung geprüft wird, baut in der Schleife keine Texte zusammen (`Habits.Rule.Words`).

**Steuerreport als PDF:** ein Trennstrich je Tabellenzeile statt je Zelle. Die Seiten sehen gleich aus.

**Speicher:** Von den Trend-Indikatoren aller Werte bleiben nur Ergebnis und Kurse liegen. Die fertigen Linien (über 60 MB) rechnet `IndicatorCache.Entry.Lines()` erst, wenn jemand einen Wert öffnet.

Gemessen am 31.12.2026: Release-Build, Datenbank mit erfundenen Daten (5.689 Buchungen, 5.044 Bankumsätze, 1,04 Mio. Werte in Marktreihen), fremde Quellen gesperrt, vier Kerne, Mitte aus mehreren Läufen nach dem Aufwärmen.

| | vorher | nachher |
|---|---|---|
| Hinweise des Finanzplans | 879 ms | 259 ms |
| Finanzberater | 860 ms | 238 ms |
| Plan mit Vorausschau | 844 ms | 237 ms |
| Vorschläge | 315 ms | 220 ms |
| Ausgaben | 269 ms | 138 ms |
| Geldfluss | 177 ms | 103 ms |
| Steuerreport als PDF | 555 ms, 556 kB | 399 ms, 446 kB |
| Belegte Objekte nach allen Endpunkten | 222 MB | 152 MB |

Die Rechenzeit sank im selben Verhältnis. 63 Antworten verglichen: Der Finanzplan ist Byte für Byte gleich, die übrigen auch, bis auf Uhrzeiten, Meldungen und die PDF- und Excel-Datei. Beim PDF wurden alle 46 Seiten als Bild verglichen; anders war nur der Zeitpunkt der Erstellung. Im Leerlauf braucht der Server 10 ms Rechenzeit in 25 Sekunden.

**Was nichts brachte oder bewusst bleibt:**

- Bankumsätze auf mehreren Kernen entschlüsseln: 30 bis 40 ms schneller, aber 15 bis 20 % mehr Rechenzeit. Entschlüsseln war danach der größte Posten (seit #183 gelöst); Entschlüsseltes bleibt trotzdem nie im Speicher.
- Den Blick ins Depot (rund 60 ms) merken: Der Gewinn ist nicht zu spüren.
- `/api/overview` und die Tafel der Indikatoren fragt der Browser auf einigen Seiten zweimal ab, je unter 30 ms. Der zweite Abruf hält den Stand frisch.

**Beim Messen beachten:** Nach dem Start übersetzt .NET noch und braucht bis zu doppelt so viel Rechenzeit. Erst zwei bis drei Durchläufe verwerfen, dann vergleichen.

#### Neustart, Finanzplan und Speicher (#183)

**Rückrechnungen überstehen den Neustart.** Wie oft frühere Prognosen stimmten, kostet am meisten Rechenzeit und ändert sich nur mit einem neuen Tag. Das Ergebnis liegt jetzt in der Tabelle `Calculations` (`ICalculationStore`, 19 Zeilen, rund 100 kB).

- Es gilt nur, solange die Kennung seiner Angaben passt (`OutlookHistory.InputsOf`): alle Kurse bis gestern, die Marktreihen, der Coin und die Fassung des Programms. Ändert sich ein früherer Kurs oder eine Regel, rechnet die App neu.
- Werte der Einflüsse aus den letzten 28 Tagen zählen nicht zur Kennung, weil keine geprüfte Prognose sie kennt. Wer den Abstand der jüngsten geprüften Prognose (30 Tage) verkürzt, passt `UnusedDays` an; ein Test hält das fest.
- Die Spannen der 18 anderen Coins rechnet die App erst, wenn jemand sie ansieht. Das dauert einmal 0,5 bis 0,8 s, danach unter 10 ms.

**Bankumsätze öffnen sich in einem Zug.** Das Entschlüsseln Zeile für Zeile war der größte Posten im Finanzplan. Umsätze werden nie geändert, nur hinzugefügt oder gelöscht. Deshalb hält die App ihre Angaben als ein einziges **verschlüsseltes** Paket im Speicher (`BankMoveBundle`), gebunden an genau diese Umsätze. Klartext bleibt weiter nirgends liegen. Kommt ein Umsatz dazu, passt das Paket nicht mehr und entsteht neu; löscht der Nutzer alles, verschwindet es. Wer Umsätze änderbar macht, muss das Paket verwerfen.

**Verträge finden:** `Recurring` prüft zuerst nur die Tage. Erst wenn ein Empfänger überhaupt einen festen Abstand haben kann, werden Zahlungen kopiert und sortiert.

**Ruhe räumt auf** (`IdleTidy`): Nach Berichten und großen Auswertungen behält .NET viel ungenutzten Speicher. Ist die App eine Minute ruhig und der Zuwachs seit dem letzten Mal über 100 MB, gibt sie ihn einmal zurück. Das kostet rund 0,15 s Rechenzeit. Solange jemand arbeitet, geschieht nichts.

Gemessen am 01.01.2027 wie bei #172: erfundene Daten, fremde Quellen gesperrt, vier Kerne, Mitte aus zehn Läufen, alt und neu direkt hintereinander.

| | vorher | nachher |
|---|---|---|
| Neustart: Rechenzeit | 45–54 s | 11–12 s |
| Neustart: alles bereit nach | 25–31 s | 10–11 s |
| Neustart: Speicher in der Spitze | 586–609 MB | 485–490 MB |
| Erster Start eines Tages oder einer neuen Fassung: Rechenzeit | 45–54 s | 34–36 s |
| Hinweise des Finanzplans | 432 ms | 263 ms |
| Plan mit Vorausschau | 290 ms | 148 ms |
| Finanzberater | 283 ms | 151 ms |
| Vorschläge | 275 ms | 179 ms |
| Ausgaben | 208 ms | 132 ms |
| Geldfluss | 152 ms | 46 ms |
| Speicher zwei Minuten nach Gebrauch aller Seiten | 740 MB | 485 MB |
| Rechenzeit in Ruhe, 20 s | 10 ms | 10 ms |

Alle 63 Antworten stimmen mit dem alten Stand überein. Anders sind nur Uhrzeiten und das Erstelldatum in PDF und Excel. Die Zahlen schwanken zwischen zwei Messungen um etwa ein Zehntel.

**Im Browser war nichts zu holen.** 18 Seiten geprüft: In Ruhe zeichnet und rechnet der Browser nichts, und nach fünf Runden durch sechs Seiten bleibt die Zahl der Elemente gleich.

**Was nichts brachte oder bewusst bleibt:**

- Einstellungen der Speicherverwaltung (`GCgen0size` mit 32 und 64 MB, `GCConserveMemory` 8 statt 6 oder aus, ohne Aufräumen im Hintergrund, `EnableWriteXorExecute` aus): höchstens 4 % weniger Speicher, meist mehr. Ohne vorübersetzte Dateien (`ReadyToRun=0`) dauert der Start länger.
- Die Prognose aller Coins nach jedem Neustart vorrechnen: Rund 8 s Rechenzeit, die nur nützt, wer alle ansieht.

**Beim Messen beachten:** `dotnet-trace` zeigt im Abtastprofil einen Finalizer-Thread mit 40 % der Zeit. Das ist ein Messfehler, in Wirklichkeit sind es 20 ms.

### Automatischer Abruf der Börsen

Alle Konten mit hinterlegtem API-Key werden beim Start, beim Öffnen der Oberfläche und täglich um 03:30 UTC abgerufen, dazu alle 5 Minuten auf einen geänderten Kontostand geprüft; abschaltbar mit
`Exchanges__AutoRefresh__Enabled=false` (Umgebungsvariable; das frühere `Bitget__DailySync__Enabled=false` gilt weiter). Fehler eines Kontos stoppen
die anderen nicht und stehen ohne Zugangsdaten im Log. Der Container braucht ausgehenden Zugriff auf `api.bitget.com:443` und `api.bitvavo.com:443`
(Bitvavo auch ohne Konto dort: für den ungefähren Euro-Wert in der Anzeige), für Kurse außerdem auf `data-api.binance.vision:443`, `api.bybit.com:443`, `api.bybit.eu:443`, `www.okx.com:443`, `api.coingecko.com:443` und
`www.ecb.europa.eu:443`. Fehlt der Zugriff auf eine dieser Quellen, springen die anderen ein. Abgefragt werden nur Coin und Zeitpunkt, keine Mengen und keine Angaben zur Person. Adressen: `Prices__EcbUrl`, `Prices__BitgetUrl`,
`Prices__BitvavoUrl`, `Prices__BinanceUrl`, `Prices__BybitUrl`, `Prices__BybitEuUrl`, `Prices__OkxUrl`. Der Bitcoin-Bereich braucht zusätzlich `community-api.coinmetrics.io`, `api.alternative.me`,
`fred.stlouisfed.org`, mit Schlüssel `api.stlouisfed.org`, und `www.okx.com` (siehe [09-bitcoin.md](09-bitcoin.md)), der Markt-Bereich die Quellen in [11-markt.md](11-markt.md), darunter `bitview.space`.
Ohne diese Quellen läuft alles Übrige weiter. Die KI in der Prognose braucht `generativelanguage.googleapis.com`, Beiträge von X `api.x.com`, die Kanäle auf Telegram `t.me`. Zugangsdaten und Schlüsselring siehe oben; ohne den Schlüsselring müssen
die Keys neu eingetragen werden.

### Pre-Commit-Hook aktivieren

```bash
# gitleaks installieren: https://github.com/gitleaks/gitleaks#installing
git config core.hooksPath .githooks
```

Der Hook bricht den Commit ab, wenn gitleaks fehlt oder ein Geheimnis findet.

### Keine echten Finanzdaten im Repository

Das Repository ist öffentlich. gitleaks erkennt Schlüssel, aber keine Beträge. Dafür gibt es ein eigenes Skript; die Datenbank muss laufen:

```bash
node scripts/echte-daten-suchen.mjs
```

Es vergleicht Beträge, Zeitpunkte und Kennungen der eigenen Datenbank mit allen Dateien des Projekts. Es liest nur, schickt nichts hinaus
und nennt nur Datei und Zeile, nie den Wert. Bei Funden endet es mit Fehler 1.

- **Nicht zu erkennen:** runde und kurze Beträge (unter fünf Ziffern), Namen und Orte. Die muss ein Mensch ansehen.
- **Zufallstreffer** gibt es; dann einen anderen erfundenen Wert nehmen, damit das Skript ohne Fund endet.
- **In der CI läuft es nicht,** weil dort die Datenbank fehlt, ebenso nicht bei Arbeiten außerhalb dieses Rechners. Dort gilt nur die Regel:
  Aus einem echten Export kommt der Aufbau, jeder Wert wird neu erfunden.

## Pull Requests

`.github/pull_request_template.md` enthält die Checkliste: Tests, Doku, CHANGELOG, Steuerregel betroffen ja/nein.
