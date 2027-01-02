# 34 – Bedienkonzept: der rote Faden

Wunsch des Nutzers (30.12.2026): Jeder soll sofort verstehen, was wo ist und warum, und sich nie verloren vorkommen. Umgesetzt mit #147.

## Reihenfolge

| Platz | Bereich | Warum dort |
| --- | --- | --- |
| Logo und erster Punkt | **Überblick** | Alles auf einen Blick, Ausgangspunkt für alles |
| oben rechts, für sich | **Konten** | Grundlage für alle Bereiche, deshalb kein Bereich unter anderen. Der Knopf zeigt auch, ob der Abruf läuft oder gestört ist |
| daneben | **KI** | Einmal einschalten, dann sind alle Stellen bereit, die eine KI nutzen (ausdrücklicher Wunsch). Seiten zeigen ohne KI nur „KI einschalten“, das die Schritte zum Einschalten öffnet, nie ein eigenes Formular. Früher ließ er sich nur in den Kästen einzelner Unterseiten eintragen; wer dort nicht nachsah, fand ihn nicht (Wunsch des Nutzers, #149) |
| 1 | **Vermögen** | Was habe ich? |
| 2 | **Finanzplan** | Was kann ich daraus machen? |
| 3 | **Steuer** | Einmal im Jahr, am Ende: Sie braucht vollständige Konten |
| abgesetzt | **Markt** | Zum Nachschauen, für alle gleich, ohne eigene Zahlen |

Der Verweis „Weiter“ am Ende jeder eigenen Seite folgt derselben Reihenfolge (`nextTab`).

## Wo bin ich?

- **Hauptmenü** zeigt den Bereich, ohne Aufklappmenü, auf dem Handy als Leiste am unteren Rand (`docs/35-design.md`), die **zweite Leiste** seine Seiten, in allen Bereichen gleich. Wo sich Seiten eine Adresse teilen (Vermögen, Finanzplan), bleibt sie beim Scrollen stehen (`.sub.stay`).
- **Pfad** (`ks-crumbs`) über jeder Seite außer dem Überblick. Er ersetzt die einzelnen „Zurück“-Verweise. Seiten mit eigenem Namen (Coin, Aktie, Report) melden ihn mit `namePage`.
- **Überschrift und Frage** kommen aus `areas.ts`: Seite, Menü, Suche und Pfad heißen dadurch immer gleich.
- **Info-Zeichen** neben der Überschrift sagt, was die Seite zeigt und welche Frage jede Ansicht beantwortet; Regeln in [35](35-design.md), „Köpfe und Angaben“.

## Aufklappen: ja oder nein?

Geprüft wurden alle Klappfelder der App. Seitdem gilt:

| Inhalt | Regel |
| --- | --- |
| Dieselbe Zahl auf mehreren Seiten | Steht ausführlich nur an einer Stelle, andere verweisen dorthin (ausdrücklicher Wunsch, #177) |
| Eigene Frage, eigenes Ergebnis | Steht offen als Abschnitt (`ks-page-section`), nie als geschlossene Zeile |
| Zu viel für eine Seite | Erst Doppeltes streichen, dann eine Unterseite in der zweiten Leiste, nie ein Klappfeld. Der Finanzplan hatte sieben Unterseiten und wirkte dadurch wirr; vier reichen |
| Anleitung und Erklärung zu einem Konto | Auf die Hilfeseite (`/konten/hilfe`), nie als Klappfeld auf die Karte (ausdrücklicher Wunsch, #188) |
| Ein bis drei Zeilen | Offen hinschreiben |
| Zwei Teile einer Marktansicht | Beide offen; ab drei Teilen klappen sie, weil jeder mehrere große Schaubilder enthält |
| Rechenweg, Quellen, Hilfe („So gerechnet“, „Wie lese ich das?“) | Bleibt zugeklappt |
| Einzelheiten zu einer Zeile, die selbst schon antwortet (Konto, Position, Laden) | Bleibt aufklappbar |
| Lange Listen und Seltenes | Bleibt zugeklappt, mit Zahl in der Überschrift |

Offen stehen seitdem: alle Abschnitte des Finanzplans, die sechs Fragen unter „Deine Finanzen im Check“, Konten ohne Bestand, Zusatzangaben im Krypto-Report, Track Record, Cycle, Einflüsse und Checkliste unter „Markt“. Ein Konto mit nur einem Posten führt direkt zum Konto. „Alle Seiten zum Markt“ auf dem Überblick ist entfallen, weil Menü und Suche dasselbe zeigen.

Bewusst geblieben: die Kategorien unter „Konten“ (ausdrücklicher Wunsch), die Bereiche der Marktlage mit ihrer Skala in der Zeile und die Schritte der Steuererklärung.

Viele Angaben auf einmal (Steuererklärung) stellt die App als einzelne Fragen mit „Ja“, „Nein“ und „Später“, nie als langes Formular; siehe [37](37-einfache-steuererklaerung.md).

## Hinweise zeigen auf die Ursache

Ausdrücklicher Wunsch (#170): Es muss immer sofort klar sein, was gemeint ist.

- **Der Text nennt den Namen und den Grund**, nie nur eine Anzahl: „AAA: Kaufpreis fehlt“ statt „1 Coin unvollständig“, „Beispielbank: Abruf gestört“ statt „1 Konto gestört“. Ab fünf stehen drei mit Namen da, der Rest als „und weitere“.
- **Der Klick endet am Eintrag**, nicht auf der Übersicht: aufgeklappt, hervorgehoben, ins Bild gerückt. Dafür nennt die Adresse ihn: `eintrag=` im Finanzplan (`ENTRY_PARAM`, `entryId`, `subPage().entry`), `coin=` mit `jahr=` und `schritt=pruefen` bei „Krypto prüfen“ (`gapQuery`), `konto=` bei „Konten“.
- **Dort stehen Wer, Wann und Vorher**, ohne einen weiteren Klick.
- **Ist es schon erledigt**, sagt die Seite das, statt den Nutzer suchen zu lassen.
- Wartet ein Coin auf einen anderen (Tausch ohne Kurs), nennt der Hinweis beide und führt zu dem, bei dem man es klärt (`HoldingGap.Asset`).

## Neue Seiten

1. Gehört es zu einer vorhandenen Frage? Dann ein Abschnitt auf deren Seite.
2. Sonst eine Seite in `NAV_AREAS`: Menü, zweite Leiste, Pfad, Suche und „Weiter“ entstehen daraus.
3. Fehlen Daten, bleibt die Seite im Menü und sagt, was fehlt und wie es dazukommt.

## Nicht geprüft

Mit Menschen, die die App zum ersten Mal sehen, wurde das Konzept nicht erprobt. Es beruht auf der Durchsicht aller Seiten im Browser mit erfundenen Daten.
