# 14 – Chartanalyse (Muster, Trends, Böden und Hochs)

Die App sucht selbst nach Chartmustern, Kerzenmustern, Trends (HH, HL, LH, LL), Unterstützungen und möglichen Boden- und Top-Zonen, auf Kerzen zu 1 Stunde, 4 Stunden, 1 Tag und 1 Woche.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

- **Indikatoren** (`/markt/krypto/indikatoren`, ganz oben): Kerzenchart für 21 Coins. Der **Überblick** zeigt die Lage in einem Wort und bis zu vier mögliche Fortsetzungen, die **Details** alle Funde mit einblendbaren Ebenen.
- **Prognose** (`/markt/krypto/prognose`, Ansicht „Kaufen & Verkaufen“, Teil „Signale“, „Was zeigt der Kerzenchart?“): alle vier Zeitebenen des gewählten Coins auf einen Blick.
- **Aktien und Rohstoffe:** dieselbe Auswertung für 7 Aktienmärkte und 7 Rohstoffe, als aufklappbarer Teil unter Indikatoren („Trend“ → „Patterns & Structure“) und Kursprognose („Kursspannen“ → „Chartanalyse“), dazu eingeklappt je Einzelaktie im Aktien-Check.
- **Die KI in der Prognose** bekommt dieselben Funde samt Trefferquote, bei Aktien und Rohstoffen ohne Kurse, nur als Abstand in Prozent ([13-ki-analyse.md](13-ki-analyse.md)).

**Was ein Muster überholen kann:** Bei Einzelaktien steht über dem Chart, wie viel der Bewegung vom Gesamtmarkt kam und wann die nächsten Quartalszahlen erwartet werden ([38](38-faktoren.md)).

## Ehrliche Kurzfassung

Von 175 Kombinationen aus Muster, Richtung und Zeitebene war in der Rückrechnung **eine** klar besser als beliebige Einstiege, drei waren leicht besser, 67 hatten zu wenige Fälle. Muster eignen sich dazu,
Kurse für Einstieg, Ziel und Stopp zu finden und eine Lage zu beschreiben. Als alleiniger Grund für einen Trade taugen sie nach diesen Daten nicht. Darum steht die Trefferquote neben jedem Fund, und die Kursspannen
der Prognose werden durch Muster nicht verschoben.

Bei Aktienmärkten, Rohstoffen und Einzelaktien fand sich **gar kein** belegter oder möglicher Vorteil: Von 100 Kombinationen mit mindestens 30 Fällen bestand keine die Prüfung (siehe unten). Trefferquoten von Coins stehen dort nie.

## Kerzen

Binance Spot (`data-api.binance.vision`, `/api/v3/klines`), Paare gegen USDT, das hier als US-Dollar gilt. Die Seite lädt alle 30 Sekunden nach, solange sie sichtbar ist (Prognose: jede Minute); das Backend fragt je Coin und
Zeitebene höchstens alle 45 Sekunden. Die laufende Kerze wird gezeigt, aber nicht ausgewertet. Abgefragt werden nur Coin und Zeitebene. Einstellung: `Bitcoin:BinanceUrl`.

Gerechnet wird auf logarithmischer Skala mit `double`, Abstände in durchschnittlichen Schwankungen (ATR über 14 Kerzen). So gelten dieselben Regeln für ruhige und unruhige Coins und alle Zeitebenen.

### Aktien und Rohstoffe: Terminkontrakte bei OKX

Die Fondsdateien enthalten nur Schlusskurse. Eröffnung, Hoch, Tief und Umsatz gibt es frei nur aus Terminkontrakten bei OKX (`/api/v5/market/history-candles`, `Api/Charting/OkxCandles`).

