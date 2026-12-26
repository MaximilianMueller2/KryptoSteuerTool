# 12 – Prognose (Reiter „Markt“, Seite „Prognose“)

Was hält die Vergangenheit für wahrscheinlich, und wie oft lag jede Methode bisher richtig? Grundlage sind nur die Tagesschlusskurse aus dem Bitcoin-Bereich (`docs/09-bitcoin.md`), es gibt keine neue Quelle.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

`GET /api/bitcoin/forecast` liefert alles zusammen (`ForecastService`); ohne mindestens vier Jahre Kurse kommt 204. Neu gerechnet wird nur, wenn sich die Kursreihe geändert hat.

## Kursspannen (`PriceOutlook`)

- 4.000 Verläufe über 365 Tage, zusammengesetzt aus zufällig gezogenen Blöcken von 20 aufeinanderfolgenden Tagesrenditen der letzten vier Jahre. Blöcke statt einzelner Tage erhalten ruhige und unruhige Phasen.
- Vom durchschnittlichen Anstieg der vier Jahre wird die Hälfte fortgeschrieben. Mit dem vollen Anstieg lagen die Spannen im Rückblick zu hoch, ohne Anstieg zu tief.
- Der Zufallsgenerator startet mit der Tageszahl, derselbe Tag ergibt also dieselbe Anzeige.
- „Unterwegs erreicht“ zählt Verläufe, die einen Kurs an mindestens einem Tagesschluss berühren.

**Rückrechnung:** dieselbe Rechnung für jeden zehnten Tag seit 01.01.2015 (1.000 Verläufe), jeweils nur mit den damals bekannten Kursen. Ergebnis am 26.12.2026:

| Zeitraum | im 80-%-Bereich | im 50-%-Bereich | geprüfte Tage |
|---|---|---|---|
| 30 Tage | 82 % | 55 % | 435 |
| 90 Tage | 82 % | 52 % | 429 |
| 365 Tage | 80 % | 46 % | 402 |

Die geprüften Zeiträume überlappen sich. Bei 365 Tagen stecken darin nur etwa elf unabhängige Jahre. Außerdem wurden Blocklänge, Rückblick und Anteil des Anstiegs an denselben Jahren ausgewählt.

**Warum keine Kennzahlen einfließen:** Geprüft wurde, ob Zinsen, Geldmenge, Stimmung, Bewertung oder Zyklusphase die Spannen verbessern. Bei den meisten zeigten die beiden
Hälften der Geschichte in verschiedene Richtungen. Beständig waren vor allem Bewertungsmaße wie MVRV: In der günstigsten Stufe stand Bitcoin ein Jahr später fast immer höher. Das stammt aber aus nur drei bis vier
Bärenmärkten. Eine Verschiebung danach sähe genauer aus, als sie ist. Die Kennzahlen stehen deshalb getrennt auf der Seite „Lage“ (`docs/11-markt.md`).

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

- Ereignisse, die es in den letzten vier Jahren nicht gab, kennt die Rechnung nicht.
- Zyklustheorie, Fear & Greed und Liquidationsbereiche stehen im Bitcoin-Bereich und gehen nicht in die Spannen ein.
