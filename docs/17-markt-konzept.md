# 17 – Gesamtkonzept Markt: Krypto, Aktien, Rohstoffe

**Stand 28.12.2026. Etappe 1 (Rahmen und Marktlage), Etappe 2 (Indikatoren), Etappe 3 (Kursprognose) und Etappe 4 (Fach-Indikatoren) sind umgesetzt, von Etappe 5 die Treiber und die Einzelansicht je Land und Rohstoff. Der Rest ist Konzept.** Es legt fest, wie der Bereich „Markt“ aufgebaut wird, welche Indikatoren jede Anlageklasse bekommt und wie die Prognose rechnet. Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung.

**Anders als geplant in Etappe 1:** 14 statt 13 Rohstoffe (Palladium zählt mit, hat aber erst seit Februar 2026 Kurse). Laufende Kurse nur von OKX, weil sich die Bedingungen von Bitget nicht lesen ließen. Die Kacheln der Landkarte sind gleich groß, bis geprüfte Gewichte vorliegen. Einzelheiten: [11](11-markt.md).

**Anders als geplant in Etappe 2:** Die Werte stehen in einer Auswahlliste statt als Knöpfe mit Suche. Das Zeugnis verlangt mindestens drei Folgejahre, die sich nicht überschneiden, und rechnet in Euro. Der Weekly RSI ist damit bei Aktien nur noch „uneinheitlich“. Eigene Bestände stehen noch nicht vorn. Messwerte und Rechenweg: [20](20-indikatoren.md).

**Anders als geplant in Etappe 3:** Länder werden nicht über den Weltindex vererbt; eine gemeinsame Verteilung aller Märkte traf und ist einfacher. Der 200-Week MA zählt nur bei Rohstoffen mit Monatswerten, weil er bei Aktien vor 2014 schadete. Kaufzonen messen auch bei Rohstoffen am 200-Week MA, bis der reale Preis da ist (Etappe 4). Spannen reichen bis fünf Jahre. Messwerte und Rechenweg: [21](21-kursprognose.md).

**Anders als geplant in Etappe 4:** Das CAPE rechnet die App selbst aus der amtlichen Gewinnstatistik, weil Shillers Datei nicht frei nutzbar ist. Lagerbestände fehlen (EIA verlangt einen eigenen Schlüssel), ebenso Marktbreite und OECD je Land. Jedes Signal wird zusätzlich am gewählten Wert allein geprüft; bei Gold widerspricht der Real Price seiner Regel. Ergebnisse und Abweichungen: [23](23-fach-indikatoren.md).

**Anders als geplant in Etappe 5:** Lager für Öl und Gas und die Vorräte der Ernten gibt es doch ohne Schlüssel, über öffentliche Tabellen von EIA und USDA; das schließt die Lücke aus Etappe 4 in der Marktlage. Den Kurs in Gewinne und Bewertung zerlegt die App nur für die USA; für andere Länder fehlen freie Gewinnreihen. Die Treiber sind gesetzte Faustregeln, nicht zurückgerechnet. Einzelheiten: [11](11-markt.md).

**Anders als geplant in Etappe 7:** Die SEC lehnt Anfragen ohne Kontaktangabe inzwischen ab, deshalb trägt der Nutzer eine E-Mail-Adresse ein. Gesucht wird nach Name und Kürzel, nicht nach ISIN, weil sie in den Fondsdateien fehlt. Der Leser für die Meldungen ist nur mit nachgestellten Antworten geprüft.

**Anders als geplant in Etappe 8:** Eine Spanne gibt es bis zwei Monate statt länger, ohne Richtung und nur bei genug Tageskursen; länger ließ sie sich nicht prüfen. Vor Quartalszahlen wird sie nicht breiter, die Seite weist nur darauf hin. Einzelheiten: [25](25-einzelaktien.md).

**Zusätzlich umgesetzt:** das Black-Swan-Barometer auf der Marktlage Aktien, siehe [22](22-black-swan.md).

Vertiefung je Anlageklasse: [18 – Aktien](18-aktien-konzept.md), [19 – Rohstoffe](19-rohstoffe-konzept.md). Was es für Krypto schon gibt, steht in [09](09-bitcoin.md), [11](11-markt.md), [12](12-prognose.md), [14](14-chartanalyse.md) und [15](15-coins.md).

## 1. Das Wichtigste in Kürze

