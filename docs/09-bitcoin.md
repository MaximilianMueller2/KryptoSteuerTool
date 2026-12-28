# 09 – Bitcoin-Indikatoren (Bereich „Markt“, Krypto, Seite „Indikatoren“)

Marktüberblick rund um den Vierjahreszyklus. **Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung. Überschriften und Linien tragen die üblichen englischen Namen, die Erklärungen sind deutsch. Zu jedem Schaubild steht ein Satz, was es gerade zeigt,
dazu „Wie lese ich das?“ und eine Tabelle. Linien lassen sich ausblenden, die Zeitspanne wählen und zoomen (`core/charts`, Bedienung in [01-anleitung.md](01-anleitung.md)).

Kurs, Barometer und Kennzahlen stehen immer oben, darunter vier Ansichten (Überblick, Bewertung, Trend, Stimmung & Umfeld), deren Teile einzeln aufklappen: Überblick (`indicator-glance.ts`: jeder Indikator mit Wert, Skala und Lesart, Klick führt zum Schaubild), Cycle, Valuation (auch 2-Year MA Multiplier), Trend, Sentiment & Fed, Patterns & Structure, Liquidations (`?ansicht=`). Momentum und Track Record kommen aus derselben Rechnung wie bei allen anderen Coins, Aktien und Rohstoffen, siehe [20-indikatoren.md](20-indikatoren.md).
Der Kerzenchart mit automatisch erkannten Mustern, Trends und Zonen (Patterns & Structure) ist in [14-chartanalyse.md](14-chartanalyse.md) beschrieben.

## Datenquellen

Alle Quellen sind öffentlich und ohne Anmeldung. Abgefragt werden nur Marktdaten, keine Angaben zur Person oder zu Beständen. Geprüft mit echten Antworten am 26.12.2026.

| Daten | Quelle | Aktualität | Einstellung |
|---|---|---|---|
| Tageskurse seit 18.07.2010 (USD) | Coin Metrics Community, `community-api.coinmetrics.io` | bis zum Vortag, alle 3 Stunden | `Bitcoin:CoinMetricsUrl` |
| laufender Tag, Kurs in USD und EUR, 24 Stunden | Binance Spot, `data-api.binance.vision` (USDT gilt als USD) | Kurs alle 2 Sekunden, laufender Tag jede Minute, solange die Seite offen und sichtbar ist | `Bitcoin:BinanceUrl` |
| Fear & Greed seit 01.02.2018 | `api.alternative.me` (Quellenangabe am Schaubild ist Nutzungsbedingung) | alle 30 Minuten, der Index selbst ändert sich täglich | `Bitcoin:FearGreedUrl` |
| US-Leitzins (Obergrenze, `DFEDTARU`) seit 16.12.2008 | FRED, `fred.stlouisfed.org` | alle 3 Stunden | `Bitcoin:FredUrl`, `Bitcoin:FredApiUrl` |
| Bilanzsumme der US-Notenbank (`WALCL`, wöchentlich) | FRED | alle 3 Stunden | `Bitcoin:FredUrl`, `Bitcoin:FredApiUrl` |
| Balanced Price und Terminal Price je Tag | Bitview, `bitview.space` (CC BY 4.0) | alle 3 Stunden | `Bitcoin:BitviewUrl` |
| Monatsendkurse Nasdaq 100 seit 1986 | FRED (`NASDAQ100`) | alle 6 Stunden | `Bitcoin:FredUrl`, `Bitcoin:FredApiUrl` |
| Fondswerte S&P 500 (IVV, seit 2000), MSCI World (URTH, seit 2012), US Tech (IYW, seit 2000) | iShares, `www.ishares.com` | alle 6 Stunden | `Market:IsharesUrl` |
| offene Futures je Stunde, 29 Tage | OKX, `www.okx.com` (BTC-USDT-SWAP) | alle 15 Minuten | `Bitcoin:OkxUrl` |

Die Tagesreihen liegen in der Tabelle `MarketSeries`; die Seite zeigt sofort den gespeicherten Stand und lädt danach nur die fehlenden Tage nach. Fällt eine Quelle aus, bleiben die anderen
aktuell, und die Seite nennt die gestörte. Ohne Coin Metrics beginnt die Historie erst am 17.08.2017 (Binance). Binance-Futures werden nicht genutzt, weil sie je nach Land gesperrt sind.

Coin Metrics stellt die Community-Daten für die nicht kommerzielle Nutzung bereit; für den privaten Einsatz dieser App passt das.

## Berechnung (`Application/Bitcoin`)

Reine Funktionen über Tagesschlusskurse (UTC). Hier wird mit `double` gerechnet, weil es um Logarithmen und Regressionen für Schaubilder geht, nicht um Geldbeträge.

- **Spirale:** Winkel = Zeit seit 01.01.2009, eine Umdrehung = 1.461 Tage; Radius = Logarithmus des Kurses. Jedes Viertel ist ein Kalenderjahr: Hoch, Rückgang,
  Erholung, Halving. Darunter steht die Kursveränderung je Jahr. Der laufende Zyklus ist kräftig gezeichnet, jeder andere lässt sich hervorheben. **Farbe** (schwach/stark): Abstand des Kurses zum 155-Tage-Durchschnitt, geteilt durch die
  übliche Schwankung dieses Abstands in den letzten vier Jahren, begrenzt auf ±2. Das nähert den Einstandskurs der Kurzzeithalter an; der echte On-Chain-Wert ist nur kostenpflichtig zu haben.
