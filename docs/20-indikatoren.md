# 20 – Indikatoren für Krypto, Aktien und Rohstoffe

Die Seiten `/markt/krypto/indikatoren`, `/markt/aktien/indikatoren` und `/markt/rohstoffe/indikatoren` rechnen dieselben bekannten Indikatoren für 19 Coins, 42 Aktienmärkte samt MSCI World und 14 Rohstoffe samt Korb. **Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung.**

Gemessen sind alle gemeinsamen Zahlen und Tabellen hier an 24 Märkten, die sich wenig überschneiden; die 18 später ergänzten (`Extra`, etwa DAX und Dow Jones) werden angezeigt, zählen aber nicht mit.

Das Besondere ist das **Zeugnis** (Track Record): Zu jedem Signal steht, ob es früher half. Was Bitcoin zusätzlich hat (On-Chain, Zyklus, Liquidationen), beschreibt [09](09-bitcoin.md); Bewertung, Stimmung, Umfeld und Jahreslauf für Aktien und Rohstoffe stehen in [23](23-fach-indikatoren.md).

## Aufbau

- **Auswahl:** `?wert=` bei Aktien und Rohstoffen, `?coin=` bei Krypto. Die Wahl gilt auch für Marktlage und Kursprognose und bleibt im Browser (`core/navigation/chosen-value.ts`, `ks-wert-{Klasse}`). Unbekannte Werte fallen auf den ersten Wert der Klasse zurück.
- **Ansichten** (`?ansicht=`): Überblick (mit Track Record), Bewertung (Valuation & Risk), Trend (mit Momentum und Monthly Returns oder Seasonality), Stimmung & Umfeld (Sentiment und Macro, nur Aktien und Rohstoffe). Der Überblick beginnt mit den Signalen, die gerade anschlagen, bewährte zuerst.
- **Bitcoin** behält seine Seite; Momentum, Track Record und die anschlagenden Signale kommen aus derselben Rechnung wie bei allen anderen. Verweise auf Ansichten, die es nur für Bitcoin gibt, wählen Bitcoin.
- Frontend: `pages/indicators` (`indicator-page` mit Auswahl, `value-indicators` mit den Ansichten, `value-readings.ts` für Werte im Überblick, `value-charts.ts` für Schaubilder, `signal-texts.ts` für Namen und Belege).

## Berechnung (`Application/Assets/TrendIndicators`)

Alles aus Schlusskursen; Aktien und Rohstoffe in Euro, mit Ausschüttungen, soweit bekannt (siehe [11](11-markt.md)), Coins in US-Dollar. Fehlt Geschichte, bleibt der Wert leer und wird nie geschätzt.

| Indikator | Rechnung |
|---|---|
| 50-Day MA, 200-Day MA, 200-Week MA | einfacher Schnitt; eine Woche hat bei Coins sieben, sonst fünf Handelstage |
| Golden Cross | 50-Day MA über dem 200-Day MA |
| 12-Month Momentum | Veränderung gegenüber dem Kurs vor einem Jahr |
| Relative Strength | Vorsprung in 90 Tagen vor Bitcoin, MSCI World bzw. S&P GSCI |
| RSI, Weekly RSI | 14 Tage bzw. 14 Wochen, Glättung nach Wilder |
| MACD | 12, 26 und 9 Tage, in Prozent des Kurses, damit Werte vergleichbar sind |
| Bollinger Bands | 20 Tage, zwei Standardabweichungen |
| Mayer Multiple | Kurs geteilt durch den 200-Day MA |
| Drawdown | Abstand vom höchsten Schlusskurs der letzten zwölf Monate |
| Volatility | Schwankung der letzten 30 Tage, aufs Jahr hochgerechnet |

Industriemetalle und Landwirtschaft gibt es nur als Monatsmittel: Dort bleiben 10-Month MA, Momentum, Drawdown und Monthly Returns, mit eigenem Zeugnis.

## Zeugnis (`SignalRecords`)

1. Für jeden Tag, an dem ein Signal anschlug, zählt das folgende Jahr. Verglichen wird mit einem beliebigen Jahr **desselben** Werts, logarithmisch gerechnet.
2. Zwei getrennte Zeiträume: Aktien und Rohstoffe bis 2010 und ab 2011, Krypto bis 2020 und ab 2021.
3. **Half in beiden Zeiträumen:** In beiden lief es in mindestens zwei Dritteln der Werte wie erhofft und im Mittel mindestens einen Punkt besser (bei Warnungen schlechter). **Uneinheitlich:** nur in einem. **Half nicht:** in keinem.
4. **Zu wenig Geschichte:** weniger als drei Werte oder weniger als drei Folgejahre, die sich nicht überschneiden, in einem der Zeiträume.

Der ganze Markt (MSCI World, S&P GSCI) zählt bei Aktien und Rohstoffen nicht mit, weil er aus den übrigen besteht. Bei Coins gelten andere Schwellen (Drawdown 70 % statt 30 %, Mayer Multiple 2,4 statt 1,2), weil sie stärker schwanken.