1. **Drei getrennte Bereiche unter „Markt“:** Krypto, Aktien, Rohstoffe. Nichts davon steht mehr gemischt auf einer Seite, außer einem kurzen Vergleich auf der Übersicht.
2. **Überall dieselben drei Seiten:** Marktlage, Indikatoren, Kursprognose. Wer eine kennt, kennt alle.
3. **Alle Werte, nicht nur Bitcoin:** Indikatoren und Prognose gibt es für 19 Coins, 24 Aktienmärkte samt Weltindex und 14 Rohstoffe. Einzelaktien kommen mit dem Aktien-Check dazu.
4. **Jeder Indikator trägt sein Zeugnis.** Neben „RSI unter 30“ steht, was danach früher geschah. Mehrere sehr bekannte Signale halfen in der Rückrechnung nicht, und die App sagt das.
5. **Laufende Kurse sind gelöst:** OKX, schon angebunden, liefert ohne Schlüssel Kurse für Edelmetalle, Kupfer, Öl, Gas, große Indizes und mehrere hundert Aktien.

## 2. Aufbau und Navigation

### 2.1 Das Menü

Fährt die Maus über „Markt“, öffnet sich ein breites Feld mit drei Spalten:

```
 Überblick   Konten   Steuer   Vermögen  │  Markt ▾
                                         ┌────────────────────┬────────────────────┬────────────────────┐
                                         │ ₿ KRYPTO        ●  │ ▥ AKTIEN        ●  │ ◆ ROHSTOFFE     ●  │
                                         │                    │                    │                    │
                                         │ Marktlage          │ Marktlage          │ Marktlage          │
                                         │ Indikatoren        │ Indikatoren        │ Indikatoren        │
                                         │ Kursprognose       │ Kursprognose       │ Kursprognose       │
                                         │ ─────────────      │ ─────────────      │                    │
                                         │ Coin-Check         │ Aktien-Check       │                    │
                                         └────────────────────┴────────────────────┴────────────────────┘
```

- Der **Punkt** neben jeder Überschrift zeigt die Lage (bullish, neutral, bearish), immer auch als Wort für Vorleseprogramme und beim Darüberfahren.
- **Ein Klick auf „Markt“** führt zur Übersicht mit drei großen Kacheln, eine je Anlageklasse.
- **„Coin-Check“ zieht in die Spalte Krypto**, der neue „Aktien-Check“ in die Spalte Aktien. So bleibt die Trennung sauber, und die Leiste wird kürzer. Rohstoffe brauchen keinen eigenen Check: Es sind wenige, ihr Steckbrief steht in der Marktlage.
- **Kein Menüpunkt ohne Inhalt.** Eine Seite erscheint im Menü erst, wenn sie etwas zeigt.
- **Handy:** Tippen auf „Markt“ öffnet die Übersicht; dort liegen die drei Bereiche untereinander, jeweils mit ihren Seiten als Knöpfe.
- **Tastatur:** Pfeiltasten hoch und runter innerhalb der Spalte, links und rechts zwischen den Spalten, Esc schließt.

### 2.2 Die zweite Leiste

```
 [ Krypto | Aktien | Rohstoffe ]     Marktlage   Indikatoren   Kursprognose   Coin-Check
```

Links die Anlageklasse als Schalter, rechts ihre Seiten. **Beim Wechsel der Klasse bleibt die Seite gleich:** von „Indikatoren Krypto“ zu „Indikatoren Aktien“, nicht zurück zum Anfang.

### 2.3 Der gewählte Wert wandert mit

Jede Klasse merkt sich einen Wert (Vorgabe: Bitcoin, MSCI World, Gold). Wer in der Marktlage Kupfer antippt, sieht in Indikatoren und Prognose ebenfalls Kupfer. Eine Auswahlleiste zeigt die wichtigsten Werte als Knöpfe, der Rest steckt in einer Suche. Werte aus dem eigenen Bestand stehen vorn; diese Auswahl bleibt im Browser.

### 2.4 Adressen

| Neu | Bisher |
|---|---|
| `/markt` | `/markt` (Übersicht über alle Märkte) |
| `/markt/krypto/lage` | `/markt/bitcoin`, Seiten für OG-Coins und Altcoins |
| `/markt/krypto/indikatoren` | `/markt/indikatoren` |
| `/markt/krypto/prognose` | `/markt/prognose` |
| `/markt/krypto/coins` | `/coins` |
| `/markt/aktien/lage`, `…/indikatoren`, `…/prognose`, `…/check` | Seite „Aktien“ der Marktlage |
| `/markt/rohstoffe/lage`, `…/indikatoren`, `…/prognose` | Seite „Rohstoffe“ der Marktlage |