- **Welche Werte:** nur die Kürzel aus `Live` in `AssetCatalog`: S&P 500, Nasdaq 100, Russell 2000, Japan, Taiwan, Südkorea, Brasilien; Gold, Silber, Platin, Palladium, Öl, Erdgas, Kupfer. Einzelaktien nur, wenn OKX den Kontrakt selbst als Aktie kennzeichnet und sein Kurs höchstens 6 % von der Fondsdatei
  abweicht (`StockContracts`). Alle anderen, etwa der DAX, haben keinen Chart, die Seite nennt den Grund.
- **Handelszeiten** (`TradingHours`, `AssetFrames`): OKX handelt rund um die Uhr. Nachts und am Wochenende bewegt sich der Kontrakt mit wenig Umsatz und ohne den Markt dahinter, solche Kerzen fallen weg.

| Kerze | Aktien | Rohstoffe |
|---|---|---|
| 1 Stunde | ihre Mitte liegt zwischen 9:30 und 16 Uhr New York | alles außer Wochenende und täglicher Pause von 17 bis 18 Uhr New York |
| 4 Stunden | aus diesen Stunden zusammengesetzt, ab 9 Uhr, nie über Nacht | ebenso, ab 18 Uhr |
| 1 Tag | nur Handelstage, Tag in UTC wie bei OKX | ebenso |
| 1 Woche | nur aus Handelstagen, ab Montag | ebenso |

- **Feiertage** werden gerechnet: die US-Börsenfeiertage samt Karfreitag und verkürzten Tagen, bei Rohstoffen nur Neujahr, Karfreitag und Weihnachten. Außerordentliche Schließungen kennt die App nicht.
- **Kurslücken:** Der Sprung von Freitag auf Montag bleibt zwischen den Kerzen sichtbar, er löst selbst kein Muster aus. Die Achse lässt die Pausen weg.
- **Aktiensplits** rechnet `StockCloses.Unsplit` auch aus Kerzen heraus.
- **Einheit:** wie auf der übrigen Seite, Indizes in Punkten, alles andere in Euro. Umgerechnet wird die ganze Reihe mit dem heutigen Wechselkurs, sonst würde der Euro Muster erzeugen. Edelmetalle je Unze, dazu der Preis je Gramm.
- **Mindestens 150 abgeschlossene Kerzen**, wie bei Coins. Reicht es nicht, steht dort, wie viele es sind. Am 28.12.2026 fehlten Wochenkerzen überall (Gold 90), Tageskerzen bei Taiwan (143), Brasilien (132), S&P 500 und Nasdaq 100 (je 75).
- **Häufigkeit:** nur bei offener Seite und höchstens alle 45 Sekunden je Kontrakt; danach holt die App nur neue Kerzen. Zwischen zwei Anfragen liegen mindestens 125 ms, nach einer Sperre wartet sie.

## Regeln (`Application/Charting`)

- **Wendepunkte und Trend** (`Structure`): Ein Hoch oder Tief zählt, sobald der Kurs danach mindestens drei Schwankungen zurückläuft. Steigen letztes Hoch und letztes Tief, ist es ein Uptrend, fallen beide, ein Downtrend, sonst keiner.
  Genannt wird der Kurs, dessen Bruch den Trend beendet.
- **Support und Resistance** (`Levels`): mindestens drei Wendepunkte der letzten 300 Kerzen dicht beieinander.
- **Chartmuster** (`PatternFinder`): Die Form allein zählt nicht. Ein Muster gilt mit dem ersten **Schlusskurs** jenseits seiner Linie. Danach verfolgt die App, ob zuerst Ziel oder Stopp erreicht wird. Trifft eine Kerze beides, zählt der Stopp.
  Muster, deren Ziel mehr als eine Verdreifachung oder einen Fall unter ein Drittel verlangt, fallen weg.
- **Kerzenmuster** (`CandleSignals`): nur nach einer passenden Bewegung davor. Hammer und Hanging Man sehen gleich aus und unterscheiden sich allein dadurch. Doji und Spinning Top zeigen Unentschlossenheit und haben keine Richtung.
- **Boden- und Top-Zonen** (`TurnZones`): mindestens vier von sechs Anzeichen zugleich, für Hochs gespiegelt.

