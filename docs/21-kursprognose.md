# 21 – Kursprognose für Aktienmärkte und Rohstoffe

Die Seiten `/markt/aktien/prognose` und `/markt/rohstoffe/prognose` nennen Kursspannen für 42 Aktienmärkte samt MSCI World und 14 Rohstoffe samt Korb. **Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung.** Die Prognose für Coins rechnet anders (Zyklus, Einflüsse, Szenarien) und steht in [12](12-prognose.md).

Gemessen sind alle gemeinsamen Zahlen und Tabellen hier an 24 Märkten, die sich wenig überschneiden; die 18 später ergänzten (`Extra`, etwa DAX und Dow Jones) werden angezeigt, zählen aber nicht mit.

Der Grundsatz: Ein Zeitraum erscheint nur, wenn dieselbe Rechnung früher verlässlich traf. Sonst steht dort, dass die App nichts sagen kann.

## Aufbau

- **Auswahl:** `?wert=`, geteilt mit Marktlage und Indikatoren.
- **Ansichten** (`?ansicht=`): Überblick (Kacheln, Trichter, alle Werte im Vergleich), Kursspannen (darin aufklappbar Einflüsse und Trefferquote), günstige Zonen.
- **KI:** Über allen Ansichten steht der Kasten „Prognose mit KI abgleichen“ ([13](13-ki-analyse.md)). Zählt eine Analyse, schaltest du in Überblick und Kursspannen zwischen „Mit KI“ und „App“ um. Alle Trefferquoten auf dieser Seite gelten nur für die App.
- **Aktienmärkte** stehen als Fonds mit Ausschüttungen in den Daten. Ihr Preis je Anteil sagt nichts, deshalb nennt die Seite Prozente gegenüber heute. Rohstoffe haben einen Preis in Euro je üblicher Einheit.
- **Hinweis bei Energie, Industriemetallen und Ernten:** Ein Fonds auf den Rohstoff kann deutlich schlechter laufen als sein Preis.
- Frontend: `pages/outlook` (`outlook-page`, `outlook-chart`, `outlook-moves`, `outlook-compare`, `outlook-record`, `outlook-factors`, Deutungen in `outlook-readings.ts`). Spannen, günstige Zonen und Kacheln teilen sich die Seiten für Coins, Aktien und Rohstoffe (`price-ranges`, `buy-zones` über `BuyModel`, `glance-tiles`).
- `GET /api/market/outlook/{Klasse}` nennt alle Werte mit ihrer Spanne in einem Jahr, `GET /api/market/outlook/{Klasse}/{id}` einen Wert vollständig. Gerechnet wird im Hintergrund, die Seite zeigt sofort den letzten Stand (`AssetForecastService`).

## Berechnung (`Application/Assets/AssetOutlook`)

1. **Kurse:** Schlusskurse in Euro, von Monat zu Monat. Quellen: [11](11-markt.md).
2. **Übliche Bewegung:** Für jeden Monat der Vergangenheit und jeden Wert der Gruppe: Wie weit lief der Kurs in 1, 3, 6, 12, 24, 36 und 60 Monaten, gemessen in seiner damaligen Schwankung? Alle Ergebnisse einer Gruppe ergeben zusammen eine Verteilung.
3. **Breite:** Diese Verteilung mal der heutigen Schwankung des Werts. Auf kurze Sicht zählt die Schwankung der letzten 60 Handelstage, auf lange die der letzten zehn Jahre (Übergang mit e hoch −Jahre).
4. **Mitte:** Bei Aktien steigt sie so, wie alle Märkte zusammen bisher stiegen (zuletzt 7,2 % im Jahr in Euro, mit Ausschüttungen). Bei Rohstoffen gibt es keinen angenommenen Anstieg.
5. **Einflüsse:** nur, was in beiden Zeiträumen half (siehe unten).

Es gibt drei Gruppen: Aktienmärkte; Rohstoffe mit Tageskursen (Gold, Silber, Platin, Palladium, Öl, Gas, Korb); Rohstoffe mit Monatswerten (Industriemetalle und Ernten). Gemeinsam gerechnet trafen die Spannen der Rohstoffe schlechter.

**Verschiedene Annahmen für Aktien und Rohstoffe:** Ein Unternehmen erwirtschaftet Gewinne, ein Barren Gold nicht. Der Anstieg von Gold in den letzten Jahren wird deshalb nicht fortgeschrieben.

### Wann ein Zeitraum gezeigt wird

Für jeden Monat rechnet die App die Prognose nach, die sie damals gestellt hätte, nur mit den damals bekannten Kursen. Gezeigt wird ein Zeitraum, wenn

- der Kurs in 72 bis 88 % der Fälle im 80-%-Bereich lag, beim Wert selbst **und** in der ganzen Gruppe, und
- mindestens vier Zeiträume dieser Länge vorliegen, die sich nicht überschneiden.

Zu enge Spannen fallen damit ebenso durch wie zu weite.

### Günstige Zonen

Dieselbe Rechnung wie bei Coins (`BuyZones`): die günstigsten 10, 5 und 2 % der Tage, gemessen am 200-Week MA. Waren günstige Kurse früher eine Falle, nennt die App keine Zone. Die Chance, eine Zone zu erreichen, kommt aus den tiefsten Kursen früherer Zeiträume.

## Messwerte (28.12.2026)

Zahl der Werte, für die ein Zeitraum gezeigt wird:

| | 1 M | 3 M | 6 M | 1 J | 2 J | 3 J | 5 J |
|---|---|---|---|---|---|---|---|
| Aktienmärkte (25) | 24 | 24 | 25 | 21 | 24 | 16 | 10 |
| Rohstoffe (15) | 13 | 13 | 10 | 8 | 6 | 1 | 0 |