### Ergebnis (28.12.2026)

Vorsprung im Folgejahr in logarithmischen Punkten, in Klammern die Werte, bei denen es besser lief. Die App rechnet laufend neu und zeigt gewöhnliche Prozent.

| Signal | Aktien bis 2010 | ab 2011 | Rohstoffe bis 2010 | ab 2011 | Krypto bis 2020 | ab 2021 |
|---|---|---|---|---|---|---|
| Mayer Multiple tief (unter 0,8) | **+20,4 (21/22)** | **+29,3 (14/14)** | **+28,9 (3/3)** | **+11,1 (2/3)** | −26,0 (3/12) | −0,2 (10/19) |
| Mayer Multiple hoch (Warnung) | −0,3 (10/19) | −8,0 (4/16) | **−22,1 (0/4)** | **−4,0 (1/4)** | **−82,7 (0/8)** | **−28,7 (4/15)** |
| Weit unter dem Jahreshoch | **+18,4 (22/22)** | **+26,6 (14/14)** | +14,4 (3/3) | +3,0 (2/4) | −54,4 (2/10) | +20,2 (13/17) |
| Unter dem 200-Week MA | **+14,0 (22/22)** | **+12,2 (19/20)** | zu wenig | +6,1 (3/4) | **+73,6 (6/6)** | **+43,5 (16/17)** |
| Weekly RSI unter 30 | +0,5 (11/21) | +20,9 (20/20) | zu wenig | +11,8 (2/4) | −55,4 (1/4) | zu wenig |
| Weekly RSI über 70 (Warnung) | +3,3 (12/22) | −5,6 (3/24) | −33,3 (0/4) | −7,1 (2/4) | −46,6 (2/11) | −12,5 (9/19) |
| RSI unter 30 | −8,8 (2/22) | +7,9 (24/24) | **+5,5 (3/3)** | **+3,7 (3/4)** | −15,1 (5/13) | +10,3 (13/19) |
| RSI über 70 (Warnung) | +4,4 (19/22) | −3,9 (2/24) | −10,4 (1/4) | −0,3 (2/4) | −23,3 (3/12) | −1,5 (8/19) |
| Über dem 200-Day MA | +2,1 (16/22) | −2,3 (0/24) | −7,3 (1/4) | −1,0 (2/4) | +4,0 (5/13) | −8,5 (6/19) |
| Golden Cross | +1,3 (14/22) | −2,2 (1/24) | −8,9 (1/4) | +0,1 (3/4) | +7,2 (6/13) | −8,7 (3/19) |
| MACD über der Signallinie | +0,8 (21/22) | 0,0 (9/24) | −1,8 (0/4) | −0,2 (1/4) | +1,7 (11/18) | +1,8 (13/19) |
| 12-Month Momentum | +0,8 (13/22) | −3,0 (0/24) | −9,3 (1/4) | −1,9 (2/4) | +3,8 (6/12) | −21,5 (0/19) |

Fett: half in beiden Zeiträumen. Bei Monatswerten half keines der vier Signale.

**Abweichung vom Konzept:** Der Weekly RSI unter 30 half in der Messung für [17](17-markt-konzept.md) bei Aktien in beiden Zeiträumen, hier nur ab 2011. Auswahl der Märkte und Zeitraum unterscheiden sich (dort 32 Reihen, meist ab 1996, hier 24 Märkte ab 1999 in Euro). Ein Ergebnis, das an solchen Einzelheiten hängt, ist nicht verlässlich; die App zeigt „uneinheitlich“.

### Grenzen

- **Wenige unabhängige Fälle.** Die Werte fallen gemeinsam, die Signale häufen sich in wenigen Krisen. „22 von 22“ ist deshalb viel weniger Beleg, als es klingt. Die Seite sagt das.
- **Viele Signale, wenige Treffer:** Bei 16 geprüften Signalen je Klasse kann eines auch zufällig in beiden Zeiträumen passen. Bei Rohstoffen beruht das Zeugnis auf nur drei bis vier Werten.
- **Nur Überlebende:** Coins und Märkte, die verschwanden, fehlen. Das schönt positive Signale nach starken Einbrüchen, bei Coins besonders.
- Trendsignale sagen nicht, wohin es geht; sie begrenzen Verluste (siehe [17](17-markt-konzept.md)). Das misst das Zeugnis nicht.

## API

- `GET /api/market/indicators/{crypto|stocks|commodities}`: Werte der Klasse mit anschlagenden Signalen, Zeugnisse (`records`, für Monatswerte `monthRecords`) und Werte ohne Kurse (`missing`).
- `GET /api/market/indicators/{Klasse}/{id}`: Schlusskurse, Linien und Monatsrenditen eines Werts. Unbekanntes ergibt `404`.

Beide lesen nur gespeicherte Kurse und warten nie auf eine fremde Quelle. Ergebnisse gelten zehn Minuten, mit Lücken 20 Sekunden (`IndicatorCache`). Nichts davon geht an die KI.