Der Wert steht als `?wert=…`, die Ansicht wie bisher als `?ansicht=…`. Alle alten Adressen leiten weiter und behalten ihre Angaben.

## 3. Die drei Seiten

Der Aufbau ist in allen Klassen gleich. Erst Bild und Zahl, Erklärungen eingeklappt.

### 3.1 Marktlage – „Steigt oder fällt es gerade, und warum?“

| Baustein | Krypto | Aktien | Rohstoffe |
|---|---|---|---|
| **Barometer** von bearish bis bullish | gibt es | gibt es, wird ausgebaut | gibt es, wird ausgebaut |
| **Landkarte:** Kacheln, Größe nach Gewicht, Farbe nach Entwicklung; Zeitraum wählbar | Coins | Länder, per Klick Branchen und größte Werte | Energie, Edelmetalle, Industriemetalle, Landwirtschaft |
| **Was treibt?** vier Balken | große Anleger, Liquidität, Stimmung, Bewertung | Konjunktur, Geldpolitik, Bewertung, Stress | Dollar und Zinsen, Nachfrage, Angebot und Lager, Stimmung |
| **Rangliste** mit Trend und Abstand vom Hoch | 19 Coins | 24 Märkte, in Euro | 13 Rohstoffe, in Euro |
| **Termine** | Halving, Zinssitzungen | Zinssitzungen, US-Inflation, Arbeitsmarkt, Quartalszahlen | OPEC, Lagerbericht, Ernteschätzung |
| **Meldungen** | gibt es | Themen Zinsen, Zölle, Wirtschaft | Themen Krieg, Zölle, Öl |
| **Steckbrief** je Wert | Coin-Check | Land bzw. Aktien-Check | wofür gebraucht, wer fördert, was den Preis bewegt |

### 3.2 Indikatoren – „Ist es teuer oder günstig, und dreht es?“

Ansichten, je Klasse nur die passenden:

| Ansicht | Krypto | Aktien | Rohstoffe |
|---|---|---|---|
| **Überblick** | alle Indikatoren als Punktreihe | ebenso | ebenso |
| **Trend** | für alle Coins | für alle Märkte | für alle Rohstoffe |
| **Valuation** | MVRV, Balanced Price, Rainbow Chart (nur Bitcoin) | CAPE, Buffett Indicator, Dividend Yield, Equity Risk Premium | Real Price, Gold/Silver Ratio |
| **Cycle** | Vierjahreszyklus | Konjunkturphase, Seasonality | Seasonality |
| **Sentiment** | Fear & Greed, Liquidations | VIX, Breadth, Credit Spread | COT Positioning, Volatility Index |
| **Macro** | Fed, Netto-Liquidität | Yield Curve, Fed, Inflation, Sahm Rule | Real Yield, Dollar, Inventories |
| **Patterns & Structure** | gibt es | Indizes, Aktien mit Kerzen von Bitget und OKX | ebenso |

Jede Karte hat denselben Aufbau: Name, heutiger Wert, Skala, ein Satz, das Schaubild mit Filter, Zoom und Zeitspanne, und das Zeugnis:

> **RSI (14)** – 27, *überverkauft*
> Zeugnis: In 31 von 32 Aktienmärkten lief das folgende Jahr seit 2011 besser als sonst, davor nur in 10 von 25. **Nicht verlässlich.**

Drei Stufen: **half in beiden Zeiträumen**, **uneinheitlich**, **half nicht**. Ohne genug Daten steht dort „zu wenig Geschichte“.

### 3.3 Kursprognose – „Wohin könnte es laufen?“

| Ansicht | Krypto | Aktien | Rohstoffe |
|---|---|---|---|
| **Überblick:** Mitte, Spanne, Chance auf höher | ja | ja | ja |
| **Kursspannen** von 1 Monat bis 4 Jahre | ja | zusätzlich 5 und 10 Jahre | bis 5 Jahre |
| **Zyklus** | ja | nein, nicht belegt | nein, nicht belegt |
| **Szenarien** mit Pfeilen | ja | Indizes, falls die Rückrechnung trägt | ebenso |
| **Signale** für Boden und Top | ja | eigene Liste, siehe 4.2 | eigene Liste, siehe 4.3 |
| **Kaufzonen** | ja | ja | ja |
| **Einflüsse** | neun | Weltmarkt, Zinsen, Bewertung | Dollar, Realzins, realer Preis |
| **KI** auf Knopfdruck | ja | ja | ja |

