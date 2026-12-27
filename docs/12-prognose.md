# 12 – Prognose (Bereich „Markt“, Reiter „Prognose“)

Was hält die Vergangenheit für wahrscheinlich, und wie oft lag jede Methode bisher richtig? Grundlage sind die Tagesschlusskurse der Indikatoren (`docs/09-bitcoin.md`), für „Boden oder Top?“ zusätzlich Kerzen von Binance.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

`GET /api/forecast/{Kürzel}` liefert alles zusammen (`ForecastService`), `GET /api/forecast/coins` die wählbaren Coins; ohne mehr als vier Jahre Kurse kommt 204. Neu gerechnet wird nur, wenn sich die Kursreihe geändert hat.

## Aufbau der Seite

Oben stehen der Coin und die Ansichten, darunter immer nur eine davon (`?ansicht=` in der Adresse, `core/navigation/current-view.ts`). Ansichten ohne Inhalt für einen Coin fehlen.

**Überblick**

- **Drei Karten:** Tief (oder Hoch) dieses Zyklus mit der Chance, dass es das schon war, das nächste Hoch, das Tief danach. Jeweils mit Zeitraum und Spanne.
- **Wann kaufen, wann verkaufen?** Wochenkerzen mit Kaufbereichen am Tief und Verkaufsbereichen am Hoch des Zyklus, dazu dessen Phasen (nur Bitcoin).
- **Schaubild** ab 2017 bis über das übernächste Tief hinaus, mit Hochs, Tiefs und Halvings.

**Kursspannen**

- **Wo könnte der Kurs stehen?** Balken für 1, 2, 3, 6 und 9 Monate und 1 Jahr, auf Wunsch bis 4 Jahre, dazu die Chance auf einen höheren Kurs. Zuerst steht der Bereich mit 50 %, darunter der weite mit 80 %. Chancen über 95 % nennt die Seite nur „über 95 %“, denn mehr Gewissheit geben vier Zyklen nicht her.
- **Welche Kurse werden erreicht?** Chance je rundem Kurs und Zeitraum.
- **Hat das früher gestimmt?**

**Signale** (nur Bitcoin)

- **Boden oder Top des Zyklus?** Welche klaren Signale gerade anliegen und was früher ein Jahr danach geschah. Der Überblick nennt den Stand in einer Zeile.
- **Fließt Geld in Altcoins?** Stand und Bilanz der Altcoin Rotation.

**Kaufzonen**

- **Kaufzonen:** selten günstige Kurse mit Chance und früherem Ergebnis, dazu tiefe Kurse für Limit-Käufe.
- **Wo wird als Nächstes abgeräumt?** Liquidationsbereiche je Marktphase (nur Bitcoin).

**Einflüsse & KI**

- **Was schiebt den Kurs?** Wirkung jedes Einflusses auf die Mitte nach einem Jahr und nach drei Monaten, auf Wunsch die einzelnen Kennzahlen in ähnlicher Lage (`docs/11-markt.md`).
- **Prognose mit KI prüfen** (`docs/13-ki-analyse.md`).

**Charttechnik**

- **Boden oder Top?** und Elliott-Wellen.

**Rechnung wählen** („Mit KI“, solange eine Analyse aktuell ist, sonst „Beides“ als Vorgabe, „Nur Zyklus“, „Ohne Zyklus“) steht bei Überblick, Kursspannen und Einflüsse & KI. Die Wahl gilt für alle Ansichten.

## Coins

Zur Wahl stehen die Coins der Chartanalyse mit mehr als vier Jahren Kursen, also alle außer SUI und PEPE. Bitcoin nutzt die Reihen der Indikatoren. Für die übrigen lädt `ForecastService` Tageskurse von Coin Metrics
(höchstens alle drei Stunden, gespeichert als `usd-day:{Kürzel}`) und die letzten Tage von Binance (höchstens alle zwei Minuten). Fällt eine Quelle aus, gilt der gespeicherte Stand.

