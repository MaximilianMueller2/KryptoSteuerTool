# 02 – Architektur

Aufbau von Backend, Frontend und Betrieb. Wofür die App da ist und was schon steht, sagt `CLAUDE.md` (Abschnitte 1 und 10).

## Überblick

Ein **modularer Monolith**: ein .NET-Backend, eine Angular-Oberfläche und PostgreSQL, alles per
Docker Compose. Die Steuerlogik liegt in einem eigenen Projekt ohne Datenbank, damit sie isoliert
und reproduzierbar testbar ist (siehe [ADR 0001](adr/0001-modularer-monolith.md)).

```mermaid
flowchart LR
  Browser --> Frontend["Frontend (nginx + Angular)"]
  Frontend -- "/api, /openapi" --> Api
  Api --> PG[(PostgreSQL)]
```

## Name

Die App heißt „Benouly Financial Assistant“, kurz „Benouly FA“, Slogan „Total Financial Control“. Der Name steht an zwei Stellen: `core/app-name.ts` (Oberfläche und Browser-Titel, dazu einmal in `index.html`; Zeichen in `public/benouly.svg`, gesetzt von `core/brand`) und
`Application/ProductName.cs` (Berichte, API). Repository, Projekte, Datenbank, Docker-Projekt mit seinen Volumes und der Name des Schlüsselrings heißen weiter `KryptoSteuer`:
Neue Namen würden eine leere Datenbank anlegen und gespeicherte API-Schlüssel unlesbar machen.

## Repository

```text
krypto-steuer/
├─ CLAUDE.md, README.md, CHANGELOG.md
├─ Directory.Build.props        gemeinsame Build-Einstellungen (net10.0, Nullable, Warnungen als Fehler)
├─ docker-compose.yml
├─ docs/                        dieses Handbuch, adr/
├─ src/backend/                 KryptoSteuer.sln, Dockerfile
│  ├─ Domain/                   reine Fachlogik, keine Abhängigkeiten
│  ├─ Application/              Use Cases und Ports (Interfaces)
│  ├─ Infrastructure/           EF Core, PostgreSQL, spätere HTTP-Clients
│  ├─ Importers/                später ein Ordner je Quelle
│  ├─ TaxEngine/                Steuer-Engine, nur von Domain abhängig
│  ├─ Reports/                  PDF- und Excel-Berichte (QuestPDF, ClosedXML), hängt von Application ab
│  └─ Api/                      ASP.NET Core Web API, OpenAPI
├─ src/frontend/                Angular-App, Dockerfile, nginx.conf
├─ tools/ChartStudy/            Rückrechnung der Chartmuster (Coins, Aktien, Rohstoffe), nicht Teil der App (docs/14-chartanalyse.md)
└─ tests/                       Domain.Tests, TaxEngine.Tests, Importers.Tests, Api.IntegrationTests
```

## Abhängigkeiten der Backend-Projekte

```mermaid
flowchart TD
  Api --> Application
  Api --> Infrastructure
  Api --> Importers
  Api --> TaxEngine
  Api --> Reports
  Reports --> Application
  Application --> TaxEngine
  Infrastructure --> Application
  Importers --> Application
  Application --> Domain
  Infrastructure --> Domain
  Importers --> Domain
  TaxEngine --> Domain
```

Regeln, die Architekturtests absichern:

- `Domain` verweist auf kein anderes Projekt.
- `TaxEngine` verweist nur auf `Domain`.
- `Importers` kennt weder `Infrastructure` noch `Api` noch `TaxEngine`.
- `Reports` kennt weder `Infrastructure` noch `Api`.

## Health-Endpunkt als Referenz-Schnitt

`GET /api/health` zeigt den Aufbau einmal von oben nach unten:

1. `Api` (`Program.cs`) nimmt die Anfrage entgegen und ruft den Use Case.
2. `Application` (`GetHealthUseCase`) fragt über den Port `IDatabaseProbe`.
3. `Infrastructure` (`NpgsqlDatabaseProbe`) prüft die Verbindung über EF Core (Timeout 3 s).

Antwort `200` mit `{ "status": "Healthy", "database": "Up", ... }`, bei fehlender Datenbank `503`
mit `Unhealthy`/`Down`. Docker-Healthchecks nutzen den Statuscode.

