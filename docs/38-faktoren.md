# 38 – Faktoren für Aktien, Fonds und Rohstoffe

Welche Faktoren bewegen Aktien, Fonds und traditionelle Märkte, was davon macht eine Kursprognose verlässlicher, und wie schwer soll jeder zählen? Dieses Kapitel gleicht die Liste des Nutzers (Geldpolitik, Konjunktur, Rohstoffe, Geopolitik, Nachrichten, drei Gewichtungen) mit der App ab und hält die Messung fest. **Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung.**

## Das Ergebnis in vier Sätzen

1. Die Faktoren sind sinnvoll, um zu **verstehen**, was gerade geschieht. Fast alle zeigt die App schon, nur an anderer Stelle als in der Prognose.
2. Als **Vorhersage** taugen sie nicht: Keiner von 33 hätte die Kursspannen in beiden Hälften der Geschichte spürbar genauer gemacht, wenn es um ein Jahr geht. Gemischt war es nicht besser.
3. Die vorgeschlagenen Gewichte sind nur **zum Teil prüfbar**. Der Makro-Teil von 60/25/15 machte Prognosen für drei und sechs Monate ungenauer; 70/20/10 änderte fast nichts. Deshalb haben die Faktoren in der Mitte der Spannen das Gewicht 0, und die Seite zeigt das samt Messwert.
4. Bei **Einzelaktien** kommt der größte Teil der Bewegung von der Firma selbst. Deshalb zeigt der Aktien-Check diesen Anteil, und eine KI kann auf Wunsch nachsehen, was dahintersteckt.

Das passt zur „goldenen Regel“ der Liste: Makro und Geopolitik gehören ins Risikobild, nicht ins Timing. Fürs Risiko gibt es das Black-Swan-Barometer ([22](22-black-swan.md)).

## Abgleich mit der Liste

„Gemessen“ heißt: in der Rückrechnung unten geprüft.

| Faktor | sinnvoll? | in der App | gemessen |
|---|---|---|---|
| Zinserwartung 6 bis 18 Monate | ja, Märkte handeln Erwartungen | Marktlage, Indikatoren | Zweijahreszins gegen Leitzins |
| Dot Plot, Aussagen der Notenbank | ja, aber Text statt Zahlenreihe | Termine in der Marktlage, KI | nein |
| Liquidität (QE, QT) | ja, überlagert sich mit Zinsen | Marktlage, Fed-Bilanz | Net Liquidity, M2 |
| Zinskurve 2/10 | Warnzeichen für Rezessionen, Vorlauf stark schwankend | Black Swan | zehn Jahre gegen drei Monate |
| Realzinsen | ja, vor allem bei Gold und Wachstumsaktien | Indikatoren | Höhe und Veränderung |
| Wirtschaftsleistung gegen Erwartung | die Überraschung zählt, nicht der Wert | Frühindikator der OECD je Land | Industrieproduktion; Erwartungen haben keine freie Quelle |
| Inflation (CPI, PCE), Nachfrage oder Angebot | ja; die Trennung bleibt ein Urteil | Marktlage, KI | Höhe und Richtung |
| Arbeitsmarkt (Quote, NFP, JOLTS, Löhne) | ja, eher nachlaufend | Black Swan, Termine | Sahm Rule, Erstanträge |
| PMI, ISM | ja, guter Taktgeber | keine freie Quelle | Philly Fed als Ersatz |
| Credit Spreads | ja, das beste Stresszeichen | Marktlage, Black Swan | Höhe, Veränderung, Excess Bond Premium |
| Dollar, Öl, Gas, Kupfer | ja | Marktlage | Dollar, Öl, Kupfer, Kupfer/Gold |
| Zölle, Lieferketten, Regulierung | ja, je Firma und Land sehr verschieden | KI | Geopolitik- und Unsicherheits-Index |
| Staatsschulden, Fiskalpolitik | langsam, kein Zeitpunkt ablesbar | Black Swan | Staatsschulden der USA |
| Demografie | wirkt über Jahrzehnte | nicht enthalten | nein, zu wenige unabhängige Zeiträume |
| Quartalszahlen, Ausblick | ja, der wichtigste Einzelauslöser | Aktien-Check ([25](25-einzelaktien.md)) | Kursbewegung danach, je Firma |
| Kunden, Lieferanten, Branche | ja | Aktien-Check (Anteil der Firma), KI | nein |
| geänderte Gewinnschätzungen | ja, gut belegt | KI; keine freie Zahlenreihe | nein |
| Kursziele, tägliche Kommentare, Panik | Rauschen, richtig aussortiert | mit Absicht nicht; die KI nennt, was sie wegließ | nein |

