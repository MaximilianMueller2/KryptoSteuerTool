# CLAUDE.md – Regeln für den Coding-Agenten

## Projektziel

Selbst gehostete Alternative zu CoinTracking für eine einzelne Person in Deutschland.
Sie importiert alle Transaktionen (Bitget per API und CSV, Trade Republic per CSV, weitere
Broker per CSV), berechnet Gewinne, Haltefristen und Einkünfte nach deutschem Steuerrecht und
erzeugt am Jahresende einen vollständig dokumentierten Steuerreport. Fokus: Krypto; Aktien und
ETFs folgen später. Die App ersetzt keine Steuerberatung.

## Arbeitsweise pro Aufgabe

1. Zuerst `CLAUDE.md` und `docs/` lesen.
2. Tests zuerst schreiben, dann implementieren.
3. `docs/` und `CHANGELOG.md` aktualisieren.
4. Pull Request öffnen und, sobald alle Checks grün sind, ohne Rückfrage selbst mergen (ausdrücklicher Wunsch des Nutzers).

## Tech-Stack

- Backend: .NET 10 (aktuelle LTS), ASP.NET Core Web API, EF Core, PostgreSQL
- Frontend: Angular 22 (Standalone Components, Signals, Angular Material, i18n Deutsch)
- Betrieb: Docker Compose
- Steuerlogik: eigenes Projekt `TaxEngine`, hängt nur von `Domain` ab, keine Datenbank, reine Funktionen

## Coding-Regeln

- Tests zuerst.
- `decimal` statt `double` für Geld und Mengen. Rundung erst in der Ausgabe (Report).
- Alle Zeitstempel in UTC speichern. Steuerliche Tagesgrenzen werden in `Europe/Berlin` berechnet.
- Rohdaten werden nie verändert oder gelöscht; Korrekturen sind eigene Overrides mit Audit-Log.
- Fehlende Daten (Kurs, Kostenbasis) werden nie stillschweigend als 0 angenommen, sondern landen in der Review-Queue.
- Abhängigkeitsrichtung: `Domain` ← `Application` ← `Infrastructure`/`Importers`/`Api`; `TaxEngine` ← nur `Domain`.
- Keine Geheimnisse (API-Keys, Passwörter) in Code, Commits, Issues oder Logs. Lokal: .NET User Secrets; in der Datenbank nur verschlüsselt über `ISecretProtector`.

## Steuerregeln

- § 23 EStG: Veräußerung steuerfrei, wenn zwischen Anschaffung und Veräußerung mehr als ein Jahr liegt. Fristbeginn = Vertragsabschluss.
- Tausch Krypto->Krypto, Krypto->Stablecoin, Bezahlen mit Krypto, Wrapping = Veräußerung + Neuanschaffung.
- Transfers zwischen eigenen Konten sind steuerneutral, Anschaffungsdaten wandern mit.
- Verbrauchsfolge FIFO je Konto (Wallet/Börse) als Standard, Methode stetig.
- Freigrenze § 23: Jahresgewinn < 1.000 EUR steuerfrei, sonst alles steuerpflichtig.
- § 22 Nr. 3 (Staking, Lending, Airdrops mit Gegenleistung): Marktwert bei Zufluss, Freigrenze < 256 EUR; Zufluss = Anschaffung.
- Reform-Entwurf (nicht beschlossen, Stand 08.09.2026): für Tauschkryptowerte, angeschafft oder zugeflossen nach 31.12.2026, keine Haltefrist mehr, 25 % Abgeltungsteuer + Soli, Sparer-Pauschbetrag; Altbestand bis 31.12.2026 bleibt im alten Recht. Muss als abschaltbarer Regelsatz umgesetzt werden, Standard AUS bis zur Verkündung im BGBl.

## Stand der Umsetzung

