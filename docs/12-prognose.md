# 12 – Prognose (Bereich „Markt“, Reiter „Prognose“)

Was hält die Vergangenheit für wahrscheinlich, und wie oft lag jede Methode bisher richtig? Grundlage sind die Tagesschlusskurse der Indikatoren (`docs/09-bitcoin.md`), für „Boden oder Top?“ zusätzlich Kerzen von Binance.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

`GET /api/bitcoin/forecast` liefert alles zusammen (`ForecastService`); ohne mindestens vier Jahre Kurse kommt 204. Neu gerechnet wird nur, wenn sich die Kursreihe geändert hat.

## Aufbau der Seite

1. **Drei Karten:** Tief (oder Hoch) dieses Zyklus mit der Chance, dass es das schon war, das nächste Hoch, das Tief danach. Jeweils mit Zeitraum und Spanne.
2. **Rechnung wählen:** „Beides“ (Vorgabe), „Nur Zyklus“, „Ohne Zyklus“. Die Wahl gilt für Schaubild, Spannen und erreichte Kurse.
3. **Schaubild** ab 2017 bis über das übernächste Tief hinaus, mit Hochs, Tiefs und Halvings.
4. **Wo könnte der Kurs stehen?** Balken für 1, 2, 3, 6 und 9 Monate und 1 Jahr, auf Wunsch bis 4 Jahre, dazu die Chance auf einen höheren Kurs.
5. **Kaufzonen für DCA:** Rate je Kursbereich und tiefe Kurse für Limit-Käufe.
6. **Prognose mit KI prüfen** (`docs/13-ki-analyse.md`).
7. **Welche Kurse werden erreicht?** Chance je rundem Kurs und Zeitraum.
8. **Was spricht dafür, was dagegen?** Beständige Zusammenhänge der Marktkennzahlen (`docs/11-markt.md`), nur zur Einordnung.
9. **Hat das früher gestimmt?**
10. **Boden oder Top?** und Elliott-Wellen.

## Kursspannen (`PriceOutlook`)

3.000 Verläufe über 1.560 Tage je Rechnung. Der Zufallsgenerator startet mit der Tageszahl, derselbe Tag ergibt also dieselbe Anzeige.

- **Ohne Zyklus (`walk`):** zufällig gezogene Blöcke von 20 aufeinanderfolgenden Tagesrenditen der letzten vier Jahre. Blöcke statt einzelner Tage erhalten ruhige und unruhige Phasen. Vom
  durchschnittlichen Anstieg wird die Hälfte fortgeschrieben; mit dem vollen Anstieg lagen die Spannen im Rückblick zu hoch, ohne Anstieg zu tief.
- **Nur Zyklus (`cycle`, `CycleModel`):** Die Verläufe laufen über die erwarteten Hochs und Tiefs, dazwischen schwanken sie wie üblich.
  - Größe: Jeder Anstieg und jeder Rückgang fiel auf logarithmischer Skala kleiner aus als der vorige. Dieses Verhältnis wird fortgeschrieben.
  - Zeit: Hochs folgen dem bisherigen Abstand zum Halving, Tiefs dem bisherigen Abstand zum Hoch.
  - Streuung: aus den bisherigen Abweichungen, mindestens 0,15 (Verhältnis) und 30 Tage, mit breiten Rändern (Student-t), weil es nur wenige Zyklen gibt.
  - Ist das Zeitfenster vorbei oder die erwartete Größe erreicht, gilt der bisher äußerste Kurs als Wendepunkt; sonst kann er noch über- oder unterboten werden.
- **Beides (`mix`):** je zur Hälfte Verläufe aus beiden Rechnungen.
- „Schon das Tief“ heißt: Der bisher tiefste Tagesschluss wird ein Jahr lang nicht unterboten. „Erreicht“ zählt Verläufe, die einen Kurs an mindestens einem Tagesschluss berühren.

### Rückrechnung (Stand 26.12.2026)

