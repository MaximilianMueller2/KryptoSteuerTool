# 14 – Chartanalyse (Muster, Trends, Böden und Hochs)

Die App sucht selbst nach Chartmustern, Kerzenmustern, Trends (HH, HL, LH, LL), Unterstützungen und möglichen Boden- und Top-Zonen, auf Kerzen zu 1 Stunde, 4 Stunden, 1 Tag und 1 Woche.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

- **Indikatoren** (`/markt/krypto/indikatoren`, ganz oben): Kerzenchart für 21 Coins. Der **Überblick** zeigt die Lage in einem Wort und bis zu vier mögliche Fortsetzungen, die **Details** alle Funde mit einblendbaren Ebenen.
- **Prognose** (`/markt/krypto/prognose`, Ansicht „Kaufen & Verkaufen“, Teil „Signale“, „Was zeigt der Kerzenchart?“): alle vier Zeitebenen des gewählten Coins auf einen Blick.
- **Die KI in der Prognose** bekommt dieselben Funde samt Trefferquote ([13-ki-analyse.md](13-ki-analyse.md)).

## Ehrliche Kurzfassung

Von 175 Kombinationen aus Muster, Richtung und Zeitebene war in der Rückrechnung **eine** klar besser als beliebige Einstiege, drei waren leicht besser, 67 hatten zu wenige Fälle. Muster eignen sich dazu,
Kurse für Einstieg, Ziel und Stopp zu finden und eine Lage zu beschreiben. Als alleiniger Grund für einen Trade taugen sie nach diesen Daten nicht. Darum steht die Trefferquote neben jedem Fund, und die Kursspannen
der Prognose werden durch Muster nicht verschoben.

## Kerzen

Binance Spot (`data-api.binance.vision`, `/api/v3/klines`), Paare gegen USDT, das hier als US-Dollar gilt. Die Seite lädt alle 30 Sekunden nach, solange sie sichtbar ist (Prognose: jede Minute); das Backend fragt je Coin und
Zeitebene höchstens alle 45 Sekunden. Die laufende Kerze wird gezeigt, aber nicht ausgewertet. Abgefragt werden nur Coin und Zeitebene. Einstellung: `Bitcoin:BinanceUrl`.

Gerechnet wird auf logarithmischer Skala mit `double`, Abstände in durchschnittlichen Schwankungen (ATR über 14 Kerzen). So gelten dieselben Regeln für ruhige und unruhige Coins und alle Zeitebenen.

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
- **Das Wort:** Überwiegen laufende Theorien nach oben, heißt es „Eher bullish“, nach unten „Eher bearish“, bei Gleichstand „Unklar“. Jede zählt gleich viel, auch die ohne Karte. Es gibt also die Lage wieder und ist keine Wahrscheinlichkeit; für dieses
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

Lädt die Kerzen, rechnet rund eine halbe Minute und schreibt `src/backend/Application/Charting/study.json`, die in die App eingebettet wird. Nach jeder Änderung an den Regeln und sonst jährlich ausführen, danach die Tabellen oben anpassen.

## API

| Aufruf | Inhalt |
|---|---|
| `GET /api/charts/coins` | auswählbare Coins (`ChartService.Coins`) |
| `GET /api/charts/study` | Ergebnis der Rückrechnung |
| `GET /api/charts/{symbol}` | was auf allen vier Zeitebenen gerade gilt |
| `GET /api/charts/{symbol}/{timeframe}` | 1.000 Kerzen mit allen Funden; `timeframe`: `1h`, `4h`, `1d`, `1w` |

`404` bei unbekanntem Coin oder unbekannter Zeitebene, `502`, wenn Binance nicht antwortet.