Der Vierjahreszyklus gehört zu Bitcoin, deshalb rechnen andere Coins nur ohne ihn. KI-Prüfung und einzelne Marktkennzahlen gibt es ebenfalls nur für Bitcoin.

## Kursspannen (`PriceOutlook`)

3.000 Verläufe über 1.560 Tage je Rechnung. Der Zufallsgenerator startet mit der Tageszahl, derselbe Tag ergibt also dieselbe Anzeige.

- **Ohne Zyklus (`walk`):** zufällig gezogene Blöcke von 20 aufeinanderfolgenden Tagesrenditen der letzten vier Jahre. Blöcke statt einzelner Tage erhalten ruhige und unruhige Phasen. Vom
  durchschnittlichen Anstieg wird die Hälfte fortgeschrieben; mit dem vollen Anstieg lagen die Spannen im Rückblick zu hoch, ohne Anstieg zu tief. Danach verschieben die Einflüsse (siehe unten) die Verläufe und ziehen sie zusammen.
- **Nur Zyklus (`cycle`, `CycleModel`):** Die Verläufe laufen über die erwarteten Hochs und Tiefs, dazwischen schwanken sie wie üblich.
  - Größe: Jeder Anstieg und jeder Rückgang fiel auf logarithmischer Skala kleiner aus als der vorige. Dieses Verhältnis wird fortgeschrieben.
  - Zeit: Hochs folgen dem bisherigen Abstand zum Halving, Tiefs dem bisherigen Abstand zum Hoch.
  - Streuung: aus den bisherigen Abweichungen, mindestens 0,15 (Verhältnis) und 30 Tage, mit breiten Rändern (Student-t), weil es nur wenige Zyklen gibt.
  - Ist das Zeitfenster vorbei oder die erwartete Größe erreicht, gilt der bisher äußerste Kurs als Wendepunkt; sonst kann er noch über- oder unterboten werden.
- **Beides (`mix`):** je zur Hälfte Verläufe aus beiden Rechnungen, dazu der Abstand zum Halving als Einfluss. Zwei verschiedene Rechnungen zusammen streuen zu breit (90 bis 99 % der früheren Kurse lagen im 80-%-Bereich), deshalb ist die Mischung
  ab 30 Tagen um ein Fünftel enger gezogen.
- „Schon das Tief“ heißt: Der bisher tiefste Tagesschluss wird ein Jahr lang nicht unterboten. „Erreicht“ zählt Verläufe, die einen Kurs an mindestens einem Tagesschluss berühren.

### Rückrechnung (Stand 27.12.2026)

Jeweils nur mit den damals bekannten Kursen.

| Zeitraum | im 80-%-Bereich, Beides | im 80-%-Bereich, ohne Zyklus |
|---|---|---|
| 1 Monat | 80 % | 81 % |
| 2 Monate | 81 % | 81 % |
| 3 Monate | 84 % | 80 % |
| 6 Monate | 87 % | 80 % |
| 9 Monate | 93 % | 79 % |
| 1 Jahr | 91 % | 79 % |
| 2 Jahre | 95 % | 90 % |

Ab sechs Monaten sind die Spannen der Mischung also eher zu breit als zu eng. Verglichen wird sie über den mittleren Fehler der Spannen (Quantilsverlust, logarithmisch, kleiner ist besser) an denselben Tagen seit 17.01.2018:

| Zeitraum | Beides | Nur Zyklus | Ohne Zyklus | nur Schwankung, ohne Einflüsse | zum Vergleich: Beides bis 26.12.2026 |
|---|---|---|---|---|---|
| 1 Jahr | 0,127 | 0,188 | 0,183 | 0,197 | 0,167 |
| 2 Jahre | 0,155 | 0,243 | 0,203 | 0,250 | 0,214 |

Die Zyklus-Regel für sich, jeweils aus Sicht vor dem Wendepunkt:

| Wendepunkt | erwartet | eingetreten |
|---|---|---|
| Tief 2018 | 5.210 $ | 3.190 $ |
| Hoch 2021 | 109.000 $ | 67.500 $ |
| Tief 2022 | 14.900 $ | 15.800 $ |
| Hoch 2025 | 132.000 $ | 125.000 $ |
| Tief 2026 (bisher) | 37.800 $ | 42.800 $ |