## Die Messung (30.12.2026)

**Frage:** Hätte die Kursprognose ([21](21-kursprognose.md)) mit dem Faktor früher besser getroffen?

- **Rechnung:** dieselbe wie in der App. Jeder Faktor hat drei Zustände (günstig, neutral, ungünstig). Je Zustand verschiebt sich die Mitte so, wie es nach früheren Fällen üblich war, zur Hälfte.
- **Nur Bekanntes:** Jeder Wert zählt erst ab seiner Veröffentlichung, jeder frühere Fall erst nach seinem Ablauf.
- **Fehlermaß:** Pinball Loss der Grenzen 10, 25, 50, 75 und 90 %. 1,00 heißt gleich gut, darunter ist besser.
- **Daten:** 23 Länderfonds in Euro (Hälften bis 2013 und ab 2014), zur Gegenprobe zehn lange Reihen der OECD, dazu 13 Rohstoffe der Weltbank (Hälften bis 1997 und ab 1998).
- **Regel:** Ein Faktor zählt nur, wenn er in **beiden** Hälften hilft ([12](12-prognose.md)).

### Aktienmärkte, ein Jahr

| Faktor | bis 2013 | ab 2014 |
|---|---|---|
| Zweijahreszins gegen Leitzins | 0,967 | 1,075 |
| Kurzfristzins | 0,972 | 1,083 |
| Zehnjahreszins | 0,993 | 1,014 |
| Yield Curve | 1,008 | 1,021 |
| Realzins, Veränderung | 1,016 | 1,000 |
| Net Liquidity | 1,009 | 0,997 |
| Inflation, Richtung | 0,990 | 1,007 |
| Sahm Rule | 1,034 | 1,040 |
| Industrieproduktion | 1,034 | 1,010 |
| Philly Fed | 1,068 | 1,033 |
| Credit Spread, Veränderung | 1,036 | 1,012 |
| Excess Bond Premium | 0,986 | 1,017 |
| NFCI | 1,166 | 1,015 |
| Dollar | 1,035 | 1,038 |
| Öl | 1,044 | 0,999 |
| Kupfer | 1,031 | 1,005 |
| Geopolitik | 1,022 | 1,005 |
| Politikunsicherheit | 1,056 | 0,972 |
| Staatsschulden | 1,014 | 1,005 |
| VIX | 1,014 | 1,000 |
| Börsenwert zu Wirtschaftsleistung | 1,000 | 1,000 |

Einzelne Zeiträume sahen besser aus, etwa auf drei Jahre der VIX (0,980 und 0,984) und die Politikunsicherheit (0,969 und 0,992). In den langen Reihen bestätigte sich das nicht (1,006 und 1,031), und drei Jahre bieten zu wenige getrennte Fälle. Auch die **Breite** der Spannen verbesserte kein Faktor verlässlich.

### Rohstoffe, ein Jahr

