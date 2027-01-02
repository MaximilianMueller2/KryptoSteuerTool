# 11 – Marktlage (Bereich „Markt“: Krypto, Aktien, Rohstoffe)

Krypto, Aktien und Rohstoffe, klar getrennt und jeweils mit eigener Marktlage. Zu Bitcoin kommt, was von außen wirkt: große Anleger, Bewertung, Stimmung, Geldpolitik, US-Wirtschaft, Aktienmarkt und Altcoins.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

## Aufbau

- **Alle Märkte** (`/markt`, `market-overview`): je Anlageklasse eine Kachel (`class-card`) mit Lage, Verlauf und ihren Seiten als Knöpfe, darunter ein Vergleich über 30 Tage, 90 Tage oder ein Jahr in Euro. Die Lage einer Klasse ist das Mittel ihrer Märkte (`classScore`).
- **Kennzahlen** tragen auf der Marktlage einen einfachen deutschen Namen, der übliche englische steht klein darunter (`plain-names.ts`). Eine neue Kennzahl bekommt dort einen Eintrag.
- **Namen:** Auf den Seiten heißen die beiden Gruppen „Ältere Coins“ und „Neuere Coins“, weil „Altcoins“ im Deutschen nach alten Coins klingt. In Adressen, im Code und in dieser Doku stehen weiter OG-Coins und Altcoins.
- **Krypto** (`/markt/krypto/lage`, `…/lage/og-coins`, `…/lage/altcoins`): Bitcoin (`market-page`) ausführlicher, weil es hier die meisten Daten gibt; OG-Coins und Altcoins (`world-page`) mit Barometer, einzelnen Coins und Umfeld. Coins führen zum Coin-Check.
- **Aktien und Rohstoffe** (`/markt/aktien/lage`, `/markt/rohstoffe/lage`, `asset-page`): Barometer, Landkarte, Verlauf des gewählten Werts (`?wert=`), Umfeld und Rangliste. Siehe „Aktienmärkte und Rohstoffe“.
- Alte Adressen (`/markt/bitcoin`, `/markt/og-coins`, `/markt/aktien`, `/markt/indikatoren`, `/markt/prognose`, `/coins` …) leiten weiter und behalten ihre Angaben.
- **Reihenfolge zum Weiterlesen:** Marktlage, Indikatoren, Kursprognose, Coin-Check; bei Aktien und Rohstoffen ohne Coin-Check.
- `GET /api/market/worlds` liefert nur die Lage je Markt ohne Reihen, für die Startseite.

### Bitcoin