| Anzeichen | Boden |
|---|---|
| Überdehnt | im unteren Viertel der letzten 100 Kerzen, nach einer Bewegung von mindestens sechs Schwankungen |
| Momentum dreht | RSI (14) in den letzten fünf Kerzen unter 30, oder tieferer Kurs bei höherem RSI |
| Volumenspitze | in den letzten acht Kerzen mindestens doppelter üblicher Umsatz |
| Lange Dochte | untere Dochte machen mindestens 35 % der letzten fünf Kerzen aus |
| Kein neues Extrem | seit fünf Kerzen kein neues Tief |
| Bekannter Kurs | an einer Unterstützung mit mindestens drei Berührungen |

Bestätigt ist eine Zone, sobald der Kurs sie binnen 20 Kerzen in die erwartete Richtung verlässt; gebrochen, sobald er klar auf der anderen Seite schließt.

## Überblick und Theorien (`chart-theories.ts`)

Der Überblick fasst die Funde einer Zeitebene zusammen, er rechnet nichts Neues.

- **Theorie:** jedes offene Muster, jede noch gültige Boden- oder Top-Zone der letzten 30 Kerzen und jeder ungebrochene Trend. Kann ein Muster in beide Richtungen ausbrechen, werden es zwei Theorien; das Ziel ist dann die größte Höhe des Musters
  ab der Linie. Fehlt eine Richtung ganz, steht dort der nächste frühere Wendepunkt als „Support bricht“ oder „Resistance bricht“.
- **Läuft oder wartet:** Laufende Theorien haben einen durchgezogenen Pfeil, wartende einen gestrichelten über den Kurs, ab dem sie gelten. Für Zonen und Trends ist das Ziel der nächste frühere Wendepunkt. Die Länge eines Pfeils sagt nichts über die Dauer.
- **Karten:** höchstens vier, laufende zuerst; eine Gegenrichtung fällt nie weg. Alle Muster stehen in den Details.
- **Das Wort:** Überwiegen laufende Theorien nach oben, heißt es „Eher positiv“, nach unten „Eher negativ“, bei Gleichstand „Unklar“. Jede zählt gleich viel, auch die ohne Karte. Es gibt also die Lage wieder und ist keine Wahrscheinlichkeit; für dieses
  Abzählen selbst gibt es keine Rückrechnung.
- **Grenze im Satz:** der nächste Kurs, an dem eine der überwiegenden Theorien hinfällig wird.

## Abgleich mit dem „Simple Trading Book“

Alle 64 Seiten sind berücksichtigt. Das Buch nennt für kein Muster eine Trefferquote und keine Quelle.

| Inhalt | In der App |
|---|---|
| Double und Triple Top/Bottom, Head & Shoulders, Wedges, Rectangles, Pennants, Diamonds, Rounding, Cup & Handle, Expanding Triangle, Flags (jeweils samt Gegenstück) | erkannt, mit Ziel und Stopp in Anlehnung an das Buch |
| Bat, AB=CD, Three Drives | erkannt; Punkte müssen die Fibonacci-Verhältnisse mit Spielraum treffen |
| Hammer, Morning Star, Engulfing, Three White Soldiers, Hanging Man, Shooting Star, Evening Star, Three Black Crows, Doji, Spinning Top | erkannt |
| Support und Resistance mit mehreren Berührungen | ab drei Berührungen |
| Einstieg erst nach Ausbruch **und** Rücklauf an die Linie | geprüft, brachte im Mittel keinen Vorteil (siehe unten); gezeigt wird der Ausbruch |
| Umgang mit Angst und FOMO, zyklischer Markt | keine Rechenregel; der Vierjahreszyklus steht in [12-prognose.md](12-prognose.md) |

Ergänzt sind Ascending, Descending und Symmetrical Triangle, Inverted Hammer, Golden und Death Cross, Marktstruktur sowie die Zonen.

## Rückrechnung (`ChartStudy`, Stand 26.12.2026)