Jeweils nur mit den damals bekannten Kursen.

| Zeitraum | im 80-%-Bereich, Beides | im 80-%-Bereich, ohne Zyklus |
|---|---|---|
| 1 Monat | 88 % | 82 % |
| 2 Monate | 90 % | 81 % |
| 3 Monate | 94 % | 83 % |
| 6 Monate | 97 % | 80 % |
| 9 Monate | 95 % | 80 % |
| 1 Jahr | 94 % | 80 % |
| 2 Jahre | 96 % | 91 % |

Die Spannen der Mischung sind also eher zu breit als zu eng. Verglichen wird sie über den mittleren Fehler der Spannen (Quantilsverlust, logarithmisch, kleiner ist besser) an denselben Tagen seit 17.01.2018:

| Zeitraum | Beides | Nur Zyklus | Ohne Zyklus |
|---|---|---|---|
| 1 Jahr | 0,167 | 0,189 | 0,197 |
| 2 Jahre | 0,214 | 0,239 | 0,252 |

Die Zyklus-Regel für sich, jeweils aus Sicht vor dem Wendepunkt:

| Wendepunkt | erwartet | eingetreten |
|---|---|---|
| Tief 2018 | 5.210 $ | 3.190 $ |
| Hoch 2021 | 109.000 $ | 67.500 $ |
| Tief 2022 | 14.900 $ | 15.800 $ |
| Hoch 2025 | 132.000 $ | 125.000 $ |
| Tief 2026 (bisher) | 37.800 $ | 42.800 $ |

**Einordnung:** Seit 2011 gab es nur vier Zyklen; aus so wenigen Fällen folgt keine verlässliche Regel. Die geprüften Zeiträume überlappen sich stark, und Blocklänge, Rückblick, Anteil des Anstiegs und die
hälftige Mischung wurden an denselben Jahren ausgewählt. Für drei und vier Jahre fehlen unabhängige Fälle, deshalb steht dort keine Trefferquote.

**Warum Marktkennzahlen die Spannen nicht verschieben:** Bei den meisten zeigten die beiden Hälften der Geschichte in verschiedene Richtungen. Beständig waren vor allem Bewertungsmaße wie MVRV, aber aus nur
drei bis vier Bärenmärkten. Sie stehen deshalb getrennt darunter, als Abweichung in Prozentpunkten von der sonst üblichen Häufigkeit steigender Kurse nach 90 Tagen.

## Kaufzonen für DCA (`DcaPlan`)

Für alle, die regelmäßig kleine Beträge kaufen: Bei welchen Kursen brachten größere Raten früher mehr?

Drei Linien teilen den Kurs in vier Zonen. Je mehr davon über dem Kurs liegen, desto größer die Rate, von der halben bis zur doppelten in gleichen Schritten:

- **2-Year MA** (730 Tage) und **200-Week MA** (1.400 Tage) aus den Tagesschlusskursen,
- **Realized Price** = Kurs geteilt durch MVRV (Coin Metrics). Ist der Wert älter als 30 Tage oder fehlt er, bleiben zwei Linien und drei Zonen.

Rückrechnung (Stand 26.12.2026), jeweils nur mit den damals bekannten Kursen, ab 2015:

| Linien über dem Kurs | Rate | ein Jahr später höher | getrennte Phasen |
|---|---|---|---|
| keine | halb | 61 % | 2 |
| eine | üblich | 91 % | 4 |
| zwei | 1,5-fach | 100 % | 3 |
| drei | doppelt | 100 % | 4 |

Über alle Tage waren es 71 %. Zwei Abschnitte gelten als getrennt, wenn mehr als 180 Tage dazwischen liegen. Die Seite schreibt deshalb „bisher immer“ und nennt die Phasen, nicht „sicher“.

