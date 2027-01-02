# 12 – Kursprognose (Bereich „Markt“, Krypto)

Für Aktienmärkte und Rohstoffe gilt eine eigene, schlichtere Rechnung: [21](21-kursprognose.md).

Was hält die Vergangenheit für wahrscheinlich, und wie oft lag jede Methode bisher richtig? Grundlage sind die Tagesschlusskurse der Indikatoren (`docs/09-bitcoin.md`), für „Was zeigt der Kerzenchart?“ zusätzlich Kerzen von Binance.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

`GET /api/forecast/{Kürzel}` liefert alles zusammen (`ForecastService`), `GET /api/forecast/coins` die wählbaren Coins; ohne mehr als vier Jahre Kurse kommt 204. Neu gerechnet wird nur, wenn sich die Kursreihe geändert hat, und zwar im Hintergrund (`ForecastRefresher`): Der letzte Stand kommt sofort mit `refreshing: true`, die Seite fragt nach.

Auf der Seite heißen Primär- und Sekundärszenario seit #194 „Am wahrscheinlichsten“ und „Auch möglich“; in dieser Doku und im Code bleiben die Fachnamen.

## Aufbau der Seite

Drei Ansichten: Überblick, Kursspannen (mit Einflüssen) und Zonen & Zyklus (günstige Zonen, Zyklus, Signale); die Teile klappen einzeln auf. Oben stehen der Coin und die Ansichten, darunter immer nur eine davon (`?ansicht=` in der Adresse, `core/navigation/current-view.ts`). Ansichten ohne Inhalt für einen Coin fehlen.

Jede Ansicht zeigt zuerst Bilder und Zahlen. Erklärungen, Grenzen und Bilanzen stehen darunter zum Aufklappen, auch je Signal, günstiger Zone, Einfluss und Muster.

**Überblick**

- **Kacheln** (`forecast-glance`): Chance auf einen höheren Kurs in einem Jahr, Hoch oder Tief dieses Zyklus, Signale, nächste günstige Zone; bei anderen Coins, wie stark sie Bitcoin folgen und ob eine zermürbende Phase läuft oder droht; zuletzt, wie genau die Prognose für diesen Coin früher war. Jede führt zu ihrer Ansicht.
- **Wohin könnte es laufen?** (`wave-scenarios`): Primär- und Sekundärszenario als Pfeile mit Kursbereich, Zeitraum und Chance, für Wochen, Monate und Jahre. Die Pfeile schwingen wie ein echter Kurs und drehen an früheren Wendekursen; die Fläche dahinter zeigt, wo 8 von 10 dieser Verläufe liegen.

**Zyklus**

- **Karten:** Tief (oder Hoch) dieses Zyklus mit der Chance, dass es das schon war, das nächste Hoch, bei Bitcoin auch das Tief danach. Jeweils mit Zeitraum und Spanne.
- **Wo lägen das nächste Tief und Hoch?** Wochenkerzen mit Bereichen für Tief und Hoch des Zyklus, dazu dessen Phasen; bei anderen Coins sind auch die zermürbenden Phasen markiert.
- **Zermürbende Phasen** (`grind-phases`, nicht bei Bitcoin): Bitcoins heutige Phase, die Chance auf die nächste und alle bisherigen, Bitcoin und Coin nebeneinander.

**Kursspannen**

- **Wo könnte der Kurs stehen?** Balken für 1, 2, 3, 6 und 9 Monate und 1 Jahr, auf Wunsch bis 4 Jahre, dazu die Chance auf einen höheren Kurs. „Alle Werte“ öffnet die Tabelle. Chancen über 90 % nennt die Seite nur „über 90 %“ (und unter 10 % entsprechend), denn mehr Gewissheit geben vier Zyklen nicht her: Bei anderen Coins trat ein, was die Rechnung mit 95 % oder mehr nannte, nach einem Jahr nur in 88 % der Fälle.
- **Wie weit kann der Kurs laufen?** Schaubild ab 2017 bis über das übernächste Tief hinaus, mit Hochs, Tiefs und Halvings.
- **Welche Kurse werden erreicht?** Chance je rundem Kurs und Zeitraum.
- **Hat das früher gestimmt?** Genauigkeit für diesen Coin, Treffer im 80-%-Bereich, übliche Abweichung der Mitte und die Zyklus-Regel.

**Signale**

- **Boden oder Top des Zyklus?** (nur Bitcoin) Welche klaren Signale gerade anliegen und was früher ein Jahr danach geschah, dazu die Altcoin Rotation.
- **Was zeigt der Kerzenchart?** Trend, Anzeichen, Support und Resistance je Zeitebene und laufende Muster.

**Günstige Zonen**