- **Lage:** Barometer, die drei stärksten Kennzahlen je Richtung und je Bereich eine Skala von negativ nach positiv. Jeder Bereich zählt gleich viel, egal wie viele Kennzahlen er hat.
- **Bereiche:** Je Bereich steht eine Zeile mit Frage, Skala und Lesart; ein Klick klappt Aussagen und Schaubilder darunter auf (`?ansicht=` öffnet einen direkt).
- **Unzen:** Edelmetalle werden je Feinunze gehandelt. Die App schreibt „je Unze“ und nennt daneben den Preis je Gramm (`ounceNote`, 31,1034768 g).
- **Je Bereich:** Karten mit Wert, Lesart und Skala. Das mittlere Drittel der Skala liegt zwischen den Grenzen aus der Tabelle unten, außerhalb geht es im selben Maßstab weiter bis zum Rand (`SignalScale`).
  Namen und Erklärungen sind deutsch, der übliche englische Name steht klein darunter. Ein Klick auf die Karte erklärt sie und sagt, was Bitcoin früher in ähnlicher Lage tat. Schaubilder öffnen sich auf Knopfdruck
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
| Rohstoffpreise seit 1960 (Weltbank), Positionen am Terminmarkt (CFTC), Gewinne der US-Unternehmen, GVZ und OVX | siehe [23](23-fach-indikatoren.md) | | |
| 23 Fonds auf Aktienmärkte (IVV, IWM, EWC, IEV, EWG und weitere, samt Ausschüttungen) und drei auf Rohstoffe (IAU, SLV, GSG); nur für die Zusammensetzung ACWI, IQQ und EZU | Fondsdatei von iShares | 6 Stunden | `Market:IsharesUrl` |
| Tagesschluss von Platin und Palladium, laufende Kurse von Indizes und Rohstoffen | Terminkontrakte bei OKX, `www.okx.com` | 6 Stunden; laufend höchstens alle 15 Sekunden | `Market:OkxUrl` |
| Preise von Erdgas (täglich), Kupfer, Aluminium, Weizen, Mais, Soja, Kaffee, Kakao, Zucker (Monatsmittel des IWF) | FRED | 12 Stunden | `Bitcoin:FredUrl`, `Bitcoin:FredApiUrl` |
| Frühindikator, Inflation, Zinsen, Arbeitslosigkeit je Land | OECD, `sdmx.oecd.org`, zwei Anfragen (CC BY 4.0, höchstens 60 Abrufe je Stunde) | 12 Stunden | `Market:OecdUrl` |
| Lager für Rohöl (ohne strategische Reserve), Diesel, Benzin und Erdgas in den USA, je Woche; Erdgas dazu je Monat seit 1973 | US-Energiebehörde EIA, `www.eia.gov`, öffentliche Tabellen ohne Schlüssel | 12 Stunden | `Market:EiaUrl` |
| Vorrat im Verhältnis zum Verbrauch: Weizen, Mais, Sojabohnen, Kaffee, Zucker, je Erntejahr | US-Landwirtschaftsministerium, `apps.fas.usda.gov` (PSD, ohne Schlüssel) | 2 Tage | `Market:UsdaUrl` |
| Größte Firmen, Branchen und Länder der Fonds | dieselbe Fondsdatei wie die Kurse | 6 Stunden | `Market:IsharesUrl` |
| Wechselkurs Dollar je Euro seit 1999, dazu 13 Landeswährungen | Europäische Zentralbank | 6 Stunden | wie bei der Steuer |
| Bitcoin-Fonds IBIT, MSCI World (URTH), US-Technologie (IYW) | Fondsdatei von iShares, `www.ishares.com` | 6 Stunden | `Market:IsharesUrl` |
| Unternehmen mit Bitcoin | CoinGecko, `api.coingecko.com` | 6 Stunden | `Market:CoinGeckoUrl` |
| Schlagzeilen | GDELT, `api.gdeltproject.org` | 1 Stunde | `Market:GdeltUrl` |
| Beiträge öffentlicher Telegram-Kanäle | öffentliche Vorschau, `t.me/s/…` | 5 Minuten je Kanal | `Social:TelegramUrl` |
| Mitteilungen der US-Notenbank (nur Geldpolitik) und der Europäischen Zentralbank | deren eigene Listen (RSS), `www.federalreserve.gov`, `www.ecb.europa.eu` | 10 Minuten je Quelle | `Social:FeedUrl` |
| Beiträge von X (nur mit eigenem Schlüssel) | offizielle Schnittstelle, `api.x.com` | 30 Minuten je Konto | `Social:XUrl` |

