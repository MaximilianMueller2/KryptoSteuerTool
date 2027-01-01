# 26 – Konzept: alle Konten an einem Ort, ohne ständiges Hochladen

**Stand 29.12.2026. Umgesetzt: Etappen A bis F.** Das Konzept vergleicht die Vorgabe „Zentrale Finanzdaten-Aggregation“ mit dem, was die App schon kann, und legt fest, was übernommen wird, was nicht und in welcher Reihenfolge.

Ziel: Unter „Vermögen“ steht jederzeit, wie viel da ist und **wo** es liegt, ohne nach jedem Kauf eine Datei hochzuladen.

## 1. Das Wichtigste in Kürze

1. **Das Grundgerüst steht.** Anbindungen mit gemeinsamer Schnittstelle, automatischer Abruf, Dublettenprüfung, verschlüsselte Schlüssel, unveränderte Rohdaten und eigene Datenbank gibt es. Bitget, Bybit und Bitvavo laufen automatisch.
2. **Die größte Lücke sind Wertpapiere:** Bestände kommen nur aus Exporten, und ihr Kurs ist der des letzten Kaufs.
3. **Scalable Capital lässt sich schließen** (umgesetzt mit Etappe B). Das offizielle Programm des Brokers liefert Bestand, Guthaben, Buchungen und Kurse, einmal pro Woche ist eine Anmeldung nötig. Seine Kurse gelten für jede ISIN, also auch für Papiere bei Trade Republic.
4. **Trade Republic lässt sich nur teilweise schließen.** Die offizielle Schnittstelle nennt Guthaben, Betrag und Tag, aber kein Depot. Mit erkannten Sparplänen und laufenden Kursen kommt die App nah heran; genau wird es erst mit dem nächsten Export.
5. **Bankkonten sind fast geschenkt.** Der Zugang über Enable Banking war gebaut, aber fest auf Trade Republic verdrahtet; seit Etappe C geht jede Bank, die der Dienst anbietet.
6. **Kein Dienst für viele Nutzer.** Das brächte Zulassungspflichten und neue Datenlizenzen, aber keinen Nutzen für die eine Person, für die diese App da ist.

## 2. Was die App schon kann

| Vorgabe | Stand | Was fehlt |
|---|---|---|
| Kryptobörsen | **ja**: Bitget, Bybit, Bitvavo, Kraken, Coinbase mit Buchungen und Kontostand; offene Futures bei Bitget, Bybit und Kraken Futures | weitere Börsen |
| Broker | **teilweise**: Buchungen per Datei; Depot und Kurse von selbst bei Scalable (Etappe B), Guthaben bei Trade Republic (Etappe C) | Depot von Trade Republic, dafür gibt es keinen erlaubten Weg |
| Bankkonten | **ja**: Stand und Umsätze nach Anmeldung bei der Bank (Etappe C) | – |
| Wallets | **ja**: Bitcoin, Ethereum und Solana aus der Blockchain (Etappe F) | andere Netze |
| Immobilien, Gold, Kredite | **von Hand**: Betrag, Gold auch nach Gewicht, Kredit mit Rate | – |
| Eine Schnittstelle je Anbieter | **ja**: `IExchangeConnector` für Abrufe, `IImporter` für Dateien | kennt nur Mengen je Kürzel, keine Wertpapiere (Abschnitt 5) |
| Automatischer Abruf | **ja**: beim Start, beim Öffnen, täglich, bei geändertem Kontostand | Protokoll der Abrufe, gleiche Regeln für Wiederholungen |
| Dubletten, Korrekturen | **ja**: externe Nummer, Inhalts-Hash, Zwillinge aus Datei und API; Rohdaten bleiben unverändert | Stornos je Anbieter prüfen |
| Erst lokaler Stand, dann neuer | **ja** bei Seiten und Kursen | Kontostände liegen nur im Arbeitsspeicher und sind nach einem Neustart weg |
| Aktualität sichtbar | **ja** je Konto („lückenlos bis“, Hinweis ab 30 Tagen) | unter „Vermögen“ nicht je Ort |
| Gesamtvermögen, Klassen, Verlauf | **ja** | Ansicht nach Ort |
| Gewinn | **ja**: Wert, Eingezahlt, Gewinn je Zeitraum, Rendite in Prozent (Etappe D) | realisiert und offen getrennt |
| Einnahmen, Ausgaben | **ja** (Etappe D), ohne verbundene Bank nur Kartenzahlungen bei Trade Republic | Kategorien wie Miete oder Lebensmittel |
| Dividenden, Zinsen | **ja**, je Monat (Etappe D) | erwartete Zahlungen |
| Interne Überweisungen | **ja** bei Coins und zwischen Bank und Broker (Etappe D) | – |
| Sicherheit | Schlüssel verschlüsselt, nur Leserechte, nur auf diesem Rechner erreichbar | keine Anmeldung; nötig, sobald die App von außen erreichbar sein soll |