- **Günstige Zonen:** selten günstige Kurse mit Chance und früherem Ergebnis, dazu mögliche tiefe Kurse.
- **Wo wird als Nächstes abgeräumt?** Liquidationsbereiche je Marktphase (nur Bitcoin).

**Einflüsse**

- **Was schiebt den Kurs?** Wirkung jedes Einflusses auf die Mitte nach einem Jahr und nach drei Monaten, auf Wunsch die einzelnen Kennzahlen in ähnlicher Lage (`docs/11-markt.md`).
- **Prognose mit KI abgleichen** (`docs/13-ki-analyse.md`), nur Bitcoin, steht nicht hier, sondern über allen Ansichten. Was die KI dabei zu einzelnen anderen Coins fand (Token Unlocks, Upgrades, Verfahren), steht unter **„Was ist los bei …?“** (`coin-notes`) bei diesen Coins.
- **Was ist berücksichtigt?** (`forecast-factors`, Liste in `factor-list.ts`) Alle geprüften Faktoren: zählt mit, formt nur Pfeile und Zonen, geprüft ohne Nutzen, sieht die KI nach, fehlt.

**Rechnung wählen** („Mit KI“, solange eine Analyse aktuell ist, sonst „Beides“ als Vorgabe, „Nur Zyklus“, „Ohne Zyklus“) steht bei Kursspannen und Einflüssen. Die Wahl gilt für alle Ansichten außer den Szenarien; sie nutzen immer „Beides“.

## Coins

Zur Wahl stehen die Coins der Chartanalyse mit mehr als vier Jahren Kursen, also alle außer SUI und PEPE. Bitcoin nutzt die Reihen der Indikatoren. Für die übrigen lädt `ForecastService` Tageskurse von Coin Metrics
(höchstens alle drei Stunden, gespeichert als `usd-day:{Kürzel}`) und die letzten Tage von Binance (höchstens alle zwei Minuten). Fällt eine Quelle aus, gilt der gespeicherte Stand.

Andere Coins haben zwei Rechnungen: **„Mit Bitcoin“** (Vorgabe, `BitcoinLead`) und „Ohne Zyklus“. KI-Prüfung und einzelne Marktkennzahlen gibt es ebenfalls nur für Bitcoin.

### Genauigkeit je Coin (`Accuracy`)

Bitcoin wird am genauesten gerechnet: Nur dort gibt es Daten aus der Blockchain, einen eigenen Zyklus und Kurse seit 2010. Kleinere Coins folgen Bitcoin und haben eine kürzere Geschichte; mehr Rechenzeit änderte daran nichts. Die Einstufung entsteht jeden Tag neu aus der Rückrechnung:

| Stufe | Regel | derzeit |
|---|---|---|
| am höchsten | Bitcoin | BTC |
| hoch | mindestens fünf Jahre prüfbar | ETH, XRP, BNB, DOGE, ADA, LINK, LTC, XLM, BCH |
| mittel | mindestens zweieinhalb Jahre prüfbar | SOL, TRX, HBAR |
| gering | weniger, oder nach drei Monaten lagen unter 70 % der Kurse im 80-%-Bereich | AVAX, DOT, NEAR, UNI, AAVE, SHIB |

Übliche Abweichung der Mitte nach drei Monaten (die Hälfte der Fälle lag näher): BTC 23 %, ETH und XRP 29 %, NEAR 42 %, AAVE 45 %.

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
  ab 30 Tagen um ein Fünftel enger gezogen, ab neun Monaten um gut ein Drittel (`MixWidths`).
- **Schwankung zurzeit (`Calm`):** Waren die letzten 90 Tage ruhiger oder unruhiger als die vier Jahre davor, werden die Spannen auf lange Sicht enger oder breiter, gedämpft mit der dritten Wurzel. Unter 30 Tagen half das nicht, voll wirkt es ab 90. Der Fehler für Bitcoin sank nach einem Jahr um 2 %.
- **Mit Bitcoin (`lead`, `BitcoinLead`, andere Coins):** Die Verläufe folgen denen von Bitcoin aus „Beides“, so stark wie der Coin in den vier Jahren davor in Wochenrenditen mitging. Dazu kommen Blöcke seiner eigenen Schwankung,
  ohne eigenen Trend, denn der frühere setzte sich im Rückblick nicht fort. Ab 30 Tagen ist auch diese Spanne um ein Fünftel enger.
  Korrigiert Bitcoin in einem Verlauf im Bullenmarkt, fällt der Coin zusätzlich (zermürbende Phasen, siehe unten).
- „Schon das Tief“ heißt: Der bisher tiefste Tagesschluss wird ein Jahr lang nicht unterboten. „Erreicht“ zählt Verläufe, die einen Kurs an mindestens einem Tagesschluss berühren.

### Rückrechnung (Stand 28.12.2026)