Der Connection-String kommt aus `ConnectionStrings:Postgres` (Umgebungsvariable
`ConnectionStrings__Postgres`) und wird erst beim ersten Datenbankzugriff gelesen. Er steht nie im Log.

## Frontend

Angular mit Standalone Components, Signals, Angular Material (Material 3, Dark Mode folgt dem
System), Routing und deutscher Locale (`sourceLocale: de`). Die Startseite (`StartPage`) fasst alle Bereiche in Kacheln zusammen (`pages/start/*-tile`), ohne Buchungen beginnt sie mit dem Upload; die Steuer-Übersicht (`TaxOverview`) führt je Jahr durch
drei Schritte; der Systemstatus (`HealthPage`, Link in der Fußzeile) ruft `/api/health` auf. Im Container leitet nginx `/api/` und `/openapi/` an den `api`-Dienst weiter;
in der Entwicklung übernimmt das `proxy.conf.json`.

Aufbau von `src/frontend/src/app`:

```
core/api/       HTTP-Dienste und Modelle (KsApi, HealthApi)
core/stores/    gemeinsamer Zustand (Übersicht, Börsen-Abruf)
core/live/       laufende Abfragen (poll; ruht in einem verborgenen Fenster, visible), letzter Stand je Seite nur im Arbeitsspeicher (remembered)
core/navigation/ Bereiche und Seiten (areas.ts; „Markt“ mit den Klassen Krypto, Aktien, Rohstoffe), Lage als Wort (tone.ts), Hauptmenü (nav-menu; fünf Punkte ohne Aufklappen, bis 860 px als Leiste am unteren Rand), Sprung zu Abschnitten (scroll-to.ts), Ansichten einer Seite (current-view.ts, view-tabs), Weiter-Verweis (next-page)
core/charts/     Schaubilder (dial ist der gemeinsame Tacho für Sparrate und Krisen-Barometer); time-axis teilt die Zeitachse ein (Monate über Jahren, Tage über Monaten, Stunden über Tagen; time-scale.ts ohne Angular)
core/steps/      Der eine Rahmen für alles, was Schritt für Schritt geht (step-frame), und sein Fenster (openSteps)
core/access/     Eigene Zugänge einrichten: Anleitung als Daten (AccessGuide), Schritte (access-steps), Fenster (showAccess); genutzt von FRED, SEC, X und KI
core/upload/     Hochladen: Fenster (öffnet sich auch, wenn man eine Datei irgendwo ablegt), Sammel-Upload, Export-Ordner
core/freshness/  Stand der Konten (FreshnessStore) und Hinweis auf veraltete Daten (stale-notice)
core/text-size/  Schriftgröße der ganzen App (TextSize)
core/ai/         KI für die ganze App: ob sie an ist (AiStore), Knopf in der Kopfzeile (ai-button), Fenster am Rand mit allen Einsatzorten und dem, was sie darf (ai-sheet, geöffnet über showAi), Schritte zum Einschalten (ai-setup, geöffnet über setUpAi), Einwilligung für eigene Finanzen (ai-consent), Knopf für Seiten ohne KI (ai-enable)
core/settings/   Einstellungen hinter dem Zahnrad (settings-menu: Schriftgröße, Verweise auf Daten, App und Status)
core/news/       Meldungen (news-feed, news-items) und das Fenster am Rand dazu (news-sheet)
core/search/     Suche über Seiten, Themen und Coins (search-index.ts mit Suchwörtern, Knopf, Fenster; Strg+K)
pages/<bereich>/<seite>/     start, tax-overview, wealth (Vermögen), bitcoin (Ansichten nur für Bitcoin), indicators (Indikatoren für alle Coins, Aktienmärkte und Rohstoffe), outlook (Kursprognose für Aktienmärkte und Rohstoffe), market (Marktlage je Anlageklasse, Meldungen, Kursprognose für Coins mit KI), coins (Coin-Check), accounts, filing (Krypto prüfen, Krypto-Report), tax-return, health
```

