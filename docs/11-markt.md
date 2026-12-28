# 11 – Marktlage (Bereich „Markt“, Reiter „Marktlage“)

Fünf Märkte auf einen Blick: Bitcoin, OG-Coins, Altcoins, Aktien und Rohstoffe. Zu Bitcoin kommt, was von außen wirkt: große Anleger, Bewertung, Stimmung, Geldpolitik, US-Wirtschaft, Aktienmarkt und Altcoins.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

## Aufbau

- **Alle Märkte** (`/markt`, `market-overview`): wo die Lage gut und wo sie schlecht ist, eine Karte je Markt mit Verlauf, Skala und Veränderung, ein Vergleich über 30 Tage, 90 Tage oder ein Jahr.
- **Je Markt** (`/markt/og-coins`, `/markt/altcoins`, `/markt/aktien`, `/markt/rohstoffe`, `world-page`): Barometer, was hilft und bremst, die Bestandteile mit Trend, das Umfeld und der Verlauf im Vergleich. Coins führen zum Coin-Check.
- **Bitcoin** (`/markt/bitcoin`, `market-page`): ausführlicher, weil es hier die meisten Daten gibt.
- `GET /api/market/worlds` liefert nur die Lage je Markt ohne Reihen, für die Startseite.

### Bitcoin

- **Lage:** Barometer, die drei stärksten Kennzahlen je Richtung und je Bereich eine Skala von bearish nach bullish. Jeder Bereich zählt gleich viel, egal wie viele Kennzahlen er hat.
- **Bereiche:** Das Menü darunter wählt einen Bereich (`?ansicht=`), der Punkt davor zeigt seine Lesart; ein Klick auf eine Skala oben führt ebenfalls dorthin.
- **Je Bereich:** Karten mit Wert, Lesart und Skala. Das mittlere Drittel der Skala liegt zwischen den Grenzen aus der Tabelle unten, außerhalb geht es im selben Maßstab weiter bis zum Rand (`SignalScale`).
  Namen sind die üblichen englischen Begriffe, Erklärungen deutsch. Ein Klick auf die Karte erklärt sie und sagt, was Bitcoin früher in ähnlicher Lage tat. Schaubilder öffnen sich auf Knopfdruck
  und lassen sich wie bei den Indikatoren filtern und zoomen.
- **Meldungen** (`/markt?ansicht=meldungen`): Schlagzeilen in englischer Sprache und Beiträge.
- Fehlen einem Schaubild die Daten, steht dort sein Name mit „Wird noch geladen“ oder „Quelle gerade nicht erreichbar“.

## Datenquellen

Öffentlich und ohne Anmeldung. Die Anfragen enthalten keine Angaben zur Person oder zu Beständen. Geprüft mit echten Antworten am 26.12.2026.