Jeweils nur mit den damals bekannten Kursen. „Daneben“: So weit lag der Kurs in der Hälfte der Fälle höchstens neben der Mitte.

| Zeitraum | im 80-%-Bereich, Beides | daneben, Beides | im 80-%-Bereich, ohne Zyklus | daneben, ohne Zyklus |
|---|---|---|---|---|
| 1 Monat | 79 % | 10 % | 81 % | 13 % |
| 2 Monate | 81 % | 17 % | 81 % | 22 % |
| 3 Monate | 82 % | 23 % | 82 % | 26 % |
| 6 Monate | 83 % | 30 % | 81 % | 39 % |
| 9 Monate | 85 % | 28 % | 80 % | 44 % |
| 1 Jahr | 87 % | 28 % | 78 % | 53 % |
| 2 Jahre | 87 % | 45 % | 85 % | 78 % |

Verglichen wird sie über den mittleren Fehler der Spannen (Quantilsverlust, logarithmisch, kleiner ist besser) an denselben Tagen seit 17.01.2018:

| Zeitraum | Beides | Nur Zyklus | Ohne Zyklus | nur Schwankung, ohne Einflüsse | zum Vergleich: Beides bis 27.12.2026 |
|---|---|---|---|---|---|
| 1 Jahr | 0,110 | 0,188 | 0,166 | 0,200 | 0,122 |
| 2 Jahre | 0,143 | 0,238 | 0,191 | 0,250 | 0,150 |

Welche Zinsdaten gerade geladen sind, verschiebt diese Werte leicht (mit allen Reihen 0,113 und 0,140).

Auch „höher als heute“ wurde geprüft (Bitcoin, alle 20 Tage): Nannte die Rechnung auf ein Jahr 90 % oder mehr, stand der Kurs in 95 % von 58 Fällen höher, bei unter 30 % in 2 % von 41. Auf 30 Tage ist sie kaum besser als ein Münzwurf. Die Fälle überlappen stark und stammen aus wenigen Zyklen.

**Andere Coins** (18 Coins, Fehler von „Mit Bitcoin“ gegenüber „Ohne Zyklus“):

| Zeitraum | Fehler | bis 2022 | seit 2023 | im 80-%-Bereich |
|---|---|---|---|---|
| 1 Monat | −1 % | −2 % | −1 % | 79 % |
| 3 Monate | −8 % | −11 % | −7 % | 78 % |
| 6 Monate | −17 % | −20 % | −16 % | 81 % |
| 1 Jahr | −21 % | −21 % | −21 % | 85 % |
| 2 Jahre | −19 % | −16 % | −25 % | 88 % |

Nannte die Rechnung eine Chance von 80 % oder mehr, in einem Jahr höher zu stehen, traf das in 83 % von 533 Fällen zu, bei 20 % oder weniger in 7 % von 506. Auf 30 Tage war sie auch hier nicht besser als ein Münzwurf.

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

## Bereiche für Tief und Hoch (`PriceBox`, `price-boxes`)

Wochenkerzen (`GET /api/forecast/{Kürzel}/candles`, höchstens alle zehn Minuten geladen): Bitcoin seit 2010 von Bitview, andere Coins und bei einem Ausfall auch Bitcoin von Binance seit 2017. Die Kästen stehen am Tief (Kaufen) und am Hoch (Verkaufen) des Zyklus, auch wenn dieser Zeitraum schon läuft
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
| Rot | 80 % | 31 von 31 | 86 % | 21 von 21 |
| Gelb | 62 % | 31 von 31 | 62 % | 22 von 22 |
| Grün | 34 % | 11 von 33 | 31 % | 3 von 26 |

Dahinter stehen nur fünf Wendepunkte, viele Tage gehören zum selben. Deshalb hebt die App die Chancen nicht an, sondern nennt den Befund daneben.
Die günstigen Zonen (unten) entstehen unabhängig davon aus der Bewertung.

## Zyklus und zermürbende Phasen anderer Coins (`LedCycle`, `GrindPhases`, `BitcoinPhase`)

**Zyklus:** Eigene Zyklen haben Altcoins zu wenige, sie drehen aber meist mit Bitcoin. Deshalb gibt Bitcoins Zyklus die Zeiträume vor. Preise und Chancen folgen aus den Verläufen des Coins („Mit Bitcoin“): der tiefste oder höchste Kurs je Verlauf in diesem Zeitraum.
Läuft der Zeitraum schon, stehen die Bereiche so, wie sie an seinem Beginn ausgesehen hätten; sonst wanderten sie dem Kurs hinterher.

Rückrechnung für 18 Coins, alle 60 Tage seit 2018, je Zeitraum bis zu dessen Ende (genannte Chance → so oft erreicht, 154 bis 393 überlappende Fälle aus zwei bis drei Zyklen):

