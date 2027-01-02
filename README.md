<img src="src/frontend/public/benouly.svg" alt="" width="64">

# Benouly Financial Assistant

**Benouly FA – Total Financial Control**

Ein selbst gehosteter Finanzassistent für eine einzelne Person in Deutschland. Er führt alles
zusammen, was jemand an Geld und Werten hat, und beantwortet die Fragen dazu:

| Bereich | Frage |
|---|---|
| Konten | Was habe ich bei welcher Bank, Börse, bei welchem Broker und in welcher Wallet? |
| Steuer | Wie viel muss ich versteuern, und was trage ich wo ein? |
| Vermögen | Wie viel ist alles zusammen wert, und wie hat es sich entwickelt? |
| Finanzplan | Wohin geht mein Geld, was kann ich mir leisten, was bringt am meisten? |
| Markt | Was passiert bei Krypto, Aktien und Rohstoffen, und wohin könnte es laufen? |

Alles bleibt auf dem eigenen Rechner. Die App liest nur: Sie bewegt kein Geld und handelt nicht.

> **Haftungshinweis: Keine Steuer- und keine Anlageberatung.** Die App bereitet Zahlen und Belege auf. Sonderfälle
> (DeFi, Mining, Futures-Verluste u. a.) sollte eine Steuerberaterin prüfen, bevor du abgibst.

## Stand

Alle fünf Bereiche sind umgesetzt. Das direkte Senden an ELSTER ist gebaut, aber gesperrt, bis die App als Steuersoftware zugelassen ist. Offen ist vor allem eine Anmeldung an der App.
Viele Anbindungen sind bisher nur mit nachgestellten Antworten geprüft, nicht mit echten Zugängen. Projektziel, Stand und Lücken im Einzelnen: `CLAUDE.md`, Abschnitte 1, 10 und 11; **Bedienung Schritt für Schritt: `docs/01-anleitung.md`**.

## Voraussetzungen

| Werkzeug | Version |
|---|---|
| .NET SDK | 10 (LTS) |
| Node.js | `^22.22.3`, `^24.15` oder `^26` (siehe `src/frontend/.nvmrc`) |
| Docker + Compose | aktuell; Testcontainers braucht einen laufenden Docker-Daemon |

## Schnellstart (alles in Docker)

```bash
cp .env.example .env        # optional, es gibt lokale Defaults
docker compose up --build
```

| Dienst | Adresse |
|---|---|
| Oberfläche | http://localhost:4200 |
| API | http://localhost:5080/api/health |
| OpenAPI-Spezifikation | http://localhost:5080/openapi/v1.json |
| PostgreSQL | `127.0.0.1:5432` |
| pgAdmin (optional) | http://localhost:5050, Start mit `docker compose --profile tools up` |

Der Rückweg von der Bank nutzt zusätzlich `https://localhost` (Port 443). Alle Ports sind nur an `127.0.0.1` gebunden.

## Entwicklung ohne Docker für API und Frontend

Einmalig: `cd src/frontend && npm install`. Danach in drei Schritten:

```bash
docker compose up -d postgres                 # 1. nur die Datenbank (Docker)
dotnet run --project src/backend/Api          # 2. API auf http://localhost:5080 (Swagger: /swagger)
cd src/frontend && npm run KryptoSteuer       # 3. Frontend auf http://localhost:4200, öffnet den Browser
```

- Die API legt im Development-Modus die Tabellen beim Start selbst an (`Database:MigrateOnStartup` in `appsettings.Development.json`).
  Läuft PostgreSQL nicht, bricht sie mit „Datenbank auf localhost:5432 nicht erreichbar“ ab: dann Schritt 1 ausführen (Docker Desktop muss laufen).
- Visual Studio und Rider nutzen dasselbe Profil (`src/backend/Api/Properties/launchSettings.json`, Port 5080).
- Das Frontend leitet `/api` über `proxy.conf.json` an `http://localhost:5080` weiter. `npm start` macht dasselbe ohne Browser.
- Die API läuft entweder lokal oder in Docker (`docker compose up`), nicht beides gleichzeitig: beide nutzen Port 5080.

## Tests

```bash
dotnet test src/backend/KryptoSteuer.sln      # Integrationstests starten PostgreSQL per Testcontainers
cd src/frontend && npm test                   # Vitest über den Angular-Builder
```

## API-Client generieren

Die API veröffentlicht ihre OpenAPI-Spezifikation unter `/openapi/v1.json`. Der Client entsteht daraus:

```bash
cd src/frontend
npm install --save-dev @hey-api/openapi-ts
# API läuft auf :5080
npm run generate:api
```

Bis dahin nutzt die Oberfläche handgeschriebene Dienste unter `src/app/core/api`.

## Aufbau

Siehe [docs/02-architektur.md](docs/02-architektur.md) und
[ADR 0001](docs/adr/0001-modularer-monolith.md). Regeln für den Coding-Agenten stehen in
[CLAUDE.md](CLAUDE.md).
