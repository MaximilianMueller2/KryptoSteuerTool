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
| Viele Ja-Nein-Fragen hintereinander | Je Kapitel einmal „Was davon trifft auf dich zu?“, danach nur Fragen zu dem, was angetippt ist |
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
| Kinder, Betreuung, Schulgeld, Alleinerziehende | ja | umgesetzt | 2 |
| Elterngeld, Arbeitslosengeld und andere Lohnersatzleistungen | ja | umgesetzt | 2 |
| Rente | ja | gesetzliche Rente umgesetzt, private nicht | 2 |
| Versicherungen, Vermögenswirksame Leistungen | ja | umgesetzt; ohne Riester, die Sparzulage wird beantragt, nicht berechnet | 2 |
| Behinderung, Pflege | ja | umgesetzt | 2 |
| Unterhalt an Angehörige (Anlage Unterhalt) | ja | fehlt | offen |
| Belege zu Ausgaben sammeln | ja | umgesetzt: je Frage, ohne Auslesen; Übersicht „Noch ohne Beleg“ und ZIP | 3 |
| Steuerbescheid mit der Erklärung vergleichen | ja, durch Hochladen | umgesetzt, Zahlen von Hand | 3 |
| Daten vor der Abgabe bestätigen (Anschrift, IBAN) | ja | umgesetzt | 3 |
| Stand nach der Abgabe | ja | abgegeben, Bescheid, Einspruchsfrist | 3 |
| Jahr zurücksetzen | ja | „Von vorn anfangen“ | 3 |
| Angaben aus dem Vorjahr übernehmen | nicht gesehen | umgesetzt | 3 |
| Übersicht der Jahre mit offenen Punkten | ja | Fortschritt und voraussichtliche Erstattung je Jahr | 1 und 3 |
| Registrierung, Vollmacht, Identifizierung, Chat, Auszahlung vorab | ja | gehört zu einem Dienst mit Steuerberatung und passt nicht zu einer App auf dem eigenen Rechner | nie |
| Absenden ans Finanzamt | ja | Ablauf gebaut, Knopf gesperrt bis zur Hersteller-ID ([08](08-steuererklaerung.md)); bis dahin nennt die App jede Zeile zum Übertragen | 4 |

## Etappe 2: Familie, Rente, Versicherungen

- **Kinder** haben eine eigene Liste (`child-list`, `ReturnChild`). Das Alter entscheidet, was gefragt wird: Betreuung bis 14, Ausbildung und eigene Wohnung ab 18. Gemeinsame Kinder eines
  Paares stehen nur bei einer Person; steht dasselbe Kind (Name und Geburtstag) bei beiden, zählt es einmal.
- **Andere Versicherungen** erscheinen nur, solange der Höchstbetrag noch Platz hat (`IncomeTaxEstimate.ProvisionsRoom`). Bei den meisten Angestellten ist er durch die Krankenversicherung verbraucht,
  und die Frage entfällt. Ohne Schätzung wird gefragt.
- **Rente** wird nur gefragt, wenn sie bei den Einnahmen gewählt ist; ohne Jahr des Beginns ist der steuerpflichtige Teil unbekannt, sie zählt dann nicht und bleibt offen.
- **Sparzulage** und **Alleinerziehend** brauchen nur Ja oder Nein (`flag`).

## Etappe 3: Belege, Abgabe, Steuerbescheid

- **Belege** (`receipt-box`, `ReceiptService`, Tabelle `TaxReceipts`) liegen bei ihrer Frage. Die App liest sie nicht: Rechnungen sehen zu verschieden aus, ein falsch gelesener Betrag wäre schlimmer als
  Abtippen. Unter „Abgabe“ steht, welche Beträge noch ohne Beleg sind (`withoutReceipt`), und alles zum Jahr als ZIP. Eingereicht werden Belege nur auf Nachfrage, das sagt die Seite.
