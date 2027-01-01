# 19 – Konzept: Rohstoffe

**Stand 28.12.2026. Umgesetzt sind Marktlage ([11](11-markt.md)), Indikatoren ([20](20-indikatoren.md), [23](23-fach-indikatoren.md)) und Kursprognose ([21](21-kursprognose.md)) für 14 Rohstoffe, alles andere ist Konzept.** Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung.

Teil des Gesamtkonzepts [17 – Markt](17-markt-konzept.md). Dort stehen Menü, gemeinsamer Seitenaufbau, Technik und Reihenfolge. Hier steht, was nur für Rohstoffe gilt.

## 1. Das Wichtigste in Kürze

1. **„Rohstoffe“ ist kein einheitlicher Markt.** Gold folgt anderen Kräften als Öl, Weizen folgt dem Wetter. Deshalb vier Gruppen und je Rohstoff eine eigene Lage, eigene Indikatoren und eine eigene Prognose.
2. **Der beste Einfluss ist der reale Preis:** Ein Rohstoff, der nach Abzug der Inflation unter seinem 10-Jahres-Schnitt lag, entwickelte sich danach meist besser. Das galt vor und nach 1998, aber **nicht für Gold**.
3. **Viele bekannte Lesarten hielten nicht:** fallender Realzins für Gold, die Kupfer-Gold-Ratio als Vorbote der Zinsen, Terminmarkt-Positionen als Warnsignal.
4. **Preis und Fonds sind zweierlei.** Der Rohstofffonds GSG verlor seit dem 10.07.2006 35 %, während Öl der Sorte Brent im selben Zeitraum rund 21 % teurer wurde. Ein wesentlicher Grund sind die Kosten beim Wechsel der Terminkontrakte; der Fonds enthält aber auch anderes als Öl. Die App zeigt das bei jedem Rohstoff, der sich nicht einlagern lässt.

## 2. Welche Rohstoffe

| Gruppe | Rohstoffe | Tageskurse lang | Laufender Kurs |
|---|---|---|---|
| **Edelmetalle** | Gold, Silber, Platin, Palladium | Gold ab 2005 und Silber ab 2006 aus Fondsdateien; Platin nur monatlich, Palladium keine gelesene Reihe | Bitget, OKX |
| **Energie** | Öl (Brent, WTI), Erdgas USA | FRED: WTI ab 1986, Brent ab 1987, Gas ab 1997 | Bitget, OKX |
| **Industriemetalle** | Kupfer, Aluminium | nur monatlich (Weltbank ab 1960, FRED bis November 2026) | Kupfer bei Bitget und OKX, Aluminium keiner |
| **Landwirtschaft** | Weizen, Mais, Sojabohnen, Kaffee, Kakao, Zucker | nur monatlich | keiner |

- Gerechnet und angezeigt werden **13 Rohstoffe mit langer Reihe**. Palladium zeigt nur Kurs und Lage, bis genug Geschichte da ist. Öl zählt als ein Rohstoff; die App zeigt Brent und den Abstand zu WTI.
- Rohstoffe mit monatlichen Preisen bekommen keine Tages-Indikatoren wie RSI (14), sondern dieselben Größen auf Monatsbasis, klar beschriftet.
- **Europäisches Erdgas** ist für Deutschland wichtiger als US-Gas. Die Weltbank führt es monatlich, die App zeigt es als Lage dazu.

## 3. Was die Rückrechnung ergab

Monatsdurchschnitte der Weltbank, 13 Rohstoffe, bei Gold, Silber und Öl ab 1973, weil deren Preise vorher festgelegt waren. Zwischen Signal und Beginn der Messung liegt ein Monat.

### 3.1 Realer Preis

Tatsächliche Verbesserung der Vorhersage, gerechnet ab 1990 nur mit damals Bekanntem. Positiv heißt: kleinerer Fehler als mit dem langjährigen Schnitt.

| Zeitraum | alle 13 | besser bei | Gold | Kaffee | Zucker | Weizen | Mais | Aluminium | Kupfer | Öl |
|---|---|---|---|---|---|---|---|---|---|---|
| 6 Monate | 1,2 % | 10 von 13 | −7 % | 2 % | 2 % | 2 % | 2 % | 2 % | 0 % | 1 % |
| 1 Jahr | 2,2 % | 10 von 13 | −10 % | 4 % | 4 % | 4 % | 4 % | 4 % | 1 % | 2 % |
| 3 Jahre | 3,2 % | 11 von 13 | −7 % | 9 % | 6 % | 7 % | 6 % | 7 % | 3 % | 0 % |
| 5 Jahre | 3,7 % | 10 von 13 | −4 % | 10 % | 7 % | 7 % | 7 % | 8 % | 4 % | 0 % |