So oft lag der Kurs im 80-%-Bereich, je Gruppe:

| | 1 M | 3 M | 6 M | 1 J | 2 J | 3 J | 5 J |
|---|---|---|---|---|---|---|---|
| Aktienmärkte | 80 % | 81 % | 80 % | 78 % | 80 % | 83 % | 81 % |
| Rohstoffe, Tageskurse | 81 % | 80 % | 79 % | 76 % | 74 % | 72 % | 56 % |
| Rohstoffe, Monatswerte | 79 % | 80 % | 79 % | 79 % | 77 % | 64 % | 59 % |

So weit lag der Kurs in der Hälfte der Fälle höchstens neben der Mitte:

| | 1 M | 3 M | 6 M | 1 J | 2 J | 3 J | 5 J |
|---|---|---|---|---|---|---|---|
| Aktienmärkte | 3 % | 5 % | 8 % | 12 % | 16 % | 18 % | 21 % |
| Rohstoffe, Tageskurse | 5 % | 8 % | 12 % | 18 % | 29 % | 40 % | 54 % |
| Rohstoffe, Monatswerte | 4 % | 8 % | 11 % | 17 % | 23 % | 29 % | 35 % |

Tiefste Kurse unterwegs, angekündigt mit 50, 25 und 10 %: bei Aktien trafen sie auf ein Jahr in 46, 18 und 8 % der Fälle ein, bei Rohstoffen in 51, 23 und 8 %.

## Geprüfte Einflüsse

Fehler der Spannen gegenüber der Rechnung ohne den Einfluss, erste Hälfte der Jahre / zweite Hälfte (geteilt beim Jahr 2014). Unter 1 ist besser. Ein Einfluss zählt nur, wenn er in **beiden** Hälften hilft.

| Einfluss | Gruppe | 3 Monate | 1 Jahr | Ergebnis |
|---|---|---|---|---|
| 200-Week MA | Rohstoffe, Monatswerte | 0,994 / 0,999 | 0,974 / 0,983 | **zählt**, zur Hälfte |
| Öllager der USA (Euro, geteilt bei 2016) | Öl | ohne Wirkung | 0,957 / 0,957 | **zählt**, zur Hälfte, sechs Monate bis zwei Jahre |
| 200-Week MA | Aktienmärkte | 1,004 / 0,999 | 1,067 / 0,990 | half erst ab 2014, zählt nicht |
| 200-Week MA | Rohstoffe, Tageskurse | 1,001 / 0,999 | 1,001 / 0,998 | ohne Wirkung |
| Schnitt von zehn Jahren | Rohstoffe, Monatswerte | 0,995 / 0,992 | 0,995 / 0,952 | hilft, misst aber dasselbe wie der 200-Week MA |
| Schnitt von zehn Jahren | Aktienmärkte | 1,000 / 1,001 | 0,984 / 1,002 | half nur vor 2014 |
| 200-Day MA | alle drei | 0,999 bis 1,009 | 1,000 bis 1,048 | zählt nicht |
| Drawdown | alle drei | 1,000 bis 1,007 | 1,000 bis 1,041 | zählt nicht |
| 12-Month Momentum | alle drei | 1,000 bis 1,007 | 1,000 bis 1,030 | zählt nicht |
| Eigener Anstieg je Markt statt des gemeinsamen | Aktienmärkte | schlechter | schlechter | zählt nicht |

Der Zug zum 200-Week MA wird aus den damals bekannten Kursen geschätzt und nur zur Hälfte angesetzt, weil wenige unabhängige Fälle dahinterstehen.

**Zinsen, Konjunktur, Kredit, Dollar, Rohstoffe, Politik und Bewertung** sind am 30.12.2026 geprüft (33 Faktoren, einzeln und gemischt): Keiner half in beiden Hälften, auch nicht mit Gewichten. Messwerte und Abgleich in [38](38-faktoren.md), auf der Seite unter „Alle geprüften Faktoren“.

**Lager, Kosten, Terminkurve, Wetter und Wetten der Spekulanten** bei Rohstoffen sind am 01.01.2027 geprüft. Es zählt nur der Stand der **Öllager bei Öl** (`StockEffects`), zur Hälfte und nur für sechs Monate bis zwei Jahre; in der Tabelle steht er mit eigener Teilung der Jahre.

Nach jeder Änderung an der Rechnung oder den Einflüssen: diese Tabellen neu messen und `factorsOf` in `outlook-readings.ts` anpassen.

**Chartanalyse:** Der Teil „Chartanalyse“ unter „Kursspannen“ zeigt laufende Muster ([14](14-chartanalyse.md)). Er verschiebt keine Spanne, weil kein Muster einen belegten Vorteil hatte.

## Grenzen

- **Aktienmärkte fallen gemeinsam.** 25 Märkte sind nicht 25 unabhängige Fälle; die Trefferquoten sehen dadurch sicherer aus, als sie sind.
- **Die Messwerte der Einflüsse** stammen aus Rechenskripten außerhalb des Repositorys. Trefferquoten, Fehler und die Auswahl der Zeiträume rechnet die App selbst.
- **Nur Märkte, die es heute noch gibt,** stecken in den Daten. Das lässt Aktien etwas besser aussehen.
- **Platin und Palladium** haben noch zu wenig Geschichte und deshalb keine Prognose.
- **Monatswerte** sind Durchschnitte und erscheinen verspätet; die Prognose beginnt am letzten bekannten Monat.
- Die Spanne sagt nichts über Ursachen. Ein Krieg oder eine Zinswende steckt nur in der üblichen Schwankung.
