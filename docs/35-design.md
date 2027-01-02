# 35 – Design: ruhig und seriös

Wunsch des Nutzers (30.12.2026): ein deutlich seriöseres Aussehen, ohne eine Funktion zu verlieren. Nichts soll verspielt wirken oder beim Öffnen erschlagen. Umgesetzt mit #148.

## Farben

- **85 bis 90 % neutral:** Weiß, sehr helles Grau und Anthrazit, dunkel entsprechend. Karten trennt eine feine Linie (`--ks-card`), kein Schatten.
- **Eine Farbfamilie:** ein ruhiges Blau (`--mat-sys-primary`) für die eine wichtigste Aktion je Abschnitt, Verweise und den gewählten Punkt im Menü.
- **Farbe mit Bedeutung nur bei echtem Zustand:** Grün, Ocker und Rot (`--ks-ok`, `--ks-warn`, `--ks-low`, `--ks-high`) für „in Ordnung“, „bitte ansehen“ und Gewinn oder Verlust, immer mit Wort oder Zeichen. Symbole ohne Zustand sind grau.
- **Schaubilder** nutzen `--ks-c1` bis `--ks-c5`. Abstand der Farben für normale Augen und bei Farbfehlsichtigkeit sowie Kontrast sind gerechnet, hell wie dunkel. Anteile einer Summe bekommen einen Ton, keine bunte Reihe.
- **Bewusst bunt geblieben:** Rainbow Chart und Zyklus-Spirale. Dort ist die Farbskala der Inhalt.

Alle Werte stehen in `styles.scss`. Eine Komponente legt keine eigenen Farben an, außer sie zeichnet eine Skala.

## Formen, Symbole, Zahlen