**Nicht in der Vorgabe erwähnt, aber da:** Steuer-Engine mit Haltefristen, Krypto-Report für das Finanzamt, Ausfüllhilfe zur Steuererklärung samt Lohnbelegen, Marktlage, Indikatoren mit Zeugnis, Prognosen mit Rückrechnung, Chartanalyse, Black-Swan-Barometer, Coin-Check, Aktien-Check, Börsen-Finder und der Blick durch das Depot.
Der eigentliche Gewinn der Anbindung liegt in der Verbindung: Je vollständiger der Bestand, desto mehr sagen diese Teile über das **eigene** Vermögen statt über den Markt allgemein.

## 3. Wege zu den Anbietern

Geprüft am 29.12.2026. „Gelesen“ heißt: Doku oder Quelltext des Anbieters selbst. „Suche“ heißt: nur Auszüge aus Suchergebnissen.

| Anbieter | Weg | Was ankommt | Haken | Beleg |
|---|---|---|---|---|
| Scalable Capital | offizielles Programm [`sc`](https://github.com/ScalableCapital/scalable-cli) (Version 1.5.1) | Bestand mit Stückzahl und Kaufkurs, Guthaben, Buchungen, Kurse für bis zu 100 ISIN je Abfrage | Anmeldung spätestens alle 7 Tage, nach 24 Stunden ohne Abruf früher; Ausgabe kann sich ändern | gelesen |
| Trade Republic | gesetzliche Kontoschnittstelle ([Leitfaden 2.5, Dezember 2026](https://assets.traderepublic.com/assets/files/TPP_API_Guide_v2.pdf)) über Enable Banking | Konten, Guthaben, Umsätze; über Enable Banking davon [nur Betrag, Währung und Tag](https://enablebanking.com/docs/markets/de/) | **kein Depot**, Freigabe höchstens 90 Tage | gelesen |
| Girokonto und andere Konten bei Banken | Enable Banking, für [eigene Konten privat ohne Vertrag](https://enablebanking.com/docs/api/linked-accounts/) | Guthaben, Umsätze | genannt sind Deutsche Bank, Commerzbank, Postbank, HypoVereinsbank, DKB, ING, Volksbanken, Sparkassen, Trade Republic; andere dort nachsehen. Kreditkarten der Sparkassen fehlen. Tagesgeld ist nicht zugesichert | gelesen |
| comdirect | [eigene Schnittstelle für Kunden](https://www.comdirect.de/cms/kontakt-zugaenge-api.html) | Depotübersicht, Salden, Umsätze | je Sitzung eine TAN | Suche |
| ING, Depot | [FinTS](https://www.ing.de/hilfe/log-in/fints/), Direkt-Depot genannt | vermutlich Depotbestand | die App bräuchte die Zugangsdaten zum Online-Banking | Suche |
| Kraken | [API-Schlüssel mit Leserecht](https://docs.kraken.com/exchange/guides/rest/api-keys.md) | Kontostand, alle Buchungen; Kraken Futures mit eigenem Key | – | Doku |
| Coinbase | [Schlüssel mit Leserecht](https://docs.cdp.coinbase.com/coinbase-app/oauth2-integration/available-apis) | Kontostand, Buchungen | Anlegen des Schlüssels prüfen | Doku |
| Binance | – | – | laut [Berichten](https://cryptonews.com/de/news/binance-mica-lizenz-rueckzug-ewr/) vom Sommer 2026 ohne EU-Zulassung; nur alte Daten per Datei | Suche |
| Bitcoin-Wallet | öffentliche Adresse, [mempool.space](https://mempool.space/docs/api/rest) | Stand, Bewegungen | begrenzte Zahl an Abfragen; der Dienst sieht die Adresse | Suche |
| Ethereum und verwandte Netze | öffentliche Adresse, Etherscan mit eigenem [kostenlosem Schlüssel](https://docs.etherscan.io/resources/rate-limits) | Stand, Bewegungen | seit 2026 weniger Netze kostenlos | Suche |

**Kein Gesetz wird das Depot öffnen.** Die EU-Kommission will den Entwurf FiDA, der auch Depots umfasst hätte, laut Arbeitsprogramm vom 04.11.2026 [zurückziehen](https://andreslehtmets.com/blog/fida-withdrawn-commission-work-programme-2027/). Ein Recht auf maschinellen Zugriff gibt es damit weiter nur für Zahlungskonten.

### Bewusst nicht

- **Trade Republic mit Telefonnummer und PIN:** Die Kundenvereinbarung untersagt es und droht mit Kündigung.
- **Zugangsdaten zum Online-Banking speichern (FinTS):** Die App fragt nie nach einem Bankpasswort. Das bleibt so, solange es für kein eigenes Depot der einzige Weg ist.
- **Sammeldienste für Unternehmen (finAPI, wealthAPI):** Vertrag und Kosten, und auch dort muss man Trade Republic und Scalable bei jeder Aktualisierung bestätigen. Enable Banking ist nur ein Weg unter mehreren: Fällt er weg, bleiben Buchungen und Verlauf in der eigenen Datenbank.
- **Dienst für viele Nutzer:** Wer fremde Konten abruft, braucht eine Registrierung bei der BaFin. Der kostenlose Zugang von Enable Banking gilt nur für eigene Konten, und mehrere Marktdaten der App sind nur für private Nutzung frei. Mandanten einzubauen, die niemand nutzt, macht jede Abfrage und jeden Test teurer. Die Punkte aus Abschnitt 5 verbauen den Weg nicht.

## 4. So sieht es am Ende aus

```
 Vermögen                                             gesamt  ●  Stand: vor 8 Sekunden
 ┌─ Wo liegt mein Geld? ──────────────────────────────────────────────────────────┐
 │ Scalable        ████████████  34 %   Depot und Guthaben   ● heute 14:10        │
 │ Trade Republic  █████████     26 %   Guthaben live, Depot vom 25.12.           │
 │                                      ◐ 2 Bewegungen seither, 1 Sparplan erkannt│
 │ Bitget          ███████       21 %   ● live                                    │
 │ Sparkasse       ████          12 %   ● heute 12:00                             │
 │ Bybit           ██             7 %   ○ Verbindung erneuern                     │
 └────────────────────────────────────────────────────────────────────────────────┘
```

(Prozente erfunden.) Regeln dazu:

- **Jede Zeile nennt Stand und Herkunft.** Das älteste Glied bestimmt, was oben als Stand steht.
- **Geschätztes heißt „geschätzt“**, geht nie in die Steuer ein und verschwindet, sobald der echte Beleg da ist.
- **Ein Klick zur Lösung:** Steht etwas an, öffnet die Zeile genau diesen Schritt (anmelden, erneuern, Export).

### Trade Republic: die Lücke zwischen zwei Exporten

Heute hätte eine verbundene App einen Fehler: Nach einem Kauf sinkt das Guthaben sofort, das Depot wächst erst mit dem nächsten Export. Das Vermögen wirkt so lange **zu niedrig**. Die Anbindung merkt sich bisher nur die Tage der Bewegungen, nicht ihre Beträge.

1. Betrag und Tag jeder Bewegung nach dem letzten Export behalten.
2. Aus dem Export wiederkehrende Käufe erkennen: gleiches Papier, gleicher Betrag, gleicher Rhythmus.
3. Passt eine Bewegung zu genau einem Sparplan, zählt sie als geschätzter Kauf zum Kurs des Tages.
4. Alles andere steht sichtbar als „noch nicht zugeordnet“ mit Betrag daneben. Ob es ein Kauf oder eine Kartenzahlung war, rät die App nicht.

### Scalable: warum die App die Anmeldung nicht selbst hält

Das Programm kann auch handeln, und einen Zugang mit reinem Leserecht gibt es beim Anbieter nicht (`--local-read-only` sperrt nur auf dem eigenen Rechner). Deshalb bleibt die Anmeldung außerhalb der App:

- Ein kleines Skript auf dem Rechner ruft ausschließlich Bestand, Guthaben, Buchungen und Kurse ab und übergibt die Antwort an die App. Die Aufgabenplanung von Windows startet es regelmäßig.
- Die App bekommt nie eine Sitzung, nur das Ergebnis. Damit funktioniert es auch, wenn die App in Docker läuft.
- Endet die Anmeldung nach sieben Tagen, steht das an der Zeile.

Umgesetzt als `scalable-abruf.ps1`. Die Feldnamen stehen im offenen Quelltext (`isin`, `quantity`, `fifo_price`, `quote_mid_price`, `quote_timestamp_utc` und andere); die frühere Aussage, sie seien unbekannt, ist überholt. Bevor auch Buchungen übernommen werden, braucht es eine echte Ausgabe, um zu prüfen, ob sich dieselbe Buchung in Datei und Abruf an ihrer Nummer erkennen lässt.
**Offen:** ob die Bedingungen von Scalable die Kurse auch für Papiere bei anderen Brokern zulassen. In der Doku des Programms steht dazu nichts.

## 5. Bessere Architektur

Der modulare Monolith bleibt. Eigene Dienste, Warteschlangen oder ein zweites Datenmodell lösen hier kein Problem. Diese acht Punkte schon (alle umgesetzt; die Spalte „Heute“ beschreibt den Stand davor, Einzelheiten zu 3 bis 7 in [04](04-importe.md)):

| Nr. | Heute | Künftig | Warum |
|---|---|---|---|
| 1 | Ein Kontostand ist eine Liste „Kürzel → Menge“ (`GetBalancesAsync`) | `Standing` mit Positionen: Art (Coin, Papier, Geld), Kennung (ISIN, Vertragsadresse, Kürzel), Menge, Kaufwert, Kurs, Zeitpunkt | Ohne das lässt sich kein Depot anbinden. Kürzel sind nicht eindeutig |
| 2 | Kontostände liegen im Arbeitsspeicher | Letzter bestätigter Stand je Konto in der Datenbank | Nach Neustart oder Störung gilt der letzte echte Stand mit Uhrzeit, nicht der Bestand laut Buchungen |
| 3 | Je Anbieter eigener Endpunkt, eigenes Formular, eigene Registrierung | Der Anbieter beschreibt sich selbst: Felder, Rechte, Takt, was er liefert. Ein Endpunkt, ein Formular | Eine neue Börse ist dann nur noch ein Ordner in `Importers` |
| 4 | `OnlyCash`, `RefreshEvery` und Sonderfälle für Banken im `ExchangeHub` | Fähigkeiten: Buchungen, Geld, Depot, Kurse, Freigabe bis | Der Hub fragt nach Fähigkeiten statt nach Anbietern |
| 5 | Alle Abrufe laufen nacheinander | Abrufen gleichzeitig (je Anbieter begrenzt), Speichern nacheinander | Eine langsame Börse hält die anderen nicht auf; doppelte Buchungen bleiben ausgeschlossen |
| 6 | Wiederholen bei Störung kann nur Bitget; der letzte Abruf ist ein Satz Text, aus dem der Fehler herausgelesen wird | Gemeinsame Regel je Anbieter, Tabelle `SyncRuns` mit Beginn, Ende, Ergebnis | Störungen werden nachvollziehbar |
| 7 | Jeder Anbieter testet auf eigene Art | Ein gemeinsamer Satz Prüfungen, den jeder besteht: Dubletten, abgelaufener Zugang, Teilausfall, kein Geheimnis in Meldungen | Neue Anbieter erben die Sicherheit der alten |
| 8 | Kontoarten Börse, Wallet, Broker | dazu Bank; Bankumsätze in einer eigenen Tabelle | Kartenzahlungen haben in den Buchungen der Steuer nichts zu suchen |

**Unverändert:** Rohdaten, Buchungen, Steuer-Engine, `StockBook`, Kursversorgung und Verlauf. Ein abgerufener Stand ersetzt nie eine Buchung. Weichen beide ab, steht das zur Prüfung an, wie heute bei den Börsen.

**Reihenfolge im Vermögen je Konto:** abgerufener Stand, sonst letzter bestätigter Stand mit Uhrzeit, sonst Bestand laut Buchungen, sonst eigener Eintrag. Nie zwei davon zusammen.

## 6. Etappen

| Etappe | Ergebnis | Aufwand | Vom Nutzer nötig |
|---|---|---|---|
| **A. Wo liegt mein Geld?** (umgesetzt; Punkt 1 kam mit B, die Punkte 4 und das gemeinsame Wiederholen aus 6 mit G) | Ansicht nach Ort mit Anteil, Stand und nächstem Schritt; letzter Stand bleibt gespeichert; Protokoll der Abrufe (Punkte 1, 2, 4, 6) | mittel | nichts |
| **B. Scalable und Wertpapierkurse** (umgesetzt, siehe [04](04-importe.md#scalable-verbinden-scalable); Buchungen erst nach einer echten Ausgabe) | Depot und Guthaben von selbst, aktuelle Kurse für Aktien und Fonds | mittel | `sc` einrichten, einmal pro Woche anmelden, eine echte Ausgabe zum Prüfen |
| **C. Banken und Trade Republic** (umgesetzt, siehe [04](04-importe.md#banken-und-trade-republic-verbinden-bank)) | Girokonto und weitere Konten; Lücke zwischen zwei Exporten (Punkt 8) | mittel | Zugang bei Enable Banking, Freigabe je Bank einmal, Anmeldung alle 90 Tage |
| **D. Geldfluss** (umgesetzt, siehe [10](10-cockpit.md#geldfluss)) | Einnahmen, Ausgaben, Dividenden und Zinsen je Monat; eigene Überweisungen zählen nicht; Rendite in Prozent | groß | nichts |
| **E. Sachwerte** (umgesetzt, siehe [10](10-cockpit.md)) | Gold nach Gewicht zum laufenden Kurs, Restschuld nach Tilgungsplan, Erinnerung bei alten Schätzwerten | klein | Angaben eintragen |
| **F. Wallets** (umgesetzt, siehe [04](04-importe.md#wallets-über-die-blockchain-wallet)) | Stand aus der Blockchain über die öffentliche Adresse: Bitcoin, Ethereum und Solana | groß | Adresse eintragen |
| **G. Weitere Börsen** (umgesetzt, siehe [04](04-importe.md#kraken-api-kraken-api)) | Kraken, Coinbase (Punkte 3, 5, 7 vorher) | klein je Börse | nur bei eigenem Konto |

A kommt zuerst: Die Etappe hilft sofort mit den vorhandenen Daten, und B und C brauchen ihre Grundlage. E lässt sich jederzeit einschieben. F und G nützen erst etwas, wenn es ein solches Konto gibt.

**Dividenden und Zinsen** aus D gehen schon ohne Bank, weil sie in den Exporten stehen.

## 7. Was danach möglich wird

Mit vollständigem Bestand können vorhandene Teile auf das eigene Vermögen antworten:

- **Was trifft mich?** Der Stresstest des Black-Swan-Barometers rechnet mit dem eigenen Vermögen statt nur mit dem Markt allgemein.
- **Klumpen je Ort:** Hinweis, wenn bei einer Bank mehr als 100.000 € liegen (Grenze der Einlagensicherung) oder ein großer Teil bei einer einzigen Börse.
- **Verkaufen oder warten?** Haltefrist, Freigrenze und Prognose zu einer Position auf einer Seite.
- **Was kommt?** Dividenden, Sparpläne, Zinsen und Raten der nächsten Wochen in einem Kalender.

Das sind Ideen, keine Zusagen. Jede wird vor dem Bau geprüft.

## 8. Grenzen, die bleiben

- **Kein Anbieter außer Bitget und Bybit** ist mit einem echten Konto verbunden. Über Enable Banking lief am 29.12.2026 erstmals eine echte Bank, Trade Republic und `sc` nie.
- **Ganz ohne Datei geht es bei Trade Republic nicht.** Für die Steuer bleibt der Export Pflicht, für die Übersicht genügt er seltener.
- **Freigaben laufen ab:** Banken höchstens 90 Tage, Scalable 7 Tage. Das ist Vorgabe der Anbieter.
- **Neue Regeln für Zahlungsdienste (PSD3, PSR)** hat das EU-Parlament [laut Berichten](https://www.it-finanzmagazin.de/psd3-psr-neue-zulassung-fristen-255973/) im Dezember 2026 beschlossen; sie gelten erst nach einer langen Übergangszeit. Folgen für diesen Weg sind nicht geprüft.
- **Jährlich prüfen:** Wege, Bedingungen und Fristen aus Abschnitt 3.
