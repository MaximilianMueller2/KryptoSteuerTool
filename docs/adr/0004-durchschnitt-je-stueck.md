# ADR 0004: Durchschnittsmethode führt alle Restkosten zum Durchschnitt

- Status: Akzeptiert
- Datum: 2026-12-29

## Kontext

Bei der Durchschnittsmethode kostet jede Einheit eines Coins auf einem Konto gleich viel: alle Restkosten geteilt durch die Restmenge. Die Engine
behielt je Lot aber den eigenen Kaufpreis und zog davon den Durchschnitt ab, höchstens bis auf 0. War ein Lot viel billiger als der Durchschnitt, trug
es seinen Anteil nicht, und ein Teil der Kosten fehlte beim Verkauf.

Beispiel: 1 Coin für 300 €, 1 Coin für 10 €, Verkauf von 1 Coin. Richtig sind (300 + 10) / 2 = 155 € Kosten, gerechnet wurden 87,50 €.

Ein erwartetes Ergebnis der Golden Tests ändert sich dadurch (Szenario 17, Restkosten je Lot), deshalb dieser ADR ([ADR 0003](0003-golden-tests.md)).

## Entscheidung

- Vor jeder Entnahme werden die Restkosten und die darin enthaltenen Kaufgebühren nach Menge auf die Lots verteilt. Anschaffungsdatum und Menge je Lot bleiben.
- In Szenario 17 stehen nach dem Verkauf 7.500 € und 7.500 € statt 2.500 € und 12.500 €. Die Summe (15.000 €), Kosten und Gewinn des Verkaufs sind unverändert.
- Grundlage: gleitender Durchschnitt nach dem BMF-Schreiben vom 06.03.2025. Standard der App bleibt FIFO.

## Konsequenzen

- Die Kosten je Stück stimmen auch bei sehr verschiedenen Kaufpreisen und über mehrere Verkäufe.
- Restkosten je Lot sagen bei dieser Methode nichts mehr über den Kaufpreis des einzelnen Lots; der steht weiter in den ursprünglichen Kosten.
- Betroffen ist nur, wer die Methode über die API gewählt hat; die Oberfläche bietet sie nicht an.

## Betrachtete Alternativen

- **Nur den fehlenden Rest auf andere Lots verteilen:** behebt die Summe des einzelnen Verkaufs, lässt aber die Restkosten je Lot weiter vom Durchschnitt abweichen.