Ehrlich eingeordnet: Der Einfluss ist echt, aber klein. Er verschiebt die Mitte ein wenig, mehr nicht. Für Gold und Platin verschlechterte er die Vorhersage, dort zählt er nicht. Für Silber und Öl brachte er fast nichts.

### 3.2 Gold

| These | Ergebnis |
|---|---|
| Gold steigt, wenn der Realzins fällt | 1975 bis 1999 im Folgejahr +7,7 % gegenüber −3,7 %, seit 2000 umgekehrt: +8,3 % gegenüber +12,2 %. Als Erklärung des Augenblicks üblich, als Vorhersage untauglich. Seit 2022 löste sich der Zusammenhang auch in den Augen vieler Beobachter ([T. Rowe Price](https://www.troweprice.com/institutional/nz/en/insights/articles/2024/q4/what-is-driving-gold-prices-to-all-time-record-highs-apac.html)) |
| Real teures Gold bringt danach weniger | Rangkorrelation mit den folgenden zehn Jahren −0,54 (1975 bis 1999) und −0,91 (seit 2000). Dasselbe fand eine bekannte Studie ([Erb, Harvey](https://www.nber.org/papers/w18706)). Es sind aber nur wenige unabhängige Zehnjahreszeiträume, und teures Gold stieg seit 2000 trotzdem meist weiter |
| Zentralbanken treiben den Preis | Seit 2022 gut 1.000 Tonnen Käufe im Jahr ([RBC](https://www.rbcwealthmanagement.com/en-us/insights/golds-regime-change)), von der französischen Notenbank als wichtiger Grund des Anstiegs genannt ([Banque de France](https://www.banque-france.fr/en/publications-and-statistics/publications/how-can-we-account-increase-price-gold)). Zu kurz für eine Rückrechnung, daher Lage |

### 3.3 Verhältnisse

| Indikator | Ergebnis | Urteil |
|---|---|---|
| **Gold/Silver Ratio über 80** | Silber lief in den drei Jahren danach besser als Gold: +16,9 Punkte (1975 bis 1999, 100 % der Fälle) und +6,9 (seit 2000, 80 %) | Kandidat. Nur 35 bis 38 Monate je Hälfte, also wenige echte Fälle |
| **Copper/Gold Ratio** als Vorbote der Zinsen | bewegt sich seit 2000 gleichzeitig mit den Zinsen (Korrelation 0,54), auf die folgenden sechs Monate −0,11 | nur Lage. Als „Frühindikator“ bezeichnet sie auch eine [Studie von 2024](https://ideas.repec.org/a/eee/ecofin/v69y2024ipas1062940823001390.html), das ließ sich hier nicht bestätigen |

### 3.4 Positionen der Händler (COT)

Die US-Aufsicht CFTC veröffentlicht jede Woche, wer am Terminmarkt auf steigende und fallende Preise setzt. Üblich ist die Lesart: Sind Spekulanten extrem optimistisch, droht ein Rückschlag. In den Daten seit 1986 war es eher andersherum, und nicht einheitlich (Folgejahr +2,7 Punkte, 6 von 9 Rohstoffen). Das passt zur Forschung: [Gorton, Hayashi und Rouwenhorst](https://www.nber.org/papers/w13249) fanden für 31 Rohstoffe keinen Beleg, dass Positionen die Erträge vorhersagen. Die App zeigt sie als Lage und schreibt das dazu.

### 3.5 Trend als Schutz

| Rohstoff | größter Verlust beim Halten | nur über dem 10-Monats-Schnitt |
|---|---|---|
| Gold | −62 % | −34 % |
| Silber | −91 % | −62 % |
| Kupfer | −65 % | −40 % |
| Öl | −84 % | −45 % |
| Zucker | −95 % | −62 % |
| US-Erdgas | −89 % | −76 % |
| Weizen | −66 % | −69 % |

Bei 12 von 13 half der Trend, Weizen ist die Ausnahme. Monatspreise ohne Handelskosten.

### 3.6 Saison

Seit 2000 stieg US-Erdgas im Mittel im Dezember um 5,8 % und fiel im Februar und März um 4,4 und 5,9 %. Vor 2000 war das Muster ein anderes. Mais fiel in beiden Zeiträumen im Juli und August. Die App zeigt Seasonality als Schaubild je Rohstoff. In die Prognose geht sie nicht ein, solange sie nicht in beiden Zeiträumen trägt.

## 4. Einflüsse je Rohstoff

| Einfluss | Edelmetalle | Energie | Industriemetalle | Landwirtschaft | Quelle |
|---|---|---|---|---|---|
| Aktuelle Schwankung | **zählt** für die Breite | **zählt** | **zählt** | **zählt** | eigene Rechnung; Volatility Index für Gold (GVZ) und Öl (OVX) über FRED als Vergleich |
| Realer Preis | nein | Kandidat | Kandidat | Kandidat | Weltbank, FRED |
| US-Dollar | Lage | Lage | Lage | Lage | FRED; noch nicht zurückgerechnet |
| Realzins | Lage | – | – | – | FRED |
| Konjunktur, China | – | Lage | Lage, wichtig | – | OECD |
| Lagerbestände | Lage | Lage; **Prognose bei Öl** | Lücke: Börsenlager nicht frei belegt, KI | Lage; half in der Prognose nicht | EIA, USDA |
| Terminkurve (Contango, Backwardation) | – | KI; half in der Rückrechnung, aber keine laufende freie Quelle | KI | KI | Terminpreise der EIA enden im April 2024 |
| Positionen (COT) | Lage | Lage | Lage | Lage | CFTC |
| Förderung, OPEC | – | KI und Termine | KI | – | Meldungen |
| Zentralbankkäufe | Lage | – | – | – | Bedingungen des World Gold Council vor dem Bau lesen |
| Wetter, Ernte | – | Lage (Heizgradtage) | – | KI und Ernteschätzung | USDA |
| Krieg, Zölle, Sanktionen | Lage | Lage | Lage | Lage | Meldungen, KI |

Lager und Terminkurve sind laut derselben Forschung die Größen, die am ehesten etwas über künftige Erträge sagen. Beide sind am 01.01.2027 geprüft; Ergebnis in [38](38-faktoren.md).

Die Spalten mit „KI“ sind umgesetzt: zehn feste Themen je Rohstoff, siehe [13-ki-analyse.md](13-ki-analyse.md).

## 5. Seiten

- **Marktlage:** Barometer für alle, darunter vier Kacheln für die Gruppen mit ihren Rohstoffen, Farbe nach Entwicklung. Je Rohstoff: Preis in Euro und in der üblichen Einheit (Unze, Fass, Tonne), Trend, realer Preis als Skala, die drei wichtigsten Treiber und der nächste Termin.
- **Steckbrief:** wofür der Rohstoff gebraucht wird, wer ihn fördert, was den Preis bewegt, wie man ihn halten kann und was das kostet. Mit Stand und Quellen, jährlich zu prüfen, wie beim Coin-Check.
- **Indikatoren:** Trend, Valuation (Real Price, Gold/Silver Ratio), Seasonality, Sentiment (COT, GVZ, OVX), Macro (Real Yield, Dollar, Inventories), Muster (umgesetzt für sieben Rohstoffe mit Kontrakt bei OKX, siehe [14-chartanalyse.md](14-chartanalyse.md)).
- **Kursprognose:** wie bei Coins, ohne Zyklus. Bei Energie, Industriemetallen und Landwirtschaft steht immer dabei: „Das ist der Preis des Rohstoffs. Ein Fonds darauf kann deutlich schlechter laufen.“
- **Vermögen:** Gold- und Rohstoffprodukte im eigenen Bestand bekommen einen Verweis auf den passenden Rohstoff.

## 6. Daten

| Quelle | Wofür | Besonderheit |
|---|---|---|
| Weltbank, „Pink Sheet“ | Monatspreise seit 1960 | gelesene Datei endet im Dezember 2025; für 2026 gibt es eine neue Adresse. Die App muss die aktuelle Datei finden oder auf FRED ausweichen |
| FRED | Öl und Gas täglich, Metalle und Landwirtschaft monatlich (Reihen des Internationalen Währungsfonds), Volatility Index | Preis als Monatsmittel, erscheint verzögert |
| iShares | Gold (IAU), Silber (SLV), Rohstoffkorb (GSG) | Wert je Anteil, nicht je Unze; Gebühren sind abgezogen |
| Bitget, OKX | laufende Kurse | siehe [17, Abschnitt 7](17-markt-konzept.md) |
| CFTC | Positionen | Stand Dienstag, veröffentlicht meist am Freitag; die Rückrechnung muss den Tag der Veröffentlichung nehmen |
| EIA, USDA | Lager, Ernten | abgerufen ohne Schlüssel, in der Marktlage gezeigt; zurückgerechnet in [38](38-faktoren.md), Öllager zählen in der Prognose |

## 7. Grenzen

- Monatsdurchschnitte glätten. Echte Verluste waren größer, und ein Anstieg innerhalb des Monats verschwindet.
- Nur zwei Zeiträume mit wenigen großen Preisschüben (1970er, 2000er, 2021/22). Vieles, was hier gut aussieht, hängt an ihnen.
- Kriege, Kartelle und Wetter lassen sich nicht vorhersagen. Bei Energie ist die Spanne deshalb besonders breit: Nach einem Jahr lag Öl in der Hälfte der Fälle mehr als 26 % neben der Mitte, US-Erdgas mehr als 32 %.
