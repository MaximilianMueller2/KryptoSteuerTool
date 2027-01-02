# 23 – Fach-Indikatoren für Aktien und Rohstoffe

Ergänzt die Indikatoren aus dem Kurs ([20](20-indikatoren.md)) um Bewertung, Stimmung, Umfeld und Jahreslauf für 42 Aktienmärkte samt MSCI World und 14 Rohstoffe samt Korb. **Reine Anzeige, geht nie in die Steuer und nie an die KI, keine Anlageempfehlung.**

Gemessen sind alle gemeinsamen Zahlen und Tabellen hier an 24 Märkten, die sich wenig überschneiden; die 18 später ergänzten (`Extra`, etwa DAX und Dow Jones) werden angezeigt, zählen aber nicht mit.

Etappe 4 aus [17](17-markt-konzept.md). Die Seiten `/markt/aktien/indikatoren` und `/markt/rohstoffe/indikatoren` haben dafür die aufklappbaren Teile **Bewertung und Risiko**, **Stimmung**, **Wirtschaft** und **Monate im Vergleich**; unter „Trefferquote“ steht eine zweite Tabelle.

## Was gezeigt wird

| Indikator | Rechnung | Für |
|---|---|---|
| Buffett Indicator | Börsenwert aller US-Unternehmen in Prozent der Wirtschaftsleistung eines Jahres; zwischen zwei Quartalsbilanzen schreibt der Kursindex den Börsenwert fort | alle Aktienmärkte |
| CAPE | Börsenwert geteilt durch den Schnitt der Gewinne aller US-Unternehmen aus zehn Jahren, ohne Inflation | alle Aktienmärkte |
| Equity Risk Premium | 100 geteilt durch das CAPE, minus zehnjähriger US-Zins ohne die Inflation der letzten zehn Jahre | alle Aktienmärkte |
| Dividend Yield | Ausschüttungen des Fonds in zwölf Monaten, aus dem Verhältnis seiner Reihen mit und ohne Ausschüttung; mittlerer Wert der letzten 31 Tage, damit verschobene Termine nicht stören | je Aktienmarkt |
| Sentiment | Mittel aus drei Rängen in den letzten zehn Jahren: VIX und Credit Spread (umgekehrt), Abstand der US-Aktien zum 200-Day MA in US-Dollar | alle Aktienmärkte |
| VIX, Credit Spread | wie veröffentlicht; Spread ist Baa-Rendite minus zehnjährige Staatsanleihe | alle Aktienmärkte |
| Yield Curve, Interest Rates, Inflation, Sahm Rule | US-Reihen je Monat | alle Aktienmärkte, Inflation auch Rohstoffe |
| Real Price | Preis ohne Inflation, Abstand zum eigenen Schnitt von zehn Jahren | 13 Rohstoffe ohne Palladium |
| Gold/Silver Ratio, Copper/Gold Ratio | Verhältnis der Preise | Gold und Silber, Kupfer |
| COT | Käufe minus Verkäufe großer Spekulanten in Prozent aller offenen Kontrakte; der COT Index misst die Lage im Bereich der letzten drei Jahre | 13 Rohstoffe ohne Aluminium |
| Implied Volatility | erwartete Schwankung aus Optionspreisen (GVZ, OVX) | Gold, Öl |
| Real Yield, US Dollar Index | zehnjähriger US-Zins minus Inflation; Dollar gegen die Währungen der Handelspartner | alle Rohstoffe |

**Das eigene CAPE liegt unter dem von Robert Shiller** (Dezember 2026: 25), weil es alle US-Unternehmen und die amtliche Gewinnstatistik nutzt statt des S&P 500. Vergleichbar ist es nur mit seiner eigenen Geschichte seit 1967. Shillers Datei und der Fear & Greed Index von CNN sind nicht frei nutzbar.

**Kein Wert schaut in die Zukunft** (`FactorMath`): Jeder steht an dem Tag, an dem man ihn kannte. Inflation und Sahm Rule zählen einen Monat später, die Wirtschaftsleistung vier, Bilanzen und Gewinne fünf Monate nach Beginn ihres Quartals, der COT-Bericht vom Dienstag ab Samstag. Ein Test rechnet mit abgeschnittenen Reihen nach.

## Zeugnis

Gemessen wird wie in [20](20-indikatoren.md): das Folgejahr gegen ein beliebiges Jahr desselben Werts, in zwei Zeiträumen. Aktien rechnen in Euro ab 1999 (Trennung 2011), Rohstoffe mit Monatsmitteln der Weltbank in US-Dollar ab 1960 (Trennung 1998, COT 2007, US-Dollar 2016). Gold, Silber und Öl zählen erst ab 1973, vorher waren ihre Preise festgelegt. Die Schwellen sind die gebräuchlichen und nicht an der Vergangenheit ausgesucht.