| | Rot | Gelb | Grün |
|---|---|---|---|
| Hoch | 70 % → 79 % | 42 % → 40 % | 20 % → 16 % |
| Tief | 76 % → 67 % | 51 % → 37 % | 25 % → 11 % |

Die Tiefs setzt die Rechnung also eher zu tief an, vor allem Jahre im Voraus (ältere Rechnung, 2020: Rot 76 % genannt, 43 % erreicht). Im Jahr davor und währenddessen passte es besser (2021: 84 → 87 %, 2022: 71 → 65 %). Dasselbe steht auf der Seite unter „Hat das früher gestimmt?“.

**Zermürbende Phasen:** Zeiten, in denen Bitcoin im Bullenmarkt korrigiert und Altcoins tiefer fallen und länger brauchen. Bitcoins Phase folgt Tag für Tag nur aus früheren Kursen:

- **Anstieg:** am Hoch oder weniger als 15 % darunter.
- **Korrektur:** mindestens 15 % unter dem Hoch, bis es überboten ist. Ab 30 Tagen Dauer zählt sie als zermürbende Phase; kürzere steckten Altcoins meist weg.
- **Bärenmarkt:** einmal mindestens 45 % unter dem Hoch, bis der Kurs vom Tief um die Hälfte gestiegen ist.

So verliefen vier dieser Phasen (Median der Altcoins mit Kursen, tiefster Stand und Stand, als Bitcoin sein Hoch wieder erreichte):

| Beginn | Dauer | Bitcoin | Altcoins tief | am Ende |
|---|---|---|---|---|
| Juni 2017 | 55 Tage | −36 % | −50 % | −30 % |
| Juli 2023 | 102 Tage | −20 % | −32 % | −15 % |
| März 2024 | 238 Tage | −26 % | −49 % | −35 % |
| Dez. 2024 | 154 Tage | −28 % | −57 % | −34 % |

Gegenüber ihrem Gleichlauf mit Bitcoin verloren sie in Korrekturen je Woche zusätzlich 1,7 % (2023 bis 2024, 17 von 18 Coins) und 1,1 % (2025 bis 2026, 16 von 18). **Ausnahme:** Anfang 2021 stiegen viele Altcoins, während Bitcoin korrigierte.

In den Verläufen läuft Bitcoins Phase mit; jeder Tag bekommt den Durchschnitt aller Coins für diese Phase aus den vier Jahren davor (mindestens fünf Coins und 200 Tage, Ausreißer auf 20 % je Tag begrenzt), **zur Hälfte**. Voll angerechnet wurde es auf lange Sicht schlechter,
ebenso Schwankungsblöcke nur aus der gleichen Phase (bis zu 7 %). Der Gewinn an Genauigkeit ist klein: Der Fehler der Spannen sank über alle Coins nach einem Jahr um 1,2 % (besser bei 10 von 17 Coins) und blieb nach zwei Jahren praktisch gleich (+0,3 %, besser bei 5 von 11). Nach Jahren getrennt
(gröbere Rechnung mit 300 Verläufen) sank er seit 2023 um 1,8 % und 4,0 %, davor stieg er um 0,5 bis 1,4 %. Eingebaut ist es, weil es die Form der Verläufe richtiger macht, nicht wegen einer viel besseren Trefferquote.

**Nächste Phase:** Anteil der Verläufe, in denen binnen zwei Jahren eine neue beginnt, mit Tiefe und Dauer der mittleren Hälfte. Rückrechnung an denselben Tagen: Tiefe im Mittel −30 % erwartet und −30 % eingetreten, in 59 % der Fälle im genannten Bereich (ideal 50 %). Dauer 102 Tage erwartet, 70 eingetreten, also eher zu lang.
Die Chance war meist zu vorsichtig: Seit 2019 kam binnen zwei Jahren fast immer eine, genannt waren 72 bis 94 %; 2018 dagegen 82 % genannt und nur 40 % eingetreten.

## Einflüsse (`DriverModel`, `OutlookDrivers`)

Gut 30 Kennzahlen gehen zusammengefasst als neun Einflüsse ein, ein zehnter (News) sammelt noch. Sie verschieben die Mitte der Spannen und machen sie enger, so weit sie sich früher bewährt haben.

