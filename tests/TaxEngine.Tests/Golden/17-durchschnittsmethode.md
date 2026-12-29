# Durchschnittsmethode statt FIFO

Steuerjahr der Auswertung: 2025. Eingabe und erwartetes Ergebnis stehen in `17-durchschnittsmethode.json`.

## Hand-Rechnung

Einstellung: Verbrauchsfolge **Durchschnitt**. Käufe: 1 BTC für 10.000 (01.01.2025), 1 BTC für 20.000 (01.02.2025). Verkauf 1 BTC am 01.03.2025 für 25.000.

- Durchschnittskosten = 30.000 / 2 = **15.000 je BTC** → Gewinn 25.000 − 15.000 = **10.000**.
- Die Menge wird anteilig aus beiden Lots entnommen (je 0,5 BTC): Erlös 12.500, Kosten 7.500, Gewinn 5.000 je Lot.
- Restlots: je 0,5 BTC zum Durchschnitt von 15.000 je BTC, also Restkosten **7.500** und **7.500** (zusammen 15.000 für 1 BTC). Früher standen hier 2.500 und 12.500; warum das geändert wurde, steht in [ADR 0004](../../../docs/adr/0004-durchschnitt-je-stueck.md).
