# 12 – Prognose (Bereich „Markt“, Reiter „Prognose“)

Was hält die Vergangenheit für wahrscheinlich, und wie oft lag jede Methode bisher richtig? Grundlage sind nur die Tagesschlusskurse der Indikatoren (`docs/09-bitcoin.md`), es gibt keine neue Quelle.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

`GET /api/bitcoin/forecast` liefert alles zusammen (`ForecastService`); ohne mindestens vier Jahre Kurse kommt 204. Neu gerechnet wird nur, wenn sich die Kursreihe geändert hat.

## Aufbau der Seite

1. **Drei Karten:** Tief (oder Hoch) dieses Zyklus mit der Chance, dass es das schon war, das nächste Hoch, das Tief danach. Jeweils mit Zeitraum und Spanne.
2. **Rechnung wählen:** „Beides“ (Vorgabe), „Nur Zyklus“, „Ohne Zyklus“. Die Wahl gilt für Schaubild, Spannen und erreichte Kurse.
3. **Schaubild** ab 2017 bis über das übernächste Tief hinaus, mit Hochs, Tiefs und Halvings.
4. **Wo könnte der Kurs stehen?** Balken für 30 und 90 Tage und 1 bis 4 Jahre, dazu die Chance auf einen höheren Kurs.
5. **Welche Kurse werden erreicht?** Chance je rundem Kurs und Zeitraum.
6. **Was spricht dafür, was dagegen?** Beständige Zusammenhänge der Marktkennzahlen (`docs/11-markt.md`), nur zur Einordnung.
7. **Hat das früher gestimmt?** und Charttechnik.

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
| 30 Tage | 88 % | 82 % |
| 90 Tage | 94 % | 82 % |
| 1 Jahr | 92 % | 80 % |
| 2 Jahre | 95 % | 91 % |

Die Spannen der Mischung sind also eher zu breit als zu eng. Verglichen wird sie über den mittleren Fehler der Spannen (Quantilsverlust, logarithmisch, kleiner ist besser) an denselben Tagen seit 17.01.2018:

| Zeitraum | Beides | Nur Zyklus | Ohne Zyklus |
|---|---|---|---|
| 1 Jahr | 0,167 | 0,189 | 0,197 |
| 2 Jahre | 0,215 | 0,242 | 0,252 |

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

## Chartmuster (`ChartPatterns`)

Wendepunkte ab 10 %; „gleich hoch“ heißt bis 3,5 % Abstand. Es zählt der Tag, an dem der Schlusskurs die entscheidende Marke bricht, höchstens 120 Tage nach dem Muster.

- Doppeltop und Doppelboden, Schulter-Kopf-Schulter (auch umgekehrt), steigendes, fallendes und symmetrisches Dreieck (es gilt die Richtung des Ausbruchs), Golden Cross und Death Cross (50 und 200 Tage).
- „Traf zu“: Der Kurs lag 60 Tage später in der erwarteten Richtung. „Bei Zufall“: wie oft das an beliebigen Tagen seit 2013 so war.
- „Deutlich besser als der Zufall“ verlangt mindestens zehn Fälle und weniger als 5 % Wahrscheinlichkeit für Glück. Am 26.12.2026 schaffte das kein Muster.

## Grenzen

- Ereignisse, die es noch nie gab, kennt keine der Rechnungen.
- Die erwarteten Hochs und Tiefs setzen voraus, dass sich der Vierjahreszyklus fortsetzt. Ob das nach der Zulassung der Bitcoin-Fonds noch gilt, weiß niemand.
- Die KI-Analyse (`docs/13-ki-analyse.md`) bekommt die Rechnung ohne Zyklus als Vergleich und den Zyklus als eigenen, vorsichtig formulierten Abschnitt.