| Einfluss | Kennzahlen (Vorzeichen: üblich positiv) |
|---|---|
| Valuation | − Abstand zum 200-Week MA, − MVRV, − Abstand vom langfristigen Wachstum (Potenzgesetz) |
| Trend & Moving Averages | + Abstand zum 50-Day MA, + Veränderung in 90 Tagen, + 50- zu 200-Day MA (Golden/Death Cross) |
| Fed & Money | + Netto-Liquidität, + Fed-Bilanz, − Dollar, − Realzins, − Änderung des Leitzinses, − Inflation, + M2 |
| Stocks & Economy | + Nasdaq 100 zum 200-Tage-Schnitt, − VIX, + OECD-Frühindikator, − Arbeitslosigkeit über dem Jahrestief, − Rezessionswahrscheinlichkeit |
| Whales & Retail | + Bestand ab 1.000 BTC, + Bestand kleiner Adressen, + Zahl der Adressen |
| Public Attention | + Aufrufe bei Wikipedia, 7 zu 90 und 30 zu 365 Tagen |
| Fear & Greed | − Index: große Angst zählt für steigende, große Gier für fallende Kurse |
| Bottom & Top Signals | halbe Zahl der Boden-Signale − Zahl der Top-Signale (`ClearSignals`, siehe unten), höchstens ±2 |
| News | Lage der Meldungen der letzten sieben Tage; zählt erst nach 365 Tagen mit Meldungen, siehe unten |
| Halving Cycle | Abstand zum letzten Halving, Richtung wird gelernt; nur in „Beides“ |

- **Je Kennzahl:** Abstand vom Mittel der bisherigen Werte in Standardabweichungen, höchstens 2, je Tag nur aus Werten, die damals schon veröffentlicht waren. Spätere Korrekturen der Quellen (z. B. M2, Rezessionswahrscheinlichkeit) stecken in der Vergangenheit mit drin.
- **Gelernt** wird je Zeitraum (30 bis 730 Tage) eine lineare Gleichung für den Kursverlauf danach, geteilt durch die Schwankung. Für jeden früheren Tag zählen nur Fälle, deren Ausgang damals feststand.
- **Bremsen gegen Zufallstreffer:** Ein Einfluss darf nur in seiner üblichen Richtung wirken, sonst zählt er 0. Alle Gewichte sind gedämpft (Ridge). Ohne diese Bremsen wurde die Rechnung mit allen Kennzahlen deutlich schlechter als ohne.
- **Halbierte Dämpfung (seit 28.12.2026, `Ridge` 0,5 statt 1):** Die Gewichte waren zu vorsichtig. Der Fehler sank für Bitcoin um 0,9 % (3 Monate), 2,4 % (6 Monate), 5,4 % (1 Jahr) und 6,1 % (2 Jahre), bis 2020 und seit 2021, für andere Coins um 1,5 bis 1,8 %. Noch weniger Dämpfung half nur in den frühen Jahren.
- **Andere Coins** folgten eher der Bewertung von Bitcoin als ihrer eigenen. Bei ihnen zählen nur diese und das öffentliche Interesse. Der Fehler sank nach einem Jahr im Schnitt um 7 %; bei NEAR stieg er um 13 %.

**Was sich zeigte (Bitcoin, Stand 27.12.2026):**

- Am meisten halfen Bewertung und Halving-Abstand (1 bis 2 Jahre) und das öffentliche Interesse (1 bis 3 Monate): Lag es weit über dem Jahresschnitt, stand Bitcoin 90 Tage später in 68 bis 77 % der Fälle höher, bei sehr geringem in 39 %.
- **Fed-Bilanz:** Seit 2012 stieg Bitcoin aufs Jahr gerechnet um rund 120 %, wenn die Fed Anleihen kaufte, um 90 % bei gleicher und um 50 % bei schrumpfender Bilanz. Vorhersagen ließ sich damit kaum etwas: Von 2022 bis 2025 vervielfachte sich
  der Kurs trotz Abbau, 2026 fiel er trotz Käufen.
- **Fear & Greed:** Unter 25 stand Bitcoin ein Jahr später in 57 % der Fälle höher, üblich waren 64 %. Extreme hielten nie länger als 76 Tage an. Angst allein ist also kein Kaufsignal; das Gewicht ist entsprechend klein.
- Zinsen, Dollar, Liquidität, Aktien, Konjunktur und Wale wechselten ihre Richtung zwischen den Hälften der Geschichte. Sie bleiben in der Rechnung, zählen derzeit aber fast nichts. Ändert sich das, lernt die Rechnung es mit.

**Nachrichten (`NewsBuilder`, `MoveAftermath`, `news-outlook`):**

- **Kein Archiv:** Nachrichten mit ihrer damaligen Lesart gibt es nicht frei. Die App zählt deshalb selbst mit: je Tag die Lage der Meldungen von −1 bis 1. Erst nach 365 Tagen mit Meldungen lernt die Rechnung daraus wie aus jedem anderen Einfluss, wieder nur in der üblichen Richtung. Bis dahin fehlt er ganz.
  Seit #167 zählen andere Quellen mit (Bloomberg und Notenbanken statt Ash Crypto). Schon gespeicherte Tage bleiben, wie sie waren; vorher und nachher sind deshalb nicht ganz vergleichbar.
  Fallen die Meldungen länger als sieben Tage aus, zählt er ebenfalls nicht. Die Übersicht zeigt, wie viele Tage gesammelt sind und wie oft Bitcoin am Tag danach in ihre Richtung ging.