**Einordnung:** Seit 2011 gab es nur vier Zyklen; aus so wenigen Fällen folgt keine verlässliche Regel. Die geprüften Zeiträume überlappen sich stark, und Blocklänge, Rückblick, Anteil des Anstiegs und die
hälftige Mischung, ihre Verengung und die Auswahl der Einflüsse stammen aus denselben Jahren; künftig wird der Vorsprung deshalb eher kleiner sein. Für drei und vier Jahre fehlen unabhängige Fälle, deshalb steht dort keine Trefferquote.

## Kauf- und Verkaufsbereiche (`PriceBox`, `price-boxes`)

Wochenkerzen seit 2010 von Bitview (`GET /api/bitcoin/candles`, höchstens alle zehn Minuten geladen; fällt Bitview aus, Binance seit 2017). Die Kästen stehen am Tief (Kaufen) und am Hoch (Verkaufen) des Zyklus, auch wenn dieser Zeitraum schon läuft
und über bereits gezeichneten Kerzen liegt. Rot wird am ehesten erreicht, Grün ist der Best Case.

- **Welche:** der Wendepunkt, der gerade gesucht wird, und der folgende. Das laufende Tief bleibt stehen, bis ein neuer Anstieg es bestätigt.
- **Zeitraum:** vom 10. bis zum 90. Perzentil der gezogenen Wendetage, gerundet auf ganze Monate. Beim gesuchten Wendepunkt (`CycleTurn.Due`) zählt nur, was am vorigen bekannt war; deshalb wandern Zeitraum und Preise nicht mit dem Kurs.
  Fällt der Kurs nach dem Zeitraum noch tiefer, reicht er bis zum Ende dieses Monats.
- **Preise:** beim Hoch zwischen dem 10., 25., 50. und 75. Perzentil, beim Tief zwischen dem 90., 75., 50. und 25.
- **Chance:** Anteil der Verläufe aus „Beides“, die den Bereich bis zum Ende des Zeitraums erreichen. Wurde er darin schon erreicht, nennt die App den Tag. Beim gesuchten Wendepunkt steht zusätzlich die Chance binnen eines Jahres, falls der Zyklus später dreht.
- **Zyklusphasen** (`cycle-years.ts`): nach Kalenderjahren, Jahreszahl geteilt durch vier mit Rest 2 Bärenmarkt, Rest 3 Übergang, sonst Bullenmarkt. Künftige Jahre zeigen die Spanne, in der die Hälfte der Verläufe liegt.

Rückrechnung (27.12.2026), nur mit damals bekannten Kursen, für die Tiefs 2018, 2022 und 2026 (30 bis 330 Tage vorher) und die Hochs 2021 und 2025 (90 bis 1.050 Tage vorher). An 58 von 59 Tagen lag der spätere Wendepunkt im genannten Zeitraum.
Gezählt sind nur Bereiche, die der Kurs damals noch nicht erreicht hatte:

| Bereich | Tiefs: genannt | erreicht | Hochs: genannt | erreicht |
|---|---|---|---|---|
| Rot | 64 % | 22 von 22 | 75 % | 17 von 17 |
| Gelb | 54 % | 30 von 30 | 57 % | 20 von 20 |
| Grün | 29 % | 11 von 33 (nur 2018) | 33 % | 2 von 24 |

Dahinter stehen nur fünf Wendepunkte, viele Tage gehören zum selben. Deshalb hebt die App die Chancen nicht an, sondern nennt den Befund daneben.
Die Kaufzonen (unten) entstehen unabhängig davon aus der Bewertung.

## Einflüsse (`DriverModel`, `OutlookDrivers`)

Gut 30 Kennzahlen gehen zusammengefasst als neun Einflüsse ein. Sie verschieben die Mitte der Spannen und machen sie enger, so weit sie sich früher bewährt haben.