Zehn große Coins, bis zu 17.000 Stundenkerzen, 14.000 Kerzen zu 4 Stunden, 5.000 Tage und 1.000 Wochen je Coin. Jeder Fund entsteht nur aus damals bekannten Kerzen (ein Test sichert das ab).

- **Vergleich:** Ein nahes Ziel wird auch ohne Muster oft erreicht. „Sonst“ ist deshalb die Quote mit demselben Abstand zu Ziel und Stopp bei Einstiegen zu beliebigen Zeiten desselben Coins.
- **Ergebnis** nach 0,2 % Gebühren, als Vielfaches des Risikos (R): +0,1 R heißt 10 € Gewinn, wenn der Stopp 100 € gekostet hätte. Finanzierungskosten von Futures und Ausführung zu schlechteren Kursen fehlen.
- **Urteil:** Coins bewegen sich gemeinsam, deshalb zählen Fälle desselben Zeitraums zusammen als einer. „Vorteil belegt“ verlangt mindestens 30 Fälle, drei Standardabweichungen und denselben Vorzug in beiden Hälften des Zeitraums, „Vorteil möglich“ zwei.
  Bei 175 Kombinationen sehen einige allein durch Glück gut aus.

| Gruppe | 1 Stunde | 4 Stunden | 1 Tag |
|---|---|---|---|
| Chartmuster: Ziel erreicht (sonst) | 28,1 % (27,6 %) | 31,3 % (27,0 %) | 36,3 % (28,0 %) |
| Chartmuster: Ergebnis | −0,12 R | +0,09 R | +0,29 R |
| … mit Einstieg erst nach Rücklauf | −0,14 R | +0,06 R | +0,27 R |
| Bat, AB=CD, Three Drives (sonst) | 70,3 % (68,9 %) | 72,3 % (69,6 %) | 79,7 % (67,1 %) |
| Kerzenmuster (sonst) | 42,0 % (41,2 %) | 39,4 % (42,6 %) | 38,7 % (41,6 %) |

| Auffällig | Fälle | Ziel (sonst) | Ergebnis | Urteil |
|---|---|---|---|---|
| Resistance Test, 4 Stunden, abwärts | 580 | 55 % (45 %) | +0,08 R | Vorteil belegt |
| Falling Wedge, 4 Stunden, aufwärts | 183 | 32 % (22 %) | +0,52 R | Vorteil möglich |
| Symmetrical Triangle, 4 Stunden, aufwärts | 250 | 20 % (14 %) | +0,31 R | Vorteil möglich |
| Triple Bottom, 4 Stunden, aufwärts | 38 | 55 % (37 %) | +0,37 R | Vorteil möglich |

Lehren daraus: Auf Stundenkerzen fressen Gebühren jeden Vorteil auf. Chartmuster schneiden auf Tageskerzen am besten ab, je Muster reichen die Fälle dort aber nicht für ein Urteil. Kerzenmuster allein halfen nicht.

**Zonen:** „Gehalten“ heißt, 60 Kerzen lang nicht gebrochen.

| | Bodenzone (sonst) | große Tiefs in einer Zone | Top-Zone (sonst) | große Hochs in einer Zone |
|---|---|---|---|---|
| 1 Stunde | 34 % (27 %) | 303 von 860 | 34 % (30 %) | 219 von 860 |
| 4 Stunden | 32 % (30 %) | 259 von 672 | 29 % (30 %) | 148 von 669 |
| 1 Tag | 46 % (32 %) | 61 von 140 | 30 % (29 %) | 27 von 147 |

Bodenzonen auf Tageskerzen sind also am ehesten brauchbar, Top-Zonen kaum besser als Zufall. Die Mehrzahl großer Wendepunkte lag außerhalb jeder Zone.

Die Regeln der Zonen wurden an denselben Daten einmal nachgebessert (Bestätigung verlangt); ihre Zahlen können dadurch etwas zu gut sein. Die zehn Coins sind heute groß, gescheiterte Coins fehlen.

