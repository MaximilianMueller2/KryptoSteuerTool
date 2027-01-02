# Krisen-Barometer

Bis zum 02.01.2027 hieß es auf den Seiten „Black-Swan-Barometer“. Kaum jemand kennt den Begriff, und er versprach zu viel: Einen echten Black Swan misst es gerade nicht. Der alte Name führt in der Suche und als Adresse weiter hierher; der Dateiname dieser Doku bleibt.

**Stand 28.12.2026.** Tacho auf „Marktlage Aktien“ (`/markt/aktien/lage`), Einzelheiten unter `/markt/aktien/lage/krisen` in drei Ansichten: Überblick (mit Checkliste), Krisen (frühere Krisen, Kombinationen, Stresstest), Weltlage. Reine Anzeige: geht nie in die Steuer und nicht in die Kursprognose ein, keine Anlageempfehlung.

## Was ein Black Swan ist

Der Begriff stammt von Nassim Taleb: ein Ereignis, das (1) außerhalb des Erwarteten liegt, (2) extreme Folgen hat und (3) erst hinterher erklärbar scheint ([Überblick](https://en.wikipedia.org/wiki/Black_swan_theory), [Vorwort des Buchs](https://mathshistory.st-andrews.ac.uk/Extras/Taleb_black_swan/)). Ob etwas ein Black Swan ist, hängt davon ab, wer hinsieht: 2008 traf die meisten unvorbereitet, einzelne hatten gewarnt.

Daraus folgt: **Einen echten Black Swan kann niemand vorhersagen.** Messen lässt sich etwas anderes, und nur das behauptet die App:

- wie oft Lagen wie der heutigen früher ein Absturz folgte,
- welche *bekannten* Gefahren wachsen (dafür liest eine KI die Nachrichten).

Dass schwere Krisen nicht ganz ohne Vorzeichen kommen, stützen Studien zu Krediten und Vermögenspreisen ([NBER 27396](https://www.nber.org/papers/w27396)) und zu steilen Anstiegen ([NBER 23191](https://www.nber.org/system/files/working_papers/w23191/w23191.pdf)).

**Absturz** heißt hier: US-Aktien stehen in den nächsten zwölf Monaten mindestens einmal 20 % unter dem heutigen Monatsdurchschnitt. US-Aktien, weil ihre Daten am weitesten zurückreichen und große Abstürze fast immer die ganze Welt erfassten.

## Rechnung der App (`CrashModel`)

Vier Zeichen mit festen Grenzen. Gezählt wird nur, wie viele anschlagen:

| Zeichen | schlägt an | danach Absturz | sonst |
|---|---|---|---|
| Yield Curve (10 Jahre minus 3 Monate) | in zwölf Monaten einmal unter 0 | 15 % | 4 % |
| 10-Month MA | Kurs darunter | 14 % | 3 % |
| Building Permits (USA) | 10 % weniger als vor einem Jahr | 18 % | 4 % |
| Oil Price | 50 % teurer als vor einem Jahr | 19 % | 5 % |

| Zeichen aktiv | Monate seit 1961 | Phasen | danach Absturz |
|---|---|---|---|
| 0 | 369 | 19 | 2 % |
| 1 | 230 | 32 | 5 % |
| 2 | 114 | 20 | 11 % |
| 3 | 50 | 9 | 30 % |
| 4 | 16 | 3 | 44 % |

- Üblich sind 6,8 %. Jeder Gruppe werden 24 Monate mit der üblichen Häufigkeit zugerechnet, damit wenige Fälle keine extreme Zahl ergeben; mehr Zeichen ergeben nie eine kleinere Zahl.
- Jeder Wert zählt erst ab dem Monat, in dem er veröffentlicht war. Der Aktienindex der OECD erscheint verspätet; ein Fonds auf den S&P 500 setzt ihn bis heute fort.
- **Tacho:** „ruhig“ unter der Hälfte des Üblichen, „erhöht“ ab dem Anderthalbfachen, „hoch“ ab dem Dreifachen. Jede Stufe nimmt ein Viertel ein.
- Feste Regeln und Auszählen, kein maschinelles Lernen; die Bedingungen von FRED untersagen es für ihre Daten.

### Wie gut das ist

Rückrechnung Monat für Monat, jeweils nur mit damals abgeschlossenen Jahren:

- Der Fehler (Brier) war **nur 5 % kleiner** als beim bloßen Durchschnitt. In der ersten Hälfte der Zeit war die Rechnung sogar etwas schlechter, in der zweiten besser. Bei Abstürzen von 15 % sind es 3 %, bei 25 % sind es 10 %.
- Von 16 Phasen mit mindestens zwei Zeichen folgte auf **5** ein Absturz.
- Vor 5 von 7 Abstürzen standen in den drei Monaten bis zum Hoch weniger als zwei Zeichen auf Warnung:

| Absturz | Verlust | Zeichen vorher | zwei Zeichen ab |
|---|---|---|---|
| Dez. 1961 bis Juni 1962 | −22 % | 0 | nie |
| Dez. 1968 bis Juli 1970 | −32 % | 0 | März 1969, −8 % |
| Jan. 1973 bis Dez. 1974 | −45 % | 0 | Mai 1973, −12 % |
| Aug. 1987 bis Dez. 1987 | −27 % | 2 | vorher |
| Sept. 2000 bis März 2003 | −33 % | 1 | Dez. 2000, −3 % |
| Okt. 2007 bis März 2009 | −53 % | 2 | vorher |
| Jan. 2020 bis März 2020 | −23 % | 1 | März 2020, −23 % |

- **Die Auswahl kannte diese Geschichte.** Zeichen und Grenzen wurden an denselben Daten ausgesucht, mit denen sie hier gemessen sind. Die Bilanz sieht deshalb eher zu gut aus. Sieben Abstürze sind wenig für eine Regel.

Die Seite zeigt diese Einschränkungen neben der Zahl, nicht eingeklappt.

### Geprüft, zählt nicht für den Tacho

Von den übrigen Messwerten halfen einige ebenfalls in beiden Hälften der Zeit. Ein fünftes Zeichen verbesserte die Rechnung aber höchstens geringfügig (Brier 5,4 % auf bestenfalls 6,5 % besser als der Durchschnitt) und machte sie schwerer verständlich. Sie zählen deshalb nur im Frühwarn-Score. Die Financial Conditions werden zudem nachträglich geändert ([Bank of Canada](https://www.bankofcanada.ca/wp-content/uploads/2017/09/swp2017-38.pdf)).

**Kriege und Drohungen** allein ließen die Kurse selten abstürzen. Monaten mit besonders vielen Kriegsdrohungen (oberstes Fünftel im Vergleich zu den Jahren davor) folgte zu 4 % ein Absturz, sonst 8 %. 25 Schocks seit 1962 (Kuba-Krise, Ölembargo, Tschernobyl, 11. September, Lehman, Brexit, Ukraine und andere) zeigen dasselbe: Der schlimmste Rückgang im Jahr danach lag im Mittel bei −4 bis −10 %. Schwer wurden sie, wenn die Wirtschaft schon angeschlagen war, etwa beim Ölembargo 1973 mit drei aktiven Zeichen (−37 %).

## Frühwarn-Score (`EarlyWarning`)

Der Score von 0 bis 100 beantwortet eine andere Frage als der Tacho: nicht „wie wahrscheinlich ist ein Absturz“, sondern „wie viel ist gerade auffällig, und wo“. Er ändert den Tacho nicht. 40 Messwerte (`RiskRules`) mit festen Grenzen liegen in acht Bereichen. Je Bereich zählt der Anteil der Messwerte, die anschlagen; der Score ist das Mittel der Bereiche. Mindestens fünf Bereiche müssen Daten haben.

| Bereich | Messwert | schlägt an | Bilanz seit | danach Absturz / sonst | half in beiden Hälften |
|---|---|---|---|---|---|
| Schulden | Credit-to-GDP Gap | über +2,0 | 1967 | 12 % / 5 % | nein |
| Schulden | Debt Service Ratio | über +1,0 | 1972 | 12 % / 3 % | ja |
| Schulden | Credit Growth | über +8,0 | 1960 | 13 % / 5 % | nein |
| Schulden | Corporate Debt / GDP | über +3,0 | 1960 | 7 % / 7 % | nein |
| Schulden | Loan Delinquencies | über +0,30 | 1986 | 32 % / 1 % | ja |
| Schulden | Real House Prices | unter 0 % | 1971 | 6 % / 7 % | nein |
| Bewertung | Buffett Indicator | über Rang 80 % | 1977 | 7 % / 2 % | nein |
| Bewertung | CAPE | über Rang 80 % | 1987 | 4 % / 9 % | nein |
| Bewertung | Equity Risk Premium | unter Rang 20 % | 1987 | 5 % / 7 % | nein |
| Bewertung | Prices vs. Earnings | über +10 % | 1958 | 3 % / 7 % | nein |
| Marktstress | Credit Spread | über +0,50 | 1957 | 9 % / 6 % | nein |
| Marktstress | Excess Bond Premium | über +0,50 | 1973 | 15 % / 5 % | nein |
| Marktstress | Financial Conditions (NFCI) | über 0 | 1971 | 15 % / 3 % | ja |
| Marktstress | VIX | über 25,0 | 1990 | 9 % / 5 % | nein |
| Marktstress | Treasury Volatility | über Rang 80 % | 1981 | 10 % / 4 % | nein |
| Marktstress | CISS (USA) | über Rang 80 % | 1989 | 22 % / 3 % | ja |
| Banken | Bank Lending Standards | über +20 % | 1990 | 18 % / 2 % | ja |
| Banken | Funding Spread | über +0,40 | 1997 | 19 % / 4 % | nein |
| Banken | Bank Deposits | unter 0 % | 1974 | 0 % / 6 % | nein |
| Banken | Loan Losses | über +0,20 | 1986 | 17 % / 3 % | ja |
| Banken | Bank Stress (Euro) | über Rang 80 % | 2008 | 0 % / 3 % | nein |
| Staat und Zinsen | Yield Curve (Tacho) | unter 0 | 1957 | 15 % / 4 % | ja |
| Staat und Zinsen | 10Y Treasury Yield | über +1,00 | 1958 | 9 % / 6 % | nein |
| Staat und Zinsen | US Debt / GDP | über +8,0 | 1969 | 2 % / 9 % | nein |
| Staat und Zinsen | Term Premium | über +0,50 | 1991 | 17 % / 5 % | ja |
| Staat und Zinsen | Bid-to-Cover (10Y) | unter 2,40 | 2000 | 15 % / 5 % | nein |
| Staat und Zinsen | BTP–Bund Spread | über +2,00 | 1991 | 0 % / 9 % | nein |
| Wirtschaft | Building Permits (Tacho) | unter −10 % | 1961 | 18 % / 4 % | ja |
| Wirtschaft | Sahm Rule | über +0,50 | 1960 | 9 % / 6 % | nein |
| Wirtschaft | Inflation (CPI) | über +4 % | 1958 | 11 % / 4 % | ja |
| Wirtschaft | Industrial Production | unter 0 % | 1958 | 9 % / 6 % | nein |
| Wirtschaft | Philly Fed Survey | unter −5,0 | 1968 | 14 % / 6 % | nein |
| Wirtschaft | Consumer Sentiment | unter −10 % | 1958 | 17 % / 4 % | ja |
| Politik und Welt | Oil Price (Tacho) | über +50 % | 1958 | 19 % / 5 % | ja |
| Politik und Welt | Geopolitical Threats | über 150 | 1957 | 6 % / 6 % | nein |
| Politik und Welt | Economic Policy Uncertainty | über 200 | 1985 | 3 % / 6 % | nein |
| Anleger | 10-Month MA (Tacho) | unter 0 % | 1957 | 14 % / 3 % | ja |
| Anleger | 3-Year Return | über +50 % | 1960 | 6 % / 7 % | nein |
| Anleger | Margin Debt | über Rang 80 % | 1977 | 8 % / 2 % | ja |
| Anleger | COT Index (S&P 500) | über 90 | 2000 | 0 % / 9 % | nein |

- **Credit-to-GDP Gap** (`CreditCycle.Gap`): Abstand der privaten Schulden vom einseitigen Hodrick-Prescott-Trend (λ = 400.000), wie die BIZ rechnet ([BIZ, März 2018](https://www.bis.org/publ/qtrpdf/r_qt1803e.htm)). Warnt laut BIZ ab 2 Prozentpunkten.
- **Debt Service Ratio** (`CreditCycle.Service`): Formel der BIZ mit fester Laufzeit, aber mit Marktzinsen genähert. Der Datendienst der BIZ war nicht erreichbar; das Niveau weicht vom amtlichen ab, verglichen wird nur mit dem eigenen Schnitt.
- **CISS** der EZB ([Beschreibung](https://data.ecb.europa.eu/data/datasets/CISS)): Für die USA gibt es nur den Gesamtindex. Für Banken steht deshalb der Beitrag der Banken im Euroraum.

### Was früher in jeder Stufe folgte

| Stufe | Score | Monate | Phasen | davon mit Absturz | Absturz in 12 Monaten |
|---|---|---|---|---|---|
| normal | unter 25 | 521 | 11 | 3 | 3 % |
| erhöht | 25 bis 40 | 208 | 19 | 5 | 12 % |
| kritisch | ab 40 | 51 | 13 | 2 | 27 % |

### Score vor den Abstürzen

| Hoch | 24 Monate vorher | 12 Monate | 6 Monate | am Hoch |
|---|---|---|---|---|
| 1961 | – | – | 13 | 7 |
| 1968 | 34 | 21 | 3 | 2 |
| 1973 | 26 | 11 | 13 | 10 |
| 1987 | 22 | 29 | 27 | 36 |
| 2000 | 29 | 40 | 32 | 31 |
| 2007 | 18 | 18 | 19 | 32 |
| 2020 | 6 | 14 | 9 | 11 |

Vor 1962, 1969, 1973 und Corona stand der Score am Hoch auf normal: Diese Krisen übersah er. Elf der 13 kritischen Phasen folgte binnen zwölf Monaten kein Absturz; viele lagen schon mitten in einem. Zur Vorhersage trennt der Score schwächer als die vier Zeichen (AUC 0,73 gegen 0,78). Die Grenzen 25 und 40 sind im Nachhinein gewählt.

### Kombinationen

| Verbindung | seit | Phasen | davon mit Absturz | danach / sonst |
|---|---|---|---|---|
| Teure Aktien und steigende Schulden | 1977 | 4 | 1 | 12 % / 2 % |
| Hohe Staatsschulden und steigende Zinsen | 1976 | 9 | 1 | 6 % / 5 % |
| Steigende Kreditaufschläge und Stress der Banken | 1997 | 7 | 1 | 26 % / 5 % |
| Aktien und Anleihen schwanken stark | 1990 | 8 | 2 | 19 % / 5 % |
| Knappe Liquidität und steigende Schwankung | 1990 | 10 | 1 | 15 % / 5 % |
| Steigende Arbeitslosigkeit und fallende Gewinne | 1961 | 8 | 3 | 15 % / 6 % |
| Viele Anleger auf Kredit und Verkaufsdruck | 1977 | 14 | 2 | 18 % / 3 % |
| Kreditausfälle und Stress der Banken | 1990 | 5 | 2 | 27 % / 2 % |
| Sehr teure Aktien und enttäuschende Gewinne | 1987 | 6 | 1 | 17 % / 5 % |
| Geopolitischer Schock in einem instabilen Finanzsystem | 1971 | 13 | 3 | 24 % / 5 % |
| Stress bei Aktien, Anleihen und Krediten zugleich | 1981 | 6 | 1 | 22 % / 5 % |

Alle elf stehen mit ihrer Bilanz auf der Seite. Die Zahl der Phasen ist klein; „Hohe Staatsschulden und steigende Zinsen“ warnte gar nicht. Grenzen sind hier zum Teil niedriger als bei den Einzelwerten, weil zwei Bedingungen zugleich zutreffen müssen.

## Stresstest (`StressTest`)

Vom Hoch bis zum Tief der US-Aktien, in US-Dollar, Monatsdurchschnitte. Anleihen: zehnjährige US-Staatsanleihen samt Zinsen, aus dem Zins genähert. Gold erst ab September 1971 (davor fester Preis).

| Absturz | Aktien | Anleihen | Gold | Öl | Monate bis zum Tief | bis zum alten Stand |
|---|---|---|---|---|---|---|
| 1961 | −22 % | +3 % | – | 0 % | 6 | 15 |
| 1968 | −32 % | +1 % | – | +8 % | 19 | 21 |
| 1973 | −45 % | +7 % | +183 % | +213 % | 23 | 62 |
| 1987 | −27 % | +2 % | +5 % | −15 % | 4 | 19 |
| 2000 | −33 % | +32 % | +24 % | −1 % | 30 | 21 |
| 2007 | −53 % | +21 % | +22 % | −44 % | 17 | 58 |
| 2020 | −23 % | +9 % | +2 % | −49 % | 2 | 9 |
| gedachter Schock | −53 % | −17 % | −36 % | −74 % | 30 | 62 |

Der **gedachte Schock** nimmt je Anlage den größeren Verlust aus dem schlimmsten Absturz und den schlimmsten zwölf Monaten überhaupt, alles gleichzeitig. So deckt er auch Zeiten ab, in denen Anleihen oder Gold fielen, ohne dass Aktien abstürzten (Anleihen 2022, Gold 1981). Bitcoin fehlt: Er erlebte nur einen dieser Abstürze.

## Checkliste

Die Ansicht „Checkliste“ (`pages/risk/checklist.ts`) führt alle Punkte eines Frühwarnsystems in 14 Abschnitten auf, jeweils mit Weg: selbst gemessen, durch einen verwandten Wert ersetzt, von der KI nachgesehen oder offen. **Bei jedem neuen oder entfernten Messwert mitpflegen.**

- **Nicht frei als Reihe zu haben**, daher Sache der KI: MOVE, CDS auf Banken und Staaten, High Yield Spread (bei FRED nur drei Jahre), Put/Call, Forward P/E, Konzentration, Earnings Revisions, Fondsflüsse, Hedgefonds, Short Interest, CET1, Private Credit, ISM, Insolvenzen, Baltic Dry.
- **Zurückgerechnet und verworfen:** VIX über 30, Haushaltsdefizit, 30-jährige Zinsen, Inflationserwartungen (Michigan), TED Spread, Erstanträge auf Arbeitslosenhilfe; Price-to-Sales verlief fast wie der Buffett Indicator.
- **Offen:** Arbeitslosigkeit in Europa (freie Reihe endet 2023).

## Prüfung der Weltlage durch die KI

Drohungen, Fristen und Politik von heute stehen in keiner Messreihe. Auf Knopfdruck (oder auf Wunsch wöchentlich) sucht Gemini im Internet und beurteilt **15 feste Gefahren**: Krieg, Taiwan und Ostasien, Handelskrieg, Energie und Seewege, Lieferketten, Zinsen, Staatsschulden, Banken und Immobilien, private Kredite, Blase bei KI und Technologie, Hebel und Zwangsverkäufe, Innenpolitik, Pandemie, Cyberangriff, Naturkatastrophe. Je Gefahr: Chance, dass sie eintritt, Chance auf einen Absturz in dem Fall, Trend, was angedroht ist, frühes Zeichen, Quelle.

- **Messwerte ohne freie Reihe (`gauges`):** Die KI sieht 18 Werte nach (siehe Checkliste), je mit Stand, Einordnung und Quelle. Sie sind gelesen, nicht gemessen, und zählen nicht im Score.
- **Eigener Schlüssel** wie bei der Prognose ([13](13-ki-analyse.md)). Gesendet werden der Auftrag und die Rechnung der App, keine Konten, Bestände oder Buchungen, keine Beiträge von Telegram. „Was wird gesendet?“ zeigt den Text. Unauffällige Anzeichen stehen dort nur mit Namen und Trefferquote, auffällige mit Erklärung ([sparsam mit Token](13-ki-analyse.md#sparsam-mit-token)).
- **Prüfung der Antwort (`RiskPrompt.Read`):** Fehlen mehr als fünf Themen, gilt sie als unvollständig. Links zählen nur, wenn die Seite in der Suche wirklich vorkam. Die Chance wird auf 1 bis 60 % begrenzt.
- **Gewicht (`RiskBlend`):** höchstens ein Drittel, voll in den ersten sieben Tagen, danach fallend bis null nach 28 Tagen. Bewegt sich der S&P 500 seitdem um mehr als 10 %, zählt sie nicht mehr. Dieses Gewicht ist gesetzt, nicht gemessen: Ob eine KI Abstürze besser einschätzt, ist nicht belegt.
- **Bilanz:** Jede Prüfung bleibt mit der Rechnung der App gespeichert; nach einem Jahr steht dabei, ob ein Absturz kam.
- **Wöchentlich:** nur, wenn eingeschaltet, und nur beim Öffnen der Seite oder der Marktlage Aktien, höchstens ein Versuch in 24 Stunden.

## Quellen

| Daten | Quelle | Bedingungen |
|---|---|---|
| 30 lange Reihen (`long-…`), darunter Schulden und Hauspreise der BIZ | FRED, Bündel `risk-core`, `risk-context`, `risk-watch` und `risk-daily`, täglich | siehe [11](11-markt.md) |
| CISS für die USA, Beitrag der Banken im Euroraum | [EZB](https://data.ecb.europa.eu/data/datasets/CISS) (`EcbStress`) | freie Nutzung mit Quellenangabe |
| Auktionen zehnjähriger Anleihen | US-Finanzministerium, Fiscal Data (`TreasuryAuctions`) | öffentlich; lehnt Anfragen ohne übliche Kennung mit 503 ab |
| COT für den S&P 500, Goldpreis, Unternehmensgewinne | CFTC, Weltbank, FRED | siehe [23](23-fach-indikatoren.md) |
| Kriegsdrohungen (`gpr-threats`), seit 1900 | [Geopolitical Risk Index](https://www.matteoiacoviello.com/gpr.htm), Caldara und Iacoviello (2022), „Measuring Geopolitical Risk“, American Economic Review 112(4) | CC BY, Autoren sind auf der Seite genannt |
| Excess Bond Premium (`fed-ebp`), seit 1973 | [Federal Reserve](https://www.federalreserve.gov/econres/notes/feds-notes/updating-the-recession-risk-and-the-excess-bond-premium-20161006.html) | öffentliche Daten der US-Notenbank |

Den Geopolitical Risk Index gibt es nur als Excel- oder Stata-Datei; `StataFile` liest die Stata-Datei nach der öffentlichen Beschreibung des Formats. Die Adressen lassen sich mit `Market:GprUrl`, `Market:FedUrl`, `Market:EcbUrl` und `Market:TreasuryUrl` ändern.

## API

| Aufruf | Wirkung |
|---|---|
| `GET /api/risk` | Stand des Tachos, Rechnung der App mit Score (`warning`) und Stresstest (`stress`), Prüfungen der KI |
| `GET /api/risk/input` | Text, der an die KI ginge; 204 ohne genügend Daten |
| `POST /api/risk/reviews` | Prüfung starten (`provider`, `model`) |
| `DELETE /api/risk/reviews/{id}` | Prüfung löschen |
| `PUT /api/risk/settings` | wöchentliche Erneuerung (`weekly`, `provider`, `model`) |
| `POST /api/risk/renew` | erneuern, falls gewünscht und fällig |

## Grenzen

- Ein Stillstand von heute auf morgen (Pandemie, Anschlag) hat keine Vorzeichen in Wirtschaftsdaten.
- Monatsdurchschnitte glätten kurze Einbrüche. Der Einbruch 1987 und Corona 2020 waren an einzelnen Tagen tiefer.
- Ein Teil der Reihen wird nachträglich korrigiert; die Rückrechnung nutzt die heutigen Werte.
- Bilanzen einzelner Zeichen zählen Monate, die sich überschneiden. Unabhängig sind nur die Phasen.
- Die KI-Prüfung ist nie mit einem echten Schlüssel gelaufen, nur mit nachgestellten Antworten.

**Nach Änderungen** an Zeichen, Grenzen oder Horizont: Tabellen hier neu messen (die App rechnet sie bei jedem Aufruf, `GET /api/risk`).