| Daten | Quelle | Abstand | Einstellung |
|---|---|---|---|
| BIP, Schulden, Inflation, Arbeitslosigkeit, Rezessionswahrscheinlichkeit, OECD-Frühindikator, Rezessionen, M2 | FRED, `fred.stlouisfed.org`, zwei Anfragen | 12 Stunden | `Bitcoin:FredUrl`, `Bitcoin:FredApiUrl` |
| Zinsen, Realzins, Zinskurve, Notenbankbilanz, Dollar, VIX, Nasdaq 100, Ölpreis (Brent) | FRED, eine Anfrage | 4 Stunden | `Bitcoin:FredUrl`, `Bitcoin:FredApiUrl` |
| Bitcoin auf Börsen, MVRV | Coin Metrics Community | 3 Stunden | `Market:CoinMetricsUrl` |
| Aufrufe des englischen Wikipedia-Artikels „Bitcoin“ je Tag seit 01.07.2015 (öffentliches Interesse) | Wikimedia, `wikimedia.org` (CC0) | 6 Stunden | `Market:WikimediaUrl` |
| Puell Multiple, LTH-SOPR, Seller Exhaustion, RHODL Ratio seit 2010/2011 (klare Signale der Prognose) | Bitview, `bitview.space` (CC BY 4.0) | 3 Stunden | `Market:BitviewUrl` |
| Vorsprung zwölf großer Altcoins vor Bitcoin in 90 Tagen seit 2014 (Altcoin Rotation) | Coin Metrics Community | 6 Stunden | `Market:CoinMetricsUrl` |
| Bitcoin-Adressen nach Bestand (Anzahl und Bitcoin je Größenklasse) seit 18.07.2010 | Bitview, `bitview.space` (CC BY 4.0, Quellenangabe am Schaubild) | 3 Stunden | `Market:BitviewUrl` |
| Marktwert und Kurs von rund 190 Coins seit 01.07.2019, daraus Dominanz und die Körbe OG-Coins und Altcoins | Coin Metrics Community | 6 Stunden | `Market:CoinMetricsUrl` |
| Kurse der 24 einzeln gezeigten Coins | Coin Metrics Community | 6 Stunden | `Market:CoinMetricsUrl` |
| Fonds für Aktien (IVV, IEV, EWG, EEM) und Rohstoffe (IAU, SLV, GSG) | Fondsdatei von iShares | 6 Stunden | `Market:IsharesUrl` |
| Bitcoin-Fonds IBIT, MSCI World (URTH), US-Technologie (IYW) | Fondsdatei von iShares, `www.ishares.com` | 6 Stunden | `Market:IsharesUrl` |
| Unternehmen mit Bitcoin | CoinGecko, `api.coingecko.com` | 6 Stunden | `Market:CoinGeckoUrl` |
| Schlagzeilen | GDELT, `api.gdeltproject.org` | 1 Stunde | `Market:GdeltUrl` |
| Beiträge öffentlicher Telegram-Kanäle | öffentliche Vorschau, `t.me/s/…` | 5 Minuten je Kanal | `Social:TelegramUrl` |
| Beiträge von X (nur mit eigenem Schlüssel) | offizielle Schnittstelle, `api.x.com` | 30 Minuten je Konto | `Social:XUrl` |

- Der Abruf läuft im Hintergrund (`MarketRefresher`). `POST /api/market/refresh` antwortet sofort mit dem bisherigen Stand und `refreshing: true`; die Seite fragt dann alle vier Sekunden nach.
- Reihen liegen in der Tabelle `MarketSeries`. Fällt eine Quelle aus, bleibt ihr letzter Stand, und die Seite nennt sie. Nach einem Fehler wird frühestens nach fünf Minuten erneut gefragt.
- **FRED** lässt Programme beim CSV-Abruf der Website nach wenigen Anfragen ohne Antwort hängen (gemessen am 27.12.2026: Die erste Anfrage kam durch, die folgenden nicht). Der dafür
  vorgesehene Weg ist die offizielle Schnittstelle `api.stlouisfed.org` mit kostenlosem, eigenem Schlüssel (höchstens 120 Anfragen je Minute). `FredClient` nutzt sie, sobald ein Schlüssel hinterlegt
  ist (`/api/fred`, verschlüsselt gespeichert, nie im Protokoll). Ohne Schlüssel bleibt der CSV-Abruf: mehrere Reihen je Anfrage, immer nur eine Anfrage zugleich, nach einer Störung eine Stunde Pause.
  Die App gibt sich nicht als Browser aus, um die Sperre zu umgehen. FRED verlangt mit Schlüssel einen festen englischen Hinweis (`fred-access`) und erlaubt private Nutzung; untersagt ist, die Daten
  zum Entwickeln oder Trainieren von KI und maschinellem Lernen zu verwenden (Nutzungsbedingungen, Stand Dezember 2026).