| Einfluss | Kennzahlen (Vorzeichen: üblich bullish) |
|---|---|
| Valuation | − Abstand zum 200-Week MA, − MVRV, − Abstand vom langfristigen Wachstum (Potenzgesetz) |
| Trend & Moving Averages | + Abstand zum 50-Day MA, + Veränderung in 90 Tagen, + 50- zu 200-Day MA (Golden/Death Cross) |
| Fed & Money | + Netto-Liquidität, + Fed-Bilanz, − Dollar, − Realzins, − Änderung des Leitzinses, − Inflation, + M2 |
| Stocks & Economy | + Nasdaq 100 zum 200-Tage-Schnitt, − VIX, + OECD-Frühindikator, − Arbeitslosigkeit über dem Jahrestief, − Rezessionswahrscheinlichkeit |
| Whales & Retail | + Bestand ab 1.000 BTC, + Bestand kleiner Adressen, + Zahl der Adressen |
| Public Attention | + Aufrufe bei Wikipedia, 7 zu 90 und 30 zu 365 Tagen |
| Fear & Greed | − Index: große Angst zählt für steigende, große Gier für fallende Kurse |
| Bottom & Top Signals | halbe Zahl der Boden-Signale − Zahl der Top-Signale (`ClearSignals`, siehe unten), höchstens ±2 |
| Halving Cycle | Abstand zum letzten Halving, Richtung wird gelernt; nur in „Beides“ |

- **Je Kennzahl:** Abstand vom Mittel der bisherigen Werte in Standardabweichungen, höchstens 2, je Tag nur aus Werten, die damals schon veröffentlicht waren. Spätere Korrekturen der Quellen (z. B. M2, Rezessionswahrscheinlichkeit) stecken in der Vergangenheit mit drin.
- **Gelernt** wird je Zeitraum (30 bis 730 Tage) eine lineare Gleichung für den Kursverlauf danach, geteilt durch die Schwankung. Für jeden früheren Tag zählen nur Fälle, deren Ausgang damals feststand.
- **Bremsen gegen Zufallstreffer:** Ein Einfluss darf nur in seiner üblichen Richtung wirken, sonst zählt er 0. Alle Gewichte sind stark gedämpft (Ridge). Ohne diese Bremsen wurde die Rechnung mit allen Kennzahlen deutlich schlechter als ohne.
- **Andere Coins** folgten eher der Bewertung von Bitcoin als ihrer eigenen. Bei ihnen zählen nur diese und das öffentliche Interesse. Der Fehler sank nach einem Jahr im Schnitt um 7 %; bei NEAR stieg er um 13 %.

**Was sich zeigte (Bitcoin, Stand 27.12.2026):**

- Am meisten halfen Bewertung und Halving-Abstand (1 bis 2 Jahre) und das öffentliche Interesse (1 bis 3 Monate): Lag es weit über dem Jahresschnitt, stand Bitcoin 90 Tage später in 68 bis 77 % der Fälle höher, bei sehr geringem in 39 %.
- **Fed-Bilanz:** Seit 2012 stieg Bitcoin aufs Jahr gerechnet um rund 120 %, wenn die Fed Anleihen kaufte, um 90 % bei gleicher und um 50 % bei schrumpfender Bilanz. Vorhersagen ließ sich damit kaum etwas: Von 2022 bis 2025 vervielfachte sich
  der Kurs trotz Abbau, 2026 fiel er trotz Käufen.
- **Fear & Greed:** Unter 25 stand Bitcoin ein Jahr später in 57 % der Fälle höher, üblich waren 64 %. Extreme hielten nie länger als 76 Tage an. Angst allein ist also kein Kaufsignal; das Gewicht ist entsprechend klein.
- Zinsen, Dollar, Liquidität, Aktien, Konjunktur und Wale wechselten ihre Richtung zwischen den Hälften der Geschichte. Sie bleiben in der Rechnung, zählen derzeit aber fast nichts. Ändert sich das, lernt die Rechnung es mit.

**Geprüft und nicht eingerechnet:**

