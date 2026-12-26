# 10 – Cockpit

Alle Besitztümer an einer Stelle (Reiter „Cockpit“, `/cockpit`). **Reine Anzeige**: Nichts davon geht in die Steuerberechnung ein, und eigene Einträge ändern weder Buchungen noch Kurse der Steuer.

## Woher die Werte kommen

| Bereich | Menge | Wert |
|---|---|---|
| Krypto auf angebundenen Börsen | Kontostand direkt von der Börse (ersetzt den Bestand laut Buchungen) | aktueller Kurs |
| Krypto auf anderen Konten | offene Lots der Steuer-Engine | aktueller Kurs |
| Geld auf angebundenen Börsen | EUR-Kontostand der Börse | Betrag |
| Fonds auf genau einen Coin (z. B. XRP- oder Bitcoin-ETP) | Summe der Buchungen | geschätzt aus dem aktuellen Kurs des Coins |
| andere Aktien, Fonds, Derivate | Summe der Buchungen | Kurs des letzten Kaufs oder Verkaufs oder ein neuerer, von Hand eingetragener Kurs, jeweils mit Datum |
| alles Übrige (Immobilien, Gold, Bargeld, Schulden …) | – | von Hand, mit Datum |

- **Laufend:** Solange die Seite sichtbar ist, holt sie alle 3 Sekunden die Kurse der eigenen Coins (`GET /api/prices/live`) und rechnet Werte und Summen nach; die Seite „Konten“ ebenso. „Live“ steht nur da,
  wenn der Kurs höchstens 20 Sekunden alt ist, sonst seine Uhrzeit. Der Server fragt Bitvavo höchstens alle 2,5 und Bitget höchstens alle 15 Sekunden; fällt eine Börse aus, gilt ihr letzter Kurs noch fünf Minuten.
- **Coins, die beide Börsen nicht mehr handeln:** Bitget nennt die Vertragsadresse des Coins, CoinGecko den Kurs dazu (`ContractPrices`). So ist die Zuordnung eindeutig, auch wenn mehrere Coins dasselbe Kürzel
  tragen. Dieser Kurs wird alle fünf Minuten erneuert.
- **Fonds auf einen Coin** (`CoinProducts`): Der letzte bekannte Kurs des Anteils geteilt durch den Coin-Kurs von damals ergibt, wie viele Coins ein Anteil vertritt. Das mal dem heutigen Kurs ist der geschätzte Wert; die
  Jahresgebühr des Fonds bleibt außen vor. Körbe, gehebelte Produkte und Aktien zählen nicht dazu. Fehlt der Kurs von damals, bleibt es beim Kurs mit Datum.
- **Kurse:** öffentliche Kurslisten von Bitvavo (Euro) und Bitget (USDT) für Coins, die Bitvavo nicht führt. USDT hat bei Bitvavo keinen Euro-Kurs; er ergibt sich aus Bitcoin in Euro geteilt
  durch Bitcoin in USDT. Übertragen werden keine Angaben zur Person oder zum Bestand.
- **Wertpapiere:** Es gibt keine freie amtliche Kursquelle. Eigene Kurse liegen als Marktreihe `quote:<Asset-ID>` in `MarketSeries`, nicht in `Prices`.
- **Fehlende Werte** zählen nie als 0: Die Position bleibt sichtbar („kein Kurs“, „Menge unklar“) und wird unter der Summe genannt.
- **Kaufpreis und Gewinn** erscheinen nur, wenn sie feststehen: Menge der Börse und der Buchungen weichen höchstens 1 % ab, und zu dem Coin ist kein Punkt offen. Bei Wertpapieren gilt der
  durchschnittliche Kaufpreis samt Kaufgebühr; steuerlich zählt FIFO, das ist hier nicht gemeint.
- **Guthaben beim Broker** wird nicht aus Buchungen berechnet, weil z. B. Kartenzahlungen bei Trade Republic nicht als Buchung zählen. Die Seite bittet stattdessen um den Betrag.

## Verlauf

Bei jedem Öffnen und beim täglichen Abruf hält die App den Stand des Tages je Bereich fest (`WealthSnapshots`, deutscher Kalendertag, der letzte Stand des Tages gilt). War eine Börse oder die
Kursliste nicht erreichbar, wird nichts gespeichert, damit kein falscher Einbruch entsteht. Rückwirkend wird nichts geschätzt; der Verlauf beginnt mit der ersten Nutzung.

## API

`GET /api/wealth`, `GET /api/prices/live?symbols=BTC,XRP` (Euro-Kurse, Coins ohne Kurs fehlen), `POST /api/wealth/possessions`, `PUT` und `DELETE /api/wealth/possessions/{id}`, `PUT /api/wealth/quotes/{assetId}`.

Code: `Application/Wealth/WealthBuilder` (reine Funktion), `Api/Wealth/WealthService`, `pages/wealth`.