- **Übertragen** wird Formular für Formular. Der Haken je Formular ist gespeichert, mit einer Prüfsumme der Werte: Ändert sich danach etwas, steht dort „Geändert“ statt „Übertragen“.
- **Abgegeben** hält die eigenen Zahlen fest (`SubmittedFigures`). Danach tritt der Bescheid an die Stelle von Frist und Datenprüfung, die übertragenen Werte klappen ein.
- **Steuerbescheid** (`tax-notice`, `AssessmentNotices`): Der Nutzer schreibt ab, was dort steht, die App stellt es den abgegebenen Zahlen gegenüber. Bis 1 € gilt als Rundung. Automatisch gelesen wird er nicht,
  weil kein geprüftes Muster vorliegt. Die App sagt nie, ob ein Einspruch sinnvoll ist, sie nennt nur die Frist.
- **Aus dem Vorjahr** (`LastYear`) kommen Kinder, Art der Einnahmen, Entfernung zur Arbeit, Rentenbeginn und Behinderung, nie Beträge oder Tage. Die Antwort heißt `carried` und bleibt offen, bis jemand sie bestätigt.
- **Übersicht der Jahre:** Offene Jahre rechnet die Seite nacheinander nach, abgegebene zeigen die festgehaltene Zahl oder den Bescheid.

## Etappe 4: Sammelfragen (#192)

Ohne Besonderheiten waren es für einen Angestellten 26 Bildschirme, davon 18 nur mit Ja oder Nein. Stehen in einem Kapitel mindestens drei solche Fragen an, die noch niemand berührt hat (`bundleOf`), kommt zuerst eine
Sammelfrage. Wer nichts Besonderes hat, tippt dreimal „Nichts davon“.

- Nicht Angetipptes gilt als Nein. Das steht sichtbar über der Auswahl, und in der Übersicht lässt sich jede Antwort ändern.
- Angetipptes wird als „Später“ gespeichert, bis die Angaben da sind. Bricht jemand ab, bleibt es offen statt verloren. Das „Ja“ ist bei der Einzelfrage schon gesetzt.
- „Geldanlage und Krypto“ fragt weiter einzeln: Dort hängt viel Geld an einer Antwort, und die Fragen brauchen ihre Erklärung.
- Wer eine Frage aus der Übersicht oder einem Hinweis öffnet, landet immer genau dort.

## Regeln für neue Fragen (`questions.ts`)

1. Eine Frage steht in `CHAPTERS` und hat eine feste Kennung. Gespeicherte Antworten hängen daran, die Kennung ändert sich deshalb nie.
2. `when` sagt, für wen die Frage gilt. Was schon im Profil steht (`knownFrom`), entfällt.
3. Die Antwort steuert nur, was noch gefragt wird. Gerechnet wird allein mit den Beträgen.
4. „Ja“ ohne Betrag oder mit halben Angaben gilt als „Später“ und bleibt ein offener Punkt. „Nein“ leert die Beträge; ein Wechsel zurück stellt sie wieder her.
5. Texte nennen Tatsachen, nie einen Rat. „Tage je Woche“ schlägt eine Zahl mit 46 Arbeitswochen vor; eingetragen wird, was der Nutzer stehen lässt.
6. Jeder Hinweis des Ergebnisses, den eine Frage klärt, nennt ihre Kennung (`ReturnCheck.Question`) und führt genau dorthin.
7. Einnahmen, die die App nicht rechnet (Vermietung, Gewerbe, freie Berufe), fragt sie trotzdem ab und nennt die fehlende Anlage. Sonst sähe die Schätzung vollständig aus.
8. Eine Auswahl mit festen Werten steht in `PICKS`, ein bloßes Ja in `flag`. Alles, was eine Frage erfasst, nennt `keysOf`, damit „Nein“ es vollständig leert. Neue Felder gehören auch in `GROUPS` („Alle Felder“).
9. Eine einfache Ja-Nein-Frage bekommt eine kurze Aussage für die Sammelfrage (`tick`). Braucht sie eine Erklärung, um richtig beantwortet zu werden, bleibt sie ohne.
10. Bleibt eine Angabe von Jahr zu Jahr gleich, gehört sie in `LastYear`. Gibt es zu einer Frage keinen Beleg, gehört ihre Kennung in `WITHOUT_PROOF`.
