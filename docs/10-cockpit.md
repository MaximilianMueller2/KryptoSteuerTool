# 10 – Vermögen (im Code: Cockpit)

Alle Besitztümer an einer Stelle (Bereich „Vermögen“, `/cockpit`). **Reine Anzeige**: Nichts davon geht in die Steuerberechnung ein, und eigene Einträge ändern weder Buchungen noch Kurse der Steuer.

## Woher die Werte kommen

| Bereich | Menge | Wert |
|---|---|---|
| Krypto auf angebundenen Börsen | Kontostand direkt von der Börse (ersetzt den Bestand laut Buchungen) | aktueller Kurs |
| Offene Futures bei Bitget, Bybit und Kraken Futures | Gewinn oder Verlust, den die Börse noch nicht gebucht hat; die Sicherheiten stehen beim Guthaben | aktueller Kurs, auch negativ |
| Krypto auf anderen Konten | alle Buchungen samt Futures-Ergebnissen und Anfangsbeständen (`StockBook`), unabhängig von Kursen und offenen Prüfpunkten der Steuer | aktueller Kurs |
| Geld auf angebundenen Börsen | EUR-Kontostand der Börse | Betrag |
| Fonds auf genau einen Coin (z. B. XRP- oder Bitcoin-ETP) | Summe der Buchungen | geschätzt aus dem aktuellen Kurs des Coins |
| Wertpapiere bei Scalable, wenn verbunden | Depot laut Scalable, siehe [04](04-importe.md#scalable-verbinden-scalable); Kaufkosten aus den Buchungen, solange die Menge übereinstimmt | Kurs von Scalable, höchstens einmal je Stunde |
| andere Aktien, Fonds, Derivate | Summe der Buchungen | Kurs von Scalable, wenn verbunden, sonst Kurs des letzten Kaufs oder Verkaufs oder ein neuerer, von Hand eingetragener Kurs, jeweils mit Datum |
| Edelmetall nach Gewicht | eingetragenes Gewicht mal Feingehalt | laufender Kurs, bei einer Störung der letzte gespeicherte mit Datum |
| Kredit mit Rate und Zins | – | Restschuld heute laut Tilgungsplan |
| alles Übrige (Immobilien, Bargeld, Schulden …) | – | von Hand, mit Datum |

- **Unterseiten** (`core/navigation/areas.ts`, `?ansicht=`): Gesamtwert (Summe, `#orte`, `#anteile`, `#gegenwert`), Bestand (`#bestand`, `#bereich-…`), Verlauf (`#verlauf`, `#geldfluss`) und Streuung (`#depot`, ohne Wertpapiere mit einem Hinweis, wie sie dazukommen). Ein Verweis auf einen Abschnitt öffnet die passende Seite (`subPage`); neue Abschnitte dort unter `parts` eintragen. Ein Konto mit nur einem Posten führt direkt zum Konto, die übrigen klappen auf.
- **Dollar und andere Währungen** auf einer Börse zählen als Geld, nicht als Coin. Der Dollar folgt dem Kurs von USDT (nur Anzeige); andere Währungen heißen „kein Kurs“. Bei CoinGecko fragt die App nie danach, dort tragen auch Coins solche Kürzel.
- **Ohne laufenden Kurs** gilt für Coins und offene Futures der letzte gespeicherte Tageskurs, höchstens sieben Tage alt (`WealthInput.LastPrices`, `DailyCoinPrices.LatestAsync`), mit Datum und ohne „Live“. Gibt es auch den nicht, heißt es „kein Kurs“: Ein Bereich ganz ohne Kurs hat keinen Wert statt 0 € (`valueOf`), und der letzte Tag des Verlaufs wird nicht mit einer unvollständigen Summe überschrieben (`courseOf`, `isComparable`).
- **Reste unter 1 €** stehen in „Dein Bestand heute“ eingeklappt am Ende (`holding-groups.ts`); mitgezählt werden sie.
- **Aufbau:** Je Position ein Balken mit ihrem Anteil. Woher die Kurse kommen und was im Verlauf fehlt, steht aufgeklappt darunter.
- **„Wo liegt mein Geld?“** (`wealth-places`, `places.ts`, `#orte`, Daten: `places` in `/api/wealth`): je Konto und je eigenem Eintrag ohne Konto ein Ort mit Wert, Anteil, Stand und nächstem Schritt. Der Stand hat genau eine Quelle, in dieser Reihenfolge: gerade
  abgerufen (`Live`, höchstens 15 Minuten alt), letzter bestätigter Stand (`Stored`), Buchungen (`Bookings`). `CashLive` heißt: Das Guthaben kommt vom Anbieter, das Depot aus Buchungen. Der letzte bestätigte Stand gilt nur, solange keine Buchung jünger ist. Schulden liegen
  nirgends und zählen nicht mit, Konten ohne Bestand sind eingeklappt.
- **Kreisdiagramm** (`wealth-pie`, `slices.ts`): Anteil jedes Coins, jeder Aktie, jedes Fonds und jedes eigenen Eintrags, über alle Konten zusammengefasst und umschaltbar nach Bereich. Die sieben größten haben eine Farbe, der Rest steht aufklappbar unter „Übrige“.
  Eine Position behält ihre Farbe, auch wenn sich mit den laufenden Kursen die Reihenfolge ändert. Schulden und Positionen ohne Wert sind nicht im Kreis; darunter steht ein Hinweis.
- **„Dein Bestand heute“** (`holdings-table`, `#bestand`, Daten aus `/api/tax/holdings`): Coins mit Haltefrist, siehe [05](05-steuerregeln.md). Ist die Börse verbunden, gilt ihre Menge (`HoldingsReport.Build`, `ExchangeHub.StandingsAsync`): Nennt sie weniger als die Buchungen, ist das zuerst Gekaufte weg; nennt sie mehr, bleiben Kaufpreis und Frist des Überschusses unbekannt. Ab 0,2 % Unterschied steht „laut Buchungen“ daneben, und was als Sicherheit in Futures steckt, ist ausgewiesen. Bis Dezember 2026 stand er bei „Konten“; `/konten#bestand` leitet hierher.
- **„Offene Futures“** (`open-futures`, `#futures`, Daten: `futures` in `/api/wealth`): je Position Richtung, Hebel, Sicherheit und Ergebnis bis jetzt, dazu der Satz zur Steuer. Die Sicherheit gehört zum Guthaben und zählt nicht noch einmal. Wurde auf einem Konto in den letzten 90 Tagen mit Futures gehandelt und die App kennt keine Positionen, sagt sie das, statt nichts zu zeigen. Eine Summe in Euro steht nur da, wenn jeder Posten einen Kurs hat.
- **Kontostände** angebundener Börsen erscheinen, sobald die App eine Änderung bemerkt (siehe [04-importe.md](04-importe.md)).
- **Laufend:** Solange die Seite sichtbar ist, holt sie alle 3 Sekunden die Kurse der eigenen Coins (`GET /api/prices/live`) und rechnet Werte und Summen nach; die Seite „Konten“ ebenso. „Live“ steht nur da,
  wenn der Kurs höchstens 20 Sekunden alt ist, sonst seine Uhrzeit. Der Server fragt Bitvavo und Binance höchstens alle 2,5 Sekunden, die übrigen Börsen höchstens alle 5.
- **Coins, die keine dieser Börsen handelt** (`CoinGeckoPrices`): Der Kurs kommt von CoinGecko und wird höchstens alle 45 Sekunden erneuert, weil dort ohne Anmeldung nur wenige Anfragen erlaubt sind. Welcher Coin gemeint ist, sagt die
  Vertragsadresse, die Bitget nennt. Fehlt sie, gilt der größte Coin mit diesem Kürzel, aber nur, wenn er mindestens zehnmal so groß ist wie der nächste. Sonst steht dort „kein Kurs“: Ein falscher wäre schlechter. Kurse, zu denen es seit
  einem Tag keinen Handel gab, zählen nicht.
- **Fonds auf einen Coin** (`CoinProducts`): Der letzte bekannte Kurs des Anteils geteilt durch den Coin-Kurs von damals ergibt, wie viele Coins ein Anteil vertritt. Das mal dem heutigen Kurs ist der geschätzte Wert; die
  Jahresgebühr des Fonds bleibt außen vor. Körbe, gehebelte Produkte und Aktien zählen nicht dazu. Fehlt der Kurs von damals, bleibt es beim Kurs mit Datum.
- **Kurse** (`ExchangeLivePrices`, `LiveFeeds`): öffentliche Kurslisten von Bitvavo (Euro), Binance, Bitget, Bybit (bybit.com und bybit.eu) und OKX (USDT). Die erste Börse, die einen Coin führt, gibt den Kurs vor. Die letzten vier fragt die App
  nur, wenn ein Coin sonst fehlt oder eine der ersten beiden gestört ist. Eine gestörte Börse rückt ans Ende, ihr letzter Kurs gilt höchstens fünf Minuten. USDT rechnet die App über Bitcoin in Euro geteilt durch Bitcoin in USDT um, notfalls
  über `EURUSDT`. Übertragen werden keine Angaben zur Person oder zum Bestand.
- **Wertpapiere:** Es gibt keine freie amtliche Kursquelle. Eigene Kurse liegen als Marktreihe `quote:<Asset-ID>` in `MarketSeries`, nicht in `Prices`.
- **Fehlende Werte** zählen nie als 0: Die Position bleibt sichtbar („kein Kurs“, „Menge unklar“) und wird unter der Summe genannt.
- **Kaufpreis und Gewinn** erscheinen nur, wenn sie feststehen: Menge der Börse und der Buchungen weichen höchstens 1 % ab, und zu dem Coin ist kein Punkt offen. Bei Wertpapieren gilt der
  durchschnittliche Kaufpreis samt Kaufgebühr; steuerlich zählt FIFO, das ist hier nicht gemeint.
- **Edelmetall nach Gewicht** (`MetalPrices`): Gold, Silber, Platin und Palladium in Gramm oder Unzen (31,1034768 g) mit Feingehalt in Tausendsteln. Der Kurs kommt von den Terminkontrakten bei OKX (`AssetLivePrices`, siehe [11](11-markt.md)), umgerechnet in Euro je
  Gramm. Gefragt wird nur, wenn ein Gewicht eingetragen ist, und nie mit Angaben zum Bestand. Der Kurs jedes Tages liegt als Reihe `metal:<Metall>` in `MarketSeries`; ist OKX gestört, gilt der letzte mit seinem Datum. Ist er älter als drei Tage oder fehlt er, sagt die Seite das
  und speichert keinen Tagesstand. Ein Händler zahlt meist etwas weniger als diesen Kurs, bei Schmuck deutlich weniger.
- **Kredit mit Rate** (`LoanPlan`): Aus Restschuld, Sollzins und Monatsrate rechnet die App die Restschuld weiter. Jeden Monat am Tag des Eintrags kommt ein Zwölftel des Jahreszinses dazu und die Rate geht ab. Sondertilgungen, Zinsbindung und Tilgungspausen kennt sie nicht; dann trägt man die Restschuld neu ein.
  Eine Rate, die die Zinsen nicht deckt, nimmt sie nicht an.
- **Alte Schätzwerte** (`isOutdated`): Ist ein eigener Eintrag lange nicht bestätigt (Geld, Krypto und Wertpapiere 60 Tage, Schulden ohne Rate 90, Edelmetall mit festem Wert 180, Immobilien und Sonstiges 365), fragt die Seite nach. „Stimmt noch“ übernimmt denselben Wert mit dem heutigen Tag. Die Fristen sind gesetzt.
- **Guthaben beim Broker** wird nicht aus Buchungen berechnet, weil z. B. Kartenzahlungen bei Trade Republic nicht als Buchung zählen. Die Seite bittet stattdessen um den Betrag. Ist Trade Republic verbunden (`docs/04-importe.md`), kommt er von dort und ersetzt den Eintrag von Hand.

## Größenordnung

`pages/wealth/wealth-equivalent` (`#gegenwert`, Seite „Gesamtwert“, ganz unten) zeigt das Gesamtvermögen als Balken zwischen drei bekannten Preisen in Deutschland, etwa Gebrauchtwagen, Neuwagen und Eigentumswohnung. Nur Frontend, ohne KI, ohne Abruf: Preise und Quellen stehen fest in `equivalents.ts`.

Bis #163 war das eine Karte mit großem Foto, Luxusgütern (Sportwagen, Yacht, Flug ins Weltall) und einem Knopf „Anderer Vergleich“. Auf ausdrücklichen Wunsch ist sie ersetzt, weil sie verspielt und unseriös wirkte. Fotos, Luxusmarken und Weiterblättern kommen nicht zurück.

- **Keine eigene Rechnung.** Es zählt `totalEur` der Seite. Ist die Summe nicht bekannt, kleiner als der halbe Preis des günstigsten Eintrags oder mehr als das Fünffache des teuersten, fehlt die Karte.
- **Welche Preise?** Der nächste, gemessen in Vielfachen (`pick-equivalent.ts`), dazu der darunter und der darüber (`around`); am Rand der Liste rückt das Fenster nach innen. Die Grenze zwischen zwei Nachbarn liegt bei der Wurzel aus dem Produkt ihrer Preise. Kein Eintrag kostet mehr als das Sechsfache des vorigen (Test).
- **Eine Skala.** Alle Balken beginnen bei null und teilen sich eine Skala (`barsOf`), geordnet nach Größe. Nur das eigene Vermögen ist blau, und sein Name steht daneben.
- **Bleibt bei Schwankungen.** Gewechselt wird erst, wenn der Wert 10 % über die Grenze hinaus ist. Damit nach dem Neuladen dieselben Preise erscheinen, spielt die Auswahl die letzten 30 Tage des Verlaufs nach. Solange noch Kurse fehlen (`refreshing`), wechselt nichts. 10 % und 30 Tage sind gesetzt, nicht gemessen.
- **Nichts verrät den Betrag.** Der Browser merkt sich nur, ob die Karte ausgeblendet ist, nie die Auswahl.
- **Preise** sind möglichst amtliche oder von Verbänden erhobene Durchschnitte (DAT-Report, Zweirad-Industrie-Verband, Hauspreisindex von Europace), gerundet, mit Stand je Eintrag. Drehleiter und Stadtbahn sind einzelne Beschaffungen, das steht dabei. Smartphone, Motorroller und Gold sind auf der genannten Seite nachgelesen; die übrigen Werte stammen vom 30.12.2026 aus Auszügen der Websuche, weil die Seiten aus der Entwicklungsumgebung nicht erreichbar waren. **Einmal im Jahr prüfen**, dann auf den Seiten selbst.
- **Neuer Eintrag:** an der richtigen Stelle der Liste, mit Quelle und Stand. Etwas, das jeder einordnen kann, kein Luxusgut.

Bewusst weggelassen: ein Fortschrittsbalken bis zum nächsten Preis (wirkt wie ein Spiel und legt einen Kauf nahe) und erzeugte Bilder oder Texte einer KI.

## Was steckt wirklich in deinem Depot?

`DepotLens` zerlegt Fonds in ihre Firmen und zählt sie mit den Einzelaktien zusammen (`GET /api/wealth/depot`, `pages/wealth/depot-lens`, `#depot`). Wer mehrere breite Fonds hält, sieht so, wie oft dieselbe Firma im Depot steckt.

- **Welcher Index?** Broker nennen nur den Namen. `FundIndexes` erkennt daran gut 35 breite Indizes und ordnet ihnen die Fondsdatei von iShares zu, die die Marktlage ohnehin lädt. Neu dafür: `acwi` (Welt samt Schwellenländern), `iqq` (Nasdaq 100), `ezu` (Eurozone).
- **Ungefähr:** Folgt der Fonds einem ähnlichen Index (FTSE All-World statt MSCI ACWI, CAC 40 statt MSCI France), steht „ungefähr“ dabei. Bei Branchenfonds auf World und S&P 500 zählt nur diese Branche.
- **Lieber keine als eine falsche Aufschlüsselung:** Dividenden-, Faktor-, Themen-, Hebel- und gleichgewichtete Fonds erkennt die App nicht. Sie stehen mit Grund und Wert unter „Nicht mitgezählt“, ebenso Edelmetalle, Coin-Produkte, Anleihen, Derivate und alles ohne Kurs.
- **Einzelaktien** werden über den Namen einer Firma aus den Fondsdateien zugeordnet, bei gleichen Namen entscheidet das Land der ISIN. Passt keine, zählt die Aktie trotzdem mit, Branche dann „Unbekannt“.
- **„Gestreut wie N gleich große Firmen“** ist der Kehrwert der Summe der quadrierten Anteile. Die Grenzen 20 und 50 für die Worte daneben („Auf wenige / einige / viele Firmen“) sind gesetzt. Die Worte beschreiben nur; bewusst keine Farbe und kein Urteil, was besser wäre ([32](32-konformitaet.md)).
- **Überschneidung:** Summe der jeweils kleineren Anteile zweier Fonds, gezeigt ab 25 %.
- **Vergleich:** Der Strich in Ländern und Branchen ist der Weltmarkt nach `acwi`.

Prozente beziehen sich auf den Teil, der sich zerlegen lässt. Reine Anzeige: geht nicht in die Steuer ein, nie an die KI. Geprüft am 28.12.2026 mit den echten Fondsdateien und einem erfundenen Depot, nicht mit einem echten.

## Verlauf

`WealthHistoryBuilder` rechnet Krypto und Wertpapiere für jeden Tag seit der ersten Buchung nach: Bestand laut Buchungen mal Tageskurs. Nach der letzten Buchung eines Kontos gilt der heutige Bestand aus dem Cockpit; ein Übertrag auf ein eigenes Konto zählt dabei auch für das Zielkonto als Buchung, sonst stünden die Coins bis dahin doppelt da.

**Wert, Eingezahlt, Gewinn.** Die Fläche zwischen den Linien „Wert“ und „Eingezahlt“ ist der Gewinn oder Verlust; die Zahl darüber gilt für die gezeigte Zeitspanne.

- Eingezahlt ist, was von außen kommt oder hinausgeht: Käufe und Verkäufe gegen Euro samt Gebühren, Ein- und Auszahlungen von Coins zum Kurs des Tages. Transfers zwischen eigenen Konten zählen nicht.
- Gewinn ist der Rest: Kursänderungen, Tausch, Futures, Erträge, Gebühren. Das ist nicht der steuerliche Gewinn.
- Bestand ohne Herkunft zählt als Einzahlung, nie als Gewinn. Coins ganz ohne Kurs bleiben außen vor und werden genannt; taucht ein Kurs erst später auf, ist das kein Gewinn.

- Offene Futures: Was bei der ersten Aufzeichnung schon offen war, zählt nicht als Gewinn dieses Tages, weil niemand weiß, wann es entstand. Danach zählt jede Änderung (Reihe `open-futures`, ein Stand je Tag).

**Rendite** (`returnIn` in `wealth-classes.ts`, bei „Verlauf“ und in der Summe oben): interner Zinsfuß über den gezeigten Zeitraum. Eine Einzahlung zählt ab ihrem Tag, eine Auszahlung bis zu ihrem Tag; so verwässert Geld, das gestern kam,
nicht das Ergebnis des ganzen Jahres. „Im Jahr“ steht erst ab 365 Tagen da, und dann statt der Zahl für den ganzen Zeitraum: Neben Verlust und Einzahlung sah diese falsch aus (ein Drittel verloren, aber „−80 %“), weil sie für Geld gilt, das von Anfang an dabei war. Sie steht mit dieser Erklärung im Aufklapper. Lag der Wert unter 0 oder ist alles verloren, gibt es keine Zahl. Bereiche ohne Buchungen zählen mit ihrem Wert als angelegtes Geld ohne Gewinn.

**„Heute“ beginnt um 0 Uhr Berliner Zeit.** Die Tageskerzen der Börsen enden erst um 1 Uhr (Sommer: 2 Uhr); bis Dezember 2026 verglich die App damit und unterschlug die Bewegung der ersten Stunden. Für den Vortag gilt jetzt der
Kurs um Mitternacht (`WealthService.MidnightAsync`, nur Börsen mit Kursen in Euro, sonst weiter die Tageskerze). Die Zeiträume 7, 30 und 365 Tage rechnen mit Tageskerzen. Bleibt die Seite über Mitternacht offen, lädt sie den
Verlauf neu und zeigt bis dahin keine Veränderung. Aktien und Fonds ohne freie Kursquelle bewegen sich hier nicht, deshalb kann „heute“ von der Anzeige des Brokers abweichen.

**Kurse.** `DailyCoinPrices` holt Tagesschlusskurse von den Börsen der eigenen Konten, dann von Bitvavo, Bitget, Binance, Bybit und OKX, und rechnet USDT über `EURUSDT` (Binance) um. Übertragen werden nur Handelspaar und Zeitraum.
Die Kurse bleiben als Marktreihe `eur-day:<COIN>` gespeichert, gefragt wird nur nach fehlenden Tagen. Ist eine Börse nicht erreichbar, steht das unter dem Schaubild. Für einen Tag ohne Tageskurs gilt der letzte bekannte.
Wertpapiere folgen den Kursen der eigenen Käufe, Verkäufe und Einträge; Fonds auf einen Coin folgen dazwischen dem Coin.

**Bereiche ohne Buchungen** (Geld, Immobilien, Schulden …) kennt die App nur aus dem täglichen Stand: Bei jedem Öffnen und beim täglichen Abruf hält sie die Summe je Bereich fest (`WealthSnapshots`, deutscher Kalendertag, der letzte Stand des Tages gilt),
eigene Einträge unter Krypto und Wertpapieren als Reihe `manual:<Bereich>`. War eine Börse oder die Kursliste nicht erreichbar, wird nichts gespeichert, damit kein falscher Einbruch entsteht. Ab wann ein Bereich mitzählt, steht unter dem Schaubild.

## Geldfluss

`CashFlow` (reine Funktion) fasst je Monat zusammen, was hereinkam und hinausging (`GET /api/wealth/cash-flow`, `pages/wealth/cash-flow`, `#geldfluss`). Vier Themen, gezeigt wird nur, wozu es etwas gibt; umschaltbar nach Monaten und Jahren.

| Thema | Quelle |
|---|---|
| Einnahmen und Ausgaben | Umsätze verbundener Bankkonten, dazu Kartenzahlungen aus dem Export von Trade Republic |
| Erträge | Dividenden, Zinsen (auch Lending), Staking, Airdrops und Boni aus den Buchungen; Coins zum Kurs ihres Tages |
| Eingezahlt | Euro, die auf Depots und Börsen ankamen oder von dort weggingen |
| Gebühren und Steuern | eigene Gebührenbuchungen und Gebühren von Käufen und Verkäufen; vom Broker einbehaltene Steuern abzüglich Erstattungen |

- **Kartenzahlungen** speichert der Import für die Steuer als „ignoriert“ ohne Betrag. Den Betrag liest `TradeRepublicCsvImporter.CardPaymentOf` aus der unveränderten Rohzeile. Sie zeigen auch ohne Bankkonto einen Teil der Ausgaben.
- **Eigene Überweisungen zählen nicht.** Erkannt an der IBAN (eigene Konten laut Freigabe und Konten, deren Kennung eine IBAN ist), sonst an zwei gleichen Beträgen auf zwei eigenen Konten innerhalb von drei Banktagen (Wochenenden kommen dazu; steht der Eingang früher als der Abgang, höchstens zwei). Nennen beide Banken ein fremdes Gegenkonto,
  gilt der gleiche Betrag nicht als Überweisung. Vom Bankkonto auf ein Depot: keine Ausgabe, aber „Eingezahlt“. Zwischen zwei Brokern: keins von beidem. Ein zufällig gleicher Betrag kann falsch zugeordnet werden; die Fristen sind gesetzt.
  Einkauf, Miete, Bargeld und Kartenzahlungen kommen dafür nie in Frage. Jede Buchung gehört zu höchstens einer Überweisung; passen mehrere, gewinnt der stärkste Beleg (Gegenkonto, Hinweis aufs Sparen, kürzester Abstand).
- **Nicht dabei:** Käufe, Verkäufe, Futures samt Finanzierungsgebühren und Kursgewinne, die stehen im Verlauf. Umsätze, die eine Bank zu einem Broker meldet, zählen nicht, weil dessen Buchungen dasselbe genauer nennen; bis zum nächsten Export fehlen sie.
- **Was fehlt, steht dabei:** Buchungen ohne Kurs oder in fremder Währung werden gezählt und genannt. Vor dem ersten Bankumsatz gibt es kein „Übrig“, weil die Einnahmen unbekannt sind.

Reine Anzeige: geht nie in Steuer oder Report ein, an eine KI nur als gerundete Summe nach Einwilligung. Geprüft mit einer Kopie echter Buchungen; Bankumsätze nur mit erfundenen.

## API

`GET /api/wealth`, `GET /api/wealth/depot` (Blick durch die Fonds; 204 ohne Wertpapiere), `GET /api/wealth/history` (Wert und Gewinn je Bereich und Tag; 204, solange es nichts gibt), `GET /api/wealth/cash-flow` (Geldfluss je Monat; 204 ohne Buchungen), `GET /api/prices/live?symbols=BTC,XRP` (Euro-Kurse, Coins ohne Kurs fehlen), `POST /api/wealth/possessions`, `PUT` und `DELETE /api/wealth/possessions/{id}`, `PUT /api/wealth/quotes/{assetId}`.

Code: `Application/Wealth/WealthBuilder` (reine Funktion), `Api/Wealth/WealthService`, `pages/wealth`.

## Doppelte Listen und falsch gemeldete Produkte

- Listen je Bereich mit mehr als fünf Positionen sind zugeklappt; Wert, Zahl der Positionen und unsichere Stückzahlen stehen in der Kopfzeile.
- Manche Broker (Scalable) melden jedes Wertpapier als Aktie. `DepotLens.IsStock` lässt deshalb den Namen entscheiden: Coin-Produkte und alles mit UCITS, ETF, ETC, ETP oder ETN zählen nie als Firma.

## Lücke zwischen zwei Exporten

Nennt die Bank das Guthaben, das Depot aber nur der Export (Trade Republic), sinkt nach einem Kauf das Guthaben sofort und das Depot wächst erst später: Das Vermögen wirkt zu klein. `PendingMoves` schließt die Lücke, so weit es sicher geht:

- **Sparplan erkennen (`PlansOf`):** mindestens drei Käufe desselben Papiers mit gleichem Betrag (± 5 Cent) im gleichen Abstand (wöchentlich, alle zwei Wochen, monatlich, vierteljährlich). Fiel vor dem letzten Export schon eine Ausführung aus, gilt er als beendet.
- **Zuordnen (`Explain`):** eine Abbuchung in genau dieser Höhe höchstens fünf Tage (bei Wochenplänen zwei) neben dem Termin. Haben mehrere Pläne denselben Betrag, nur wenn gleich viele Abbuchungen da sind; sonst bleibt alles offen.
- **Zählen:** mit dem gezahlten Betrag als eigene Position (`WealthBasis.Estimated`), ohne Stückzahl und Kurs, überall als geschätzt gekennzeichnet. Der nächste Export ersetzt sie. In Steuer, Haltefristen und Buchungen kommt sie nie.
- **Rest (`OpenMoves`):** Anzahl und Summe stehen sichtbar unter „Wo liegt mein Geld?“. Ob es ein Kauf, eine Kartenzahlung oder eine Überweisung war, sagt die Bank nicht, deshalb rät die App nicht.

Toleranzen und Mindestzahl sind gesetzt, nicht gemessen. Geprüft mit erfundenen Buchungen und Umsätzen.