- **Was sofort wirkt:** der Kurs. Alle Spannen beginnen beim laufenden Kurs und werden breiter, wenn er stärker schwankt.
- **Lohnt es sich, sofort zu reagieren?** Bei starken Bewegungen (ab dem 1-, 1,5- oder 2,5-Fachen der üblichen Tagesschwankung) zeigt die App, wie oft der Kurs 1, 7 und 30 Tage später höher stand, verglichen mit allen Tagen. Unterschiede unter 10 Punkten nennt sie „kaum anders“.
  Bitcoin stand nach Stürzen ab dem 2,5-Fachen eine Woche später in 59 % (bis 2019, üblich 56 %) und 45 % (seit 2020, üblich 52 %) der Fälle höher, nach ebenso starken Anstiegen einen Monat später in 67 % und 62 % (üblich 57 % und 54 %), bei je rund 60 Fällen.
- **Ersatzreihen, geprüft und verworfen (2013 bis 2019 und 2020 bis 2026):** die Unsicherheit in US-Zeitungen (FRED `USEPUINDXD`) und die Aufrufe der englischen Wikipedia-Artikel „World War III“ und „Tariff“. Richtung und Schwankung über 1 bis 90 Tage hingen kaum damit zusammen (Rangkorrelation meist unter 0,12), das Vorzeichen wechselte.
  Einzige Ausnahme: „Tariff“ gegen den Kurs nach 30 Tagen (0,31 und 0,18). Bei über 100 geprüften Paaren ist ein solcher Treffer durch Zufall zu erwarten; eingerechnet wird er nicht. Die Tonlage von GDELT war wegen der Sperre nicht abrufbar.

**Geprüft und nicht eingerechnet:**

- **US-Wahlen** liegen im selben Vierjahrestakt wie die Halvings und lassen sich davon nicht trennen. Kriege und Gesetze: zu wenige, zu verschiedene Fälle. Dafür gibt es die KI-Prüfung.
- **Altcoin Rotation** und rund 100 weitere Kennzahlen, siehe „Klare Signale“.
- **Unterstützungen und Widerstände** veränderten die Chancen nicht (siehe „Szenarien“), ebenso wenig ähnliche frühere Marktphasen oder eine Korrektur aus den letzten Fehlern der Prognose.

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
| Kern-PCE, Kern-CPI, Leitzins der EZB, erwartete Zinsschritte (2-jährige Zinsen gegen Leitzins), 2- und 10-jährige Zinsen, BIP, Staatsschulden | höchstens 1 % besser oder nur in einer Hälfte der Geschichte |
| Bilanzen von EZB und Bank of Japan einzeln, Anteil der Stablecoins | ebenso |
| Gold, Silber, Kupfer, Öl, S&P 500, wechselnde Korrelation mit Aktien, Bitcoin-Dominanz | ebenso |
| Aktive Adressen, Transaktionen, Gebühren, Hashrate, Marktwert je aktiver Adresse | ebenso |
| Saisonalität, MACD (Tage und Wochen), 100-Tage-Schnitt | ebenso |
| Andere Coins: eigenes MVRV, Umlaufmenge und Inflation, aktive Nutzer, Bestand auf Börsen | ebenso; eigenes MVRV −0,7 %, nur seit 2023 |
| Funding Rates, Put/Call Ratio, COT Report, Long/Short-Verhältnis, Zuflüsse aller Fonds, angelegtes Kapital (TVL), Token Unlocks | nicht zurückgerechnet: keine lange Reihe frei erreichbar. Die KI sieht sie nach |
| Orderbook, Volumenprofil | fehlen, keine Vergangenheit frei erreichbar |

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

## Günstige Zonen (`BuyZones`)

Wo lohnte sich ein Kauf wirklich? Bis Dezember 2026 teilte die Seite den ganzen Kursbereich in Raten; dabei galt auch ein Kurs über dem 200-Week MA als Zone, obwohl er im Rückblick kaum besser war als ein beliebiger Tag.

- **Vergleichswert:** Bitcoin gegen den Realized Price (Kurs geteilt durch MVRV, Coin Metrics; höchstens 30 Tage alt; danach gegen den 200-Week MA, ganz ohne Werte gibt es keine Zonen), alle anderen gegen den 200-Week MA (bei jüngeren Coins der Durchschnitt seit Beginn, ab zwei Jahren).
- **Zonen:** Kurse, die gemessen am Vergleichswert zu den günstigsten 10, 5 und 2 % aller Tage seit 2014 gehören. Alles darüber ist ausdrücklich keine günstige Zone. Schwankt ein Coin zu wenig, gibt es keine Zonen.
- **Chance:** Anteil der Verläufe ohne Zyklus, die die obere Grenze in 3 Monaten oder 1 Jahr berühren.
- **Verlässlichkeit (`BuyTrust`):** gut ab drei getrennten Phasen und bestandener Gegenprobe; dünn bei weniger Phasen; keine Zonen, wenn der Kurs ein Jahr später in weniger als 75 % der Fälle höher stand, auch in der Gegenprobe
  mit den jeweils damals bekannten Kursen. Phasen gelten als getrennt, wenn mehr als 180 Tage dazwischen liegen.

