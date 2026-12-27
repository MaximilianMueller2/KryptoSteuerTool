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

Nach dem Start lädt die App Marktdaten und rechnet die Prognosen aller Coins nacheinander im Hintergrund (`WarmUp`), damit die Seiten gleich da sind. Das lastet den Rechner etwa eine Minute lang teilweise aus; abschaltbar mit
`WarmUp__Enabled=false`. nginx liefert Skripte und Daten gepackt aus (`gzip`); Dateien mit Prüfsumme im Namen behält der Browser.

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
