# 15 – Coin-Check (Bereich „Markt“, Krypto)

Steckbriefe, die ein Projekt auf einen Blick erklären. **Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

## Aufbau

- Übersicht `/markt/krypto/coins` (`pages/coins/coins-page`): Coins mit Steckbrief (zuerst 15, der Rest auf Knopfdruck), Filter und Reihenfolge nach Merkmalen („Wonach sortieren?“). Die Seite zeigt allen dasselbe und kennt den Bestand des Nutzers nicht ([32](32-konformitaet.md)); zu den eigenen Coins führt unter „Vermögen“ der Name jeder Position.
- Steckbrief `/markt/krypto/coins/{Kürzel}` (`pages/coins/coin-page`): drei Ansichten (`?ansicht=ueberblick|dahinter|zukunft`), Vergleich mit einem zweiten Coin.
- `GET /api/coins` liefert die Übersicht, `GET /api/coins/{Kürzel}` einen Steckbrief. Unbekannte Kürzel ergeben 404. Frühere Kürzel (z. B. FTM) führen zum heutigen Coin.

## Woher die Texte stammen

Die Texte liegen als JSON in `src/backend/Application/Coins/Profiles` und sind für diese App geschrieben. Grundlage ist eine Webrecherche; die Quellen und das Datum (`asOf`) stehen in jedem Steckbrief. Viele Quellen sind Berichte über das Projekt oder Angaben des Projekts selbst,
nicht unabhängig geprüfte Messungen. Aussagen zu Plänen sind Ankündigungen, keine Zusagen.

Zahlen (Kurs, Marktwert, Handel, Menge, Höchststand) kommen laufend von CoinGecko (`CoinGeckoFacts`): eine gemeinsame Anfrage für alle Coins, höchstens alle fünf Minuten. Bei einer Störung gilt der letzte Stand bis zu einem Tag, danach steht „gerade nicht abrufbar“, nie 0. Den laufenden Kurs liefert `/api/prices/live`.

Coins ohne Steckbrief zeigen die Beschreibung von CoinGecko, gekennzeichnet als unverändert und meist englisch. Dabei erfährt CoinGecko das Kürzel des geöffneten Coins, aber nie Mengen oder Konten. Mehrdeutige Kürzel werden nicht geraten.

## Maßstab

| Punkt | 5 | 4 | 3 | 2 | 1 |
|---|---|---|---|---|---|
| Nutzung | weltweit täglich von Millionen genutzt oder führend | breit genutzt | klarer, begrenzter Nutzen | wenig Nutzung | wird fast nur gehandelt |
| Wirtschaft | hohe Einnahmen, die Halter erreichen, kaum neue Coins | gute Einnahmen mit Nutzen für Halter | etwas Einnahmen oder knappe Menge | wenig Einnahmen | kaum Einnahmen, viele neue Coins |
| Tempo (Zahlung endgültig) | rund 1 Sekunde | bis 10 Sekunden | bis etwa 1 Minute | bis etwa 15 Minuten | länger |
| Sicherheit und Unabhängigkeit | sehr viele unabhängige Betreiber, lange ohne schweren Fehler | viele Betreiber | gemischt | wenige bestimmen | hängt an einem Einzigen |
| Stabilität | seit mindestens 5 Jahren kein Stillstand bekannt | ein kurzer oder alter Ausfall, oder keiner, aber jung | ein mehrstündiger Ausfall in etwa 3 Jahren | mehrere Ausfälle, auch ältere | wiederholt im letzten Jahr |
| Quantenschutz | von Anfang an | Konten lassen sich im Hauptnetz absichern | teilweise im Hauptnetz | Testnetz oder Plan mit Termin | kein beschlossener Plan |
| Etabliert | seit Jahren unter den größten | groß und breit zugänglich | mittelgroß | klein oder jung | sehr klein |

„Offen“ (`null`) heißt, dass eine belastbare Quelle fehlt. Beim Sortieren zählt „offen“ wie 1, damit Ungeprüftes nicht nach vorn rückt. Stufen sind Ermessen anhand der Quellen: Eine Stufe Unterschied sagt wenig, drei Stufen sagen viel. Eine Gesamtnote gibt es bewusst nicht.

## Pflege

Mindestens jährlich und nach großen Ereignissen (Ausfall, Hack, neues Konsensverfahren, Quanten-Umstellung) prüfen: Texte und Stufen anpassen, Quellen ergänzen, `asOf` setzen. Ein neuer Coin ist ein weiterer Eintrag in der passenden Datei mit der Kennung (`id`) von CoinGecko.
`CoinProfilesTests` prüft Vollständigkeit, Länge der Texte, Quellen und eindeutige Kürzel, nicht die Richtigkeit.

## Grenzen

- Die Auswahl „mit Potenzial“ folgt Nutzung, Einnahmen, Technik und Verbreitung, nicht einer Kurserwartung.
- Nicht jede Quelle war im Volltext erreichbar; manche Angaben stützen sich auf Suchergebnisse.
