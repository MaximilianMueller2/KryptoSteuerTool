# 33 – Geldanlage verstehen

Seite `/markt/wissen`, Menü „Markt“. Sie zeigt gemessene Geschichte als allgemeines Wissen: Was brachten Aktien, Anleihen, Gold und Tagesgeld, wie tief fielen sie, wie lange dauerte ein Rückschlag? **Sie ist für alle gleich**, kennt keine Konten, Beträge oder Angaben und empfiehlt nichts. Warum das so streng getrennt ist: [32](32-konformitaet.md).

## Aufbau

| Teil | Inhalt |
|---|---|
| Fünf Beispiele im Vergleich | 0, 20, 40, 60 und 80 % Aktien: Zuwachs im Jahr und größter Rückschlag nebeneinander |
| So verlief es wirklich | was aus 1 € wurde, als Linien |
| Wie oft stand am Ende weniger da? | für jeden möglichen Startmonat nach 1, 3, 5 und 10 Jahren; dazu „auf einmal oder in zwölf Raten“ |
| Wie lange kann ein Rückschlag dauern? | weltweite Aktien: −56 % von August 2000 bis Februar 2009, aufgeholt im Mai 2014 |
| Was ist was?, So gemessen | Begriffe, Quellen und Grenzen |

Die Beispiele heißen nach ihrem Anteil an Aktien und nicht „vorsichtig“ oder „für dich“. Keines ist hervorgehoben.

## Rechnung

`Application/Knowledge` (`Mixes`, `LongRun`, `KnowledgeView`), `KnowledgeService`, `GET /api/market/knowledge` (204, solange Reihen fehlen). Woher die Reihen kommen und wie sie gegen eine getrennte Studie geprüft sind, steht in [30](30-finanzberater-konzept.md), Abschnitt 3. Kurz: monatlich ab Juli 2000 in Euro, nach Kosten der Fonds, vor Steuern; der Weltfonds beginnt erst 2012, davor stehen USA (55 %), Europa (30 %) und Japan (15 %). Anleihen sind aus dem Zins geschätzt.

## Regeln beim Weiterbauen

- `Application/Knowledge` darf nichts vom Nutzer kennen. Ein Architekturtest prüft, dass weder dieser Bereich noch die übrigen Marktbereiche Konten, Buchungen, Bankumsätze, Vermögen oder Finanzplan verwenden.
- Kein Feld für einen eigenen Betrag, keine Vorauswahl, kein Verweis mit eigenen Zahlen.
- Immer Zuwachs und Rückschlag zusammen zeigen, nie eine Zukunft daraus rechnen.
