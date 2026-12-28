# 17 – Konzept: Aktienmärkte (Welt, Länder, Einzelaktien)

**Stand 28.12.2026. Konzept, noch nichts davon ist umgesetzt.** Es legt fest, was gebaut wird, woher die Daten kommen und welcher Einfluss etwas zählt. Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung.

## 1. Das Wichtigste in Kürze

1. **Drei Ebenen, von oben nach unten:** Welt → Länder → Einzelaktien. Jede Ebene erbt die Lage der darüberliegenden. Das ist gemessen: Der Weltmarkt erklärt 76 % der Schwankung deutscher und 64 % der japanischen Aktien, aber nur 32 % der indischen und 17 bis 19 % der chinesischen.
2. **MSCI World allein reicht nicht als Weltmaß.** Er enthält nur Industrieländer: kein China, kein Indien, kein Taiwan, kein Südkorea. 73 % sind USA. Er bleibt der Hauptindikator, daneben stehen immer der Weltindex mit Schwellenländern (ACWI, 65 % USA) und die Schwellenländer einzeln.
3. **Lage und Prognose werden streng getrennt.** Fast alle gewünschten Kennzahlen erklären gut, *warum* ein Markt steht, wo er steht. Kaum eine sagt, *wohin* er in den nächsten zwölf Monaten geht. Die App zeigt die erste Gruppe und rechnet nur mit der zweiten.
4. **Was in der Rückrechnung trug:** die aktuelle Schwankung (für die Breite der Spanne), die Bindung an den Weltmarkt, die Richtung der Zinsen, der Trend (weniger Verlust, nicht mehr Gewinn) und die Bewertung auf sehr lange Sicht.
5. **Was nicht trug:** Länder nach Wachstum, Bewertung, Trend oder Zuflüssen auszuwählen. Einzelaktien nach KGV, Umsatz- oder Gewinnwachstum.
6. **Daten:** Welt, Länder und Zahlen von Unternehmen mit US-Börsennotierung gibt es kostenlos und amtlich. Lücken sind Zahlen rein europäischer Unternehmen, Gewinnschätzungen, Einkaufsmanagerindizes und lange Kursreihen für Einzelaktien.

## 2. Was die Rückrechnung ergab

Gerechnet am 28.12.2026 mit den Fondsdateien von iShares, Reihen von FRED und den Pflichtmeldungen der US-Börsenaufsicht SEC. Jede Prüfung ist in zwei Zeiträume geteilt: Was nur im ersten hilft, zählt nicht.

### 2.1 Länder gegeneinander: Welches läuft besser?

27 Länderfonds, monatlich seit 1996, mit Ausschüttungen, in US-Dollar. „Vorsprung“ ist das beste Drittel minus das schlechteste, in Prozentpunkten je Jahr, bei Umschichtung jeden Monat und ohne Kosten.

| Auswahl nach | Vorsprung bis 2011 | Vorsprung ab 2012 | Urteil |
|---|---|---|---|
| Kursstärke der letzten 12 Monate (ohne den letzten) | +4,1 | −0,1 | verschwunden |
| Kursstärke der letzten 6 Monate | +2,9 | +1,7 | zu schwach, kann Zufall sein |
| Dividendenrendite (hoch = günstig) | +2,4 | +0,6 | zu schwach |
| Dividendenrendite gegenüber dem eigenen Schnitt | −0,2 | +1,4 | kann Zufall sein |
| Verlierer der letzten fünf Jahre | −4,6 | +0,5 | nein |
| Niedrige Schwankung | −3,1 | +0,3 | nein |
| Zuflüsse in den Fonds, 12 Monate | −5,3 | −0,2 | nein |
| Industrieproduktion (9 Länder) | +2,7 | −5,6 | kehrt sich um |
| Inflation (11 Länder) | +10,0 | −0,6 | verschwunden |
| Zinsniveau 10 Jahre (10 Länder) | +9,6 | −1,3 | verschwunden |
| OECD-Frühindikator hoch (11 Länder) | −5,5 | −5,0 | auffällig, aber mit Rückschaufehler, siehe 2.4 |