## 4. Bekannte Indikatoren im Test

Gerechnet am 28.12.2026. Verglichen wird das Jahr nach dem Signal mit einem beliebigen Jahr desselben Markts, in Prozentpunkten (logarithmisch). In Klammern: In wie vielen Märkten es besser lief.

### 4.1 Charttechnik in 32 Aktienmärkten und 6 Rohstoffreihen

Messung für das Konzept. Was die App heute rechnet und anzeigt, steht in [20](20-indikatoren.md).

30 Länder- und Regionenfonds von iShares (meist ab 1996, mit Ausschüttungen), Nasdaq seit 1971, Nikkei seit 1949. Rohstoffe: Gold, Silber, GSCI, WTI, Brent, US-Erdgas.

| Signal | Aktien bis 2010 | Aktien seit 2011 | Rohstoffe bis 2010 | Rohstoffe seit 2011 | Urteil |
|---|---|---|---|---|---|
| **Wochen-RSI unter 30** | +16,2 (22/24) | +19,3 (28/28) | +20,0 (4/4) | +10,5 (5/6) | half in beiden |
| **Mayer Multiple unter 0,8** (20 % unter dem 200-Day MA) | +24,6 (25/26) | +23,8 (23/23) | +24,9 (5/5) | +8,9 (4/5) | half in beiden |
| **Mehr als 30 % unter dem Jahreshoch** | +18,0 (23/26) | +17,7 (22/23) | +13,7 (5/5) | +5,2 (4/5) | half in beiden |
| **Unter dem 200-Week MA** | +12,1 (25/26) | +10,0 (30/31) | +10,9 (3/4) | +5,6 (3/6) | Aktien: half in beiden |
| RSI (14) unter 30 | −1,8 (10/25) | +6,3 (31/32) | +0,7 (3/5) | +0,6 (3/6) | uneinheitlich |
| RSI (14) über 70 | +3,5 (21/26) | −0,7 (8/32) | −11,6 (0/6) | −1,6 (3/6) | uneinheitlich |
| Über dem 200-Day MA | +1,3 (17/26) | −2,1 (3/32) | −6,9 (0/6) | −0,7 (3/6) | als Vorhersage half es nicht |
| Golden Cross (50 über 200 Tage) | +1,2 (19/26) | −2,3 (2/32) | −7,4 (0/6) | +0,5 (3/6) | half nicht |
| MACD über der Signallinie | +0,6 (22/26) | 0,0 (16/32) | +0,1 (3/6) | −0,3 (2/6) | half nicht |
| Nahe am 52-Week High | +2,8 (19/26) | −3,0 (2/32) | −26,2 (0/6) | +2,2 (5/6) | uneinheitlich |
| Momentum 12 Monate | 0,0 (14/26) | −2,5 (2/32) | −8,1 (0/6) | −0,4 (3/6) | half nicht |
| Mayer Multiple über 1,2 | −0,5 (11/25) | +1,3 (12/22) | −28,8 (0/6) | +0,8 (3/6) | uneinheitlich |

Bollinger Bands (20 Tage, zwei Standardabweichungen) brachten über alle Jahre weder oben noch unten einen Vorteil, der sich zu nennen lohnt.

**Was das heißt**

- **Trendsignale sagen nicht, wohin es geht. Sie begrenzen Verluste.** Wer nur über dem 10-Monats-Schnitt investiert war, hatte in 17 von 18 Ländern (siehe [18](18-aktien-konzept.md)) und bei 12 von 13 Rohstoffen einen kleineren größten Verlust. So erklärt die App sie auch.
- **Starke Einbrüche waren im Schnitt günstige Zeitpunkte.** Das ist der einzige Befund, der bei Aktien und Rohstoffen in beiden Zeiträumen trug.
- **Große Vorsicht bei dieser Aussage:** Die Signale häufen sich in wenigen Krisen (2002, 2008, 2020, 2022), und die Märkte fallen gemeinsam (mittlere Korrelation der Länder 0,58). Aus 32 Märkten werden so nur wenige unabhängige Fälle. Märkte, die nicht zurückkamen, fehlen: Einen Fonds auf Russland gibt es in den Daten nicht mehr. Für **einzelne** Aktien gilt der Befund ausdrücklich nicht, sie können auf null fallen.