- **iShares** liefert eine „XML-Kalkulationstabelle 2003“ mit kleinen Formfehlern (nackte `&`-Zeichen); `IsharesWorkbook` bereinigt sie vor dem Lesen.
- **Bitview** begrenzt die Größe einer Antwort; der erste Abruf holt die Reihen deshalb in Stücken zu 1.000 Tagen, danach nur die letzten Tage.
- **Öffentliches Interesse:** Beiträge und Suchanfragen in sozialen Netzwerken mit langer Vergangenheit gibt es nicht kostenlos und amtlich (Google Trends hat keine offene Schnittstelle, X und Telegram liefern nur Aktuelles). Die Aufrufe bei
  Wikipedia sind der beste freie Ersatz. Wikimedia sperrt viele schnelle Anfragen, deshalb wird nur ein Artikel geladen.
- **GDELT** erlaubt eine Anfrage je fünf Sekunden und Internetanschluss und antwortet zeitweise gar nicht. Dann fehlen die Schlagzeilen; der Rest der Seite ist davon unberührt.

## Beiträge von Telegram (`TelegramSource`, `/api/social`)

- **Weg:** die öffentliche Vorschau eines Kanals (`t.me/s/name`), wie sie jeder Browser ohne Konto zeigt. Kein Schlüssel, keine Kosten. Kanäle ohne Vorschau und geschlossene Gruppen lassen sich nicht lesen. Ändert Telegram den Aufbau der Seite, muss `TelegramSource` angepasst werden.
- **Kanäle:** Beim ersten Start stehen `@WatcherGuru` (von Telegram bestätigt) und `@AshCryptoTG` bereit. Letzterer nennt sich selbst den einzigen offiziellen Kanal, ist von Telegram aber nicht bestätigt; es gibt mehrere Kanäle ähnlichen Namens. Bis zu zehn sind möglich.
- **Abruf:** solange Startseite, Prognose oder die Ansicht „Meldungen“ offen ist, je Kanal höchstens alle 5 Minuten, beim ersten Mal drei Tage zurück und höchstens drei Seiten. Weitergeleitete Beiträge und Bilder ohne Text fehlen. Mit den echten Kanälen geprüft am 27.12.2026.
- **Nicht für die KI:** Die [Bedingungen von Telegram](https://telegram.org/tos/content-licensing) untersagen, Inhalte für KI auszulesen oder zu verwenden. Beiträge von Telegram gehen deshalb nie an Claude oder Gemini; `SocialService.ForAiAsync` liefert nur X, ein Test sichert das ab.
  Eingeordnet werden sie mit festen Wortregeln auf deinem Rechner. In die Prognose geht höchstens eine Zahl je Tag ein, nie ein Text.
  Gelesen wurden die Bedingungen nur in Auszügen, weil `telegram.org` aus der Entwicklungsumgebung gesperrt ist. Sie wenden sich auch allgemein gegen massenhaftes Auslesen; die App ruft nur wenige Seiten für die eigene Anzeige ab.

## Meldungen einordnen (`Application/News`, `GET /api/news/{Kürzel}`)

Aus den Beiträgen der Kanäle macht die App Meldungen mit Thema, üblicher Lesart, genannten Coins und der Kursbewegung seither. Sie stehen auf der Startseite („Was gerade passiert“), in der Prognose („Nachrichten und die nächsten Tage“) und vollständig unter „Meldungen“.

- **Nachricht oder Meinung (`NewsReader`):** Als Nachricht zählt nur, was der Kanal selbst so kennzeichnet („JUST IN“, „BREAKING“ und Ähnliches) und nicht nach Werbung aussieht. Alles andere steht unter „Meinungen & Werbung“.
- **Thema:** Angriffe & Pannen, Krieg & Zölle, Zinsen & Geld, Gesetze, Große Käufer, Wirtschaft, Kurs, Sonstiges, in dieser Rangfolge. Die Ursache geht dem Kurs vor.
- **Lesart:** „eher gut“ oder „eher schlecht für Kurse“ nur bei eindeutigen Wörtern (z. B. „cuts rates“, „military strike“). Verneinungen, Warnungen und Vermutungen bleiben offen, ebenso Gesetze, Angriffe und Käufe ohne Bezug zu Krypto. Wortregeln irren sich; deshalb steht die gemessene Kursbewegung daneben.
- **Dieselbe Meldung** aus zwei Kanälen binnen zwölf Stunden erscheint einmal, mit beiden Quellen.
- **Kursbewegung:** aus Stundenkerzen, für den genannten Coin, sonst für Bitcoin. Sie zeigt, was seither geschah, nicht, dass die Meldung der Grund war.
- **Auswahl auf der Startseite:** eigene Coins zuerst, dann Coins, Zinsen und alles mit klarer Lesart; jeder Tag Alter kostet eine Stufe. Deine Bestände bleiben dafür im Browser.
- **Kein X:** Der Hintergrundabruf fragt nur Telegram, weil X jeden Beitrag berechnet. Was unter „Meldungen“ von X geladen wurde, zählt mit.
- **Gespeichert** wird je abgeschlossenem Tag die Lage von −1 bis 1 (Reihe `news-balance`), auch nachdem die Beiträge nach 30 Tagen gelöscht sind. Wozu: `docs/12-prognose.md`.

Geprüft mit den echten Kanälen am 28.12.2026: 24 Beiträge aus drei Tagen, davon 13 als Nachricht erkannt.

## Beiträge von X (`Application/Social`, `/api/social`)

- **Weg:** nur die offizielle Schnittstelle (Version 2) mit deinem eigenen Bearer Token; die Seiten von X auszulesen verbieten deren Bedingungen. Vorgeschlagen sind `@WatcherGuru` und `@KryptoWolfGER`; bis zu zehn Konten sind möglich.
  Ob die beiden Namen die gemeinten Konten sind, wurde nicht auf X geprüft.
- **Kosten:** X rechnet jeden gelesenen Beitrag ab, laut mehreren Übersichten vom Dezember 2026 etwa 0,005 $ (`SocialService.PostUsd`, jährlich prüfen). Die Tagesgrenze gilt für alle Konten zusammen, Standard 50.
  Die App zählt jeden gelesenen Beitrag (`SocialDays`), auch wenn das Konto später entfernt wird.
- **Abruf:** beim Öffnen der Ansicht „Meldungen“ und vor einer Prüfung durch die KI, je Konto höchstens alle 30 Minuten, nur Neues, ohne Antworten und Weiterleitungen, beim ersten Mal drei Tage zurück. Reicht die Grenze nicht für alles, kommen die neuesten.
- **Speicherung:** Text, Zeitpunkt und Kennung, nach 30 Tagen gelöscht (auch bei Telegram). Beiträge erscheinen als reiner Text mit Verweis auf das Original. Das Barometer beeinflussen sie nicht; zur Prognose siehe „Meldungen einordnen“.
- Mit einem echten Schlüssel wurde der Abruf noch nicht ausgeführt. Aufrufe und Felder stammen aus dem amtlichen Paket `@xdevplatform/xdk` 0.15.0.

## Aussagen (`MarketSignals`)

Die Grenzen sind gängige Faustregeln, keine Ergebnisse einer Optimierung. Fehlt ein Wert, fehlt die Aussage.

| Aussage | bullish | bearish |
|---|---|---|
| Käufe über den BlackRock-Fonds, 30 Tage | ab +1 % des Bestands | ab −1 % |
| Bitcoin auf Börsen, 90 Tage | ab −1 % | ab +1 % |
| Bestand großer Adressen (ab 1.000 BTC), 30 Tage | ab +1 % | ab −1 % |
| MVRV | bis 1,2 | ab 2,8 |
| Kurs zum 200-Tage-Schnitt | ab +2 % | ab −2 % |
| Fear & Greed | bis 25 | ab 75 |
| Öffentliches Interesse (Wikipedia), 30 Tage zum Jahresschnitt | ab +10 % | ab −25 % |
| Bilanz der US-Notenbank, 3 Monate | ab +0,75 % (kauft Anleihen) | ab −0,75 % (baut ab) |
| Netto-Liquidität, 180 Tage | ab +1 % | ab −1 % |
| Geldmenge M2 zum Vorjahr | ab 5 % | bis 2 % |
| Leitzins, 180 Tage | gesenkt | erhöht |
| Realzins 10 Jahre, 180 Tage | ab −0,25 Punkte | ab +0,25 Punkte |
| Dollar, 180 Tage | ab −2 % | ab +2 % |
| Konjunkturphase (OECD-Frühindikator, Richtung über 3 Monate) | Erholung, Aufschwung | Abschwung |
| Reales BIP, aufs Jahr gerechnet | ab 1 % | bis 0 % |
| Sahm-Regel | bis 0,2 Punkte | ab 0,5 Punkte |
| Inflation | bis 2,5 % | ab 3,5 % |
| Zinskurve 10 Jahre minus 2 Jahre | ab 0,5 Punkte | bis 0 |
| Rezessionswahrscheinlichkeit | bis 10 % | ab 30 % |
| MSCI World und US-Technologie zum 200-Tage-Schnitt | ab +1 % | ab −1 % |
| VIX | bis 16 | ab 25 |

Verschuldung, Gleichlauf mit dem Nasdaq, Dominanz und Altcoin-Season stehen ohne Wertung da, weil es für Bitcoin keine eindeutige Lesart gibt.

**Vierjahreszyklus:** bullish vor dem erwarteten Hoch, bearish vor dem erwarteten Tief, sonst neutral. Ist das Fenster für das Tief verstrichen, ohne dass es bestätigt ist, sagt die App genau das.

**Sprünge im Börsenbestand:** An 99 % der Tage seit 2016 änderte sich der Bestand um weniger als 1,5 %. Liegt in den letzten 90 Tagen eine Änderung über 2 % an einem Tag, gibt es keine Wertung.
Solche Sprünge entstehen, wenn Börsen Coins auf Adressen verschieben, die Coin Metrics noch nicht zugeordnet hat. Im Dezember 2026 war das der Fall: Der Bestand fiel um rund 300.000 BTC,
passte aber nicht zu den gemeldeten Zu- und Abflüssen.

**Wale und Kleinanleger** (`HolderClasses`): Die Tabelle zeigt acht Größenklassen von mehr als 10.000 BTC bis unter 0,01 BTC, jeweils mit Zahl der Adressen, Anteil an allen Bitcoin und Veränderung in 30 Tagen. Für die
kleinste Klasse nennt sie nur die Zahl der Adressen. Schaubilder zeigen die Zahl großer und kleiner Adressen und den Bestand beider Gruppen. Alle Schaubilder außer dem Aktienvergleich lassen sich nach Zyklen
übereinanderlegen (siehe [09-bitcoin.md](09-bitcoin.md)); verglichen wird die erste Linie.

## Lage je Markt (`MarketWorlds`)

| Markt | Gemessen an | Umfeld |
|---|---|---|
| Bitcoin | sieben Bereiche der Tabelle oben, jeder zählt gleich viel | darin enthalten |
| OG-Coins | zwölf Coins, die es seit 2017 oder länger gibt (`AltcoinMarket.Established`), nach Marktwert gewichtet | Vorsprung vor Bitcoin, Anteil steigender Coins, Trend von Bitcoin, Anteil der Stablecoins |
| Altcoins | die 50 größten übrigen Coins ohne Stablecoins, nach Marktwert gewichtet; einzeln gezeigt werden zwölf (`AltcoinMarket.Newer`) | wie OG-Coins |
| Aktien | MSCI World, S&P 500, US-Technologie, Europa, Deutschland, Schwellenländer, über Fonds in US-Dollar | VIX, Zinsen, Realzins, US-Konjunktur, Rezessionsrisiko |
| Rohstoffe | Gold, Silber, Öl (Brent), Korb vieler Rohstoffe | Dollar, Realzins, US-Konjunktur |

- **Rechnung** außer bei Bitcoin: je zur Hälfte Trend und Umfeld. Trend ist der Abstand zum Schnitt der letzten 200 Tage, gemittelt über die Bestandteile; ab ±1 % (Aktien) bis ±4 % (Coins) gilt er als bullish oder bearish. Fehlt das Umfeld, zählt nur der Trend; die Seite nennt bei Aktien und Rohstoffen, was gerade fehlt. Ohne 200 Tage Kurse gibt es keine Lage.
- Diese Gewichte sind gesetzt, nicht zurückgerechnet. Die Lage beschreibt die Gegenwart und ist keine Vorhersage.
- **Körbe:** tägliche Veränderung, gewichtet mit dem Marktwert vom Vortag. Sprünge auf mehr als das Dreifache oder unter ein Drittel an einem Tag gelten als Datenfehler und fallen samt Rücksprung heraus (so geschehen bei drei kleinen Coins).
- Fonds: Kurs ohne Ausschüttungen und nach Kosten. Der Vergleich von Fonds und Öl mit Coins ist deshalb nur ungefähr.
- Geprüft mit echten Dateien am 27.12.2026: Fonds ohne Lücken durch Aktiensplits, Körbe ohne unplausible Tage.

## Rückblick („In ähnlicher Lage …“)

`MarketMath.Look` teilt die Werte seit 01.01.2015 in fünf gleich große Stufen und zählt, wie oft Bitcoin nach Tagen in der heutigen Stufe 90 Tage später höher stand.

- Jeder Wert zählt erst ab dem Tag, an dem er veröffentlicht war (`Lag` in `MarketSignals`). Spätere Korrekturen der Statistikämter lassen sich nicht herausrechnen.
- Angegeben ist die Zahl getrennter Phasen, weil aufeinanderfolgende Tage nicht unabhängig sind. Oft sind es weniger als zehn; das trägt keine sichere Vorhersage.
- Zeigt die erste Hälfte der Zeit in eine andere Richtung als die zweite, steht das dabei.
- Spricht die Geschichte deutlich (ab fünf Punkten) und in beiden Hälften gegen die übliche Lesart, weist die Seite darauf hin.

## Berechnete Reihen

- **Bestand des Fonds IBIT:** umlaufende Anteile × Bitcoin je Anteil. Der heutige Wert je Anteil stammt aus der Bestandsliste, früher war er um die Jahresgebühr von 0,25 % höher.
- **Netto-Liquidität:** `WALCL − WTREGEN − RRPONTSYD`.
- **Dominanz:** Anteil am geschätzten Marktwert der Coins in `AltcoinMarket.Coins` und `AltcoinMarket.Stable`. Die Liste enthält auch früher große, heute wertlose Coins. Neue große Coins dort nachtragen.
- **Altcoin-Season-Index:** Anteil der 50 größten Coins (ohne Bitcoin und Stablecoins), die in 90 Tagen besser liefen als Bitcoin; mindestens 30 vergleichbare Coins nötig.

## Grenzen

- Eine Adresse ist kein Mensch. Unter den größten Adressen sind Börsen und Fonds, die das Guthaben vieler Kunden bündeln; umgekehrt kann eine Person viele Adressen haben. Wer dahintersteht, ist nicht öffentlich.
  Die Größenklassen sind deshalb nur eine Näherung an „Wale“ und „Kleinanleger“.
- Berücksichtigt ist nur der Fonds von BlackRock, der größte seiner Art, nicht alle Bitcoin-Fonds.