- Ecken 12 px bei Karten, 8 px bei Knöpfen, 4 px bei Marken, 14 px bei Fenstern. Andere Werte gibt es nicht, außer 0, 2 px an Balken und Kreisen.
- Symbole sind dünne Striche (`'wght' 300`) und stehen nur, wo sie Orientierung geben. Im Hauptmenü am Rechner stehen keine, neben einer Überschrift nur das Info-Zeichen. Glitzer, Blitz, Rakete, Sparschwein und Glühbirne sind ausgeschlossen. Einzige Ausnahme ist das übliche Zeichen für KI am Knopf in der Kopfzeile (ausdrücklicher Wunsch, #181).
- Ziffern sind überall gleich breit (`tabular-nums`). Beträge und Prozente stehen in Listen rechtsbündig.

## Karten bündig und ohne Löcher (#178)

Ausdrücklicher Wunsch: Karten nebeneinander enden links und rechts immer auf derselben Höhe, und keine Karte zeigt eine große leere Fläche.

- **Nebeneinander nur, was etwa gleich lang ist.** Sonst nimmt jede Karte die ganze Breite und teilt sich innen in zwei Spalten (`.sides`, etwa Reserve, Sparrate, „Das legst du heute zurück“). Zwei Karten, von denen eine aufklappt, stehen nicht nebeneinander, wenn die andere dadurch leer wirkt.
- **Platz füllt Inhalt, nicht Abstand.** Im Überblick wächst der Verlauf des Vermögens; in den Kacheln teilen sich die Zeilen die Höhe (`flex: 1 0 auto`). Nie eine Höchsthöhe auf Zeilen mit Text setzen: In großer Schrift überlappen sie sonst.
- **Reihen werden voll.** Kacheln, deren Zahl sich mit den Daten ändert, stehen in einer umbrechenden Reihe mit `flex: 1 1 …`, damit auch eine einzelne letzte die Breite nimmt.
- **Länge anpassen.** Der Rückblick zeigt so viele größte Ausgaben, wie links Unterschiede stehen; die Haltefrist nennt bei ein oder zwei Coins Einzelheiten; Finanzplan und Offenes stehen nur neben dem Vermögen, wenn sie zusammen mindestens vier Zeilen haben (`StartPage.flat`).

## Listen und Hervorhebung (#176)

- **Zeilen zwischen Strichen** haben nie runde Ecken. Unter dem Zeiger reicht der Ton bis an beide Ränder der Karte: `background: var(--ks-hover); box-shadow: var(--ks-row);`. Liegt die Liste nicht mit 24 px Abstand in einem `.panel`, setzt sie `--ks-row` selbst. So verschiebt sich nichts.
- **Ein Ton für alles:** `--ks-hover` auf Karten, `--ks-hover-card` für ganze Karten auf grauem Grund.
- **Ein Wort für den Stand**, rechts in der Zeile, in der Farbe des Zustands. Kein Symbol zusätzlich, kein Farbstreifen, keine Anzahl bunter Felder.
- **Veränderungen** schreibt `core/charts/change.ts`: Vorzeichen statt Dreieck, und 0 ist neutral.
- **Nichts bewegt sich von selbst:** kein Pulsieren, kein Aufblinken bei neuen Kursen.

`src/app/design.spec.ts` prüft Ecken, Hervorhebung und ausgeschlossene Symbole in allen Dateien.

## Köpfe und Angaben (#181)

- **Kein Text schwebt.** Zwischen Überschrift und erster Karte steht kein loser Satz. Was eine Seite oder ein Abschnitt zeigt, steht am Info-Zeichen neben der Überschrift (`core/navigation/page-info`): Mit der Maus reicht Zeigen, auf dem Handy Antippen, Esc schließt. Ein reiner Tooltip schied aus, weil er auf dem Handy nicht erreichbar ist.
- **Die Frage jeder Ansicht** nennt dasselbe Zeichen; die Reiter melden sie über `PageViews`. Eine Zeile unter den Reitern gibt es nicht mehr.
- **Nie ins Info-Zeichen** gehört, was ein Ergebnis in Frage stellt oder eine Folge hat, etwa fehlende Daten oder Fristen. Das bleibt sichtbar.
- **Kopf einer Seite** ist `.page-head`: links `.title` mit Überschrift und Zeichen, rechts Auswahl oder Knöpfe. Verweise zur ganzen Seite stehen darunter in `.page-links`, Anmerkungen und Quellen am Ende in `.page-note`.
- **Angaben in einer Karte** bilden Gruppen mit eigener Überschrift und gleich gebauten Zeilen: links, was es ist, rechts der Wert (`market-tile`). Worauf eine Seite beruht, steht als feste Zeile mit Beschriftung (`bank-step`).
- **Der Hinweis von FRED** steht im vorgeschriebenen Wortlaut am Fuß jeder Marktseite (`core/market-foot`).

## Auswahl zum Antippen (#187)

- **Immer `ks-choice`** (`core/choice`), als kleine Knöpfe (`pill`) oder Kacheln mit Erklärung (`tile`). Wer eine Frage stellt, baut keine eigenen Knöpfe.
- **Geht mehreres,** steht „Mehreres möglich.“ darüber, und jede Antwort trägt ein Kästchen. Geht nur eines, trägt keine ein Kästchen, und die gewählte ist gefüllt. So sieht man vorher, was ein Tippen bewirkt.
- Was es bedeutet, nichts zu wählen, steht im selben Satz (`empty`).
- Umschalter für die Ansicht eines Schaubilds bleiben `mat-button-toggle-group`, dort geht immer nur eines. `design.spec.ts` prüft beides.

## Schritt für Schritt (#188)

Ausdrücklicher Wunsch: Was ähnlich abläuft, sieht überall gleich aus.

- **Immer `ks-step-frame`** (`core/steps/step-frame`): oben der Fortschritt, dann eine Überschrift, ein Satz, der Inhalt, unten die Knöpfe. „Zurück“ steht links, „Später“ daneben oder in der Mitte, der eine gefüllte Knopf rechts, auf dem Handy über die ganze Breite.
- **Ein Schritt, eine Aufgabe.** Handgriffe auf einer fremden Seite stehen als kurze nummerierte Liste mit dem Knopf, der dorthin führt.
- **Als Fenster** (`step-window`): oben verankert, Mindesthöhe, die Knöpfe bleiben unten sichtbar. Ein Klick daneben schließt es nicht, damit nichts verloren geht.
- **Eigene Zugänge** (KI, US-Notenbank, Börsenaufsicht, X) beschreibt ein `AccessGuide`; das Fenster dazu ist immer dasselbe (`showAccess`). Auf der Seite steht nur ein Hinweis mit dem Knopf „Einrichten“, nie ein Formular zum Aufklappen.
- **Auf einer ganzen Seite** („Krypto prüfen“, Steuererklärung) gilt derselbe Rahmen in einer Karte (`.flow`). Kein Stepper von Material mehr: Kreise mit Linien sahen anders aus als alle übrigen Strecken. Lässt sich ein Teil jederzeit anspringen, stehen die Teile als `ks-choice` darüber.
- **Nichts geht verloren:** Wer zurückgeht, findet den Schritt so vor, wie er ihn verlassen hat.
- Mehrere Antworten zur Wahl nur über `ks-choice`.

## Vertrauen

Wer hier sein Geld ordnet, soll sich sicher fühlen. Das entsteht durch Klarheit, nicht durch Versprechen:

- **Keine Widersprüche.** Passen zwei Zahlen nicht zusammen, etwa Gespartes über dem, was übrig bleibt, steht der Grund gleich dabei.
- **Eine Sache zuerst.** Ein nächster Schritt mit einem Knopf, der Rest ruhig darunter.
- **Nie drängen, nie loben, nie Wohlstand versprechen.** Kein Spiel, keine Punkte, kein Zeitdruck.
- **Sagen, wo die Daten liegen.** Der Satz steht unten auf jeder Seite.

## Navigation

- **Am Rechner** fünf einfache Punkte (Überblick, Vermögen, Finanzplan, Steuer, Markt) ohne Aufklappmenü. Die Unterseiten stehen erst im jeweiligen Bereich, in der zweiten Leiste.
- **Bis 860 px** wandern die fünf Punkte in eine feste Leiste am unteren Rand. Die zweite Leiste lässt sich seitlich schieben.
- **Rechts oben** Suche, „KI“ und Einstellungen als stille Knöpfe, daneben Konten. „KI“ schaltet Gemini für die ganze App ein; blaue Schrift und der Hinweis am Knopf sagen, ob das schon so ist. Der Knopf trägt das übliche Zeichen für KI, Rand und runde Ecken wie „Konten“ (ausdrücklicher Wunsch, #181). „Konten“ steht ohne Symbol; ein Zeichen auf der Ecke erscheint nur, solange ein Abruf läuft oder gestört ist (ausdrücklicher Wunsch: nicht verspielt, #157). Bis 370 px steht das Logo ohne Namen. Die Einstellungen enthalten die Schriftgröße und führen zu „Deine Daten“, „Über die App“ und dem Systemstatus.

## Überblick

1. **Nettovermögen** mit Besitz und Schulden getrennt, kein gemeinsamer Balken. Daneben der Betrag, der im üblichen Monat frei ist.
2. **Zu erledigen:** Alles Offene steht an einer Stelle (`pages/start/todo`), Dringendes zuerst, jeder Punkt führt an seine Stelle. Neue Hinweise gehören dorthin, nicht in eine Kachel.
3. **Krypto: Haltefrist, Steuer, Konten.** Die Prozentzahl gilt für den geprüften Bestand. Coins mit offenen Punkten stehen darunter und zählen nicht mit.
4. **Markt** als nüchterne Werte. Der Kurs in einem Jahr heißt „Mitte des Modells“, daneben steht die Wahrscheinlichkeit, darunter aufklappbar, was das heißt.
5. **Meldungen** sind eine Zeile. Schlagzeilen und Quellen öffnen sich in einem Fenster (`core/news/news-sheet`), am Rechner rechts, auf dem Handy von unten.

## Sprache

Die Lage heißt „positiv“, „negativ“ oder „gemischt“ statt „bullish“ und „bearish“. Namen einzelner Indikatoren und Muster (RSI, Golden Cross) bleiben englisch, weil man sie überall so findet. Deutsch sind seit #193 alle Überschriften, Ansichten und Einstufungen: Bewertung, Trefferquote, Stimmung, „überhitzt“ statt Overheated, „große Angst“ statt Extreme Fear. Wer ein Fachwort neu auf eine Seite bringt, erklärt es in `core/words/glossary.ts`; die Liste steht unter „Begriffe einfach erklärt“ im Fuß jeder Seite und in der Suche. Englische Schlagzeilen sind als Original gekennzeichnet.

## Was aus der Wunschliste anders gelöst ist

| Vorschlag | Entscheidung |
| --- | --- |
| Konten als Punkt im Hauptmenü | Bleibt oben rechts, das war der neuere Wunsch |
| Hochladen als Knopf in der Kopfzeile | Steht unter „Konten“; eine Datei lässt sich weiter überall ablegen |
| Hinweis „Demo-Modus“ | Entfällt, die App hat keine Beispieldaten |
| „Modell-Einfluss: neutral“ bei den Meldungen | Wäre falsch: Meldungen zählen in der Prognose erst nach 365 Tagen Aufzeichnung. Die Zeile sagt, ob sie eher gut oder schlecht für Kurse klingen |

## Nicht geprüft

Mit Menschen, die die App zum ersten Mal sehen, wurde das Aussehen nicht erprobt. Angesehen wurde es in Chromium mit erfundenen Daten, nicht in Firefox und Safari.
