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
- Lokal: `dotnet test src/backend/KryptoSteuer.sln`, im Frontend `npm run lint`, `npm test`, `npm run build`
  (Node-Version laut `src/frontend/.nvmrc`). Mit npm 10 bricht `npm install` wegen eines npm-Bugs ab
  (`Cannot read properties of null (reading 'edgesOut')`); Node 24 bringt npm 11 mit, dort läuft es.

## Branch-Schutz (Empfehlung für `main`)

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
| Börsen-API-Keys, Schlüssel für Claude, Gemini und X | in der Datenbank nur verschlüsselt, über `ISecretProtector` (ASP.NET Data Protection) |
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

### Vorwärmen nach dem Start

Nach dem Start rechnet `WarmUp` im Hintergrund vor, was sonst der erste Besuch einer Seite abwarten müsste. Die Bitcoin-Prognose beginnt allein, danach laufen zwei Aufträge zugleich, jeder mit eigenem Datenbankkontext. Das lastet den Rechner kurz stark aus; abschaltbar mit `WarmUp__Enabled=false`. nginx liefert Skripte und Daten gepackt aus (`gzip`); Dateien mit Prüfsumme im Namen behält der Browser.

### Tempo

Drei Regeln halten die Seiten schnell:

1. **Reihen und Fonds bleiben im Speicher** (`SeriesCache`, `FundReportCache`, zusammen etwa 60 MB), bis neue Werte gespeichert werden. Wer viele Reihen braucht, ruft zuerst `PreloadAsync` auf: eine Abfrage statt einer je Reihe. In diese Tabellen darf nur die App selbst schreiben; nach einer Wiederherstellung muss sie neu starten.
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
- Vorübersetzter Code (`PublishReadyToRun`): nur der allererste Aufruf von `/api/overview` war schneller (426 statt 573 ms), andere gleich oder langsamer. Nicht übernommen.
- Server-GC, `TieredPGO` oder `TieredCompilation` abschalten: 29,2, 26,4 und 26,8 s gegenüber 26,4 s.

Alle Antworten wurden vorher und nachher verglichen. Steuervorschau, Einzelaufstellung und Bestand sind gleich; die Bitcoin-Prognose unterscheidet sich nur so weit wie zwei Läufe des alten Stands, weil sie von der Uhrzeit abhängt. Beim PDF weichen einzelne Bytes ab, wie bei zwei Läufen des alten Stands.

### Automatischer Abruf der Börsen

Alle Konten mit hinterlegtem API-Key werden beim Start, beim Öffnen der Oberfläche und täglich um 03:30 UTC abgerufen, dazu alle 5 Minuten auf einen geänderten Kontostand geprüft; abschaltbar mit
`Exchanges__AutoRefresh__Enabled=false` (Umgebungsvariable; das frühere `Bitget__DailySync__Enabled=false` gilt weiter). Fehler eines Kontos stoppen
die anderen nicht und stehen ohne Zugangsdaten im Log. Der Container braucht ausgehenden Zugriff auf `api.bitget.com:443` und `api.bitvavo.com:443`
(Bitvavo auch ohne Konto dort: für den ungefähren Euro-Wert in der Anzeige), für Kurse außerdem auf `data-api.binance.vision:443`, `api.bybit.com:443`, `api.bybit.eu:443`, `www.okx.com:443`, `api.coingecko.com:443` und
`www.ecb.europa.eu:443`. Fehlt der Zugriff auf eine dieser Quellen, springen die anderen ein. Abgefragt werden nur Coin und Zeitpunkt, keine Mengen und keine Angaben zur Person. Adressen: `Prices__EcbUrl`, `Prices__BitgetUrl`,
`Prices__BitvavoUrl`, `Prices__BinanceUrl`, `Prices__BybitUrl`, `Prices__BybitEuUrl`, `Prices__OkxUrl`. Der Bitcoin-Bereich braucht zusätzlich `community-api.coinmetrics.io`, `api.alternative.me`,
`fred.stlouisfed.org`, mit Schlüssel `api.stlouisfed.org`, und `www.okx.com` (siehe [09-bitcoin.md](09-bitcoin.md)), der Markt-Bereich die Quellen in [11-markt.md](11-markt.md), darunter `bitview.space`.
Ohne diese Quellen läuft alles Übrige weiter. Die KI in der Prognose braucht `api.anthropic.com` oder `generativelanguage.googleapis.com`, Beiträge von X `api.x.com`, die Kanäle auf Telegram `t.me`. Zugangsdaten und Schlüsselring siehe oben; ohne den Schlüsselring müssen
die Keys neu eingetragen werden.

### Pre-Commit-Hook aktivieren

```bash
# gitleaks installieren: https://github.com/gitleaks/gitleaks#installing
git config core.hooksPath .githooks
```

Der Hook bricht den Commit ab, wenn gitleaks fehlt oder ein Geheimnis findet.

## Pull Requests

`.github/pull_request_template.md` enthält die Checkliste: Tests, Doku, CHANGELOG, Steuerregel betroffen ja/nein.