### Aktienmärkte, Rohstoffe und Einzelaktien (Stand 28.12.2026)

7 Aktienmärkte, 7 Rohstoffe und 58 große US-Aktien, dieselben Regeln und dasselbe Urteil. Jede Zelle nennt Fälle, Ziel erreicht (sonst) und Ergebnis.

| Gruppe | Kerze | Aktienmärkte | Rohstoffe | Einzelaktien |
|---|---|---|---|---|
| Chartmuster | 1 Stunde | 203: 33,0 % (31,5 %), −0,12 R | 1.093: 29,6 % (29,0 %), −0,17 R | 1.709: 30,5 % (30,9 %), −0,06 R |
| Chartmuster | 4 Stunden | 33: 39,4 % (31,7 %), +0,06 R | 273: 34,4 % (28,7 %), +0,14 R | 378: 27,0 % (30,9 %), −0,25 R |
| Chartmuster | 1 Tag | 7 Fälle | 25: 32,0 % (36,8 %), +0,30 R | 63: 33,3 % (29,6 %), −0,19 R |
| Bat, AB=CD, Three Drives | 1 Stunde | 43: 69,8 % (64,3 %), −0,04 R | 215: 68,4 % (69,0 %), −0,12 R | 338: 67,5 % (64,9 %), −0,04 R |
| Bat, AB=CD, Three Drives | 4 Stunden | 13: 46,2 % (62,5 %), −0,47 R | 53: 64,2 % (69,7 %), −0,14 R | 81: 77,8 % (68,1 %), +0,05 R |
| Bat, AB=CD, Three Drives | 1 Tag | 1 Fall | 3 Fälle | 16: 81,2 % (70,9 %), +0,11 R |
| Kerzenmuster | 1 Stunde | 196: 43,4 % (47,5 %), −0,24 R | 1.355: 40,9 % (44,7 %), −0,26 R | 1.503: 46,7 % (46,7 %), −0,09 R |
| Kerzenmuster | 4 Stunden | 33: 54,5 % (47,7 %), +0,01 R | 370: 44,1 % (44,4 %), −0,09 R | 381: 52,2 % (46,3 %), +0,08 R |
| Kerzenmuster | 1 Tag | 12 Fälle | 60: 50,0 % (38,7 %), +0,08 R | 153: 41,8 % (41,7 %), −0,01 R |

| Zone gehalten (sonst) | Aktienmärkte | Rohstoffe | Einzelaktien |
|---|---|---|---|
| Boden, 1 Stunde | 94: 19 % (21 %) | 576: 24 % (24 %) | 1.006: 23 % (26 %) |
| Top, 1 Stunde | 82: 26 % (31 %) | 497: 27 % (27 %) | 909: 27 % (29 %) |
| Boden, 4 Stunden | 23: 9 % (12 %) | 131: 18 % (23 %) | 130: 17 % (18 %) |
| Top, 4 Stunden | 12: 50 % (35 %) | 95: 21 % (29 %) | 98: 32 % (30 %) |

- **Urteil:** Mindestens 30 Fälle hatten 8 Kombinationen bei Aktienmärkten, 41 bei Rohstoffen und 51 bei Einzelaktien. Keine erreichte „Vorteil belegt“ oder „Vorteil möglich“. Alle anderen zeigen „Zu wenige Fälle“.
- **Boden- und Top-Zonen** hielten nicht besser als der Zufall, oft schlechter. Bei wenigen Zonen (Top, 4 Stunden, Aktienmärkte: 12) sagt die Quote nichts.
- **Grenzen:** Fast alle Kontrakte gibt es erst seit 2026, die auf S&P 500 und Nasdaq 100 bei OKX erst seit dem 10.09.2026. Das ist eine einzige Marktphase ohne Krise. Die 58 Aktien sind heute groß und wurden im Nachhinein ausgewählt.

## Was Studien sagen

