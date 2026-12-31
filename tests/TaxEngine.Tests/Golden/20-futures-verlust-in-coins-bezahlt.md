# Futures: Verlust wird in USDT bezahlt, Gewinn in USDT gutgeschrieben

Steuerjahr der Auswertung: 2025. Eingabe und erwartetes Ergebnis stehen in `20-futures-verlust-in-coins-bezahlt.json`.

## Hand-Rechnung

Kauf am 10.01.2025: 1.000 USDT für 900 EUR (0,90 je Stück). Kurse: 0,80 EUR am 02.03., 0,85 EUR am 10.03.

**Futures selbst (Anlage KAP, keine Haltefrist):**

| Tag | Buchung | USDT | EUR |
|---|---|---|---|
| 02.03. | Verlust | −300, Gebühr 5 | −240, Gebühr 4,00 |
| 02.03. | Funding | −15 | −12 |
| 10.03. | Gewinn | +100, Gebühr 2 | +85, Gebühr 1,70 |

- Netto = 85 − 240 − 12 − 5,70 = **−172,70 EUR**.

**Die USDT, mit denen bezahlt wurde (§ 23, FIFO):**

- 02.03.: 300 + 5 + 15 = 320 USDT verlassen das Konto. Erlös 320 × 0,80 = 256, Kosten 320 × 0,90 = 288, Ergebnis **−32**.
- 10.03.: 100 − 2 = 98 USDT kommen dazu, angeschafft für 98 × 0,85 = 83,30.
- 01.06.: Verkauf von 778 USDT für 700,20 EUR (0,90 je Stück): zuerst die übrigen 680 aus dem Kauf (Erlös 612, Kosten 612, Ergebnis 0), dann die 98 aus dem Gewinn (Erlös 88,20, Kosten 83,30, Ergebnis **4,90**).
- Summe § 23: 4,90 − 32 = **−27,10 EUR**. Danach ist der Bestand 0: So viel lag auch wirklich auf dem Konto.