### 4.2 Aktien: Stimmung, Bewertung, Saison

Veränderungen auch hier logarithmisch.

| Indikator | Ergebnis | Urteil |
|---|---|---|
| **VIX ab 30** | S&P 500 seit 2000: im Folgejahr +15,9 % bei 30 bis 40, +29,4 % ab 40, gegenüber +9,1 % bei 13 bis 20 | half, wenige Krisen |
| VIX 20 bis 25 | nur +0,5 % im Folgejahr, schlechter als sehr ruhige *und* sehr unruhige Zeiten | die übliche Lesart „niedrig gut, hoch schlecht“ stimmt nicht |
| **CAPE, Buffett Indicator** | Rangkorrelation mit den folgenden zehn Jahren −0,57 bis −0,79, mit einem Jahr schwach | zählt ab fünf Jahren |
| **Winterhalbjahr** (November bis April) | bis 2012 in 25 von 25 Märkten besser als der Sommer (+10,7 Punkte), seit 2013 in 27 von 32 (+5,0) | Kandidat, Vorteil halbiert. Eine Studie kam für 37 Länder zum selben Schluss ([Andrade, Chhaochharia, Fuerst](https://rpc.cfainstitute.org/research/financial-analysts-journal/2013/sell-in-may-and-go-away-just-wont-go-away)) |
| Fallende Zehnjahreszinsen | bester Einfluss aus der Wirtschaft, siehe [18](18-aktien-konzept.md) | Kandidat |
| Breadth (Anteil der Werte über dem 200-Day MA) | aus den Fondsdateien erst ab Start messbar | Lage, eigene Aufzeichnung |
| Put/Call Ratio, AAII-Umfrage, CNN Fear & Greed | keine belegte freie Quelle mit Erlaubnis | Lücke |

Statt des Fear & Greed Index von CNN baut die App einen eigenen aus VIX, Kreditaufschlag, Abstand zum 200-Day MA und Finanzstress. Er heißt dann auch so: „Stimmung, berechnet von der App“.

### 4.3 Rohstoffe

Monatspreise der Weltbank seit 1960 für 13 Rohstoffe, zwei Hälften (bis 1997, seit 1998), Folgejahr.

| Indikator | bis 1997 | seit 1998 | Urteil |
|---|---|---|---|
| **Real Price** unter dem eigenen 10-Jahres-Schnitt | +9,4 (10/12) | +7,7 (10/13) | half in beiden |
| **Real Price** mindestens rund 22 % darunter | +10,0 (12/13) | +7,5 (11/13) | half in beiden |
| Trend (10-Monats-Schnitt) | +3,2 (9/13) | +0,7 (7/13) | uneinheitlich |
| Momentum 12 Monate | −0,4 (8/13) | −0,7 (7/13) | half nicht |
| US-Industrie wächst | +9,9 (13/13) | −8,6 (1/13) | kehrte sich um |
| Steigende Inflation | +0,9 (7/13) | −5,3 (3/13) | half nicht |
| Fallender Realzins | +3,1 (7/13) | −2,5 (6/13) | half nicht, auch bei Gold nicht |
| COT: Spekulanten sehr optimistisch | +4,1 (5/6) | +2,7 (6/9) | die übliche Lesart als Warnung stimmt nicht |

Einzelheiten, auch zu Gold/Silver Ratio und Kupfer, stehen in [19](19-rohstoffe-konzept.md).

### 4.4 Krypto

Indikatoren und Rückrechnungen gibt es, siehe [09](09-bitcoin.md) und [12](12-prognose.md). Neu:

- **Trend-Indikatoren für alle 19 Coins**, nicht nur für Bitcoin: RSI, MACD, Bollinger Bands, 50- und 200-Day MA, 200-Week MA, Mayer Multiple, Drawdown, Monthly Returns, Volatility, relative Stärke gegenüber Bitcoin.
- **Dasselbe Zeugnis** wie bei Aktien und Rohstoffen, einheitlich gerechnet.
- Bitcoin behält seine eigenen Ansichten (On-Chain, Zyklus). Bei anderen Coins fehlen sie; die App sagt warum, statt leere Karten zu zeigen.

## 5. Prognose für alle

### 5.1 Wie genau sind Spannen?

Eine einfache Rechnung nur aus damals bekannten Kursen: halber bisheriger Anstieg als Mitte, Breite nach bisherigen Ausschlägen und aktueller Schwankung.

| Wert | im 80-%-Bereich nach 1 Monat | 3 Monaten | 1 Jahr | daneben nach 1 Monat | 3 Monaten | 1 Jahr |
|---|---|---|---|---|---|---|
| S&P 500 | 73 % | 68 % | 64 % | 3 % | 5 % | 12 % |
| Deutschland | 73 % | 79 % | 75 % | 4 % | 6 % | 16 % |
| Japan | 81 % | 85 % | 92 % | 3 % | 6 % | 13 % |
| China, große Werte | 76 % | 85 % | 86 % | 4 % | 8 % | 13 % |
| Gold | 82 % | 77 % | 77 % | 3 % | 5 % | 12 % |
| Silber | 76 % | 74 % | 90 % | 6 % | 8 % | 18 % |
| Öl (Brent) | 72 % | 76 % | 70 % | 7 % | 11 % | 26 % |
| US-Erdgas | 83 % | 82 % | 79 % | 8 % | 14 % | 32 % |
| *Bitcoin, heutige App (Beides)* | *79 %* | *82 %* | *87 %* | *10 %* | *23 %* | *28 %* |

„Daneben“: So weit lag der Kurs in der Hälfte der Fälle höchstens neben der Mitte.

- **Aktien und Gold sind enger vorherzusagen als Bitcoin**, weil sie weniger schwanken, nicht weil die Rechnung klüger ist.
- **Der einfache Weg reicht nicht.** Beim S&P 500 lagen nach einem Jahr nur 64 % statt 80 % im Bereich; der Kurs stieg in 84 % der Fälle, viel öfter als die vorsichtige Mitte annahm. Auf drei Jahre waren es nur 36 %. Die App muss das vor der Freigabe mit längerer Geschichte und der Bindung an den Weltmarkt verbessern.
- **Freigabe:** Ein Zeitraum erscheint erst, wenn im Rückblick 72 bis 88 % der Kurse im 80-%-Bereich lagen. Sonst steht dort „noch nicht verlässlich genug“.

### 5.2 Die Rechnung je Klasse

| Klasse | Leitwert | Rechnung |
|---|---|---|
| Krypto | Bitcoin | wie bisher |
| Aktien | Welt | Land = Bindung an den Weltmarkt + eigener Teil; Einzelaktie = Land + Branche + eigener Teil |
| Rohstoffe | keiner | jeder für sich, Gruppen teilen sich die Einflüsse. Gold und Silber (Korrelation 0,81), Kupfer und Aluminium (0,86) sowie Weizen, Mais und Soja (0,70 bis 0,74) laufen zusammen, Kakao mit fast nichts |

- **Vorhandene Bausteine:** `PriceOutlook`, `Accuracy`, `DriverModel`, `BuyZones` und `BitcoinLead` (für die Bindung) rechnen schon ohne Bezug auf Krypto oder lassen sich davon lösen.
- **Einflüsse** zählen nur nach der Regel in Abschnitt 6.
- **Bilanz:** Neben jeder Prognose steht, wie gut die einfache Annahme „wie im langjährigen Schnitt“ gewesen wäre.

### 5.3 Kaufzonen (in der App heute „Günstige Zonen“)

Die Idee von Bitcoin gilt auch hier: nur die günstigsten 10, 5 und 2 % der Tage. Gemessen wird bei Aktienindizes am 200-Week MA, bei Rohstoffen am realen Preis. Für Einzelaktien gibt es keine Kaufzonen.

## 6. Regel für jeden Einfluss

| Zeichen | Bedeutung |
|---|---|
| **Zählt** | verschiebt oder verengt die Prognose, weil es in beiden Zeiträumen und in der Mehrheit der Märkte half |
| **Kandidat** | wird beim Bau mit damaligem Wissensstand zurückgerechnet und zählt nur bei Erfolg |
| **Lage** | wird gezeigt und erklärt, verändert die Prognose nicht |
| **KI** | nur aus Texten zu beurteilen; auf Knopfdruck, mit Quellen und Datum |
| **Lücke** | keine freie, erlaubte Quelle; steht als „fehlt“ da, nie als 0 |

Je mehr Kennzahlen man prüft, desto mehr sehen zufällig gut aus. Deshalb zwei Zeiträume, mehrere Märkte und der Tag der Veröffentlichung statt des Berichtsmonats.

## 7. Daten

| Quelle | Wofür | Kosten | Geprüft am 28.12.2026 |
|---|---|---|---|
| **Bitget, OKX** (öffentliche Kurse) | laufende Kurse und Kerzen: Gold, Silber, Platin, Palladium, Kupfer, WTI, Brent, Erdgas, S&P 500, Nasdaq 100, Länderfonds, Aktien | frei, ohne Schlüssel | Bitget 466, OKX 270 solcher Kontrakte |
| iShares-Fondsdateien | Tageskurse von über 30 Märkten, Gold, Silber, GSCI, Zusammensetzung | frei, nur persönlich und nicht kommerziell | 47 Fonds gelesen |
| FRED | Zinsen, VIX, Öl, Gas, Konjunktur USA | frei, eigener Schlüssel empfohlen | gelesen |
| Weltbank | rund 70 Monatsreihen von Rohstoffpreisen, viele seit 1960 | frei, Bedingungen vor dem Bau lesen | gelesen, Datei bis Dezember 2025; die Adresse wechselt jährlich |
| CFTC | Positionen der Händler je Woche seit 1986 | frei, ohne Schlüssel | gelesen, bis 21.12.2026 |
| OECD | Konjunktur je Land | frei, begrenzte Abrufe | gelesen, Frühindikator 2026 |
| SEC | Zahlen der Unternehmen | frei, ohne Schlüssel | gelesen |
| EIA | US-Lager für Öl und Gas | Tabellen der Website ohne Schlüssel; Schnittstelle mit eigenem Schlüssel ([Anmeldung](https://www.eia.gov/opendata/register.php)) | Tabellen abgerufen |
| USDA | Ernten und Lager weltweit | Datenbank PSD als ZIP ohne Schlüssel | abgerufen |

**Zu den Kursen von Bitget und OKX**

- Es sind **Terminkontrakte ohne Laufzeit**, nicht die Aktie selbst. Verglichen mit der Fondsdatei vom 24.12.2026 wichen sechs große US-Aktien höchstens 0,15 % ab, ASML 1,3 %, weil dort die Börse in Amsterdam schließt, während der Kontrakt weiterläuft.
- **Nachts und am Wochenende** folgt der Kurs dem Handel auf der Plattform, nicht der Börse ([Bitget](https://www.bitget.com/en/support/articles/12560603845668)). Die App kennzeichnet ihn dann als „außerbörslich“ und nimmt für alle Rechnungen den amtlichen Tagesschluss.
- **Nur zur Anzeige.** Vermögen und Steuer bekommen diese Kurse nicht.
- **Kurze Geschichte:** Die meisten Kontrakte gibt es erst seit 2026. Lange Reihen kommen weiter aus Fondsdateien, FRED und Weltbank.
- **Verwechslungsgefahr bei Kürzeln:** „CL“ ist bei Bitget Öl, an der New Yorker Börse Colgate-Palmolive. „COP“ ist ConocoPhillips, Kupfer heißt „COPPER“ oder „XCU“. Die Zuordnung ist deshalb eine geprüfte Liste und wird nie erraten.
- **Einheiten:** Kupfer kostet dort Dollar je Pfund, bei der Weltbank Dollar je Tonne.
- Ob die Bedingungen beider Börsen diese Anzeige erlauben, wird vor dem Bau gelesen; die Suche danach blieb ohne Ergebnis.

## 8. Technik

- **Ein gemeinsamer Kern:** `Application/Assets` mit `AssetClass` (Krypto, Aktien, Rohstoffe) und `Asset` (Kennung, Name, Klasse, Gruppe, Währung, Einheit, Quelle der Tageskurse, Quelle der laufenden Kurse, Leitwert). Indikatoren, Prognose und Chartanalyse bekommen einen `Asset` statt eines Coin-Kürzels.
- **`IndicatorBook`:** jeder Indikator einmal als reine Funktion über eine Kursreihe, mit Grenzen, Lesart und Klassen, für die er gilt. Daraus entstehen Karte, Überblick, Zeugnis und Suche. Ein neuer Indikator ist damit ein Eintrag, keine neue Seite.
- **`TrackRecord`:** rechnet das Zeugnis aus derselben Funktion, einmal am Tag im Hintergrund.
- **Quellen** wie bisher als `IMarketSource`, Reihen in `MarketSeries`. Neu: `Reading` für veröffentlichte Stände mit Tag der Veröffentlichung.
- **Frontend:** eine Seite je Aufgabe (`lage-page`, `indikatoren-page`, `prognose-page`), die Klasse kommt aus der Adresse. Die heutigen Bitcoin-Seiten werden schrittweise dahin überführt, nicht kopiert.
- **Schnittstellen:** `/api/assets`, `/api/assets/{Klasse}/{Wert}/indicators`, `…/forecast`, `…/outlook`. Bestehende Adressen bleiben, bis das Frontend umgestellt ist.
- **Tempo:** wie bisher, keine Seite wartet auf eine Quelle (`SingleRun`, `remembered`, `WarmUp`). Gerechnet wird, was geöffnet oder im Bestand ist, der Rest nachts.
- `decimal` für Geld, UTC, Tests zuerst, Quellen in Tests nur nachgestellt. Die Steuer bleibt unberührt.

## 9. Reihenfolge

Jede Etappe ist ein eigener Pull Request, für sich nutzbar und geprüft.

| Etappe | Inhalt | Danach sichtbar |
|---|---|---|
| **1 Rahmen** (umgesetzt) | Menü mit drei Spalten, zweite Leiste mit Schalter, neue Adressen, Übersicht mit drei Kacheln, Umzug der vorhandenen Seiten, 24 Aktienmärkte und 13 Rohstoffe in der Marktlage mit laufenden Kursen, soweit vorhanden | klare Trennung, Marktlage für alle drei |
| **2 Indikatoren** (umgesetzt) | gemeinsamer Kern, Trend-Indikatoren mit Zeugnis für alle Werte | Indikatoren für alle drei |
| **3 Kursprognose** (umgesetzt) | Spannen, Chancen, Kaufzonen und Bilanz für Aktienmärkte und Rohstoffe, Rückrechnung vor der Freigabe | Prognose für alle drei |
| **4 Fach-Indikatoren** (umgesetzt, ohne Lager) | CAPE, Buffett Indicator, Yield Curve, VIX, Stimmung; Real Price, Gold/Silver Ratio, COT, Lager | Ansichten Valuation, Sentiment, Macro |
| **5 Tiefe Marktlage** (umgesetzt) | Treiber, Länder mit Währungsanteil, Steckbriefe, Termine | „Warum?“ statt nur „Was?“ |
| **6 Eigenes Depot** (umgesetzt, `docs/10-cockpit.md`) | Blick durch die Fonds, Startseite, Suche | persönlicher Nutzen |
| **7 Aktien-Check** (umgesetzt, `docs/24-aktien-check.md`) | Unternehmen mit SEC-Zahlen, fünf Skalen | Einzelaktien |
| **8 Einzelaktien vertiefen** (umgesetzt, `docs/25-einzelaktien.md`) | Kursspanne bis zwei Monate, Quartalstermine, Käufe der Führung | „Und was kommt als Nächstes?“ |
| **9 Muster und KI** (umgesetzt, `docs/14-chartanalyse.md`, `docs/13-ki-analyse.md`) | Chartanalyse und KI für Aktien und Rohstoffe | Muster mit eigener Rückrechnung |

Etappe 1 bis 3 erfüllen den Kern: drei Bereiche mit je drei Seiten.

## 10. Entscheidungen

| Frage | Entscheidung |
|---|---|
| Menü | drei Anlageklassen unter „Markt“ (Wunsch des Nutzers); ersetzt den früheren Vorschlag mit eigenen Hauptpunkten |
| Kurse für Einzelaktien | laufend über Bitget und OKX, Tagesschluss aus den Fondsdateien ab Start aufgezeichnet; Anbieter mit eigenem Schlüssel später als Ergänzung für lange Reihen |
| Kontaktangabe für die SEC | freiwilliges Feld in den Einstellungen, Vorgabe leer; ohne sie nutzt die App nur `data.sec.gov` |
| Telegram, FRED, iShares und eigener Bestand | gehen nie an eine KI |

## 11. Grenzen

- Kein Indikator und keine Prognose schlägt verlässlich den Markt. Aktien und Rohstoffe sind stärker beobachtet als Krypto.
- Die Prüfungen stammen aus Rechenskripten für dieses Konzept, die nicht im Repository liegen. In den Etappen 2 und 3 rechnet die App sie selbst neu; ihre Werte ersetzen dann diese hier.
- Ohne Handelskosten und Steuern gerechnet. Die Zahlen der Fonds sind in US-Dollar; in der App stehen Euro.
- Rohstoffpreise sind Kassapreise. Ein Fonds kann deutlich schlechter laufen, siehe [19](19-rohstoffe-konzept.md).
