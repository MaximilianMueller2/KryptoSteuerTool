# Black-Swan-Barometer

**Stand 28.12.2026.** Tacho auf „Marktlage Aktien“ (`/markt/aktien/lage`), Rechenweg unter `/markt/aktien/lage/black-swan`. Reine Anzeige: geht nie in die Steuer und nicht in die Kursprognose ein, keine Anlageempfehlung.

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

### Geprüft, zählt nicht mit

Diese Anzeichen stehen mit eigener Bilanz unter „Weitere Anzeichen“:

| Anzeichen | danach Absturz / sonst | warum nicht |
|---|---|---|
| Inflation über 4 % | 11 % / 4 % | als fünftes Zeichen wurde die Rechnung schlechter |
| Bank Lending Standards | 18 % / 2 % | Daten erst seit 1990 |
| Financial Conditions (NFCI) | 15 % / 3 % | frühere Werte werden nachträglich geändert ([Bank of Canada](https://www.bankofcanada.ca/wp-content/uploads/2017/09/swp2017-38.pdf)) |
| Excess Bond Premium | 15 % / 5 % | half erst ab 1992, erst seit 1973, wird neu berechnet |
| Sahm Rule, Credit Spread | 9 % / 6 % | nicht in beiden Hälften |
| Buffett Indicator | 7 % / 2 % | hohe Bewertungen hielten oft jahrelang |
| 3-Year Return über 50 % | 6 % / 7 % | half nicht |
| Economic Policy Uncertainty | 3 % / 6 % | half nicht |
| Geopolitical Threats über 150 | 6 % / 6 % | half nicht |

**Kriege und Drohungen** allein ließen die Kurse selten abstürzen. Monaten mit besonders vielen Kriegsdrohungen (oberstes Fünftel im Vergleich zu den Jahren davor) folgte zu 4 % ein Absturz, sonst 8 %. 25 Schocks seit 1962 (Kuba-Krise, Ölembargo, Tschernobyl, 11. September, Lehman, Brexit, Ukraine und andere) zeigen dasselbe: Der schlimmste Rückgang im Jahr danach lag im Mittel bei −4 bis −10 %. Schwer wurden sie, wenn die Wirtschaft schon angeschlagen war, etwa beim Ölembargo 1973 mit drei aktiven Zeichen (−37 %).

## Prüfung der Weltlage durch die KI

Drohungen, Fristen und Politik von heute stehen in keiner Messreihe. Auf Knopfdruck (oder auf Wunsch wöchentlich) sucht Claude oder Gemini im Internet und beurteilt **13 feste Gefahren**: Krieg, Taiwan und Ostasien, Handelskrieg, Energie und Seewege, Zinsen, Staatsschulden, Banken und Kredite, Blase bei KI und Technologie, Hebel und Zwangsverkäufe, Innenpolitik, Pandemie, Cyberangriff, Naturkatastrophe. Je Gefahr: Chance, dass sie eintritt, Chance auf einen Absturz in dem Fall, Trend, was angedroht ist, frühes Zeichen, Quelle.

- **Eigener Schlüssel** wie bei der Prognose ([13](13-ki-analyse.md)). Gesendet werden der Auftrag und die Rechnung der App, keine Konten, Bestände oder Buchungen, keine Beiträge von Telegram. „Was wird gesendet?“ zeigt den Text.
- **Prüfung der Antwort (`RiskPrompt.Read`):** Fehlen mehr als fünf Themen, gilt sie als unvollständig. Links zählen nur, wenn die Seite in der Suche wirklich vorkam. Die Chance wird auf 1 bis 60 % begrenzt.
- **Gewicht (`RiskBlend`):** höchstens ein Drittel, voll in den ersten sieben Tagen, danach fallend bis null nach 28 Tagen. Bewegt sich der S&P 500 seitdem um mehr als 10 %, zählt sie nicht mehr. Dieses Gewicht ist gesetzt, nicht gemessen: Ob eine KI Abstürze besser einschätzt, ist nicht belegt.
- **Bilanz:** Jede Prüfung bleibt mit der Rechnung der App gespeichert; nach einem Jahr steht dabei, ob ein Absturz kam.
- **Wöchentlich:** nur, wenn eingeschaltet, und nur beim Öffnen der Seite oder der Marktlage Aktien, höchstens ein Versuch in 24 Stunden.

## Quellen

| Daten | Quelle | Bedingungen |
|---|---|---|
| 13 lange Reihen (`long-…`) | FRED, Bündel `risk-core` und `risk-context`, täglich | siehe [11](11-markt.md) |
| Kriegsdrohungen (`gpr-threats`), seit 1900 | [Geopolitical Risk Index](https://www.matteoiacoviello.com/gpr.htm), Caldara und Iacoviello (2022), „Measuring Geopolitical Risk“, American Economic Review 112(4) | CC BY, Autoren sind auf der Seite genannt |
| Excess Bond Premium (`fed-ebp`), seit 1973 | [Federal Reserve](https://www.federalreserve.gov/econres/notes/feds-notes/updating-the-recession-risk-and-the-excess-bond-premium-20161006.html) | öffentliche Daten der US-Notenbank |

Den Geopolitical Risk Index gibt es nur als Excel- oder Stata-Datei; `StataFile` liest die Stata-Datei nach der öffentlichen Beschreibung des Formats. Die Adressen lassen sich mit `Market:GprUrl` und `Market:FedUrl` ändern.

## API

| Aufruf | Wirkung |
|---|---|
| `GET /api/risk` | Stand des Tachos, Rechnung der App, Prüfungen der KI |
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