**Neu: der Wert für sich** (`own`). Eine Regel kann im Mittel helfen und bei einem Wert nie. Lief es dort in beiden Zeiträumen andersherum, steht „hier umgekehrt“ am Signal, und es gilt im Überblick nicht als bewährt.

### Ergebnis Aktien (28.12.2026)

Vorsprung im Folgejahr in logarithmischen Punkten, in Klammern die Märkte, in denen es besser lief, danach die getrennten Folgejahre.

| Signal | bis 2010 | ab 2011 | Zeugnis |
|---|---|---|---|
| **VIX über 30** | +16,7 (22/22), 7 | +11,9 (24/24), 6 | half |
| **Sentiment unter 20** | +11,9 (22/22), 3 | +15,4 (24/24), 4 | half |
| **Winterhalbjahr** (gegen Sommerhalbjahr) | +7,4 (21/22) | +4,0 (20/24) | half |
| VIX unter 13 (Warnung) | +8,3 (19/22), 3 | −4,2 (2/24), 9 | uneinheitlich |
| Buffett Indicator hoch (Warnung) | −3,7 (0/22), 12 | −0,2 (4/24), 15 | uneinheitlich |
| Credit Spread stark gestiegen (Warnung) | −6,5 (1/22), 6 | +9,0 (24/24), 5 | uneinheitlich |
| Fallende Zinsen, zehn Jahre | −5,0 (0/22), 10 | +1,0 (17/24), 12 | uneinheitlich |
| Fallende Zinsen, drei Monate | −3,2 (2/22), 7 | +10,5 (23/24), 4 | uneinheitlich |
| CAPE hoch (Warnung) | −0,7 (9/22), 9 | +1,1 (13/24), 5 | half nicht |
| Dividend Yield hoch | +10,1 (12/19), 8 | +0,8 (15/22), 15 | half nicht |
| Equity Risk Premium niedrig, Sentiment über 80, Yield Curve unter null, Inflation über 4 %, Sahm Rule | | | zu wenige getrennte Fälle |

### Ergebnis Rohstoffe

| Signal | erster Zeitraum | zweiter Zeitraum | Zeugnis |
|---|---|---|---|
| **Real Price mehr als 20 % unter dem Schnitt** | +4,1 (9/13), 28 | +5,0 (11/13), 25 | half |
| **Real Price mehr als 50 % über dem Schnitt** (Warnung) | −15,0 (3/13), 17 | −15,4 (1/13), 17 | half |
| Real Price unter dem Schnitt | +0,8 (8/13), 29 | +3,5 (11/13), 28 | uneinheitlich |
| Real Yield fällt (Gold, Silber, Platin) | +4,0 (3/3), 33 | −1,5 (0/3), 23 | uneinheitlich |
| COT Index unter 10 | −5,5 (1/12), 16 | −2,9 (4/12), 18 | half nicht |
| COT Index über 90 (Warnung) | +1,2 (8/12), 17 | +0,5 (6/12), 18 | half nicht |
| US-Dollar fällt | −0,8 (6/13), 8 | +1,7 (7/13), 7 | half nicht |
| Inflation steigt | +0,8 (8/13), 28 | −2,7 (3/13), 20 | half nicht |

**Gold folgt dem Real Price nicht:** Nach günstigen Zeiten stieg es weniger, nach teuren mehr als sonst, jeweils in beiden Zeiträumen. Fast alles je geförderte Gold ist noch da, deshalb drückt neue Förderung den Preis kaum.

**Abweichungen vom Konzept:** Für [17](17-markt-konzept.md) kam „Real Price unter dem Schnitt“ auf +9,4 und +7,7. Dort wurde mit den übrigen Jahren verglichen und mit weniger Rohstoffen gerechnet, hier mit allen Jahren; ein getrenntes Skript bestätigte die Werte der App. Das Verhältnis Gold/Silber hat kein eigenes Zeugnis, weil es über den Vergleich der beiden etwas sagt und nicht über steigende Preise.

### Bewertung über viele Jahre (`LaterYears`)

Ein Jahr ist für Bewertungen zu kurz. Deshalb zeigt „Was in den folgenden Jahren kam“ die mittlere Veränderung je Jahr nach günstigen, mittleren und teuren Zeiten.

| Indikator | Zeitraum danach | erster Zeitraum: günstig, mittel, teuer | zweiter Zeitraum |
|---|---|---|---|
| Buffett Indicator | 10 Jahre, US-Aktien real ohne Dividenden | +6,6 / +8,0 / +5,7 % | – / +7,0 / +2,5 % |
| CAPE | ebenso | – / +10,0 / +7,5 % | +7,0 / +4,1 / +2,0 % |
| Equity Risk Premium | ebenso | – / +9,7 / +7,6 % | +4,9 / +3,4 / +1,8 % |
| Real Price | 5 Jahre, alle Rohstoffe real | −1,5 / −2,5 / −4,6 % | +5,0 / +3,3 / −1,6 % |
| Gold/Silver Ratio | 3 Jahre, Silber gegen Gold | +6,1 / −1,3 / −4,6 % | +3,3 / −1,0 / −11,3 % |