- Namen: Eine Seite heißt in Menü, Überschrift, Suche und Weiter-Verweis gleich. Jeder Eintrag in `areas.ts` trägt die Frage, die seine Seite beantwortet (ein Test prüft das). Neue Seiten und Ansichten auch in `search-index.ts` eintragen.
- Jede Komponente hat einen eigenen Ordner mit `.ts`, `.html` und `.scss`; Vorlagen und Stile stehen nie im TypeScript. Teile einer Seite liegen als Unterordner bei ihr.
- Alle Komponenten sind **standalone**: Was sie brauchen, steht in ihrem `imports`. `*.module.ts` gibt es deshalb nicht; ein NgModule und eine Standalone-Komponente schließen sich
  gegenseitig aus. Die Seiten werden über `app.routes.ts` einzeln nachgeladen.
- Seiten laden Daten und kennen die Adressen; Teilkomponenten bekommen sie per `input()` und melden Änderungen per `output()`. Reine Logik steht in Dateien ohne Komponente
  (`home-steps.ts`, `review-kinds.ts`, `account-catalog.ts`).
- **Kopfzeile:** Sie läuft beim Scrollen mit; `--ks-bar` (`styles.scss`) ist ihre stehende Höhe, daran halten sich mitlaufende Elemente und Sprungmarken. Bis 860 px läuft die Kopfzeile mit dem Inhalt weg (`--ks-bar` ist 0), dafür steht das Hauptmenü fest am unteren Rand.
- **Teile einer Ansicht:** Eine Marktseite hat höchstens vier Ansichten, in jeder Klasse mit denselben Namen. Verwandtes fasst `grouped` zusammen; `ks-view-part` zeigt es als aufklappbare Abschnitte und lädt Zugeklapptes nicht. Neues kommt in eine vorhandene Gruppe, nicht in eine neue Ansicht.
  `?ansicht=` nennt weiter den einzelnen Teil (`momentum`): `currentView` findet die Ansicht dazu, `currentParts` öffnet genau diesen Teil und die Seite springt hin. Eine Gruppe heißt in der Adresse wie ihr erster Teil.
- **Ansichten:** Seiten mit viel Inhalt zeigen immer nur eine Ansicht. `currentView` liest sie aus `?ansicht=`, `ks-view-tabs` ist das mitlaufende Menü. Verweise von anderen Seiten nennen die Ansicht mit, „Zurück“ funktioniert.
  Unbekannte Werte führen zur ersten Ansicht. Eine andere Seite beginnt immer oben (`App.startAtTop`).
- **Erst Bild und Zahl, dann Text:** Eine Seite zeigt Wert und Balken (`ks-segments`, `ks-limit-meter`, `ks-tone-scale`). Erklärungen, Rechenwege und Grenzen stehen in `<details>`: nichts weglassen, sondern einklappen. Hinweise, die ein Ergebnis in Frage stellen, bleiben sichtbar.
- **Lesbar auch für ältere Augen:** Die Schriftstufen stehen als `$type-scale` in `styles.scss` und sind größer als bei Material: kein Fließtext unter 14 px, keine Beschriftung unter 13 px. Alle Schriften laufen über `--mat-sys-*` oder `rem`, damit `TextSize` (100, 112,5 oder 125 % am `html`) überall wirkt; feste Pixel sind nur dort erlaubt, wo der Platz fest ist (Hauptmenü, Achsen über `--ks-axis`).
  Was man antippt, ist mindestens 40 px hoch; `summary` hat dafür einen eigenen Abstand. Text hat gegenüber seinem Hintergrund mindestens 4,5 : 1, in hell und dunkel. Neue Seiten auch in „Sehr groß“ auf dem Handy ansehen.
- **Alle Größen:** Jede Seite muss von 320 px bis zum Fernseher stimmen: nichts ragt hinaus, nichts überlappt, kein Satz ist mittendrin abgeschnitten. Geprüft wird bei 320, 360, 390, 600, 768, 900, 1024 × 600, 1280, 1366, 1920, 2560 und 3840 px, dazu „Sehr groß“ ab 360 px und alles aufgeklappt.
  Auf großen Bildschirmen wächst die ganze Oberfläche mit: `--ks-zoom` in `styles.scss` ist 1, ab 2200 × 1100 px 1,25, ab 2900 × 1350 px 1,5 und ab 3500 × 1750 px 2, gesetzt als CSS-`zoom` an `ks-root` und an Fenstern. Dabei gilt:
  `getBoundingClientRect` und `clientX` zählen Fensterpixel, `offsetWidth`, ResizeObserver und CSS die unvergrößerten. Wer beides mischt (Mauszeiger im Schaubild, Lage eines Menüs), teilt durch `zoomOf` (`core/screen-zoom.ts`). `vh` und `vw` wachsen mit und brauchen `/ var(--ks-zoom)`. Auswahllisten von Material hängen in `ks-root` und werden deshalb zurückgerechnet.
