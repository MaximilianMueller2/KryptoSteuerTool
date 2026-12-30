# 37 – Einfache Steuererklärung (Konzept)

Ziel (ausdrücklicher Wunsch): Jeder soll seine Steuererklärung erfassen können, ohne an Formularen zu verzweifeln. Vorbild sind Steuer-Apps, die mit einfachen Fragen durch die Erklärung
führen. Grundlage ist eine Funktionsübersicht einer solchen App (Zasta, Web-Version, Stand 30.12.2026), die der Nutzer bereitgestellt hat. Übernommen werden Ideen zum Ablauf, keine Texte und keine Gestaltung.

## Was das Eintragen schwer macht

| Hürde | Lösung in der App |
| --- | --- |
| Ein Formular zeigt alles, auch was niemanden betrifft | Erst die Einnahmen, dann nur Fragen, die dazu passen |
| Fachwörter statt Fragen | „Bist du 2025 zur Arbeit gefahren?“ statt „Entfernungspauschale“ |
| Ein fehlender Beleg hält alles auf | „Später“ merkt die Frage vor, die App erinnert im Ergebnis daran |
| Doppelt fragen | Was Konten, Belege oder Profil schon wissen, wird nicht gefragt |
| Man weiß nicht, wie weit man ist | Prozent über jeder Frage und je Jahr in der Übersicht |
| Man weiß nicht, ob sich ein Beleg auswirkt | Balken mit den eigenen Kosten für den Job und dem Pauschbetrag von 1.230 € |

## Abgleich

| Thema | Vorbild | App | Etappe |
| --- | --- | --- | --- |
| Eine Frage je Bildschirm, Fortschritt, überspringen, später weitermachen | ja | umgesetzt | 1 |
| Einnahmen, Familienstand, Anschrift, Steuer-ID mit Hilfe | ja | umgesetzt | 1 |
| Lohn, Arbeitsweg, Homeoffice, Arbeitsmittel, Fortbildung, Gewerkschaft, Bewerbung | ja | umgesetzt | 1 |
| Haushaltshilfe, Handwerker, Krankheitskosten, Spenden | ja | umgesetzt | 1 |
| Kapitalerträge und Krypto | nur Beträge | aus den eigenen Konten gerechnet | vorhanden |
| Kinder, Betreuung, Schulgeld, Alleinerziehende | ja | fehlt | 2 |
| Elterngeld, Arbeitslosengeld und andere Lohnersatzleistungen | ja | nur Kurzarbeitergeld | 2 |
| Rente | ja | fehlt | 2 |
| Versicherungen, Vermögenswirksame Leistungen | ja | nur Beiträge vom Lohn | 2 |
| Behinderung, Pflege, Unterstützung von Angehörigen | ja | fehlt | 2 |
| Belege zu Ausgaben sammeln | ja | nur Lohnbelege | 3 |
| Steuerbescheid mit der Erklärung vergleichen | ja | fehlt | 3 |
| Übersicht der Jahre mit offenen Punkten | ja | Fortschritt je Jahr | 1 und 3 |
| Registrierung, Vollmacht, Identifizierung, Chat, Auszahlung vorab | ja | gehört zu einem Dienst mit Steuerberatung und passt nicht zu einer App auf dem eigenen Rechner | nie |
| Absenden ans Finanzamt | ja | nicht möglich ohne Hersteller-ID; die App nennt jede Zeile zum Übertragen | offen |

## Regeln für neue Fragen (`questions.ts`)

1. Eine Frage steht in `CHAPTERS` und hat eine feste Kennung. Gespeicherte Antworten hängen daran, die Kennung ändert sich deshalb nie.
2. `when` sagt, für wen die Frage gilt. Was schon im Profil steht (`knownFrom`), entfällt.
3. Die Antwort steuert nur, was noch gefragt wird. Gerechnet wird allein mit den Beträgen.
4. „Ja“ ohne Betrag oder mit halben Angaben gilt als „Später“ und bleibt ein offener Punkt. „Nein“ leert die Beträge; ein Wechsel zurück stellt sie wieder her.
5. Texte nennen Tatsachen, nie einen Rat. „Tage je Woche“ schlägt eine Zahl mit 46 Arbeitswochen vor; eingetragen wird, was der Nutzer stehen lässt.
6. Jeder Hinweis des Ergebnisses, den eine Frage klärt, nennt ihre Kennung (`ReturnCheck.Question`) und führt genau dorthin.
7. Einnahmen, die die App nicht rechnet (Vermietung, Gewerbe, freie Berufe), fragt sie trotzdem ab und nennt die fehlende Anlage. Sonst sähe die Schätzung vollständig aus.