- P1 (Projektgerüst) ist umgesetzt; siehe `docs/02-architektur.md`.
- P2 (Datenmodell) ist als Code und Doku umgesetzt; siehe `docs/03-datenmodell.md`. Die EF-Migration `Initial` liegt unter `src/backend/Infrastructure/Persistence/Migrations`.
- P3 (Qualität, CI, Sicherheit) ist umgesetzt; siehe `docs/07-betrieb.md`. Backend und Frontend laufen in der CI.
- P4 (Import-Framework) ist umgesetzt; siehe `docs/04-importe.md`.
- P5 (Bitget-API) ist umgesetzt; siehe `docs/04-importe.md`. Die Bitget-Doku war nicht erreichbar, Endpunkte stammen aus dem npm-Paket `bitget-api` 3.2.6; Annahmen sind dort aufgeführt. Testdaten sind synthetisch; der Sync hat eine Oberfläche (Seite „Konten“).
- P6 (Bitget-CSV) ist für den Futures-Export umgesetzt und mit einer echten Datei geprüft (5.009 Zeilen); siehe `docs/04-importe.md`. Der Sammelexport (ZIP) ist mit einer echten Datei geprüft: Spot und USDT-M-Futures werden importiert (80 und 5.273 Zeilen), leere Dateien und Übersichten übersprungen. Earn-, Margin-, Onchain- und Unified-Exporte mit Zeilen werden nur gemeldet, weil Beispielzeilen fehlen.
- Bitvavo-CSV (`bitvavo-csv`) und Bitvavo-API (`bitvavo-api`) sind umgesetzt, aber nur mit synthetischen Daten geprüft; siehe `docs/04-importe.md`.
- Bybit-API (`bybit-api`, `Importers/Bybit`) ist umgesetzt, aber nur mit synthetischen Daten geprüft (offizielle Doku gelesen, API aus der Sandbox gesperrt); siehe `docs/04-importe.md`. Offen: ob bybit.eu selbst erzeugte Keys zulässt, Import von Bybit-Dateien.
- Anbieter-Suche beim Anlegen eines Kontos (`provider-list.ts`, `account-catalog.ts`, `provider-search`, `provider-guide`, `provider-logo`) ist umgesetzt; siehe `docs/04-importe.md`. Wege zu Kennung und Export sind recherchiert, nicht in echten Konten geprüft; Länder und Wege jährlich prüfen.
- Angebundene Börsen (`IExchangeConnector`, `ExchangeHub`): automatischer Abruf beim Start, beim Öffnen und täglich, Live-Kontostände (`/api/connections`). Trade Republic hat keine offizielle Schnittstelle und wird bewusst nicht angebunden.
- Scalable Capital: Vorlage und CSV-Import (`scalable-csv`) sind umgesetzt, der Aufbau der Datei ist nicht mit einer echten Datei geprüft. Offen: automatischer Abruf über das offizielle Programm `sc` (Feldnamen der Ausgabe fehlen, Anmeldung alle 7 Tage).
- P7 (Trade Republic CSV) ist umgesetzt und mit einer echten Datei geprüft (753 Zeilen); siehe `docs/04-importe.md`. Wertpapiere und Kapitalmaßnahmen werden gespeichert bzw. zur Prüfung vorgemerkt, die Auswertung folgt in P20. Das PDF-Fallback fehlt mangels Beispiel-PDFs.
- Steuer-Engine (P12 bis P19, Kern) ist als reine Logik umgesetzt und über 22 Golden-Test-Szenarien, Property-Tests und Randfälle abgesichert (Abdeckung 99 %); siehe `docs/05-steuerregeln.md`. Wertpapiere (P20) werden von der Krypto-Engine ignoriert. Kurse (P21) ermittelt `PriceFiller` selbst: EZB für USD-Stablecoins, Kurshistorie von Bitvavo, Bitget, Binance, Bybit und OKX, sonst abgeleitet aus einem Tausch; Handkurse gehen vor. Mit den echten Schnittstellen geprüft. Anfangsbestände vor dem Export (`OpeningBalances`, bisher nur Bitget-Spot-CSV) setzt die App bei USD-Stablecoins selbst an, sonst fragt sie.
- P12–P19 (Steuer-Engine) sind umgesetzt; siehe `docs/05-steuerregeln.md`. Berechnungslauf, Einzelaufstellung und EZB-Kurse sind über die API erreichbar (`/api/tax`, `/api/prices`); die Oberfläche (Angular) führt auf der Startseite je Jahr durch drei Schritte (Konten, „Krypto prüfen“, Steuererklärung). „Krypto prüfen“ ist ein Material-Stepper mit vier Schritten (Jahr und Daten, Prüfen, Zusatzangaben, Ergebnis) und speichert einen „Krypto-Report“ (`/api/tax/filings`; das Wort „Steuermeldung“ wird nicht mehr verwendet). Fehlende Kurse ermittelt der Schritt Prüfen selbst (`/api/prices/fill`) oder fragt sie an der Buchung ab. Die Seite „Konten“ hat Upload, Bitget-Abruf und Bestand; der Abruf wurde nie gegen die echte Bitget-API ausgeführt. Die Review-Queue (`/api/review`) kennt vier Entscheidungen: Transfer auf ein eigenes Konto, Prüfbuchung bestätigen, Kauf eines Bestands ohne Kaufbeleg (vor dem Export oder später aufgetaucht) und Angabe zu Coins, die keine Quelle erklärt (0 € nur auf ausdrückliche Wahl).
- P25 (Steuerreport als PDF, Excel und CSV) ist umgesetzt; siehe `docs/06-berichte.md`. Je Börse gibt es einen Kontonachweis; das ZIP ist ein Unterlagenpaket fürs Finanzamt (Anschreiben, Gesamtreport mit Kontenverzeichnis, Transfers, Bestandsentwicklung, Kursnachweis und Verfahrensdokumentation, Kontonachweise, Tabellen, Datenbestand je Konto, Originaldateien, SHA-256-Prüfsummen). Kauf- und Verkaufsgebühren und die Anschaffungs-ID stehen je Verkauf in der Einzelaufstellung; Konten haben eine Kennung (Kunden-ID, Wallet-Adresse). Der Verlustvortrag § 23 wird aus den Vorjahren der Daten berechnet und im Schritt Zusatzangaben vorbelegt (`/api/tax/loss-carry`); Nicht-Krypto-Buchungen stehen getrennt in Vorschau und Report und blockieren den Krypto-Report nicht; die Bitget-UID wird als Kontokennung übernommen. Konten lassen sich auf der Seite „Konten“ vorab mit allen Angaben anlegen und bearbeiten (Vorlagen je Anbieter, Vollständigkeitsanzeige). Je Konto gibt es einen Datenbestand („lückenlos bis“, „zuletzt aktualisiert“, Lücken bei mehr als 90 Tagen ohne Bitget-Sync, fortlaufende CSV, `/api/ledger`) und einen Sammel-Upload für mehrere Dateien, ZIP oder Ordner mit automatischer Zuordnung zum Broker (`/api/imports/batch`); siehe `docs/04-importe.md`. Offen: Wertpapiere (P20), eigenständige Verfahrensdokumentation der Software (P27; die Berechnungsdokumentation steht im Report).
- Steuererklärung ist umgesetzt; siehe `docs/08-steuererklaerung.md`: Steuerprofile (Personen, Unternehmen nur Stammdaten) als Karten, Konten je Profil, Einkommensteuererklärung mit Schätzung (Einzelveranlagung), ELSTER-Zeilen (nur 2025 mit dem amtlichen Vordruck abgeglichen), Ausfüllhilfe als PDF (deckt P26 ab). Jährlich neu abgleichen: `ElsterForms` (Zeilen) und `IncomeTaxRules` (Tarif). Offen: direktes Senden (ERiC, Hersteller-ID nötig), Zusammenveranlagung, Erklärung für Unternehmen.
- Frontend-Aufbau: `core/` und `pages/`, jede Komponente standalone mit eigenem Ordner (`.ts`, `.html`, `.scss`), keine Inline-Vorlagen, keine NgModules; siehe `docs/02-architektur.md`.
- Navigation: `core/navigation/areas.ts` legt drei Bereiche fest (Steuer, Vermögen, Markt) mit ihren Seiten; Fachbegriffe der Indikatoren sind englisch, Erklärungen deutsch.
- Bitcoin-Indikatoren (`/markt/indikatoren`, `Application/Bitcoin`, `/api/bitcoin`) ist umgesetzt und mit echten Daten geprüft; siehe `docs/09-bitcoin.md`. Reine Anzeige, geht nie in die Steuer ein. Diagramme zeichnet `core/charts/time-chart` selbst (SVG, keine Bibliothek), samt Filter, Zoom und Zeitspanne (`span.ts`, `span-picker`, `chart-navigator`).
- Cockpit (`/cockpit`, `Application/Wealth`, `/api/wealth`) ist umgesetzt; siehe `docs/10-cockpit.md`. Reine Anzeige, geht nie in die Steuer ein. Bestand (`StockBook`) und Verlauf (`WealthHistoryBuilder`, `DailyCoinPrices`) kommen aus den Buchungen, nicht aus den Lots der Steuer. Offen: automatische Kurse für Wertpapiere (keine freie amtliche Quelle).
- Markt-Bereich (`/markt`, `Application/Market`, `/api/market`) ist umgesetzt und mit echten Daten geprüft; siehe `docs/11-markt.md`. Reine Anzeige, geht nie in die Steuer ein.
- Laufende Kurse: `core/live` (`poll`, `LivePricesApi`, `live-badge`), `/api/prices/live` und `/api/bitcoin/price`; Fonds auf einen Coin folgen dessen Kurs (`CoinProducts`), Kurslisten von sechs Quellen (`LiveFeeds`), sonst CoinGecko (`CoinGeckoPrices`); Bybit dabei nur mit nachgestellten Antworten geprüft (aus der Sandbox gesperrt).
- „Zyklen übereinander“ für Indikatoren: `core/charts/cycles.ts` und `cycle-overlay`, eingebunden über `overlay` an `ks-chart-card`. Wale und Kleinanleger: `HolderClasses`, Quelle Bitview.
- Prognose (`/markt/prognose`, `ForecastService`, `PriceOutlook`, `CycleModel`, `/api/bitcoin/forecast`) ist umgesetzt und mit echten Kursen geprüft; siehe `docs/12-prognose.md`. Spannen bis vier Jahre aus drei Rechnungen (mit, ohne und je zur Hälfte Vierjahreszyklus), Hoch und Tief des Zyklus und Elliott-Wellen, jeweils mit Rückrechnung. Kennzahlen des Markts verschieben die Spannen nicht, sie stehen getrennt daneben.
- Kaufzonen für DCA (`DcaPlan`, `dca-plan`, tiefe Kurse in `OutlookResult.Dips`) sind umgesetzt und mit echten Kursen zurückgerechnet; siehe `docs/12-prognose.md`. Tiefe Kurse stammen immer aus der Rechnung ohne Zyklus, weil sie früher besser trafen.
- Chartanalyse (`Application/Charting`, `/api/charts`, `pages/market/chart-analysis` in Indikatoren, `chart-outlook` in Prognose) ist umgesetzt und mit echten Kerzen geprüft; siehe `docs/14-chartanalyse.md`. Der Überblick (`chart-theories.ts`, `theory-list`) fasst die Funde zu höchstens vier Theorien zusammen, alles Weitere steht in `chart-details`. Nach jeder Änderung an den Regeln `tools/ChartStudy` neu laufen lassen (schreibt `study.json`) und die Tabellen der Doku anpassen.
- KI in der Prognose (`ai-forecast`, `Application/Ai`, `Api/Ai/ClaudeAnalyst` und `GeminiAnalyst`, `/api/ai`) ist umgesetzt; siehe `docs/13-ki-analyse.md`. Eigener Schlüssel je Anbieter, nur auf Knopfdruck, nur öffentliche Daten; die KI korrigiert die Spannen der App, die Bilanz vergleicht beide. Nie mit einem echten Schlüssel ausgeführt; Kosten für Claude geschätzt, für Gemini bewusst nicht genannt. Preise und Modellname jährlich prüfen.
- Beiträge von Telegram (`TelegramSource`, öffentliche Vorschau ohne Schlüssel) sind umgesetzt und mit den echten Kanälen geprüft; siehe `docs/11-markt.md`. Sie gehen nie an die KI, weil Telegram das untersagt. Aufbau der Seite kann sich ändern.
- Beiträge von X (`Application/Social`, `Api/Social/XSource`, `social-feed`, `/api/social`) sind umgesetzt; siehe `docs/11-markt.md`. Offizielle Schnittstelle mit eigenem Bearer Token, kostet je Beitrag (`PostUsd` jährlich prüfen). Nie gegen X selbst ausgeführt; die vorgeschlagenen Namen sind nicht geprüft.
- Bedienung: `docs/01-anleitung.md`; Betrieb, Backup und Restore: `docs/07-betrieb.md` und `scripts/`.
- Geprüft (27.12.2026): Kurse aus sechs Börsenlisten und CoinGecko mit echten Quellen (außer Bybit) und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 438, Integration 161), Frontend 241 Tests und Lint.
- Geprüft (27.12.2026): Telegram-Kanäle und Betrag am Mauszeiger mit allen Backend-Suites (Domain 33, TaxEngine 144, Importer 438, Integration 156), Frontend 241 Tests, Lint und Build; Oberfläche im Browser mit echten Kanälen und Kursen (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): Kaufzonen für DCA und Zwischenstufen der Prognose mit allen Backend-Suites (Domain 33, TaxEngine 144, Importer 438, Integration 145), Frontend 238 Tests, Lint und Build; Oberfläche im Browser mit echten Kursen (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): Verlauf im Cockpit mit allen Backend-Suites (Domain 33, TaxEngine 144, Importer 430, Integration 145), Frontend 234 Tests, Lint und Build; Oberfläche im Browser mit echten Kursen und erfundenen Buchungen (Desktop dunkel, Handy hell), dazu lokal mit dem echten Bitget-Export.
- Geprüft (26.12.2026): Überblick der Chartanalyse mit Frontend 231 Tests, Lint und Build; Oberfläche im Browser gegen die echte API mit echten Kerzen (Desktop und Handy, hell und dunkel).
- Geprüft (26.12.2026): KI in der Prognose (Claude, Gemini) und Beiträge von X mit nachgestellten Antworten und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 418, Integration 140), Frontend 220 Tests, Lint und Build; Oberfläche im Browser mit echten Kursen und erfundenen Antworten (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): Chartanalyse mit echten Kerzen und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 412, Integration 123), Frontend 212 Tests, Lint und Build; Oberfläche im Browser gegen die echte API (Desktop dunkel und hell, Handy hell).
- Geprüft (26.12.2026): Bybit-Abruf mit nachgestellten Antworten und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 378, Integration 121), Frontend 195 Tests, Lint und Build; Oberfläche im Browser gegen die echte API der App. Nie gegen Bybit selbst.
- Geprüft (26.12.2026): Anbieter-Suche und Anleitungen mit allen Backend-Suites (Domain 33, TaxEngine 144, Importer 345, Integration 120), Frontend 195 Tests, Lint und Build; Oberfläche im Browser gegen die echte API (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): Navigation, Marktlage mit Skalen, Prognose mit Zyklus und englische Indikatornamen mit echten Kursen und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 344, Integration 120), Frontend 181 Tests, Lint und Build; Oberfläche im Browser (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): laufende Kurse, Spirale, Zyklenvergleich, Wale mit echten Quellen und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 331, Integration 117), Frontend 173 Tests, Lint und Build; Oberfläche im Browser (Desktop dunkel, Handy hell). Fonds auf einen Coin nur in Tests, nicht mit echtem Depot.
- Geprüft (26.12.2026): KI-Analyse mit nachgestelltem Dienst über das echte SDK und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 313, Integration 114), Frontend 164 Tests, Lint und Build; Oberfläche im Browser mit echten Marktdaten und erfundener Antwort (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): Prognose mit echten Kursen und allen Backend-Suites (Domain 33, TaxEngine 144, Importer 298, Integration 109), Frontend 159 Tests, Lint und Build; Oberfläche im Browser (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): Markt-Bereich gegen die echten Quellen (FRED, Coin Metrics, iShares, CoinGecko) mit allen Backend-Suites (Domain 33, TaxEngine 144, Importer 281, Integration 108), Frontend 150 Tests, Lint und Build; Oberfläche im Browser (Desktop dunkel, Handy hell). GDELT antwortete nur einmal, sonst mit Sperre; Schlagzeilen im Browser nicht gesehen.
- Geprüft (26.12.2026): Filter, Zoom und Zeitspanne der Schaubilder mit Frontend 138 Tests, Lint und Build; im Browser mit echten Kursen (Desktop dunkel, Handy hell).
- Geprüft (26.12.2026): Coins ohne Kaufbeleg mit allen Backend-Suites (Domain 33, TaxEngine 144, Importer 259, Integration 106), Frontend 129 Tests, Lint und Build; Schritt „Prüfen“ im Browser gegen die echte API mit echten Kursen und erfundenen Buchungen.
- Geprüft (26.12.2026): Cockpit mit allen Backend-Suites (Domain 33, TaxEngine 138, Importer 255, Integration 105), Frontend 128 Tests, Lint und Build; Oberfläche im Browser mit echten Kursen und erfundenen Einträgen. Kontostände angebundener Börsen dabei nur in Tests mit Ersatzantworten.
- Geprüft (26.12.2026): Bitcoin-Bereich und automatische Kurse gegen die echten Quellen (Coin Metrics, Binance, alternative.me, FRED, OKX, Bitget, Bitvavo, EZB) mit allen Backend-Suites (Domain 33, TaxEngine 138, Importer 247, Integration 102), Frontend 119 Tests, Lint und Build; Oberfläche im Browser hell, dunkel und Handy.
- Geprüft (26.12.2026): schnellere Berechnung, automatische Kurse, Anfangsbestände und Frontend-Umbau mit allen Backend-Suites (Domain 33, TaxEngine 138, Importer 235, Integration 97), Frontend 101 Tests, Lint und Build; echter Bitget-Export im Browser gegen die echte API, Kurse dabei von einem nachgestellten Kursserver.
- Geprüft (26.12.2026): automatischer Abruf, Kontostände, Bitvavo-API und Scalable-CSV mit allen Backend-Suites (Domain 33, TaxEngine 130, Importer 234, Integration 89), Frontend 99 Tests, Lint und Build; Oberfläche im Browser gegen die echte API, Kontostände dabei mit nachgestellten Antworten (Börsen in der Sandbox gesperrt).
- Geprüft (26.12.2026): überarbeitete Oberfläche mit allen Backend-Suites (Domain 33, TaxEngine 130, Importer 205, Integration 85), Frontend 94 Tests, Lint und Build; Ablauf Hochladen, Kurs eintragen, Punkte klären, zurück zur Steuererklärung im Browser gegen die echte API (hell, dunkel, Handy). Der automatische EZB-Abruf wurde im Browser nur im Fehlerfall geprüft (Host in der Sandbox gesperrt).
- Geprüft (26.12.2026): Steuererklärung mit allen Backend-Suites (Domain 33, TaxEngine 130, Importer 205, Integration 84), Frontend 76 Tests, Lint und Build; Ablauf im Browser gegen die echte API mit erfundenen Daten (Desktop und Handy, dunkel).
- Geprüft (26.12.2026): Bitget-Sammelexport und neue Upload-Ansicht mit allen Backend-Suites (Importer 184, Integration 78), Frontend 52 Tests, Lint und Build; echter Export im Browser gegen die echte API.
- Geprüft (25.12.2026): Datenbestand und Sammel-Upload mit allen Backend-Suites (Integration 76), Frontend 51 Tests, Lint und Build; im Browser gegen die echte API (Desktop und Handy, dunkel).
- Geprüft (20.10.2026): `dotnet build` ohne Warnungen, `dotnet test` (Domain, Importer und Integrationstests inkl. Testcontainers) grün, Frontend Lint/Test/Build grün, API gegen PostgreSQL gestartet (Migration, `/api/health`). Backend-Image gebaut und gestartet (Migration, Health, PDF-Erzeugung, Schlüsselring als unprivilegierter Benutzer; Build nur mit zusätzlichem Proxy-Zertifikat der Sandbox). Nicht geprüft: das Frontend-Image (Docker Hub in der Entwicklungsumgebung gedrosselt); vor dem Merge einmal `docker compose up --build` lokal ausführen. Backup- und Restore-Skript wurden gegen PostgreSQL getestet.