- Der Abruf läuft im Hintergrund (`MarketRefresher`). `POST /api/market/refresh` antwortet sofort mit dem bisherigen Stand und `refreshing: true`; die Seite fragt dann alle vier Sekunden nach.
- Reihen liegen in der Tabelle `MarketSeries`. Fällt eine Quelle aus, bleibt ihr letzter Stand.
- **Abrufstand** (`SourceChecks`, Tabelle `SourceCheckpoints`, #179): Wann welche Quelle gefragt wurde und was herauskam, übersteht einen Neustart. Vorher lud jeder Start alles neu. Kommt bei einer Quelle eine Reihe dazu oder fehlen ihre Werte, gilt der gespeicherte Stand nicht. Nachrichten und die Bestände der Unternehmen liegen nur im Arbeitsspeicher und kommen nach jedem Start neu.
- **Pausen nach Fehlern:** 5 Minuten, 15 Minuten, 1 Stunde, danach alle 6 Stunden. „Jetzt versuchen“ (`?again=true`) fragt gestörte Quellen sofort und nur sie.
- **Hinweis erst, wenn es zählt:** Eine Störung erscheint, sobald die letzte Antwort länger als das übliche Alter der Quelle plus einen Tag zurückliegt (`IsOutdated`) oder es nie eine gab.
- **`refreshing` heißt „gleich kommt etwas Neues“:** Quellen, die zuletzt schon ausfielen oder länger als 20 Sekunden brauchen, halten den Ladebalken nicht auf, sofern schon Werte da sind (`MarketRefresher.Loading`).
- **FRED** fragt die App höchstens einmal je Sekunde, mit und ohne Schlüssel (`FredClient.WaitAsync`).
- **FRED** lässt Programme beim CSV-Abruf der Website nach wenigen Anfragen ohne Antwort hängen (gemessen am 27.12.2026: Die erste Anfrage kam durch, die folgenden nicht). Der dafür
  vorgesehene Weg ist die offizielle Schnittstelle `api.stlouisfed.org` mit kostenlosem, eigenem Schlüssel (höchstens 120 Anfragen je Minute). `FredClient` nutzt sie, sobald ein Schlüssel hinterlegt
  ist (`/api/fred`, verschlüsselt gespeichert, nie im Protokoll). Ohne Schlüssel bleibt der CSV-Abruf: mehrere Reihen je Anfrage, immer nur eine Anfrage zugleich, nach einer Störung eine Stunde Pause.
  Die App gibt sich nicht als Browser aus, um die Sperre zu umgehen. FRED verlangt mit Schlüssel einen festen englischen Hinweis (`core/market-foot`, am Fuß jeder Marktseite) und erlaubt private Nutzung; untersagt ist, die Daten
  zum Entwickeln oder Trainieren von KI und maschinellem Lernen zu verwenden (Nutzungsbedingungen, Stand Dezember 2026).
- **iShares** liefert eine „XML-Kalkulationstabelle 2003“ mit kleinen Formfehlern (nackte `&`-Zeichen); `IsharesWorkbook` bereinigt sie vor dem Lesen.
- **Bitview** begrenzt die Größe einer Antwort; der erste Abruf holt die Reihen deshalb in Stücken zu 1.000 Tagen, danach nur die letzten Tage.
- **Öffentliches Interesse:** Beiträge und Suchanfragen in sozialen Netzwerken mit langer Vergangenheit gibt es nicht kostenlos und amtlich (Google Trends hat keine offene Schnittstelle, X und Telegram liefern nur Aktuelles). Die Aufrufe bei
  Wikipedia sind der beste freie Ersatz. Wikimedia sperrt viele schnelle Anfragen, deshalb wird nur ein Artikel geladen.
- **GDELT** erlaubt eine Anfrage je fünf Sekunden und Internetanschluss und antwortet zeitweise gar nicht. Dann fehlen die Schlagzeilen; der Rest der Seite ist davon unberührt.

## Aktienmärkte und Rohstoffe (`Application/Assets`, `asset-page`)

- **Welche:** `AssetCatalog` nennt 42 Aktienmärkte in fünf Gruppen und 14 Rohstoffe in vier Gruppen, dazu MSCI World und den Korb S&P GSCI für den ganzen Markt.
- **Auswahl der Aktienmärkte nach fester Regel:** die bekannten breiten Indizes je Region und jedes Land mit mindestens 0,2 % Anteil am MSCI ACWI (Fondsdatei vom 24.12.2026; Mexiko lag bei 0,19 % und bleibt). Branchenindizes, etwa für Chips, gehören nicht dazu. Steht hinter einem Land ein MSCI-Index, sagt der Eintrag das und nennt den ähnlichen bekannten Index (CAC 40, SMI, AEX, FTSE MIB, IBEX 35, TOPIX); die Suche findet ihn darüber.
- **Echte Indizes (`IsharesIndex`):** Für DAX, MDAX, TecDAX, EURO STOXX 50, STOXX Europe 600, FTSE 100, FTSE 250, Dow Jones, ATX und Nikkei 225 gibt es keine freie amtliche Reihe. Gemessen wird am deutschen iShares-Fonds auf genau diesen Index: Tageswerte seit Auflage (2000 bis 2006) mit wieder angelegten Ausschüttungen, nach Kosten. Der Punktestand des Index fehlt deshalb. Die Seite rechnet in der Währung des Fonds; gespeichert wird in US-Dollar mit dem EZB-Kurs desselben Tags, sodass die Rückrechnung in Euro genau aufgeht. Tage, für die der EZB-Kurs noch fehlt, warten auf ihn.
- **`Extra`:** Die 18 neuen Einträge haben eigene Seiten, zählen aber nicht in gemeinsame Zahlen: Lage, „17 von 24 Märkten“, Trefferquote, Jahreslauf und die Verteilung der Kursprognose. DAX und Deutschland oder Dow Jones und S&P 500 sind großteils dieselben Firmen; doppelt gezählt sähe das nach mehr Belegen aus, als es gibt. So bleiben auch die gemessenen Tabellen in [20](20-indikatoren.md), [21](21-kursprognose.md) und [23](23-fach-indikatoren.md) gültig.
- **In Euro** mit den Referenzkursen der EZB. Fehlen sie, stehen alle Zahlen in US-Dollar, und die Seite sagt das; gemischt wird nie.
- **Mit Ausschüttungen (`FundReturns`):** Am Tag einer Ausschüttung fällt der Fondspreis um den ausgezahlten Betrag. Ohne Korrektur sah das wie ein Verlust aus: Taiwan stand am 28.12.2026 bei −11,7 % in 30 Tagen, richtig sind −2,4 %. Der Nasdaq 100 kommt als Kursindex von FRED und enthält keine Dividenden.
- **Trend:** Abstand zum 200-Tage-Schnitt, bei Monatswerten zum Schnitt von zehn Monaten. „Vom Jahreshoch“ steht erst da, wenn es ein ganzes Jahr Geschichte gibt.
- **Lage:** Der ganze Markt und das Mittel der Gruppen zählen gleich viel, jede Gruppe gleich viel; dazu die vier Treiber zur Hälfte. So überstimmen neun Märkte Europas nicht die USA.
- **Landkarte (`asset-map`):** gleich große Kacheln, weil geprüfte Gewichte je Land noch fehlen. Farbe nach Entwicklung, volle Farbe ab 8 % (30 Tage), 15 % (90 Tage) oder 30 % (ein Jahr); die Zahl trägt immer ihr Vorzeichen.
- **Monatswerte:** Industriemetalle und Landwirtschaft gibt es frei nur als Monatsmittel. Die Kachel sagt, bis zu welchem Monat die Änderung reicht.
- **Was fehlt, steht da:** Die Seite nennt Werte ohne Kurse (`missing`), statt sie wegzulassen.
- **Laufende Kurse (`AssetLivePrices`, `GET /api/market/live`):** Terminkontrakte bei OKX, umgerechnet mit dem laufenden Euro-Kurs. Nur zur Anzeige, auch als Kurs von eingetragenem Edelmetall unter „Vermögen“; Lage, Trend und Verlauf nutzen den Tagesschluss. Außerhalb der Börsenzeiten und an Feiertagen (`TradingHours`) steht dabei, dass die Börse zu hat. Kerzen derselben Kontrakte nutzt die Chartanalyse, siehe [14-chartanalyse.md](14-chartanalyse.md).
  Die Kürzel sind eine geprüfte Liste und werden nie erraten („CL“ ist dort Öl, nicht Colgate).
- **Bedingungen von OKX** ([Abschnitt 9.4](https://www.okx.com/en-eu/help/okx-api-agreement), gelesen am 28.12.2026, Fassung vom 28.07.2026): private, nicht gewerbliche Nutzung, keine Weitergabe, nur so oft wie nötig. Deshalb höchstens alle 15 Sekunden und nur bei offener Seite; wer Edelmetall nach Gewicht eingetragen hat, fragt zusätzlich einmal am Tag für den Verlauf. Die Bedingungen von Bitget ließen sich nicht lesen; Kurse für Aktien und Rohstoffe holt die App dort deshalb nicht.
- **Zeiträume** zählen ab dem letzten Kurs des Werts selbst (30, 90, 365 Tage; bei Monatswerten Kalendermonate). Bis zum 28.12.2026 zählten sie ab dem jüngsten Tag des ganzen Markts; hing eine Quelle hinterher, war das „Jahr“ kürzer (Erdgas −10,1 % statt −19,2 %). Kurse, die über 45 Tage alt sind, gelten als Lücke.
- **Drei Ansichten:** „Überblick“ (Lage, Treiber, Landkarte), „Ein Markt genau“ oder „Ein Rohstoff genau“ (`?ansicht=genau&wert=japan`) und „Vergleich“.
- **Verlauf:** `GET /api/market/assets/{id}/history` liefert Wert und ganzen Markt in Euro.
- **Krisen-Barometer** (Tacho, Rechenweg, eigene Reihen und Quellen): [22-black-swan.md](22-black-swan.md).
- **Indikatoren** zu jedem Wert samt Zeugnis: [20-indikatoren.md](20-indikatoren.md). **Kursprognose:** [21-kursprognose.md](21-kursprognose.md).
- Nichts davon geht an die KI.

Geprüft mit echten Kursen am 28.12.2026. FRED antwortete der App dabei nicht; die Reihen (Öl, Gas, Metalle, Ernten, Nasdaq 100, Zinsen) wurden von Hand geladen und eingespielt.

### Was treibt den Markt? (`WorldDrivers`, `world-drivers`)

Vier Bereiche je Klasse, jeder ist das Mittel seiner Kennzahlen und zählt gleich viel. Über einem Drittel „stützt“, unter minus einem Drittel „bremst“, dazwischen „gemischt“. Fehlt eine Kennzahl, nennt die Seite sie beim Namen.

| Bereich | Kennzahlen | günstig / ungünstig |
|---|---|---|
| **Aktien:** Konjunktur | US-Konjunktur, Arbeitsmarkt, Rezessionsrisiko | wie bei Bitcoin |
| | Global Business Cycle: Anteil der 15 Volkswirtschaften mit steigendem Frühindikator (3 Monate) | ab 60 % / bis 40 % |
| | Industrial Production USA zum Vorjahr | ab +2 % / unter 0 % |
| Geldpolitik | Zinsen, Realzins, Net Liquidity, Inflation | wie bei Bitcoin |
| Bewertung | CAPE, Buffett Indicator, Equity Risk Premium der USA | billigstes / teuerstes Drittel aller früheren Monate |
| Ruhe an den Börsen | VIX; Credit Spread (Änderung in 6 Monaten); Financial Conditions (NFCI); CISS als Rang seit 1980 | wie bei Bitcoin; 0 / +0,5 Punkte; −0,4 / 0; Rang 50 % / 80 % |
| **Rohstoffe:** Dollar und Zinsen | Dollar, Realzins | wie bei Bitcoin |
| Nachfrage | US-Konjunktur; Frühindikator Chinas (3 Monate); Global Business Cycle; Industrial Production | ±0,1 Punkte bei China, sonst wie oben |
| Angebot und Lager | Rohöl; Erdgas; Weizen, Mais und Soja im Mittel, jeweils gegen das Übliche | −3 / +3 %; −5 / +5 %; −5 / +5 % |
| Stimmung | COT Index des mittleren Rohstoffs, umgekehrt gelesen | bis 25 / ab 75 |

- Die Grenzen sind gängige Faustregeln und **nicht zurückgerechnet**. Die Treiber beschreiben den Stand von heute und gehen in keine Prognose ein. Was früher half, steht bei den [Fach-Indikatoren](23-fach-indikatoren.md).
- Lage = zur Hälfte Trend, zur Hälfte das Mittel der vier Bereiche.

### Ein Markt oder Rohstoff genau (`AssetStoryService`, `GET /api/market/assets/{id}/story`, `asset-story`)

- **Woher kam die Entwicklung? (`ReturnSplits`):** Die Veränderung in Euro, zerlegt in Kurs in Landeswährung, Ausschüttungen und Währung für 30 Tage, 90 Tage, ein und fünf Jahre. Kurs, Ausschüttung und Währung multiplizieren sich; zerlegt wird deshalb auf der logarithmischen Skala, danach werden die Teile anteilig auf die echte Veränderung umgelegt. So ergeben sie immer genau die Summe.
  Beispiel: Japan brachte in fünf Jahren 57,3 %; der schwache Yen kostete davon 36,8 Punkte.
- Weltmarkt, STOXX Europe 600, S&P Europe 350 und Schwellenländer enthalten viele Währungen; ihr Anteil steckt ausdrücklich im Kurs. Der Taiwan-Dollar kommt über FRED, weil ihn die EZB nicht führt; der saudische Riyal ist fest an den Dollar gebunden (3,75).
- **USA:** Der Kurs teilt sich über ein und fünf Jahre in Gewinne und Bewertung. Die Gewinne sind die **aller** US-Unternehmen (`CP`) und enden ein bis zwei Quartale früher; beides steht auf der Seite.
- **Was steckt drin? (`Compositions`):** zehn größte Firmen, Branchen, bei Sammelfonds Länder, aus der Fondsdatei ohne Bargeld und Terminkontrakte. Aktiengattungen derselben Firma zählen zusammen. „Gestreut wie N gleich große“ ist der Kehrwert der Summe quadrierter Gewichte. Der Nasdaq 100 kommt als Index von FRED und hat keine Ausschüttungen; seine Firmen stammen aus dem Fonds IQQ.
- **Wirtschaft je Land:** Frühindikator (100 = langjähriges Mittel; über 100 und steigend „Aufschwung“, über 100 und fallend „Abkühlung“, darunter „Abschwung“ oder „Erholung“), Inflation, Zinsen für zehn Jahre und einen Tag, Arbeitslosigkeit. Älter als sechs Monate wird nicht gezeigt. Für Taiwan und Hongkong hat die OECD nichts; für den Euroraum gibt es keinen Frühindikator.
- **Lager:** Öl und Gas gegen dieselbe Woche der fünf Vorjahre, Ernten gegen die zehn Jahre davor, angezeigt als Tage Verbrauch. Für Metalle und Kakao fehlt eine freie Quelle.

### Steckbriefe (`AssetProfiles`, `Assets/Profiles/*.json`, `asset-profile`)

Jeder der 42 Aktienmärkte und 14 Rohstoffe sowie die beiden Gesamtwerte haben einen Steckbrief: was es ist, höchstens drei Gründe für und gegen den Kurs, was gerade zählt, bei Rohstoffen auch, wie man sie halten kann. Die Texte beruhen auf einer Webrecherche vom 28.12.2026, vor allem auf dem Ausblick der OECD vom Dezember 2026, dem US-Geologiedienst (USGS), dem US-Agrarministerium (USDA) und Branchenberichten. Gelesen wurden Auszüge aus Suchergebnissen, nicht jeder Bericht im Ganzen. Aussagen zur Zusammensetzung sind mit den Fondsdateien von iShares abgeglichen. Was stützt und drückt, ist die übliche Lesart und nicht zurückgerechnet; die Steckbriefe gehen weder in die Lage noch in die Prognose ein.

Einmal im Jahr zu prüfen, am besten nach dem Dezember-Ausblick der OECD. Laufende Zahlen gehören nicht hinein, sie stehen darunter.

### Termine (`MarketCalendar`, `GET /api/market/calendar`, `next-dates`)

Die Tage für 2027 sind von Hand eingetragen, Stand 28.12.2026:

| Termin | Quelle | Uhrzeit vor Ort |
| --- | --- | --- |
| Zinsentscheid der Fed | [Federal Reserve](https://www.federalreserve.gov/monetarypolicy/fomccalendars.htm), geändert am 12.11.2026 | 14:00 New York |
| Zinsentscheid der EZB | [EZB](https://www.ecb.europa.eu/press/calendars/mgcgc/html/index.en.html) | 14:15 Berlin |
| US-Inflation, US-Arbeitsmarkt | [BLS](https://www.bls.gov/schedule/2027/home.htm) | 8:30 New York |
| Treffen der OPEC+ | [OPEC](https://www.opec.org/pr-detail/628-29-november-2026.html), 06.06.2027 oder früher | offen |
| Öllager, Gaslager der USA | EIA, [Öl](https://www.eia.gov/petroleum/supply/weekly/schedule.php) mittwochs, [Gas](https://ir.eia.gov/ngs/schedule.html) donnerstags | 10:30 New York, in Feiertagswochen an einem anderen Tag um 12:00 |
| Ernteschätzung (WASDE) | [USDA](https://www.usda.gov/about-usda/general-information/staff-offices/office-chief-economist/commodity-markets/wasde-report) | 12:00 New York |

Die Sitzung der Fed am 26. und 27.10.2027 fehlt mit Absicht: Dort geht es nur um die Strategie, ein Zinsentscheid ist nicht geplant. Die Uhrzeiten der Zinsentscheide sind die üblichen und nicht eigens für 2027 bestätigt. Kennt die App für einen Termin keinen künftigen Tag mehr, sagt sie das und schätzt keinen. **Jedes Jahr im Dezember** die neuen Tage eintragen (`Entries`, `Checked`, `Weekly`). Dass Kurse an solchen Tagen stärker schwanken, ist bekannt, aber hier nicht nachgemessen.

### Vergleich (`GET /api/market/table`, `market-table`)

Alle Aktienmärkte mit Jahresrendite, Ausschüttung samt Rang in der eigenen Geschichte, Zins für zehn Jahre samt Änderung in sechs Monaten und Gleichlauf: Korrelation der Wochenrenditen in Euro mit dem MSCI World über drei Jahre. Der Rang der Ausschüttung ist eine Einordnung; ob er früher half, steht unter [Fach-Indikatoren](23-fach-indikatoren.md).

## Beiträge von Telegram (`TelegramSource`, `/api/social`)

- **Weg:** die öffentliche Vorschau eines Kanals (`t.me/s/name`), wie sie jeder Browser ohne Konto zeigt. Kein Schlüssel, keine Kosten. Kanäle ohne Vorschau und geschlossene Gruppen lassen sich nicht lesen. Ändert Telegram den Aufbau der Seite, muss `TelegramSource` angepasst werden.
- **Kanäle:** Beim ersten Start stehen `@WatcherGuru` und `@bloomberg` bereit, beide von Telegram bestätigt. Vorgegeben wird nur, wessen Betreiber nachweislich der echte ist (ausdrücklicher Wunsch); welche Namen deshalb fehlen, steht unten. Bis zu zehn sind möglich. Beim Verwalten steht je Kanal, ob Telegram ihn bestätigt hat (`SocialAccount.Verified`).
- **Abruf:** solange Startseite, Prognose oder die Ansicht „Meldungen“ offen ist, je Kanal höchstens alle 5 Minuten, beim ersten Mal drei Tage zurück und höchstens drei Seiten. Weitergeleitete Beiträge und Bilder ohne Text fehlen. Mit den echten Kanälen geprüft am 27.12.2026.
- **Nicht für die KI:** Die [Bedingungen von Telegram](https://telegram.org/tos/content-licensing) untersagen, Inhalte für KI auszulesen oder zu verwenden. Beiträge von Telegram gehen deshalb nie an eine KI; `SocialService.ForAiAsync` liefert nur X, ein Test sichert das ab.
  Eingeordnet werden sie mit festen Wortregeln auf deinem Rechner. In die Prognose geht höchstens eine Zahl je Tag ein, nie ein Text.
  Gelesen wurden die Bedingungen nur in Auszügen, weil `telegram.org` aus der Entwicklungsumgebung gesperrt ist. Sie wenden sich auch allgemein gegen massenhaftes Auslesen; die App ruft nur wenige Seiten für die eigene Anzeige ab.

## Direkt von der Quelle (`OfficialFeeds`, `FeedSource`)

Notenbanken melden ihre Entscheidungen selbst, schneller und verlässlicher als jeder Kanal. Die App liest ihre öffentlichen Listen (RSS), ohne Konto und kostenlos. Unter „Quellen verwalten“ lassen sie sich abschalten.

- **US-Notenbank:** nur die Liste zur Geldpolitik. **EZB:** Pressemitteilungen und Pressekonferenzen; Reden und Interviews einzelner Mitglieder bleiben draußen, weil sie Meinungen sind.
- Jede Quelle höchstens alle 10 Minuten, beim ersten Mal drei Tage zurück. Fällt eine aus, laufen die anderen weiter. Verweise, die von der Seite der Quelle wegführen, werden verworfen.
- Eine neue Quelle kommt nur dazu, wenn sie ihre Liste selbst veröffentlicht und die Weiterverwendung erlaubt ([32](32-konformitaet.md), Abschnitt 5).

**Geprüft und nicht vorgegeben (30.12.2026):**

| Name | Warum nicht |
| --- | --- |
| Ash Crypto (Telegram) | von Telegram nicht bestätigt, mischt Meldungen mit Meinung. Mit #167 entfernt, samt gespeicherten Beiträgen |
| FinancialJuice | Der Kanal `t.me/financialjuice` nennt sich selbst eine automatische Kopie „ohne Verbindung“ zum Anbieter. Die eigene Liste von FinancialJuice ist öffentlich, aber die [Nutzungsbedingungen](https://www.financialjuice.com/tos.aspx) untersagen Sammeln und Anzeigen ohne schriftliche Erlaubnis. Über X mit eigenem Zugang möglich |
| Walter Bloomberg (`t.me/walter_bloomberg`, auf X `DeItaone`) | anonymer Betreiber, hat nichts mit Bloomberg zu tun |
| The Kobeissi Letter (`t.me/KobeissiLetter`) | letzter Beitrag im Mai 2024, auf der eigenen Seite nicht genannt. Dort steht nur das X-Konto `KobeissiLetter`; das wird beim Einrichten von X vorgeschlagen |
| Glassnode (`t.me/glassnode`) | von Telegram nicht bestätigt; ob er echt ist, ließ sich nicht nachsehen, weil die Seite von Glassnode automatische Abrufe abweist |
| `t.me/BloombergOfficial` | kleiner russischer Kanal, nicht Bloomberg. Der echte heißt `@bloomberg` |
| US-Börsenaufsicht (SEC, RSS) | verlangt bei jedem Abruf Kontaktdaten |

## Meldungen einordnen (`Application/News`, `GET /api/news/{Kürzel}`)

Aus den Beiträgen der Kanäle macht die App Meldungen mit Thema, üblicher Lesart, genannten Coins und der Kursbewegung seither. Sie stehen auf der Startseite („Was gerade passiert“), in der Prognose („Nachrichten und die nächsten Tage“) und vollständig unter „Meldungen“.

- **Nachricht oder Meinung (`NewsReader`):** Als Nachricht zählt nur, was der Kanal selbst so kennzeichnet („JUST IN“, „BREAKING“ und Ähnliches) und nicht nach Werbung aussieht. Bei Redaktionen (`Newsrooms`: Bloomberg) und Notenbanken ist jeder Beitrag eine Nachricht, außer Werbung wie „LIVE NOW“. Alles andere steht unter „Meinungen & Werbung“.
- **Thema:** Angriffe & Pannen, Krieg & Zölle, Zinsen & Geld, Gesetze, Große Käufer, Wirtschaft, Kurs, Sonstiges, in dieser Rangfolge. Die Ursache geht dem Kurs vor.
- **Lesart:** „eher gut“ oder „eher schlecht für Kurse“ nur bei eindeutigen Wörtern (z. B. „cuts rates“, „military strike“). Verneinungen, Warnungen und Vermutungen bleiben offen, ebenso Gesetze, Angriffe und Käufe ohne Bezug zu Krypto. Wortregeln irren sich; deshalb steht die gemessene Kursbewegung daneben.
- **Dieselbe Meldung** aus zwei Kanälen binnen zwölf Stunden erscheint einmal, mit beiden Quellen. Oben steht immer die schnellste.
- **Derselbe Vorgang** (`NewsBuilder.Stories`): Berichtet ein anderer Kanal später über dasselbe Ereignis, hängt seine Meldung unter der schnellsten („Eine weitere Meldung dazu“). Nötig sind drei gemeinsame Wörter und die Hälfte der kürzeren Meldung. Für Lage und Prognose zählt weiter jede einzeln.
  Gemessen an 395 Beiträgen dreier Kanäle seit dem 19.12.2026: 12 solche Paare zwischen Kanälen, alle zum selben Ereignis. Wortregeln übersehen Vorgänge, die ganz anders formuliert sind.
- **Ein Kanal wiederholt sich** nur, wenn eine Meldung ganz in der anderen steckt (`Repeats`). Vorher galten auch ähnlich klingende als doppelt, und so fielen Zahlenreihen wie „Rohöl …“ und „Benzin …“ weg.
- **Kursbewegung:** aus Stundenkerzen, für den genannten Coin, sonst für Bitcoin. Sie zeigt, was seither geschah, nicht, dass die Meldung der Grund war.
- **Auswahl auf der Startseite:** Coins, Zinsen und alles mit klarer Lesart zuerst; jeder Tag Alter kostet eine Stufe. Eigene Coins spielen bewusst keine Rolle ([32](32-konformitaet.md)).
- **Kein X:** Der Hintergrundabruf fragt nur Telegram und die Notenbanken, weil X jeden Beitrag berechnet. Was unter „Meldungen“ von X geladen wurde, zählt mit.
- **Gespeichert** wird je abgeschlossenem Tag die Lage von −1 bis 1 (Reihe `news-balance`), auch nachdem die Beiträge nach 30 Tagen gelöscht sind. Wozu: `docs/12-prognose.md`.

Geprüft mit den echten Kanälen am 28.12.2026: 24 Beiträge aus drei Tagen, davon 13 als Nachricht erkannt.

## Beiträge von X (`Application/Social`, `/api/social`)

- **Weg:** nur die offizielle Schnittstelle (Version 2) mit deinem eigenen Bearer Token; die Seiten von X auszulesen verbieten deren Bedingungen. Vorgeschlagen sind `@WatcherGuru`, `@financialjuice`, `@KobeissiLetter` und `@KryptoWolfGER`; bis zu zehn Konten sind möglich.
  FinancialJuice und The Kobeissi Letter verlinken ihre Konten auf der eigenen Seite. Bei den beiden anderen ist nicht geprüft, ob es die gemeinten sind.
- **Kosten:** X rechnet jeden gelesenen Beitrag ab, laut mehreren Übersichten vom Dezember 2026 etwa 0,005 $ (`SocialService.PostUsd`, jährlich prüfen). Die Tagesgrenze gilt für alle Konten zusammen, Standard 50.
  Die App zählt jeden gelesenen Beitrag (`SocialDays`), auch wenn das Konto später entfernt wird.
- **Abruf:** beim Öffnen der Ansicht „Meldungen“ und vor einer Prüfung durch die KI, je Konto höchstens alle 30 Minuten, nur Neues, ohne Antworten und Weiterleitungen, beim ersten Mal drei Tage zurück. Reicht die Grenze nicht für alles, kommen die neuesten.
- **Speicherung:** Text, Zeitpunkt und Kennung, nach 30 Tagen gelöscht (auch bei Telegram). Beiträge erscheinen als reiner Text mit Verweis auf das Original. Das Barometer beeinflussen sie nicht; zur Prognose siehe „Meldungen einordnen“.
- Mit einem echten Schlüssel wurde der Abruf noch nicht ausgeführt. Aufrufe und Felder stammen aus dem amtlichen Paket `@xdevplatform/xdk` 0.15.0.

## Aussagen (`MarketSignals`)

Die Grenzen sind gängige Faustregeln, keine Ergebnisse einer Optimierung. Fehlt ein Wert, fehlt die Aussage.

| Aussage | positiv | negativ |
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

**Vierjahreszyklus:** positiv vor dem erwarteten Hoch, negativ vor dem erwarteten Tief, sonst neutral. Ist das Fenster für das Tief verstrichen, ohne dass es bestätigt ist, sagt die App genau das.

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
| Aktien | MSCI World, S&P 500, US-Technologie, Europa, Deutschland, Schwellenländer, über Fonds in US-Dollar | vier Bereiche: Konjunktur, Geldpolitik, Bewertung, Ruhe an den Börsen |
| Rohstoffe | Gold, Silber, Öl (Brent), Korb vieler Rohstoffe | vier Bereiche: Dollar und Zinsen, Nachfrage, Angebot und Lager, Stimmung |

- **Rechnung** außer bei Bitcoin: je zur Hälfte Trend und Umfeld. Trend ist der Abstand zum Schnitt der letzten 200 Tage, gemittelt über die Bestandteile; ab ±1 % (Aktien) bis ±4 % (Coins) gilt er als positiv oder negativ. Fehlt das Umfeld, zählt nur der Trend; die Seite nennt bei Aktien und Rohstoffen, was gerade fehlt. Ohne 200 Tage Kurse gibt es keine Lage.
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