- **US-Wahlen** liegen im selben Vierjahrestakt wie die Halvings und lassen sich davon nicht trennen. Kriege und Gesetze: zu wenige, zu verschiedene Fälle. Dafür gibt es die KI-Prüfung.
- **Altcoin Rotation** und rund 60 weitere Kennzahlen, siehe „Klare Signale“.

## Klare Signale (`ClearSignals`, `clear-signals`)

Ja/Nein-Signale mit festen Grenzen, nur für Bitcoin. „Sehr hoch“ und „sehr niedrig“ messen sich an den vier Jahren davor (über 95 % oder unter 5 % der Tage), weil die Ausschläge von Zyklus zu Zyklus kleiner wurden. Werte aus der Blockchain gelten ab dem Tag danach.

Ein Jahr nach dem Signal stand der Kurs in so vielen Fällen höher (in Klammern getrennte Phasen, mindestens 90 Tage Abstand; üblich waren 77 % bis 2018 und 63 % seit 2019, Stand 27.12.2026):

| Signal | | bis 2018 | seit 2019 |
|---|---|---|---|
| Kurs unter 200-Week MA | Boden | 100 % (2) | 100 % (2) |
| Kurs unter Realized Price (MVRV unter 1) | Boden | 99 % (3) | 100 % (3) |
| Puell Multiple unter 0,5 | Boden | 95 % (3) | 100 % (3) |
| LTH-SOPR unter 1 (Monatsmittel) | Boden | 92 % (4) | 96 % (4) |
| Seller Exhaustion sehr niedrig | Boden | 90 % (7) | 100 % (3) |
| Kurs unter 20-Week MA, MVRV höchstens 120 Tage vorher über 90 % der Tage | Top | 26 % (3) | 17 % (2) |
| Puell Multiple sehr hoch | Top | 11 % (2) | 0 % (1) |
| RHODL Ratio sehr hoch | Top | 0 % (2) | 11 % (1) |
| Altcoin Rotation: Vorsprung großer Altcoins in 90 Tagen über 90 % der Tage | nur Anzeige | 98 % (2) | 8 % (4) |

- **Andere Grenzen:** Bei den Boden-Signalen blieb das Bild gleich (z. B. Puell 0,4 bis 0,6: 85 bis 100 %, MVRV 0,95 bis 1,1: 94 bis 100 %), ebenso beim RHODL. Der hohe Puell Multiple ist empfindlicher: Ab 90 statt 95 % der Tage waren es 40 und 48 %. Die Bilanz rechnet die App selbst mit jedem neuen Tag nach.
- **Nur auf Sicht von etwa einem Jahr:** Nach 90 Tagen stand der Kurs nach Boden-Signalen je nach Signal nur in 52 bis 100 % der Fälle höher.
- **In der Prognose** sank der Fehler von „Beides“ um 1,8 % (1 Jahr) und 1,0 % (2 Jahre). Mit sechs verschiedenen Zufallsreihen gerechnet war er in jedem Zeitraum von 30 Tagen bis 2 Jahren kleiner, um 0,2 bis 1,9 %, „Ohne Zyklus“ um 0,3 bis 2,7 %. Von 100 zeitlich verschobenen Reihen waren 9 in „Beides“ und 25 in „Ohne Zyklus“ mindestens so gut. Das ist ein Hinweis, kein Beweis.
- **Grenzen:** vier Zyklen; mehrere Signale entstehen aus derselben Lage; Signale und Grenzen wurden im Nachhinein ausgewählt. Rund um das Hoch im Oktober 2025 schlug kein Top-Signal an.
- **Andere Coins:** Bei 11 von 14 wurde die Prognose mit den Signalen schlechter. Sie zählen dort nicht.

**Altcoin Rotation.** These: Ist Bitcoin überhitzt, fließt das Geld in Altcoins, danach endet der Zyklus. Geprüft mit bis zu 29 Altcoins; die App nutzt zwölf große mit langer Geschichte (`AltcoinMarket.Established`) und kam zum selben Bild.