| Faktor | bis 1997 | ab 1998 |
|---|---|---|
| Industrieproduktion | 0,987 | 1,011 |
| Öl | 0,984 | 1,012 |
| Kupfer | 0,997 | 0,997 |
| Kurzfristzins | 0,998 | 1,006 |
| Realzins, Veränderung | 1,002 | 1,001 |
| Dollar | – | 1,016 |
| Real Price | 1,008 | 0,997 |

Kupfer half zweimal, aber nur um 0,3 %. Bei so vielen geprüften Faktoren kommt das auch zufällig vor; gezählt wird erst ab 0,5 %.

### Die vorgeschlagenen Gewichte

Die Faktoren einer Mischung ergeben zusammen einen Punktestand mit drei Zuständen, danach wird ausgezählt wie bei den einzelnen.

| Mischung | Daten | 3 Monate | 6 Monate | 1 Jahr | 2 Jahre | 3 Jahre |
|---|---|---|---|---|---|---|
| alle Faktoren gleich | Fonds | 1,028 / 1,005 | 1,084 / 1,014 | 0,994 / 1,024 | 1,026 / 1,022 | 1,021 / 0,992 |
| | lange Reihen | 1,003 / 0,991 | 1,000 / 0,981 | 0,995 / 0,978 | 1,011 / 0,998 | 1,013 / 0,989 |
| kurzfristig, der Teil mit 60 % (Makro, Liquidität, Zinsen, Stimmung) | Fonds | 1,015 / 1,006 | 1,079 / 1,021 | 0,989 / 1,049 | 0,997 / 1,034 | 1,065 / 1,025 |
| | lange Reihen | 1,005 / 0,998 | 1,004 / 0,997 | 1,001 / 1,000 | 1,001 / 1,008 | 1,005 / 1,005 |
| langfristig: 70 % Bewertung, 20 % Makro, 10 % Politik | Fonds | nicht prüfbar | | | | |
| | lange Reihen | 1,008 / 1,000 | 1,011 / 1,000 | 1,000 / 0,996 | 0,989 / 0,993 | 1,010 / 0,981 |

- **Nur teilweise prüfbar:** Für Nachrichten und geänderte Gewinnschätzungen (25 %) und die Fundamentaldaten je Zeitpunkt (15 %) gibt es keine freie Geschichte. Die „Unternehmensqualität“ (70 %) steht hier ersatzweise als Bewertung des ganzen Markts, und die galt in allen Jahren der Fonds als hoch. Über einzelne Firmen sagt das nichts.
- **70/20/10** half in den langen Reihen auf zwei Jahre beide Male um rund 1 %, auf ein und drei Jahre nicht. Das ist zu wenig und zu vereinzelt, um darauf zu bauen. Dass Bewertungen über zehn Jahre etwas sagen, zeigt [23](23-fach-indikatoren.md).
- **Warum es nicht hilft:** Vermutlich, weil veröffentlichte Zahlen schon im Kurs stecken. Belegt ist nur, dass es nicht hilft.
- **Folge:** Es gibt keinen Regler und keine Gewichte in Prozent. Eine Zahl, die nichts verbessert, würde Genauigkeit nur vortäuschen.

### Einzelaktien (`StockForces`)

67 US-Aktien mit mindestens 100 gemeinsamen Handelstagen, alle aus 2026:

| Was erklärt die täglichen Bewegungen? | mittlere Aktie |
|---|---|
| Gesamtmarkt (S&P 500) | 28 % (0 bis 48 %) |
| zusätzlich Technologie | 9 % |
| Firma, Branche, Zufall | der Rest |

- Die vier größten eigenen Tage machen 19 % der ganzen Bewegung aus. Dort steckt das „Signal“. Welche Meldung jeweils dahinterstand, ist nicht geprüft.
- Wie stark eine Aktie mit dem Markt geht (Beta), blieb zwischen erster und zweiter Hälfte stabil (Korrelation 0,91).
- **Zinsen, Dollar, Öl:** verglichen wurde das Drittel der Tage mit dem stärksten Anstieg mit dem Drittel mit dem stärksten Rückgang. Einen klaren Unterschied gab es bei Zinsen für 5, bei Öl für 9 und beim Dollar für 18 der 67 Aktien. Die Wirkung der Zinsen war nicht beständig (Korrelation der beiden Hälften −0,21). Deshalb stehen sie nicht einzeln auf der Seite.

