# Börsen-Finder

Seite `/konten/finden` („Passende Börse finden“), erreichbar über „Konten“ und die Suche. Sie empfiehlt nach Wohnort, Zweck, Betrag und Wunsch eine Börse oder einen Broker
und ein zweites Konto als Reserve. Reine Anzeige im Frontend: kein Backend, keine Standortabfrage, keine Anfrage an Dritte, keine Provision, keine Anlageberatung.

## Aufbau

| Datei in `pages/accounts/venue-finder` | Inhalt |
| --- | --- |
| `venues.ts` | Angaben je Anbieter mit Quellen, Stand (`AS_OF`) und Liste der nicht vorgeschlagenen Namen (`LEFT_OUT`) |
| `venue-rating.ts` | reine Funktionen: Gebühr, Bewertung, Rangfolge, Reservekonto |
| `venue-finder.*`, `venue-card/` | Fragen, Empfehlung, Karten |

„Konto in der App anlegen“ führt zu `/konten?anbieter=…`; das Formular ist dann mit dem Anbieter ausgefüllt.

## Maßstab

| Merkmal | gut (3) | mittel (2) | schwach (1) |
| --- | --- | --- | --- |
| Kosten Krypto | bis 0,4 % des Betrags | bis 1 % | darüber |
| Kosten Aktien | bis 0,15 % | bis 0,6 % | darüber |
| Schutz bei Pleite | gesetzliche Einlagensicherung fürs Guthaben | getrennt verwahrt, ohne diese Garantie | – |
| Erreichbar im Ansturm | nie vergeben | nur kleinere Störungen belegt | an einem Tag mit großem Ansturm gestört |
| Steuer auf Aktien (DE, AT) | geht automatisch ab | – | selbst zu erklären |
| Passt zu dieser App | API | Export wird direkt gelesen | nur allgemeine Vorlage |

- Kosten, Schutz und Erreichbarkeit zählen doppelt, Steuer und App einfach. Was der Person am wichtigsten ist, zählt dreimal so viel wie sonst.
- „Nicht belegt“ (`null`) zählt 1,5. Nennt ein Anbieter seinen Kursaufschlag nicht, sind die Kosten höchstens „mittel“. Bei „beides“ zählt die schlechtere der beiden Kostenstufen.
- Bei gleicher Bewertung steht der günstigere vorn, und die Seite nennt die anderen als gleichauf.
- Die Zulassung ist Voraussetzung und keine Note. Ohne MiCA-Lizenz für die EU kommt eine Krypto-Börse nicht in die Liste.
- Das Reservekonto hat immer einen anderen Betreiber (`system`): Finanzen invest und Traders Place hängen beide an der Baader Bank, Yuh und Swissquote gehören zusammen.
- Die Gewichte und Grenzen sind gesetzt, nicht gemessen.

## Quellen und Grenzen

Stand 28.12.2026. Die Angaben stammen aus Zusammenfassungen einer Websuche; die Seiten der Anbieter waren aus der Entwicklungsumgebung gesperrt und wurden nicht selbst gelesen. Links stehen je Anbieter in `venues.ts`. Nur der Schutz verwahrter Coins (§ 45 KMAG) ist am Gesetzestext geprüft.

- **Erreichbarkeit:** Eine neutrale Messung gibt es nicht. Statusseiten zählen Meldungen, nicht Zuverlässigkeit; wer mehr meldet, sähe schlechter aus. Deshalb zählen nur belegte Ausfälle, und „gut“ gibt es nicht.
- **Widersprüchlich belegt:** OKX am 10.10.2025, Steuerabzug bei Scalable und Bitpanda in Österreich, Gebühr von Bitstamp (daher nicht in der Rangfolge), Krypto-Gebühr von Traders Place, Depotgebühr von Swissquote.
- **Nicht gefunden:** Schutz von Euro bei Bybit EU und BISON, Auszahlung von Coins bei Interactive Brokers und Traders Place, Krypto-Gebühr der DADAT.
- **Anderes EU-Land:** Nur Anbieter, die in der ganzen EU zugelassen sind. Einzelne Länder können abweichen.
- **Schweiz:** MiCA gilt dort nicht; Aufsicht ist die FINMA, Guthaben sichert esisuisse bis 100.000 CHF. Der Steuerabzug wird nicht bewertet.

## Einmal im Jahr

`AS_OF`, Gebühren, Lizenzen, Ausfälle, Steuerabzug und `LEFT_OUT` prüfen (Bitget: Freigabe für Deutschland). Neuer Anbieter: Eintrag in `venues.ts` mit mindestens einer Quelle und derselbe Name in `provider-list.ts`.