Rückrechnung für Bitcoin (Stand 27.12.2026, Realized Price 49.400 $):

| Zone | ein Jahr später höher | Mitte | Phasen |
|---|---|---|---|
| 41.400 – 45.300 $ | immer | +103 % | 4 |
| 39.300 – 41.400 $ | immer | +124 % | 3 |
| unter 39.300 $ | immer | +99 % | 3 |
| beliebiger Tag | 66 % | +58 % | |

Gegenprobe mit den damals bekannten Kursen: immer höher, Mitte +131 % (142 Tage, 2 Phasen). Keine Zonen bekommen derzeit DOT, LINK und SHIB: Dort wurde Günstiges oft noch günstiger.

**Nur auf die Zonen zu warten, lohnte sich nicht:** Wer nur in ihnen kaufte und sonst sparte (in einer Zone je Woche ein Zehntel des Ersparten), hatte nach zwei Jahren in 37 % und nach vier Jahren in 3 % der Zeiträume mehr als bei gleichen
wöchentlichen Käufen, im Mittel 17 und 23 % weniger. Die Seite rät deshalb, die Zonen für zusätzliches Geld zu nutzen.

**Tiefe Kurse für Limit-Käufe:** Kurs, den 50, 25 und 10 % der Verläufe bis dahin mindestens einmal erreichen, für 1 Monat bis 1 Jahr. Sie kommen immer aus der Rechnung ohne Zyklus, unabhängig von der gewählten: Seit 2015 wurden
ihre Kurse je nach Zeitraum in 36 bis 41, 19 bis 27 und 3 bis 9 % der Fälle erreicht, also etwas seltener als genannt; das steht unter der Tabelle.

**Einordnung:** Es gab nur wenige Bärenmärkte, und untersucht sind nur Coins, die es heute noch gibt; das lässt Käufe in Schwächephasen besser aussehen, als sie waren. Eine Garantie oder Anlageempfehlung ist das nicht.

## Szenarien (`WaveScenarios`, `ZigZag`)

„Wohin könnte es laufen?“ setzt die Elliott-Zählung in die Zukunft fort. **Die Kurse kommen von Elliott, die Chancen und Zeiträume aus den 3.000 Verläufen der Prognose.**

1. **Zählen:** `ZigZag` zerlegt den Kurs in Wendepunkte. Die kleinste gezählte Bewegung richtet sich nach der Schwankung des Coins: 3, 6 und 12 übliche Tagesschwankungen für Wochen (120 Tage), Monate (1 Jahr) und Jahre (4 Jahre).
   Es gelten die üblichen Regeln: Welle 2 läuft nicht hinter den Beginn von Welle 1 zurück, Welle 3 ist nicht die kürzeste, Welle 4 überschneidet Welle 1 nicht.
2. **Auswählen:** Von mehreren möglichen Zählungen gilt die mit den meisten abgeschlossenen Wellen, bei der höchstens 35 % der Verläufe bis zum Ende des Zeitraums unentschieden bleiben.
3. **Fortsetzen** in vier Wegen, die sich ausschließen: Die Zählung läuft weiter (`Count`), der Kurs dreht (`Turn`), er läuft ohne Gegenbewegung weiter (`Straight`), oder die Zählung ist falsch (`Broken`). Zielbereiche folgen aus Fibonacci-Verhältnissen auf logarithmischer Skala.
4. **Auszählen:** Die Chance ist der Anteil der Verläufe, die genau diesen Weg nehmen. Der Zeitraum nennt, wann die mittlere Hälfte davon ankam. „Hinfällig“ ist ein Szenario hinter dem Beginn der Welle.

Das häufigste Szenario ist das Primärszenario, dann folgen Sekundär und Alternative. Unter 5 % zählt es zu „Offen“. Folgeschritte unter 10 % zeigt nur die Karte.