- Stand der MVRV im oberen Fünftel der vier Jahre davor, lief der mittlere von 13 Altcoins 180 Tage lang bis 2020 um 16 % besser als Bitcoin, seit 2021 um 18 % schlechter. Untersucht sind nur Coins, die es noch gibt.
- Auf Bitcoin wirkte eine starke Rotation bis 2018 und seit 2019 entgegengesetzt (Tabelle). In der Prognose brachte sie über 30 bis 365 Tage, als Altcoin-Season-Index, Dominanz, ETH/BTC, DOGE/BTC oder zusammen mit einer Überhitzung höchstens 1 %, zusammen mit dem Halving höchstens 0,4 %, teils wurde sie schlechter. Auch Prognosen für Altcoins wurden damit nicht verlässlich besser.

**Weitere geprüfte Kennzahlen (nicht eingerechnet):**

| Kennzahl | Ergebnis |
|---|---|
| Reserve Risk, LTH-SOPR und RHODL als Zahl | sagen zu 90 bis 95 % dasselbe wie die Bewertung |
| Wachstum der Stablecoins, Stablecoin Supply Ratio | Prognose schlechter |
| Zuflüsse zu Börsen, Börsenbestand | Richtung seit 2021 umgekehrt |
| Zinskurve (180 Tage) | half bis 2020, seither nicht |
| National Financial Conditions Index (Veränderung in 90 Tagen) | half „Ohne Zyklus“ bis 9 Monate (1 bis 3 %), brachte „Beides“ bis 9 Monate fast nichts (0 bis 0,6 %) und machte es auf 1 und 2 Jahre um 1,0 und 1,3 % schlechter. Mit den damals veröffentlichten Ständen (ALFRED, 406 Stände seit 2011) war es etwas besser (1 Jahr +0,2 %, 2 Jahre −1,0 %), aber nicht eindeutig |
| Pi Cycle Top | als Signal seit 2019 kein Fall; als Zahl kleiner Gewinn, der Zufall sein kann (44 bzw. 20 von 100 verschobenen Reihen waren ebenso gut) |
| NUPL unter 0,1 und Kurs 70 % unter dem Hoch | als Boden-Signal ähnlich klar, aber dieselbe Lage wie Realized Price; deshalb nicht doppelt gezählt |
| Hash Ribbons, Hashrate, Fear & Greed unter 15 | seit 2019 kaum besser als ein beliebiger Tag |
| NVT Signal, Dormancy, Liveliness, alte Coins | Prognose schlechter |
| Bilanzen von Fed, EZB und Bank of Japan zusammen, Inflationserwartung, Kreditaufschläge, Erstanträge, Verbraucherstimmung | kein Nutzen |
| RSI, Schwankung, Abstand vom Hoch, Handelsvolumen, Gebühren als Zahl | kein Nutzen |
| Funding Rates | nicht geprüft, keine lange Reihe frei erreichbar |

## Liquidationsbereiche (`LiquidationTargets`)

„Wo wird als Nächstes abgeräumt?“ nennt für Bitcoin je Seite den größten geschätzten Liquidationsbereich in 2 bis 15 % Abstand und die Chance, dass der Kurs ihn in 7, 14 oder 30 Tagen erreicht.
Schätzung und Quelle sind dieselben wie bei der Heatmap (`docs/09-bitcoin.md`). Die Spannen verschiebt das nicht; es geht um einzelne Kurse der nächsten Wochen.

- **Übliche Chance:** Wie oft ein Kurs erreicht wird, hängt fast nur vom Abstand geteilt durch die Schwankung ab. Die Kurve dazu passte in beiden Hälften der Geschichte auf wenige Prozentpunkte.
- **Marktphase:** Bärenmarkt unter dem 200-Day MA; Korrektur darüber, aber unter dem 50-Day MA oder mehr als 12 % unter dem 90-Tage-Hoch; sonst Bullenmarkt.
- **Rückrechnung** an 2.013 Tagen (Ende 2020 bis Ende 2026, Stundenkurse und offene Kontrakte von Binance), größter Bereich je Seite, binnen 30 Tagen erreicht, in Klammern die Abweichung in der ersten und zweiten Hälfte in Prozentpunkten:

| Phase | Longs unter dem Kurs | Shorts über dem Kurs |
|---|---|---|
| Bärenmarkt | 47 statt 54 % (−5/−10) | 62 statt 54 % (+9/+6) |
| Korrektur | 68 statt 56 % (+7/+17) | 49 statt 47 % (−3/+7) |
| Bullenmarkt | 46 statt 46 % (−4/+3) | 69 statt 60 % (+13/+5) |

- **Zufall?** Verglichen mit gleich weit entfernten Kursen derselben Phase und Seite und 250 Versuchen mit zeitlich verschobenen Bereichen ist der Zusammenhang im Bärenmarkt bei Shorts deutlich (30 Tage: +9 Punkte, in keinem Versuch erreicht),
  in der Korrektur bei Longs schwächer (14 Tage: +8 Punkte, in 1,6 % der Versuche). Im Bullenmarkt ist kein eigener Effekt belegt; die höhere Quote dort kommt vom Aufwärtstrend. Ohne Trennung nach Phase verschwindet der Unterschied fast ganz.
- **Richtung:** Auf welcher Seite insgesamt mehr liegt, sagte in keiner Phase, ob der Kurs danach stieg oder fiel (Rangkorrelation −0,11 bis +0,02).
- **Nach großen Liquidationswellen** (offene Kontrakte −10 %, Kurs −5 % in 24 Stunden, 27 Fälle, darunter der 10.10.2025) stand der Kurs 30 Tage später in 74 % der Fälle höher, sonst in 55 %; in der jüngeren Hälfte nur noch in 57 %. Das ist nicht eingerechnet.
- **Wer solche Bewegungen auslöst,** zeigen die Daten nicht. Echte Positionen veröffentlicht keine Börse. Zurückgerechnet wurde mit Binance, der laufende Stand kommt von OKX.

## Kaufzonen (`BuyZones`)

Wo lohnte sich ein Kauf wirklich? Bis Dezember 2026 teilte die Seite den ganzen Kursbereich in Raten; dabei galt auch ein Kurs über dem 200-Week MA als Zone, obwohl er im Rückblick kaum besser war als ein beliebiger Tag.

- **Vergleichswert:** Bitcoin gegen den Realized Price (Kurs geteilt durch MVRV, Coin Metrics; höchstens 30 Tage alt), alle anderen gegen den 200-Week MA (bei jüngeren Coins der Durchschnitt seit Beginn, ab zwei Jahren).
- **Zonen:** Kurse, die gemessen am Vergleichswert zu den günstigsten 10, 5 und 2 % aller Tage seit 2014 gehören. Alles darüber ist ausdrücklich keine Kaufzone. Schwankt ein Coin zu wenig, gibt es keine Zonen.
- **Chance:** Anteil der Verläufe ohne Zyklus, die die obere Grenze in 3 Monaten oder 1 Jahr berühren.
- **Verlässlichkeit (`BuyTrust`):** gut ab drei getrennten Phasen und bestandener Gegenprobe; dünn bei weniger Phasen; keine Zonen, wenn der Kurs ein Jahr später in weniger als 75 % der Fälle höher stand, auch in der Gegenprobe
  mit den jeweils damals bekannten Kursen. Phasen gelten als getrennt, wenn mehr als 180 Tage dazwischen liegen.

Rückrechnung für Bitcoin (Stand 27.12.2026, Realized Price 49.400 $):

| Zone | ein Jahr später höher | Mitte | Phasen |
|---|---|---|---|
| 41.400 bis 45.300 $ | immer | +103 % | 4 |
| 39.300 bis 41.400 $ | immer | +124 % | 3 |
| unter 39.300 $ | immer | +99 % | 3 |
| beliebiger Tag | 66 % | +58 % | |

Gegenprobe mit den damals bekannten Kursen: immer höher, Mitte +131 % (142 Tage, 2 Phasen). Keine Zonen bekommen derzeit DOT, LINK und SHIB: Dort wurde Günstiges oft noch günstiger.