## Was die App zeigt

- **Kursprognose, „Was steckt in der Prognose?“** (`market/factor-map`, Zahlen in `factor-table.ts`): Einleitung in zwei Sätzen, darunter aufklappbar jeder Faktor mit beiden Messwerten, dazu, was die KI nachsieht und wofür eine Quelle fehlt.
- **Aktien-Check, „Was bewegt diese Aktie?“** (`StockForces`, `stock-forces`, Feld `influence`): Anteile von Gesamtmarkt, Technologie und Firma, das Beta, die letzten 21 Handelstage und die auffälligsten eigenen Tage, mit Hinweis, wenn kurz zuvor Geschäftszahlen kamen.
- **Neben der Chartanalyse der Aktie:** der Marktanteil und die nächsten Quartalszahlen samt früherer Bewegung, weil beides jedes Muster überholen kann. Kein Chartmuster hatte einen belegten Vorteil ([14](14-chartanalyse.md)).
- **Aktien-Check, „Prognose mit KI abgleichen“:** die KI sieht je Aktie zehn Themen nach, die in keiner freien Zahlenreihe stehen, und trennt Signal von Rauschen ([13](13-ki-analyse.md), „Einzelne Aktien“). Ihr Gewicht (höchstens die Hälfte) ist gesetzt, nicht gemessen; eine Bilanz misst ab jetzt mit.

Rechenweg von `StockForces`: Bewegungen zwischen aufeinanderfolgenden US-Handelstagen, an denen es Aktie, `ivv-nav` und `iyw-nav` gibt, höchstens 250, mindestens 100. Anteile aus den drei Korrelationen, Beta aus Korrelation und Schwankung. Ein eigener Tag weicht mehr als 2,5 Standardabweichungen und mindestens 1 % von dem ab, was der Markt erklärt. Ohne genug Kurse, bei veralteten Kursen und bei Aktien außerhalb der USA bleibt das Feld leer.

## Regeln zum Weiterbauen

- Kein Faktor kommt mit einem Gewicht in die Prognose, der nicht in beiden Hälften hilft. Das gilt auch, wenn er einleuchtet.
- Ändert sich die Rechnung der Kursprognose, alles hier neu messen und `factor-table.ts` anpassen. Ein Test hält fest, dass bisher kein Faktor zweimal half; der Satz auf der Seite beruht darauf.
- Reihen von FRED nur auszählen, nie zum Lernen eines Modells nutzen ([32](32-konformitaet.md)).

## Grenzen

- **Verworfene Versuche:** Ein erster Durchlauf schätzte die Mischungen, laufend gelernte Gewichte und den Anteil von Zinsen, Dollar und Öl je Aktie mit einer Regression, auch über Reihen von FRED. Das widerspricht der Regel, diese Reihen nur auszuzählen. Die Ergebnisse sind verworfen und stehen hier nicht; alle Zahlen oben sind ausgezählt, der Anteil von Markt und Technologie beruht auf Korrelationen mit Fondskursen.
- Die Messwerte stammen aus Rechenskripten außerhalb des Repositorys, nicht aus der App.
- Geprüft sind drei Zustände je Faktor, keine Wechselwirkungen und keine einzelnen Tage. Die Reihen stammen fast alle aus den USA; Zahlen wie Industrieproduktion wurden später berichtigt, damals sah man leicht andere.
- 23 Märkte fallen gemeinsam und sind nicht 23 unabhängige Fälle.
- Die Messung an Einzelaktien umfasst nur 2026 und nur Aktien, zu denen es Terminkontrakte gibt.