Wöchentliche Käufe mit gestaffelter gegen immer gleiche Rate, Beginn alle 30 Tage: Der Durchschnittspreis war über ein Jahr in 63 % der Zeiträume niedriger (Mittel 5 %), über zwei Jahre in 85 % (Mittel 12 %).
Verglichen wird der Preis je Bitcoin, nicht der Gewinn; wer gestaffelt kauft, setzt bei fallenden Kursen mehr Geld ein.

**Tiefe Kurse für Limit-Käufe:** Kurs, den 50, 25 und 10 % der Verläufe bis dahin mindestens einmal erreichen, für 1 Monat bis 1 Jahr. Sie kommen immer aus der Rechnung ohne Zyklus, unabhängig von der gewählten: An denselben Tagen
seit 2018 wurden ihre Kurse in 43, 23 und 9 % der Fälle erreicht, die der Mischung nur in 38, 14 und 3 %. Seit 2015 sind es 38, 21 und 7 %, also etwas seltener als genannt; das steht unter der Tabelle.

**Einordnung:** Die Linien sind bekannt, weil sie früher passten, und die Abstufung der Rate ist eine einfache Setzung. Es gab nur wenige Bärenmärkte. Eine Garantie oder Anlageempfehlung ist das nicht.

## Elliott-Wellen (`ElliottWaves`, `ZigZag`)

Von Hand gezählt sieht jeder etwas anderes. Deshalb gelten feste Regeln:

1. `ZigZag` zerlegt den Kurs in Wendepunkte, mit Bewegungen ab 10, 15, 20 und 30 %. Ein Wendepunkt zählt erst ab dem Tag, an dem die Gegenbewegung groß genug war.
2. Welle 2 läuft nicht hinter den Beginn von Welle 1 zurück, Welle 3 ist nicht die kürzeste, Welle 4 überschneidet Welle 1 nicht. Gemessen wird auf logarithmischer Skala.

| Lage | Bedingung | Ziel | Grenze |
|---|---|---|---|
| Welle 3 | Welle 2 gibt 38,2 bis 78,6 % von Welle 1 ab | Länge von Welle 1 ab dem Ende von Welle 2 | Beginn von Welle 1 |
| Welle 5 | Wellen 1 bis 4 regelgerecht | Ende von Welle 3 | Ende von Welle 1 |
| Gegenbewegung | fünf Wellen abgeschlossen | 38,2 % der gesamten Bewegung | Ende von Welle 5 |

Gezeigt werden nur Zählungen, die am letzten Wendepunkt enden und weder Ziel noch Grenze erreicht haben. Die Trefferquote zählt alle abgeschlossenen gleichartigen Lagen seit 2013, auf- und abwärts zusammen.
„Bei reinem Zufall“ folgt aus den Abständen zu Ziel und Grenze: Ein Ziel in der Nähe wird auch ohne jede Regel oft zuerst erreicht. Weil vier Größen und drei Lagen geprüft werden, kann eine gute Quote Zufall sein.

## Boden oder Top, Chartmuster

„Boden oder Top?“ zeigt für Kerzen zu 1 Stunde, 4 Stunden, 1 Tag und 1 Woche den Trend, mögliche Boden- und Top-Zonen und laufende Muster (`ChartOutlook`, `GET /api/charts/BTC`). Regeln und Rückrechnung stehen in
[14-chartanalyse.md](14-chartanalyse.md). Die Kursspannen verschiebt das nicht, weil sich für fast kein Muster ein Vorteil gegenüber dem Zufall belegen ließ.

## Grenzen

- Ereignisse, die es noch nie gab, kennt keine der Rechnungen.
- Die erwarteten Hochs und Tiefs setzen voraus, dass sich der Vierjahreszyklus fortsetzt. Ob das nach der Zulassung der Bitcoin-Fonds noch gilt, weiß niemand.
- Aktuelle Ereignisse kennt die Rechnung nicht. Dafür kann eine KI sie auf Wunsch prüfen und korrigieren; ihre Spannen für 7 Tage bis 1 Jahr stehen getrennt daneben, die Rechnung selbst ändert sich nicht (`docs/13-ki-analyse.md`).