**Nur auf die Zonen zu warten, lohnte sich nicht:** Wer nur in ihnen kaufte und sonst sparte (in einer Zone je Woche ein Zehntel des Ersparten), hatte nach zwei Jahren in 37 % und nach vier Jahren in 3 % der Zeiträume mehr als bei gleichen
wöchentlichen Käufen, im Mittel 17 und 23 % weniger. Die Seite rät deshalb, die Zonen für zusätzliches Geld zu nutzen.

**Tiefe Kurse für Limit-Käufe:** Kurs, den 50, 25 und 10 % der Verläufe bis dahin mindestens einmal erreichen, für 1 Monat bis 1 Jahr. Sie kommen immer aus der Rechnung ohne Zyklus, unabhängig von der gewählten: Seit 2015 wurden
ihre Kurse je nach Zeitraum in 36 bis 41, 19 bis 27 und 3 bis 9 % der Fälle erreicht, also etwas seltener als genannt; das steht unter der Tabelle.

**Einordnung:** Es gab nur wenige Bärenmärkte, und untersucht sind nur Coins, die es heute noch gibt; das lässt Käufe in Schwächephasen besser aussehen, als sie waren. Eine Garantie oder Anlageempfehlung ist das nicht.

## Elliott-Wellen (`ElliottWaves`, `ZigZag`)

Von Hand gezählt sieht jeder etwas anderes. Deshalb gelten feste Regeln:

1. `ZigZag` zerlegt den Kurs in Wendepunkte, mit Bewegungen ab 10, 15, 20 und 30 %. Ein Wendepunkt zählt erst ab dem Tag, an dem die Gegenbewegung groß genug war.
2. Welle 2 läuft nicht hinter den Beginn von Welle 1 zurück, Welle 3 ist nicht die kürzeste, Welle 4 überschneidet Welle 1 nicht. Gemessen wird auf logarithmischer Skala.

| Lage | Bedingung | Ziel | Grenze |
|---|---|---|---|
| Welle 3 | Welle 2 gibt 38,2 bis 78,6 % von Welle 1 ab | Länge von Welle 1 ab dem Ende von Welle 2 | Beginn von Welle 1 |
| Welle 5 | Wellen 1 bis 4 regelgerecht | Ende von Welle 3 | Ende von Welle 1 |
| Gegenbewegung | fünf Wellen abgeschlossen | 38,2 % der gesamten Bewegung | Ende von Welle 5 |

Gezeigt werden nur Zählungen, die am letzten Wendepunkt enden und weder Ziel noch Grenze erreicht haben. Die Trefferquote zählt alle abgeschlossenen gleichartigen Lagen seit 2013, auf- und abwärts zusammen.
„Bei reinem Zufall“ folgt aus den Abständen zu Ziel und Grenze: Ein Ziel in der Nähe wird auch ohne jede Regel oft zuerst erreicht. Weil vier Größen und drei Lagen geprüft werden, kann eine gute Quote Zufall sein.

## Boden oder Top, Chartmuster

„Boden oder Top?“ zeigt für Kerzen zu 1 Stunde, 4 Stunden, 1 Tag und 1 Woche den Trend, mögliche Boden- und Top-Zonen und laufende Muster (`ChartOutlook`, `GET /api/charts/BTC`). Regeln und Rückrechnung stehen in
[14-chartanalyse.md](14-chartanalyse.md). Die Kursspannen verschiebt das nicht, weil sich für fast kein Muster ein Vorteil gegenüber dem Zufall belegen ließ.

## Grenzen

- Ereignisse, die es noch nie gab, kennt keine der Rechnungen.
- Die erwarteten Hochs und Tiefs setzen voraus, dass sich der Vierjahreszyklus fortsetzt. Ob das nach der Zulassung der Bitcoin-Fonds noch gilt, weiß niemand.
- Aktuelle Ereignisse kennt die Rechnung nicht. Dafür kann eine KI sie auf Wunsch prüfen; solange deren Analyse aktuell ist, steht die Prognose „Mit KI“ zuerst ([13-ki-analyse.md](13-ki-analyse.md)). Die übrigen Rechnungen ändert sie nicht.