- **Hochs und Tiefs:** Ein Hoch ist bestätigt nach einem Rückgang von 75 %, ein Tief nach einem Anstieg auf das 2,5-Fache. Liegt der Kurs mindestens 30 % unter dem letzten Hoch, gelten Hoch
  und tiefster Kurs seitdem als **vorläufig** (offene Punkte).
- **Zyklustheorie:** kleinster und größter Abstand Halving → Hoch und Hoch → Tief der bestätigten Zyklen ab 2012, fortgeschrieben. Drei Zyklen sind wenig Daten; der Zeitraum ist keine Prognose.
- **Zyklen übereinander** (`core/charts/cycles.ts`, `cycle-overlay`): Jeder Indikator mit Werten aus mindestens zwei Zyklen lässt sich von „Verlauf“ auf „Zyklen übereinander“ umschalten, ab Halving, Tief
  oder Hoch. Verglichen werden die letzten vier Zyklen. Schaubilder, in denen Kurse mit einem Durchschnitt verglichen werden, zeigen dann den Abstand, weil Kurse aus verschiedenen Jahren in Dollar
  nicht vergleichbar sind; Fear & Greed ist über 30 Tage geglättet.
- **Rainbow:** Regression `log10(Kurs) = a + b · log10(Tage seit 09.01.2009)` über alle Tage, neun gleich hohe Bänder zwischen dem 1. und 99. Perzentil der Abweichung. Die Bänder sind selbst
  berechnet und weichen von anderen Rainbow Charts ab.
- **Moving Averages:** bis zu fünf Linien nach Wahl, 2 bis 1.500 Tage oder bis 210 Wochen, einfach (SMA) oder exponentiell (EMA), gerechnet im Browser (`core/charts/averages.ts`) und dort gemerkt (`MaSettings`). Vorgabe: 50 und 200 Tage, 200 Wochen.
- **Feste Durchschnitte:** Bullenmarkt-Band aus 20 Wochen (einfach, 140 Tage) und 21 Wochen (exponentiell, 147 Tage); 2-Year MA Multiplier (730 Tage, × 5);
  Pi Cycle Top (111 Tage gegen das Doppelte von 350 Tagen).
- **Balanced Price:** Realized Price abzüglich Transferred Price, von Bitview berechnet. Verhältnis des Tagesschlusses dazu an den Tiefs: 2015 0,72, 2018 0,88, 2022 0,97. Terminal Price (21 × Transferred Price) an den Hochs:
  2013 2,07, 2017 1,69, 2021 0,86, 2025 0,50. Beide Abstände schrumpfen also von Zyklus zu Zyklus.
- **Monthly Returns** (`MonthlyReturns`, `returns.ts`): Veränderung von Monatsende zu Monatsende. Durchschnitt, Standardabweichung (Stichprobe) und Win Rate ohne den laufenden Monat, beim Gesamtjahr nur ganze Jahre. Midterm Years sind 2022, 2026 usw. Fonds ohne Ausschüttungen.
- **ROI After Fed Rate Moves** (`fed-readings.ts`): Kurs geteilt durch den Kurs am Tag, an dem der Zinsschritt gilt (ein Tag nach der Entscheidung). „Sep Midterm“ sind Erhöhungen im September eines Midterm Year, „First Hike“ und „First Cut“ Wendepunkte. Der Durchschnitt enthält nur abgeschlossene Verläufe.
- **Fed Balance Sheet:** Phase nach der Veränderung der Bilanz über 91 Tage, aufs Jahr gerechnet: über 3 % wächst sie, unter −3 % schrumpft sie. Phasen unter 60 Tagen zählen zur vorigen.
- **Zyklus-Barometer (0–100):** Mittel aus der Lage im Rainbow, der Lage zwischen den Linien des 2-Year MA Multipliers (logarithmisch) und Fear & Greed.
- **Liquidationsbereiche:** Schätzung (`LiquidationEstimate`). Steigt das offene Interesse in einer Stunde, wurden zum mittleren Kurs Positionen eröffnet, je Kontrakt eine Long- und eine
  Short-Seite, verteilt auf 10-, 25-, 50- und 100-fachen Hebel (40, 30, 20, 10 %), Erhaltungsmarge 0,4 %. Sinkt es, schließen alle anteilig; berührte Schwellen fallen weg. Die Hebelverteilung
  ist eine Annahme, die Beträge gelten nur für OKX.

## API

`GET /api/bitcoin` (gespeicherter Stand), `GET /api/bitcoin/price` (nur der laufende Kurs, `204` ohne Kurs), `POST /api/bitcoin/refresh` (Fälliges im Hintergrund nachladen; antwortet nach höchstens 0,3 Sekunden mit dem bisherigen Stand und `refreshing: true`), `GET /api/bitcoin/liquidations`. Monatsrenditen: `GET /api/market/returns`; `refreshing` heißt, dass fehlende Reihen noch laden.

## Jährlich prüfen

`BitcoinCycles.Halvings` nach dem nächsten Halving (etwa April 2028) ergänzen.