Dazu passt eine Untersuchung vieler Rechenwege: Die meisten Ländermuster liefern nur in 15 bis 20 % der Varianten deutliche Gewinne ([Universität Vaasa](https://osuva.uwasa.fi/bitstreams/c933fd48-833d-4971-b73a-a5719bc96fc0/download)). Ältere Arbeiten fanden mehr ([AQR](https://www.aqr.com/insights/research/journal-article/parallels-between-the-cross-sectional-predictability-of-stock-and-country-returns)).

**Folge:** Die App erstellt keine Rangliste „diese Länder steigen“. Sie zeigt je Land Lage, Bewertung und Risiko.

### 2.2 Ein Markt für sich: Wann lief es besser?

Bis zu 18 Länder, Kursindizes in Landeswährung ohne Dividenden. Unterschied der folgenden 12 Monate zwischen „Signal an“ und „Signal aus“, in Klammern die Zahl der Länder mit Vorteil.

| Signal | 1960 bis 1993 | seit 1994 | Urteil |
|---|---|---|---|
| Zehnjahreszins niedriger als vor einem Jahr | +5,3 (7 von 7) | +5,9 (9 von 11) | **bester Kandidat** |
| Inflation niedriger als vor einem Jahr | +0,6 (8 von 10) | +3,5 (8 von 12) | Kandidat |
| Kurs über dem 10-Monats-Schnitt | +4,4 (12 von 16) | +0,1 (10 von 18) | nicht für die Richtung |
| Kurs höher als vor einem Jahr | +0,2 (5 von 15) | −2,2 (6 von 18) | nein |
| Rückgang von mehr als 20 % | +2,1 (10 von 14) | +4,1 (11 von 18) | schwach |
| Industrieproduktion wächst | −2,8 (2 von 7) | −6,8 (1 von 10) | gute Wirtschaft, eher schwächere Folgejahre |
| Inflation über 4 % | −1,5 (5 von 9) | −1,8 (6 von 11) | uneinheitlich |

- **Trend senkt das Risiko.** Wer nur oberhalb des 10-Monats-Schnitts investiert war, hatte in 17 von 18 Ländern einen kleineren größten Verlust (USA −24 statt −53 %, Deutschland −30 statt −68 %, Japan −33 statt −74 %). Der Ertrag war in 11 Ländern höher, in 7 niedriger. Kosten, Steuern, Dividenden und Zinsen auf Geparktes fehlen in der Rechnung, und Monatsdurchschnitte glätten die Verluste.
- **Schwankung ist vorhersagbar, Richtung kaum.** Bei sieben großen Märkten hängt die Schwankung des nächsten Monats deutlich an der des letzten (Korrelation 0,49 bis 0,70), die Richtung fast nicht (−0,13 bis 0,11).

### 2.3 USA: Bewertung und Konjunktur

Rangkorrelation mit der folgenden Entwicklung des US-Markts.

| Kennzahl | 12 Monate, bis 1993 / seit 1994 | 10 Jahre, bis 1993 / seit 1994 |
|---|---|---|
| Börsenwert im Verhältnis zum BIP | −0,38 / −0,36 | **−0,79 / −0,57** |
| Börsenwert zu Gewinnen aus zehn Jahren (Ersatz für das Shiller CAPE) | −0,40 / −0,18 | **−0,66 / −0,61** |
| Zinskurve | 0,14 / 0,02 | 0,28 / 0,42 |
| Kreditaufschlag | 0,12 / −0,15 | 0,48 / 0,05 |
| Inflation | 0,08 / −0,01 | 0,48 / −0,16 |
| Konsumklima | −0,04 / −0,11 | −0,24 / −0,29 |
| Baugenehmigungen | −0,19 / 0,16 | −0,20 / 0,15 |
| VIX | – / −0,02 | – / −0,14 |

**Bewertung taugt für zehn Jahre, kaum für zwölf Monate.** Vorsicht: Je Hälfte sind das nur rund drei unabhängige Zehnjahreszeiträume, und die Bewertung steigt seit Jahrzehnten im Trend. Beide Werte stehen derzeit am oberen Ende der Geschichte (Börsenwert zum BIP rund 2,6).

### 2.4 Der OECD-Frühindikator ist nicht so gut, wie er aussieht

„Unter 100 und steigend“ brachte seit 1994 in 12 von 12 Ländern bessere Folgejahre (+9,5 Punkte). Das ist **nicht verwertbar, solange es ungeprüft ist**: Die OECD berechnet frühere Werte laufend neu und kennt dabei die Zukunft. Bei mehreren Ländern stecken zudem Aktienkurse im Indikator. Die damals veröffentlichten Stände ließen sich nicht abrufen. Die App zeichnet deshalb ab dem ersten Tag jeden Stand selbst auf und zeigt den Wert bis dahin nur als Lage.

### 2.5 Einzelaktien

Rund 500 bis 1.150 US-Unternehmen mit mehr als 2 Mrd. US-Dollar Streubesitz, 15 Jahre (Mitte 2010 bis Mitte 2025), Zahlen des Vorjahres gegen die Kursentwicklung des Folgejahres. „Güte“ ist die mittlere Rangkorrelation; 0 heißt kein Zusammenhang, 1 perfekt.

| Kennzahl | Güte | Jahre mit richtigem Vorzeichen | bestes minus schlechtestes Fünftel |
|---|---|---|---|
| **Gewinn des laufenden Jahres, im Nachhinein bekannt** | **0,14** | 13 von 15 | **+10,9** |
| Rückkäufe | 0,06 | 10 von 15 | +1,2 |
| Freier Cashflow zum Börsenwert | 0,06 | 10 von 15 | +3,8 |
| Umsatz zum Börsenwert (KUV) | 0,05 | 9 von 15 | +3,8 |
| Eigenkapitalrendite (ROE) | 0,05 | 10 von 15 | −0,7 |
| EBIT zum Börsenwert (nah an EV/EBITDA) | 0,04 | 9 von 15 | +0,6 |
| Gewinnrendite (KGV) | 0,04 | 8 von 15 | +0,4 |
| Bruttogewinn zum Vermögen | 0,04 | 8 von 15 | +3,0 |
| EBIT-Marge | 0,00 | 8 von 15 | −4,2 |
| Umsatzwachstum des Vorjahres | −0,02 | 7 von 15 | +0,6 |
| Gewinnwachstum des Vorjahres | −0,02 | 7 von 15 | −2,4 |
| Kurs-Buchwert | −0,02 | 7 von 15 | −0,1 |
| Kursanstieg des Vorjahres | −0,04 | 5 von 14 | −3,8 |
| Wenig Schulden | −0,03 | 8 von 15 | −2,4 |

- **Deine Leitfrage stimmt:** Entscheidend ist, wie sich die Gewinne entwickeln. Nur kennt sie vorher niemand. Selbst mit diesem Wissen erklärt der Gewinn nur einen kleinen Teil.
- **Schon bekanntes Wachstum ist eingepreist.** Es sagt für sich genommen nichts über das nächste Jahr.
- **Das Risiko einer einzelnen Aktie ist groß:** Im Mittel verloren 11 % der Unternehmen binnen eines Jahres mehr als 30 %, in schlechten Jahren jedes dritte. Nur 45 % schlugen den Durchschnitt.
- **Grenzen:** Der Kurs ist aus Pflichtangaben abgeleitet (Streubesitz je Aktie, einmal im Jahr), ohne Dividenden. 5 bis 9 % der Unternehmen fehlen im Folgejahr, etwa nach Übernahme oder Pleite; das schönt das Bild. Bei so vielen Prüfungen fällt immer etwas zufällig gut aus.
- **Fonds nach diesen Regeln** blieben hinter dem S&P 500 oder gleichauf: Momentum +0,1, Quality −0,2, Value −1,2, kleine Werte −2,1, geringe Schwankung −2,5 Punkte je Jahr (seit 2011/2013). Der Kursmaßstab ist dabei selbst ein Fonds.

### 2.6 Was die Forschung sagt

| Thema | Befund |
|---|---|
| Kennzahlen insgesamt | Die Mehrheit von 153 Kennzahlen lässt sich in 93 Ländern bestätigen ([Jensen, Kelly, Pedersen](https://research.cbs.dk/en/publications/is-there-a-replication-crisis-in-finance/)), aber der Vorteil schrumpft nach der Veröffentlichung ([McLean, Pontiff](https://www.bc.edu/bc-web/schools/carroll-school/news/2017/pontiff-paper.html)) |
| Vorhersage des Gesamtmarkts | Von 29 neueren Größen ist mehr als ein Drittel schon im Nachhinein nicht mehr bedeutsam, von den übrigen versagt die Hälfte im Praxistest ([Goyal, Welch, Zafirov](https://academic.oup.com/rfs/article/37/11/3490/7749383)) |
| Wirtschaftswachstum | Länder mit mehr Wachstum hatten 1900 bis 2002 eher *niedrigere* Aktienerträge, Korrelation −0,37 über 16 Länder ([Ritter](https://site.warrington.ufl.edu/ritter/files/2015/04/Economic-growth-and-equity-returns-2005.pdf)) |
| Trend | Über zwölf Monate in 58 von 58 Terminmärkten positiv ([Moskowitz, Ooi, Pedersen](https://fairmodel.econ.yale.edu/ec439/jpde.pdf)), mit langen Durststrecken |
| Käufe von Insidern | Ungewöhnliche, nicht regelmäßige Käufe und Verkäufe hatten Aussagekraft (0,82 Punkte je Monat, 1986 bis 2007), regelmäßige keine ([Cohen, Malloy, Pomorski](https://www.nber.org/papers/w16454)) |
| Leerverkäufe | Für den Gesamtmarkt 1973 bis 2013 starker Vorbote, seither umstritten ([Rapach, Ringgenberg, Zhou](https://econpapers.repec.org/RePEc:eee:jfinec:v:121:y:2016:i:1:p:46-65)) |
| Kurs nach Quartalszahlen | Das lange bekannte Nachlaufen ist bei großen Aktien umstritten oder verschwunden ([UCLA](https://anderson-review.ucla.edu/is-post-earnings-announcement-drift-a-thing-again)) |
| Änderung der Gewinnschätzungen | Ältere Studien finden eine Wirkung, vor allem nach oben ([Universität Hongkong](https://hub.hku.hk/bitstream/10722/182132/1/Content.pdf)); ob sie noch besteht, ist nicht belegt |
| Krisen und Kriege | Nach 32 Ereignissen im Mittel −6 % in 17 Handelstagen, Erholung in 16 weiteren; Ausnahme Ölkrise 1973 mit fast sechs Jahren ([Bericht über eine Auswertung der Deutschen Bank](https://finance.yahoo.com/news/happens-stocks-geopolitical-market-shock-234744625.html)) |
| Einzelaktien | 4 % der US-Aktien erzeugten seit 1926 den gesamten Mehrwert gegenüber Staatspapieren ([Bessembinder](https://wpcarey.asu.edu/index.php/department-finance/faculty-research/do-stocks-outperform-treasury-bills)) |
| KI als Vorhersager | Rückrechnungen mit Sprachmodellen täuschen, weil das Modell die Vergangenheit kennt ([Glasserman, Lin](https://arxiv.org/abs/2309.17322)) |

Gelesen wurden Zusammenfassungen und Auszüge aus einer Websuche, nicht die vollständigen Arbeiten.

## 3. Regel für jeden Einfluss

| Zeichen | Bedeutung |
|---|---|
| **Zählt** | verschiebt oder verengt die Prognose, weil es in beiden Zeiträumen trug |
| **Kandidat** | wird beim Bau mit täglichem Wissensstand zurückgerechnet und zählt nur bei Erfolg |
| **Lage** | wird gezeigt und erklärt, verändert die Prognose nicht |
| **KI** | nur aus Texten zu beurteilen; auf Knopfdruck, mit Quellen und Datum |
| **Lücke** | keine freie, erlaubte Quelle; steht als „fehlt“ in der App, nicht als 0 |

Ein Einfluss steigt nur auf, wenn er mit dem damaligen Wissensstand gerechnet ist (Tag der Veröffentlichung, nicht Ende des Quartals) und in beiden Hälften sowie in der Mehrheit der Märkte hilft.

## 4. Ebene 1: Welt

**Frage:** Wie entwickeln sich weltweite Gewinne, Liquidität und Bewertungen?

| Dein Punkt | Urteil | Umsetzung und Quelle |
|---|---|---|
| **A. Konjunktur:** BIP, Konsum, Handelsvolumen, Industrieproduktion | Lage | OECD; kommt spät und sagte Kurse nicht voraus |
| Einkaufsmanagerindizes (PMI) | Lücke | gehören S&P Global und werden verkauft ([Angebot](https://www.marketplace.spglobal.com/en/datasets/purchasing-managers-index-pmi-(1669318732))); Ersatz ist der OECD-Frühindikator |
| Wichtigste Volkswirtschaften, Gleichlauf oder Auseinanderlaufen | Lage | Anteil der zwölf Länder mit steigendem Frühindikator, als Punktreihe |
| **B. Geldpolitik:** Fed, EZB, Bank of Japan, People's Bank of China | Lage | FRED, EZB; China nur, soweit frei verfügbar |
| Anleiherenditen und ihre Richtung | **Kandidat** | bester Befund in 2.2; 11 Länder über FRED |
| Liquidität, Zentralbankbilanzen, Zinsdifferenzen | Lage | Bilanzen von Fed, EZB, BoJ über FRED; bei Aktien noch nicht geprüft |
| **C. Gewinne:** EPS-Wachstum, Margen, Produktivität | Lage | aus Pflichtmeldungen aufsummiert, zuerst nur US-Teil (73 % des MSCI World) |
| Gewinnrevisionen | Lücke | nur kostenpflichtig |
| KI-Investitionen, Automatisierung, Investitionen | Lage + KI | Investitionsausgaben der großen Technologiekonzerne aus Pflichtmeldungen, das ist messbar statt gefühlt |
| **D. Bewertung:** Shiller CAPE, Kapitalisierung zum BIP | **Zählt nur ab fünf Jahren** | für die USA aus FRED selbst gerechnet; kürzer nur Lage |
| Forward KGV, KBV | Lage | von Hand aus dem Datenblatt der MSCI (Stand 30.11.2026: KGV 21,2, erwartet 16,5, KBV 3,9; [MSCI](https://www.msci.com/indexes/index/990100/msci-world-index)); automatischer Abruf erst nach Prüfung der Bedingungen |
| Unterschiede zwischen Regionen | Lage | Dividendenrendite je Land gegenüber dem eigenen Schnitt, einheitlich aus den Fondsdateien |
| Konzentration, US-Gewicht | Lage, wichtig | Fondsdatei: zehn größte Werte 26 % des MSCI World; Verlauf zeichnet die App ab Start selbst auf |
| **E. Kapitalströme:** ETF-Zuflüsse | Lage | aus der Zahl der Fondsanteile; sagte Kurse nicht voraus |
| Institutionelle Gelder, Staatsfonds, Pensionsfonds | Lücke / nein | erscheinen mit Monaten Verzug, kein Nutzen für die Prognose erkennbar |
| Risikoappetit | **Zählt für die Breite** | Schwankung (VIX, eigene Messung), Kreditaufschlag, Finanzstress (NFCI) |
| **F. Risiken:** Konflikte, Handelskriege, Lieferketten, Energie, Pandemien | KI + Meldungen | Wirkung meist kurz, siehe 2.6; Ausnahme anhaltende Energiekrisen, deshalb Ölpreis als eigene Kennzahl |
| Systemische Risiken, globale Verschuldung | Lage | Kreditaufschlag und NFCI zeigen Stress früher als Schuldenstände |

## 5. Ebene 2: Länder und Indizes

**Frage:** Wie entwickeln sich die Gewinne eines Landes, und was ist der Markt bereit, dafür zu bezahlen?

### 5.1 Welche Märkte

| Region | Märkte mit eigener Seite | Hinweis |
|---|---|---|
| Nordamerika | USA (S&P 500, **Nasdaq 100**, kleine Werte), Kanada | Nasdaq ist kein Land und steht deshalb unter USA |
| Europa | Europa gesamt, **Deutschland**, Frankreich, Großbritannien, Schweiz, Niederlande, Italien, Spanien, Schweden | für den DAX fehlt eine freie, amtliche Kursreihe; gezeigt wird MSCI Germany (51 Werte) und so benannt |
| Asien | Japan, **China**, Indien, Taiwan, Südkorea, Hongkong, Australien | China als breiter Index (542 Werte) und als große Werte |
| Weitere | Brasilien, Mexiko, Südafrika, Schwellenländer gesamt | |

Die Kurse stammen aus den Fondsdateien von iShares (Nutzung laut Datei nur persönlich und nicht kommerziell). Gezeigt wird immer **in Euro**, dazu getrennt: Was kam vom Markt, was von der Währung.

### 5.2 Kennzahlen

| Dein Punkt | Urteil | Umsetzung und Quelle |
|---|---|---|
| **A. Makro:** BIP, Industrieproduktion, Arbeitslosigkeit, Konsumklima, Einzelhandel, Investitionen, Außenhandel | Lage | OECD-Schnittstelle, kostenlos ([Beschreibung](https://www.oecd.org/en/data/insights/data-explainers/2024/09/api.html)). FRED reicht nicht: Inflation endet dort 2025, Industrieproduktion 2024 |
| PMI | Lücke | wie oben, Ersatz Frühindikator |
| **B. Leitzins, Zinserwartungen, QE/QT, Liquidität** | Lage | Zentralbanken, FRED; Zinserwartung als Abstand kurzer zu langer Zinsen |
| Zehnjahreszins, Inflation, Kerninflation | **Kandidat** (Richtung) | siehe 2.2 |
| **C. Gewinn- und Umsatzwachstum, Margen im Index** | Lage | USA selbst aufsummiert; andere Länder Lücke, bis das europäische Register startet |
| Dividendenentwicklung | Lage | Ausschüttungen der Fonds seit 1996 |
| Produktivität, Wettbewerbsfähigkeit | Lage | OECD, jährlich, klein gezeigt |
| Branchenzusammensetzung | Lage, wichtig | erklärt vieles: Taiwan ist zu 73 % Technologie, in Südkorea stellen zehn Werte 58 % |
| **D. KGV, Forward KGV, KBV, CAPE je Land** | Lücke, teils von Hand | einheitlich frei ist nur die Dividendenrendite |
| Dividendenrendite, Kapitalisierung zum BIP | Lage | letztere außerhalb der USA bei FRED nur bis 2020, daher vorerst nur USA |
| **E. Steuern, Staatsprogramme, Handel, Zölle, Stabilität, Regulatorik** | KI | Steckbrief je Land mit Quellen und Datum |
| Staatsverschuldung, Demografie, Energie | Lage | OECD; langsame Größen, nur als Steckbrief |
| **F. Wechselkurs, Zinsdifferenz, Kapitalflüsse, Währungsrisiko** | Lage, wichtig | EZB-Kurse; Anteil der Währung am eigenen Ergebnis |

„Der ETF steigt, obwohl die Wirtschaft schwächelt“ bekommt ein festes Bild: **Kursänderung = Gewinn + Bewertung + Dividende + Währung**, als vier Balken. Für die USA vollständig, für andere Länder zunächst nur Dividende, Währung und Rest; der Rest heißt auch so.

## 6. Ebene 3: Einzelaktien („Aktien-Check“)

| Dein Punkt | Urteil | Umsetzung und Quelle |
|---|---|---|
| **A. Umsatz- und Gewinnwachstum, EBIT/EBITDA** | Lage | Pflichtmeldungen der SEC; allein ohne Vorhersagekraft |
| Margen, Effizienz | Lage | Verlauf über zehn Jahre statt Einzelwert |
| Free Cashflow | Kandidat | |
| Verschuldung, Liquidität | Lage, als **Warnung** | bringt keinen Mehrertrag, hilft aber gegen böse Überraschungen |
| ROE | Lage | kann durch Schulden geschönt sein; daneben der Bruttogewinn zum Vermögen |
| Prognosen des Managements | KI | aus der Pflichtmeldung zu den Quartalszahlen (Formular 8-K, Punkt 2.02) |
| **B. KGV, Price-to-Sales, EV/EBITDA** | Lage | immer gegen die eigene Geschichte *und* die Branche |
| Forward P/E, PEG | Lücke | brauchen Schätzungen. PEG teilt zwei unsichere Zahlen und wird auch später nicht zählen |
| DCF | Lage, **umgekehrt** | kleine Änderungen der Annahmen kippen das Ergebnis. Statt eines Kursziels rechnet die App rückwärts: „Der Kurs verlangt x % Wachstum je Jahr. In den letzten fünf Jahren waren es y %.“ |
| Eigene Geschichte, Wettbewerber | Lage | Branche nach dem SEC-Schlüssel, Vergleichsgruppe änderbar |
| **C. Marktanteile, Moat, Konkurrenz, Preissetzung, Innovation, Abhängigkeiten** | KI, mit messbarem Beleg | Belege: stabile Bruttomarge, Forschung zum Umsatz. Kunden mit mehr als 10 % Umsatzanteil müssen US-Unternehmen nennen |
| **D. Institutionelle Käufe** | Lage | Pflichtmeldung 13F, bis 45 Tage alt |
| Insider | Kandidat | Pflichtmeldung Formular 4; nur ungewöhnliche Käufe, keine Verkäufe werten |
| Short Interest | Lage | FINRA, zweimal im Monat; Bedingungen vor dem Bau lesen |
| Analystenrevisionen, Optionsmarkt | Lücke | nur kostenpflichtig; Ersatz für die Optionen ist die gemessene Schwankung |
| Relative Stärke | Lage | gegen Welt, Land und Branche |
| **E. Zinsen, Inflation, Konjunktur, Währung** | geerbt | kommt aus Ebene 1 und 2, wird nicht doppelt gezählt |
| Regulierung, Geopolitik | KI | |

**Quartalszahlen, Produkte, Wettbewerb:** Solche Tage lassen sich nicht vorhersagen, aber ankündigen. Jede Aktie zeigt „Nächste Zahlen voraussichtlich um den …“ (geschätzt aus früheren Terminen und so gekennzeichnet) und „So stark bewegte sich der Kurs an früheren Terminen“. Vor dem Termin wird die Spanne breiter.

## 7. Was zusätzlich hilft

| Neu | Warum |
|---|---|
| **Bindung an den Weltmarkt** | zeigt, ob ein zweiter ETF überhaupt etwas streut |
| **Blick durch das eigene Depot** | Wer World-, Nasdaq- und S&P-Fonds hält, besitzt dieselben Werte mehrfach. Aus den Fondsdateien berechnet: echter Anteil je Land, Branche und Unternehmen. Wahrscheinlich der nützlichste Teil für dich |
| **Zahl der wirksamen Werte** | der S&P 500 verhält sich nach Gewichten wie 51 gleich große Aktien, Südkorea wie 10 |
| **Aktienzahl** | Rückkäufe senken sie, Ausgaben verwässern; zuverlässiger als EPS-Wachstum allein |
| **Gewinnqualität** | Abstand zwischen gemeldetem Gewinn und Geldzufluss, als Warnung |
| **Kreditaufschlag und Finanzstress** | melden Krisen meist früher als Konjunkturdaten |
| **Verlustrisiko statt Kursziel** | „In 10 von 100 Jahren verlor ein solcher Markt mehr als x %“ |
| **Teuer und fallend zugleich** | Kombination aus Bewertung und Trend, als Kandidat zu prüfen |

**Bewusst nicht dabei:** Kursziele von Analysten, Saisonregeln („Sell in May“), Elliott-Wellen für Einzelaktien, ein Gesamtpunktwert ohne Erklärung.

## 8. Prognose

- **Aufbau:** Spannen für 1, 3, 6 und 12 Monate, 3, 5 und 10 Jahre aus den Verläufen des Markts, Breite nach aktueller Schwankung. Die Bausteine `PriceOutlook` und `Accuracy` gibt es schon; der Vierjahreszyklus von Bitcoin entfällt.
- **Vererbung:** Land = Bindung × Weltprognose + eigener Teil. Einzelaktie = Bindung × Land + Branche + eigener Teil. Das Prinzip kennt die App von `BitcoinLead`.
- **Einflüsse:** nur Kandidaten, die die Regel aus Abschnitt 3 bestehen. Bewertung verschiebt erst ab fünf Jahren.
- **Einzelaktien:** Ohne lange Kursreihe gibt es keine Prognose, sondern die Spanne vergleichbarer Aktien und ein klares „nicht berechenbar“.
- **Bilanz:** Trefferquote je Zeitraum neben der einfachen Annahme „wie im langjährigen Schnitt“. Ist die App nicht besser, steht das dort.
- **Chartanalyse:** für Indizes erst nach einem eigenen Lauf von `tools/ChartStudy`; die Fondsdatei hat nur Schlusskurse, keine Kerzen.

## 9. KI

- Wie bei Krypto: eigener Schlüssel, nur auf Knopfdruck, Kosten vorher genannt, Ergebnis mit Quellen und Datum.
- **Drei Aufgaben:** Welt- und Länderrisiken, Wettbewerb und Marktposition eines Unternehmens, Zusammenfassung der neuesten Quartalsmeldung mit Vergleich zur vorigen.
- **Was sie bekommt:** Pflichtmeldungen der SEC, eigene Websuche und die Einstufungen der App. **Was nicht:** dein Bestand, Beiträge von Telegram, Rohdaten von FRED und iShares.
- KI-Urteile ändern Spannen nur wie bei Bitcoin (`AiBlend`) und werden getrennt bilanziert. Eine Rückrechnung ist nicht ehrlich möglich, siehe 2.6.

## 10. Datenquellen

| Quelle | Wofür | Kosten | Stand |
|---|---|---|---|
| iShares-Fondsdateien | über 30 Länder und Regionen seit bis zu 30 Jahren, Ausschüttungen, Anteile, Zusammensetzung, Tageskurs jedes enthaltenen Werts | frei, nur persönlich und nicht kommerziell | geprüft, 44 Fonds gelesen |
| SEC, `data.sec.gov` | Bilanzen, Quartalszahlen, Pflichtmeldungen aller in den USA gelisteten Unternehmen, auch SAP | frei, ohne Schlüssel, höchstens 10 Anfragen je Sekunde ([SEC](https://www.sec.gov/search-filings/edgar-application-programming-interfaces)) | geprüft; `www.sec.gov` lehnte Anfragen ohne Kontaktangabe ab |
| FRED | Zinsen, USA, Aktienindizes von 18 Ländern | frei, eigener Schlüssel empfohlen | geprüft |
| OECD | Konjunktur je Land | frei, höchstens 60 Abrufe je Stunde ([OECD](https://www.oecd.org/en/data/insights/data-explainers/2024/11/Api-best-practices-and-recommendations.html)) | nicht abgerufen, in der Entwicklungsumgebung gesperrt |
| EZB | Wechselkurse | frei | im Einsatz |
| FINRA | Leerverkäufe USA | frei, Bedingungen offen | nicht geprüft |
| ESAP, europäisches Register | Zahlen europäischer Unternehmen | frei | startet bis 10.07.2027 stufenweise ([ESMA](https://www.esma.europa.eu/node/223341)) |
| Kursanbieter mit eigenem Schlüssel | lange Kursreihen für Einzelaktien, Schätzungen | siehe unten | nicht geprüft |

**Kurse für Einzelaktien:**

1. **Ohne Anbieter:** Die Fondsdateien enthalten den Tageskurs jedes gehaltenen Werts (Weltfonds ACWI: 2.127 Aktien). Die App zeichnet sie ab dem ersten Tag auf. Kostenlos und laut Datei für den persönlichen Gebrauch gedacht, aber ohne Vergangenheit und einen Tag verzögert.
2. **Mit eigenem Schlüssel:** Tiingo (kostenlos bis 500 Aktien im Monat, laut Übersichtsseiten; deutsche Börsenplätze nicht bestätigt, dauerhaftes Speichern im kostenlosen Tarif offenbar untersagt), Twelve Data (800 Abrufe am Tag kostenlos), EODHD (Fundamentaldaten [59,99 US-Dollar im Monat](https://eodhd.com/pricing)), FMP (kostenlos 250 Abrufe am Tag, weltweite Abdeckung nur im teuersten Tarif). Angaben überwiegend von Dritten, vor dem Bau auf den Anbieterseiten prüfen.

Yahoo Finance und das Auslesen von Webseiten nutzt die App nicht, solange keine Erlaubnis belegt ist.

## 11. Oberfläche

**Menü:** Der Bereich „Markt“ wird zu groß. Vorschlag:

| Bereich | Seiten | Frage |
|---|---|---|
| Märkte | eine Seite, alle Märkte | Steigen oder fallen die Märkte gerade? |
| Krypto | Bitcoin-Lage, Indikatoren, Prognose, Coin-Check | wie bisher |
| **Aktien** | **Weltlage**, **Länder**, **Aktien-Check**, **Prognose** | siehe unten |

Alte Adressen leiten weiter. Jede Seite beginnt mit einem Bild und einer Zahl, Erklärungen sind eingeklappt.

- **Weltlage:** ein Barometer, vier Balken (Konjunktur, Geldpolitik, Bewertung, Stress), darunter eine Weltkarte als Kacheln, Größe nach Gewicht im Weltindex, Farbe nach Entwicklung. Ein Klick führt zum Land.
- **Länder:** Tabelle mit fünf Spalten (12 Monate in Euro, Trend, Bewertung, Zinsrichtung, Bindung an die Welt). Je Land eine Seite mit den vier Balken „Woher kam die Entwicklung?“, den größten Werten und dem Steckbrief.
- **Aktien-Check:** Suche nach Name, Kürzel oder ISIN. Fünf Fragen mit je einer Skala: Wächst es? Verdient es gut? Ist es teuer? Ist es solide? Wie stark schwankt es? Fehlt etwas, steht dort „fehlt“. Vorgelegt werden zuerst Werte aus dem eigenen Depot.
- **Prognose:** dieselbe Darstellung wie bei Coins.
- **Startseite:** die Marktkachel zeigt Bitcoin und Welt nebeneinander. **Vermögen:** neuer Abschnitt „Was steckt wirklich in meinem Depot?“.

## 12. Technik

- `Application/Equities` (Märkte, Länder, Unternehmen, Prognose), Quellen in `Api/Equities`. Die Steuer bleibt unberührt.
- Reihen weiter in `MarketSeries`. Neu: `Company` (SEC-Nummer, Kürzel, ISIN, Branche), `CompanyFact` (Kennzahl, Zeitraum, Wert, **Tag der Meldung**), `FundHolding` je Fonds und Tag, `Reading` für veröffentlichte Stände.
- Der Tag der Meldung und der damalige Stand sind Pflicht, sonst ist jede Rückrechnung geschönt.
- Unternehmen werden erst geladen, wenn man sie öffnet oder besitzt. Keine Seite wartet auf eine Quelle (`SingleRun`, `remembered`).
- `decimal`, UTC, Tests zuerst, Quellen nur mit nachgestellten Antworten in den Tests.
- Zuordnung ISIN zu Kürzel: über Fondsdateien und SEC-Liste nach Namen, Zweifelsfälle fragt die App; [OpenFIGI](https://www.openfigi.com/api/documentation) als Ergänzung.

## 13. Reihenfolge

| Etappe | Inhalt | Umfang |
|---|---|---|
| 1 | Menü, Fondsdaten für alle Märkte, Weltlage, Länderübersicht in Euro | mittel |
| 2 | Blick durch das eigene Depot | klein bis mittel |
| 3 | Länderseiten mit Konjunktur, Zinsen, Bewertung, Währung | groß |
| 4 | Prognose für Welt und Länder mit Rückrechnung nach damaligem Stand | groß |
| 5 | Aktien-Check mit SEC-Zahlen und fünf Skalen | groß |
| 6 | Termine, Quartalszahlen, Insider, Leerverkäufe | mittel |
| 7 | KI für Länder und Unternehmen, Startseite, Suche | mittel |

Jede Etappe ist ein eigener Pull Request und für sich nutzbar. Die Steuer auf Wertpapiere (P20) ist davon unabhängig.

## 14. Offene Entscheidungen

| Frage | Vorschlag |
|---|---|
| Kurse für Einzelaktien: kostenlos ab heute aufzeichnen oder Anbieter mit eigenem Schlüssel? | kostenlos beginnen, Anbieter später als Ergänzung |
| Die SEC verlangt eine Kontaktangabe in jeder Anfrage. Darf die App eine Adresse senden, die du selbst in den Einstellungen einträgst? | ja, freiwillig; ohne sie bleiben nur die Zahlen aus `data.sec.gov` |
| Menü teilen in Märkte, Krypto und Aktien? | ja |

## 15. Grenzen

- Aktienmärkte sind besser erforscht und stärker beobachtet als Krypto. Ein dauerhafter Vorsprung ist hier unwahrscheinlicher.
- Deutsche und europäische Unternehmen ohne US-Notierung haben bis auf Weiteres keine automatischen Zahlen. Das steht dann auf ihrer Seite.
- Die Rückrechnungen stammen aus Rechenskripten für dieses Konzept, die nicht im Repository liegen. Was zählt, wird in Etappe 4 und 5 mit damaligem Wissensstand neu gerechnet und hier ersetzt.
