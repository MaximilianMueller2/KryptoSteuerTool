# Börsen-Finder

Seite `/konten/finden` („Passende Börse finden“), erreichbar über „Konten“ und die Suche. Sie vergleicht nach Wohnort, Zweck, benötigten Funktionen, Betrag und Wunsch Börsen und Broker und stellt voran, wer die Angaben am besten erfüllt. Das ist ein Vergleich nach selbst eingetippten Merkmalen, keine Anlageempfehlung: Eigene Bestände und Umsätze gehen nicht ein, und die Seite nennt, wie viele Anbieter verglichen sind
und ein zweites Konto als Reserve. Reine Anzeige im Frontend: kein Backend, keine Standortabfrage, keine Anfrage an Dritte, keine Provision, keine Anlageberatung.

## Aufbau

| Datei in `pages/accounts/venue-finder` | Inhalt |
| --- | --- |
| `venues.ts` | Angaben je Anbieter mit Quellen, Stand (`AS_OF`) und Liste der nicht vorgeschlagenen Namen (`LEFT_OUT`) |
| `venue-rating.ts` | reine Funktionen: Gebühr, Bewertung, Rangfolge, Reservekonto |
| `venue-finder.*`, `venue-card/` | Fragen, Empfehlung, Karten |

„Konto in der App anlegen“ führt zu `/konten?anbieter=…`; das Formular ist dann mit dem Anbieter ausgefüllt.

## Funktionen

Frage „Was soll das Konto können?“, mehrere Antworten möglich, ohne Auswahl geht es ums Kaufen und Halten. Angaben in `can` je Angebot (`venues.ts`), Auswahl in `NEEDS` (`venue-rating.ts`).

| Funktion | gut (3) | mittel (2) | fehlt bzw. schwach (1) |
| --- | --- | --- | --- |
| Hebel und Futures | Futures oder Optionen | nur Kauf auf Kredit oder Hebel-Zertifikate | belegt nicht |
| Stop-Loss und Limit | beides | – | nur sofort ausgeführte Aufträge |
| Sparplan | ja | – | belegt nicht |
| Staking | ab etwa 20 Coins | wenige Coins | belegt nicht |
| Viele Coins | ab 400 | ab 100 | darunter |

- Reihenfolge: zuerst, wem am wenigsten Gewünschtes fehlt (nicht belegt zählt als fehlend), dann, wer am wenigsten nur eingeschränkt kann, erst dann die Bewertung unten. Eine niedrige Gebühr wiegt eine fehlende Funktion nie auf.
- Bei „beides“ zählt die schwächere Seite. `except` nennt Wohnorte, an denen es die Funktion nicht gibt (Bybit: Sparplan nicht in Österreich).
- Kann niemand nachweislich alles, sagt die Seite, was fehlt und wer es kann.
- Beim Hebeln steht immer ein Hinweis zu Totalverlust, möglicher Grenze der ESMA und Bitget dabei. Die gezeigte Gebühr gilt für normale Käufe; Gebühren für Futures sind nur bei Kraken belegt.
- **Futures für Privatkunden in der EU** brauchen eine Zulassung nach MiFID II, MiCA reicht nicht. Belegt sind Kraken, OKX und Coinbase, je bis 10-fach. Die ESMA hält solche Futures seit dem 24.2.2026 für wahrscheinliche CFDs; dann gälte 2-fach.
- **Bitget** bietet weltweit bis 150-fach, führt Deutschland, Österreich und Frankreich aber als gesperrt; die MiCA-Lizenz vom Dezember 2026 gilt für Österreich und deckt Futures nicht ab. Deshalb nur in `LEFT_OUT`.

## Kosten zeigen (#187)

- Gefragt wird, für wie viel man meist auf einmal kauft; die Karte nennt dann die Kosten in Euro für genau diesen Kauf, darunter den Satz („0,25 % vom Kaufbetrag“ oder „1,00 € je Kauf, egal wie groß“).
- Die Tabelle daneben rechnet 10, 100, 1.000 und 10.000 € vor. Nie wieder ein Betrag „je Kauf“ ohne die Kaufsumme dazu: Er las sich wie eine feste Gebühr.
- Nennt ein Anbieter seinen Aufschlag auf den Kurs nicht, steht das dabei. Beträge darunter gelten ohne diesen Aufschlag.

## Maßstab

| Merkmal | gut (3) | mittel (2) | schwach (1) |
| --- | --- | --- | --- |
| Kosten Krypto | bis 0,4 % des Betrags | bis 1 % | darüber |
| Kosten Aktien | bis 0,15 % | bis 0,6 % | darüber |
| Schutz bei Pleite | gesetzliche Einlagensicherung fürs Guthaben | getrennt verwahrt, ohne diese Garantie | – |
| Erreichbar im Ansturm | nie vergeben | nur kleinere Störungen belegt | an einem Tag mit großem Ansturm gestört |
| Steuer auf Aktien (DE, AT) | geht automatisch ab | – | selbst zu erklären |
| Passt zu dieser App | API | Export wird direkt gelesen, oder API nur für Krypto, wenn beides gesucht ist | nur allgemeine Vorlage |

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
- **Funktionen, widersprüchlich belegt:** Hebel bei Bitvavo (5- oder 10-fach), Zahl der Coins und Staking fast überall, Optionen bei flatex, Futures bei DADAT, Orderarten bei Yuh, Staking bei OKX und Bybit EU (steht als nicht belegt).
- **Funktionen, nicht gefunden:** Hebel bei BISON und ING, Krypto-Funktionen bei Finanzen invest und Traders Place, Stop-Loss bei Swissquote, Sparplan und Orderarten für Aktien bei Bitpanda.
- **Nicht gefunden:** Schutz von Euro bei Bybit EU und BISON, Auszahlung von Coins bei Interactive Brokers und Traders Place, Krypto-Gebühr der DADAT.
- **Anderes EU-Land:** Nur Anbieter, die in der ganzen EU zugelassen sind. Einzelne Länder können abweichen.
- **Schweiz:** MiCA gilt dort nicht; Aufsicht ist die FINMA, Guthaben sichert esisuisse bis 100.000 CHF. Der Steuerabzug wird nicht bewertet.

## Einmal im Jahr

`AS_OF`, Gebühren, Lizenzen, Ausfälle, Steuerabzug, Funktionen und `LEFT_OUT` prüfen (Bitget: Freigabe für Deutschland; Hebel: Grenze der ESMA, Futures bei Bybit EU). Neuer Anbieter: Eintrag in `venues.ts` mit mindestens einer Quelle und derselbe Name in `provider-list.ts`.