- **Farben und Formen:** Regeln in `docs/35-design.md`; alle Werte stehen in `styles.scss`.
- **Fenster am Rand:** `panelClass: 'side-sheet'` öffnet einen Dialog rechts, auf dem Handy von unten. Nachgeladen wird es erst beim Öffnen (`import()`).
- **Umschalter** (`mat-button-toggle-group`) brechen in `styles.scss` zentral um, statt aus dem Bild zu laufen. Umrandete Suchfelder mit Symbol davor bekommen `floatLabel="always"`, sonst sitzt ihre Beschriftung auf dem Fernseher falsch.
- **Nachfragen enden mit der Seite:** Wer nach einer Antwort die nächste Anfrage plant, bestellt beim Verlassen auch die laufende ab (`takeUntilDestroyed` oder gemerktes Abo), sonst fragt die verlassene Seite endlos weiter. Wartezeiten über `poll`, `followUp` oder `pauseOf`, damit das verborgene Fenster ruht.
- **Fachwörter** erklärt `ks-market-words` (`core/navigation/market-words`) in einem Satz: „positiv“ und „negativ“, mit `coins` auch ältere und neuere Coins. Überall einbinden, wo die Wörter ohne Erklärung stehen. Alle übrigen Begriffe stehen in `core/words/glossary.ts`, sichtbar unter `/begriffe` und in der Suche; ein neues Fachwort auf einer Seite bekommt dort einen Eintrag.
- **Störungen** meldet `ks-broken-sources` als ruhige Zeile, kein Warnkasten: was gerade fehlt, warum, wann geprüft und wann wieder. Was eine Quelle liefert und auf welchen Seiten das jemanden betrifft, steht in `source-topics.ts`; jede neue Marktquelle dort eintragen. Deutsche Zahlen kommen aus `core/german.ts` (Minuszeichen statt Bindestrich).
- **Linie oder Kerzen** (#180, #184, ausdrücklicher Wunsch: überall umschaltbar, jede Karte für sich): Jedes Schaubild mit einem Kurs bekommt an `ks-time-chart` oder `ks-sparkline` `price` mit einem eigenen, festen Namen der Karte (etwa `price="rainbow"`), bei Coins dazu `[coin]`. Die Wahl liegt je Name in `PriceStyles` (`core/charts/chart-style`) und bleibt im Browser; ohne eigene Wahl behält eine Karte ihre übliche Form. Der Name gehört zur Karte, nicht zum Coin: Wer den Coin wechselt, behält die Darstellung. Umgeschaltet wird über `ks-chart-style`, zwei kleine Zeichen oben rechts in der Karte ohne Text (Namen für Vorleseprogramme, 40 px Klickfläche). `ks-time-chart` bringt sie selbst mit, bei `ks-sparkline` setzt sie die Karte in die Zeile des Namens; eine Liste ist eine Karte und hat sie einmal in ihrer Überschrift. Kerzen rechnet `candlesOf` (`core/charts/price-candles.ts`) aus den Schlusskursen, die das Schaubild schon hat: Eine Kerze beginnt mit dem Schluss davor, ihre Länge richtet sich nach dem Ausschnitt, Wochen beginnen montags, Tage ohne neuen Kurs ergeben keine. Hoch und Tief je Tag kommen bei Coins von `GET /api/charts/{coin}/days` (`DayRanges`, Binance, erst wenn Kerzen zu sehen sind). Bei Aktien, Fonds und Rohstoffen gibt es dafür keine freie Quelle: Dort sind Hoch und Tief die höchsten und tiefsten Schlusskurse, und das steht unter dem Schaubild. Kein Kurs, also immer eine Linie: Indikatoren, das eigene Vermögen, Vergleiche von Zyklen, Risiko und Beispielrechnungen.
- Gemeinsame Bausteine (Panel, Banner, Chip, Tabelle) stehen in `src/styles.scss`.

### Fehlermeldungen

Was gerade nicht geklappt hat, meldet `ks-alert` (`core/alert`): Die Meldung kommt von oben herein, bleibt beim Scrollen stehen und verschwindet nie von selbst.

```html
@if (error(); as e) { <ks-alert data-testid="error" (closed)="error.set(null)">{{ e }}</ks-alert> }
```

- `(closed)` muss den Fehlertext löschen, sonst erscheint derselbe Fehler beim nächsten Mal nicht mehr.
- Wäre die Seite ohne die Meldung leer, bleibt sie stehen: `[closable]="!!view()"`.
- Mehrere Meldungen stapelt `AlertStack`. Sie liegen als `popover` über allem, auch über offenen Fenstern.
- **An ihrem Platz bleiben** (`banner`): Hinweise direkt an einem Eingabefeld, die Störung eines Kontos an seiner Karte, Warnungen zu Zahlen und Bereiche, in denen ohne Daten nur die Meldung mit „Erneut versuchen“ steht.

### Neue Daten setzen nie eine Auswahl zurück

Fast jede Seite lädt im Hintergrund nach, und jede Antwort ist ein neues Objekt. Was jemand gewählt, gezoomt, aufgeklappt oder eingetippt hat, muss das überstehen:

- Eigene Wahl und Vorgabe trennen: `own` (leer, solange nichts gewählt ist) und `choice = computed(() => this.own() ?? vorgabe)`. Ein `linkedSignal`, das direkt aus der Antwort rechnet, fällt bei jeder Antwort auf die Vorgabe zurück.
- Soll ein Wechsel (anderer Coin, anderer Zeitraum) die Wahl verwerfen, ist `source` ein `computed` mit einem Schlüssel: `linkedSignal({ source: computed(() => this.view().coin.symbol), computation: () => null })`. Eine einfache Funktion als `source` reicht nicht, Angular vergleicht ihren Wert nicht.
  Was in `computation` gelesen wird, löst ebenfalls aus; deshalb dort `untracked`.
- Antworten gehören zu der Frage, die sie gestellt hat: Eine neue Anfrage bricht die vorige ab (`latestOf` in `pages/market`), verspätete Antworten eines anderen Werts werden verworfen.
- Ein Test dazu schickt nach der Wahl eine Kopie der Antwort (`structuredClone`) und prüft, dass die Wahl steht.

## Docker Compose

| Dienst | Image | Port (nur 127.0.0.1) | Healthcheck |
|---|---|---|---|
| `postgres` | `postgres:17-alpine` | 5432 | `pg_isready` |
| `api` | eigenes Image (.NET 10) | 5080 → 8080 | `curl /api/health` |
| `frontend` | nginx mit Angular-Build | 4200 → 80 | `wget /` |
| `zurueck` | nginx, nur Weiterleitung ([04](04-importe.md#banken-und-trade-republic-verbinden-bank)) | 443 → 443 | keiner |
| `pgadmin` (Profil `tools`) | `dpage/pgadmin4` | 5050 → 80 | `wget /misc/ping` |

Startreihenfolge: `postgres` gesund → `api` gesund → `frontend` gesund → `zurueck`. Der Rückweg von der Bank startet bewusst als Letztes: Ist Port 443 belegt, meldet Docker einen Fehler, aber alles andere läuft schon. Geprüft wird beim Start alle zwei Sekunden, danach jede Minute (Docker ab Version 25).

## Offene Punkte aus P1

- Der Angular-Client wird noch nicht aus der OpenAPI-Spezifikation generiert, sondern ist für den
  Health-Aufruf von Hand geschrieben (Anleitung in der README).
- CI, Coverage und Sicherheits-Scans: siehe [07-betrieb.md](07-betrieb.md) (P3).
- Docker-Image-Builds (`docker compose up --build`) sind noch nicht in einer Umgebung mit Internet im Container geprüft; Backend und Frontend wurden direkt gebaut und getestet.