| Studie | Ergebnis |
|---|---|
| [Lo, Mamaysky, Wang 2000](https://www.nber.org/papers/w7613) | Einige Chartmuster enthalten bei US-Aktien Information; ob sich damit Geld verdienen lässt, zeigt die Studie nicht |
| [Savin, Weller, Zvingelis 2007](https://ideas.repec.org/a/oup/jfinec/v5yi2p243-265.html) | Head & Shoulders sagt bei US-Aktien Überrenditen voraus, taugt allein aber nicht als Strategie |
| [New York Fed, Staff Report 42](https://www.newyorkfed.org/medialibrary/media/research/staff_reports/sr42.pdf) | Handel nach Head & Shoulders war bei US-Aktien nicht profitabel |
| [Marshall, Young, Rose 2006](https://ideas.repec.org/a/eee/jbfina/v30y2006i8p2303-2323.html) | Kerzenmuster ohne Wert bei US-Aktien |
| [Kerzenmuster bei 23 Coins](https://ieeexplore.ieee.org/document/9671826) | 68 Muster geprüft, kaum Nutzen |
| [Cohen 2021](https://ideas.repec.org/a/kap/rqfnac/v57y2021i3d10.1007_s11156-021-00973-6.html) | Bei Bitcoin half unter den geprüften Kerzenmustern nur Engulfing |
| [Gerritsen u. a. 2020](https://research-portal.uu.nl/en/publications/the-profitability-of-technical-trading-rules-in-the-bitcoin-marke/) | Ausbrüche aus einer Handelsspanne hatten bei Bitcoin Aussagekraft |
| [Resta u. a. 2020](https://ideas.repec.org/a/gam/jrisks/v8y2020i2p44-d354452.html) | Bei Bitcoin waren tägliche Signale besser als solche innerhalb des Tages |

Das passt zur Rückrechnung. Zu Bat, AB=CD und Three Drives fand sich keine belastbare Studie. Gelesen wurden überwiegend Zusammenfassungen, nicht jede Studie im Volltext.

## Rückrechnung erneuern

```bash
dotnet run -c Release --project tools/ChartStudy
```

Aktien und Rohstoffe rechnet ein eigener Aufruf. Die Datei nennt je Zeile ein geprüftes Kürzel einer US-Aktie; Aktienmärkte und Rohstoffe kommen aus dem Katalog. Er schreibt `study-stocks.json`, `study-commodities.json` und `study-equities.json`.

```bash
dotnet run -c Release --project tools/ChartStudy -- maerkte kuerzel.txt
```

Der erste Aufruf lädt die Kerzen, rechnet rund eine halbe Minute und schreibt `src/backend/Application/Charting/study.json`, die in die App eingebettet wird. Nach jeder Änderung an den Regeln und sonst jährlich ausführen, danach die Tabellen oben anpassen.

## API

| Aufruf | Inhalt |
|---|---|
| `GET /api/charts/study/{kind}` | Rückrechnung für `stocks`, `commodities` oder `equities` |
| `GET /api/charts/asset/{kind}/{id}` | alle Zeitebenen eines Werts, dazu fehlende mit Grund (`gap`, `missing`) |
| `GET /api/charts/asset/{kind}/{id}/{timeframe}` | Kerzen und Funde einer Zeitebene |
| `GET /api/charts/coins` | auswählbare Coins (`ChartService.Coins`) |
| `GET /api/charts/study` | Ergebnis der Rückrechnung |
| `GET /api/charts/{symbol}` | was auf allen vier Zeitebenen gerade gilt |
| `GET /api/charts/{symbol}/{timeframe}` | 1.000 Kerzen mit allen Funden; `timeframe`: `1h`, `4h`, `1d`, `1w` |

`404` bei unbekanntem Coin oder unbekannter Zeitebene, `502`, wenn Binance oder OKX nicht antwortet. Ein bekannter Wert ohne Kontrakt ist kein Fehler: Die Antwort nennt den Grund.