**Woran sich die Szenarien unterscheiden:** Jede Karte sagt, welche Grenze zuerst fällt („Steigt über 86.500 $, ohne vorher unter 42.800 $ zu fallen“). Was nach dem Ziel kommt, steht getrennt unter „Danach möglich“, mit dem Anteil der Fälle dieses Szenarios.
Nach einem Einbruch erholt sich der Kurs meist ein Stück; vorher stand diese Erholung gleichrangig im Abwärts-Szenario, hieß wie der erste Schritt des Aufwärts-Szenarios „Welle B“, und beide Pfeile endeten oben. Im Schaubild zeigt deshalb nur das Primärszenario blass, wie es nach dem Ziel weiterginge;
gestrichelt ist nur das Sekundärszenario (und die Alternative), bis zu seinem Ziel. Chancen und Rückrechnung ändert das nicht, sie betreffen das Ziel und das Primärszenario.

### Der Weg des Pfeils (`WaveRoutes`, `PriceLevels`)

Kein Kurs läuft gerade auf sein Ziel zu. Der Pfeil folgt deshalb einem der 3.000 Verläufe:

- **Welchem:** Er nimmt das Szenario, erreicht die Ziele im genannten Zeitraum, bleibt nah an der Mitte aller Verläufe mit diesem Szenario und dreht möglichst an früheren Wendekursen. Gezeichnet werden höchstens vier Schwünge je Schritt.
- **Wendekurse (`PriceLevels`):** Kurse, an denen der Markt mindestens zweimal drehte. Die Seite zeigt die nächsten als „Widerstand“ und „Unterstützung“.
- **Korridor:** Bereich, in dem 80 % der Verläufe mit diesem Szenario liegen.

Rückrechnung an 1.241 früheren Pfeilen: Traf das Szenario ein, lag der Kurs an 80 % der Tage im Korridor, sonst an 53 bis 56 %. Die geschwungenen Pfeile lagen im Schnitt um 26 % näher am wirklichen Kurs als gerade.
**Grenze:** Noch näher lag im Schnitt, wer einfach den Kurs von heute fortschrieb. Der Pfeil ist ein Beispiel, wie das Szenario aussehen könnte, keine Vorhersage einzelner Tage. Auch die Wendekurse machen die Chancen nicht genauer: Der Kurs drehte dort kaum öfter als an beliebigen Kursen (39 zu 37 % und 43 zu 41 %). Sie formen deshalb nur den Weg.

**Rückrechnung der Chancen** (28.12.2026, 19 Coins, alle 40 Tage, nur mit damals bekannten Kursen, Primärszenario mit gezeichnetem Weg):

| | Fälle | genannt | eingetreten |
|---|---|---|---|
| Wochen | 595 | 60 % | 59 % |
| Monate | 646 | 67 % | 66 % |
| Monate, genannt 80 bis 90 % | 95 | 85 % | 85 % |
| Monate, genannt 50 bis 60 % | 143 | 55 % | 60 % |
| Monate, bis 2022 | 273 | 69 % | 66 % |
| Monate, seit 2023 | 373 | 65 % | 67 % |
| Bitcoin, Monate | 69 | 76 % | 83 % |
| Bitcoin, Wochen | 59 | 60 % | 66 % |

Im Schnitt stimmen die Chancen also. Bei einzelnen Coins weichen sie ab, zum Beispiel XRP in Wochen (genannt 60, eingetreten 45 %) und BNB in Monaten (67 zu 48 %). Für Jahre gibt es zu wenige Fälle. Die Fälle überlappen, und die Auswahl der Zählung wurde an
derselben Geschichte festgelegt. Dass Elliott-Wellen selbst etwas vorhersagen, ist damit nicht belegt.

## Boden oder Top, Chartmuster

„Was zeigt der Kerzenchart?“ zeigt für Kerzen zu 1 Stunde, 4 Stunden, 1 Tag und 1 Woche den Trend, mögliche Boden- und Top-Zonen und laufende Muster (`ChartOutlook`, `GET /api/charts/{Kürzel}`). Regeln und Rückrechnung stehen in
[14-chartanalyse.md](14-chartanalyse.md). Die Kursspannen verschiebt das nicht, weil sich für fast kein Muster ein Vorteil gegenüber dem Zufall belegen ließ.

## Grenzen

- Ereignisse, die es noch nie gab (Schwarze Schwäne), kennt keine der Rechnungen.
- Eine Prognose gibt es nur für Coins. Für Aktien und Rohstoffe zeigt die App die Marktlage ([11-markt.md](11-markt.md)); Kennzahlen wie KGV, Cashflow oder Käufe der Zentralbanken fließen nirgends ein.
- Die erwarteten Hochs und Tiefs setzen voraus, dass sich der Vierjahreszyklus fortsetzt. Ob das nach der Zulassung der Bitcoin-Fonds noch gilt, weiß niemand.
- Aktuelle Ereignisse kennt die Rechnung nicht. Dafür kann eine KI sie auf Wunsch prüfen; solange deren Analyse aktuell ist, steht die Prognose „Mit KI“ zuerst ([13-ki-analyse.md](13-ki-analyse.md)). Die übrigen Rechnungen ändert sie nicht.
