# 10 – Cockpit

Alle Besitztümer an einer Stelle (Reiter „Cockpit“, `/cockpit`). **Reine Anzeige**: Nichts davon geht in die Steuerberechnung ein, und eigene Einträge ändern weder Buchungen noch Kurse der Steuer.

## Woher die Werte kommen

| Bereich | Menge | Wert |
|---|---|---|
| Krypto auf angebundenen Börsen | Kontostand direkt von der Börse (ersetzt den Bestand laut Buchungen) | aktueller Kurs |
| Krypto auf anderen Konten | offene Lots der Steuer-Engine | aktueller Kurs |
| Geld auf angebundenen Börsen | EUR-Kontostand der Börse | Betrag |
| Aktien, Fonds, Derivate | Summe der Buchungen | Kurs des letzten Kaufs oder Verkaufs oder ein neuerer, von Hand eingetragener Kurs, jeweils mit Datum |
| alles Übrige (Immobilien, Gold, Bargeld, Schulden …) | – | von Hand, mit Datum |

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

`GET /api/wealth`, `POST /api/wealth/possessions`, `PUT` und `DELETE /api/wealth/possessions/{id}`, `PUT /api/wealth/quotes/{assetId}`.

Code: `Application/Wealth/WealthBuilder` (reine Funktion), `Api/Wealth/WealthService`, `pages/wealth`.