Zehnjahreszeiträume, die sich nicht überschneiden, gibt es bei Aktien nur einen bis drei je Hälfte. Die Seite schreibt das dazu.

### Jahreslauf (`Seasonality`)

Balken zeigen jeden Monat in beiden Zeiträumen. Darüber steht, wie viele Monate beide Male auf derselben Seite des Durchschnitts lagen: Bei Zufall wären es etwa sechs von zwölf, erst ab zehn nennt die App es auffällig. Fast überall sind es drei bis neun; einzelne Monate taugen also nicht als Muster. Nur Mexiko (zehn) und Schweden (elf) liegen darüber, und bei 35 geprüften Werten kommt das auch zufällig vor. Die Seite schreibt das dazu.

## Grenzen

- **Die USA stehen für alle.** So lange, freie Reihen gibt es für andere Länder nicht. „24 von 24 Märkten“ heißt hier: ein Wert, 24-mal angewandt. Belastbar ist die Zahl der getrennten Folgejahre, sie steht bei jedem Signal.
- **Überarbeitete Zahlen:** Wirtschaftsleistung, Gewinne und Inflation werden später berichtigt. Die App kennt nur die berichtigten; damals sah man leicht andere.
- **Viele Signale, wenige Treffer:** Bei 22 geprüften Signalen kann eines auch zufällig passen.
- **VIX und Sentiment** schlagen in denselben Krisen an und sind keine zwei unabhängigen Belege.
- Ohne Kosten und Steuern gerechnet, Rohstoffe zum Kassapreis; ein Fonds kann deutlich schlechter laufen.

**Fehlt noch:** ein Zeugnis für Lagerbestände (die Marktlage zeigt sie, siehe [11](11-markt.md); ihre Wirkung auf die Kursprognose steht in [38](38-faktoren.md)), Marktbreite (keine freie Quelle mit Geschichte), ein Zeugnis für Frühindikatoren der OECD je Land (ebenfalls in der Marktlage; frühere Werte rechnet die OECD laufend neu), europäischer Gaspreis. Die günstigen Zonen der Kursprognose nutzen den Real Price nicht; das wäre erst zurückzurechnen.

## Quellen

| Daten | Quelle | Abstand | Einstellung |
|---|---|---|---|
| 13 Rohstoffpreise je Monat seit 1960 (`wb-…`) | The World Bank: Commodity Price Data, CC BY 4.0, Quellenangabe am Schaubild. Die Adresse der Datei wechselt; die App liest sie von `www.worldbank.org/en/research/commodity-markets` | 1 Tag | `Market:WorldBankUrl`, feste Datei über `Market:WorldBankFileUrl` |
| Positionen am Terminmarkt seit 1986 (`cot-…`) | CFTC, `publicreporting.cftc.gov`, gemeinfrei | 12 Stunden | `Market:CftcUrl` |
| Gewinne der US-Unternehmen (`long-CP`), GVZ und OVX | FRED | wie [11](11-markt.md) | `Bitcoin:FredUrl`, `Bitcoin:FredApiUrl` |
| Wert der Fonds ohne Ausschüttung (`…-nav`) | iShares, dieselbe Datei wie die Kurse | 6 Stunden | `Market:IsharesUrl` |

Reihen von FRED werden nur ausgezählt, nie zum Lernen eines Modells genutzt.

## API und Aufbau

`GET /api/market/factors/{stocks|commodities}/{id}`: Verläufe (`lines`), Zeugnisse (`records`, für den Wert allein `own`), anschlagende Signale (`active`), spätere Jahre (`later`), `season`, `winter` und fehlende Indikatoren (`missing`). Coins und Unbekanntes ergeben `404`.

`FactorService` antwortet sofort mit dem letzten Stand und rechnet dahinter neu, sobald neue Daten da sind; nur die erste Rechnung nach dem Start dauert einige Sekunden, `WarmUp` nimmt sie vorweg. Gerechnet wird in `Application/Assets`: `FactorMath`, `FactorSignals`, `LaterYears`, `Seasonality`, zusammengestellt von `FactorBuilder`. Das Monatsraster `MonthGrid` teilt sich der Bereich mit dem [Krisen-Barometer](22-black-swan.md).

Frontend: `pages/indicators` mit `factor-readings.ts` (Namen und Karten), `factor-charts.ts` (Schaubilder und Erklärungen), `later-years` und `season-card`.
