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

- Ecken 12 px bei Karten, 8 px bei Knöpfen und Marken, 14 px bei Fenstern.
- Symbole sind dünne Striche (`'wght' 300`) und stehen nur, wo sie Orientierung geben. Im Hauptmenü am Rechner stehen keine.
- Ziffern sind überall gleich breit (`tabular-nums`). Beträge und Prozente stehen in Listen rechtsbündig.

## Navigation

- **Am Rechner** fünf einfache Punkte (Überblick, Vermögen, Finanzplan, Steuer, Markt) ohne Aufklappmenü. Die Unterseiten stehen erst im jeweiligen Bereich, in der zweiten Leiste.
- **Bis 860 px** wandern die fünf Punkte in eine feste Leiste am unteren Rand. Die zweite Leiste lässt sich seitlich schieben.
- **Rechts oben** Suche, „KI“ und Einstellungen als stille Knöpfe, daneben Konten. „KI“ verbindet Claude oder Gemini für die ganze App; gefüllte Sterne und der Hinweis am Knopf sagen, ob das schon so ist, sonst sind sie nur ein Umriss. „Konten“ steht ohne Symbol; ein Zeichen auf der Ecke erscheint nur, solange ein Abruf läuft oder gestört ist (ausdrücklicher Wunsch: nicht verspielt, #157). Wird es eng (861 bis 1000 px, unter 385 px), bleibt das Wort „KI“ ohne Sterne, bis 370 px steht das Logo ohne Namen.  Die Einstellungen enthalten die Schriftgröße und führen zu „Deine Daten“, „Über die App“ und dem Systemstatus.

## Überblick

1. **Nettovermögen** mit Besitz und Schulden getrennt, kein gemeinsamer Balken. Daneben der Betrag, der im üblichen Monat frei ist.
2. **Zu erledigen:** Alles Offene steht an einer Stelle (`pages/start/todo`), Dringendes zuerst, jeder Punkt führt an seine Stelle. Neue Hinweise gehören dorthin, nicht in eine Kachel.
3. **Krypto: Haltefrist, Steuer, Konten.** Die Prozentzahl gilt für den geprüften Bestand. Coins mit offenen Punkten stehen darunter und zählen nicht mit.
4. **Markt** als nüchterne Werte. Der Kurs in einem Jahr heißt „Mitte des Modells“, daneben steht die Wahrscheinlichkeit, darunter aufklappbar, was das heißt.
5. **Meldungen** sind eine Zeile. Schlagzeilen und Quellen öffnen sich in einem Fenster (`core/news/news-sheet`), am Rechner rechts, auf dem Handy von unten.

## Sprache

Die Lage heißt „positiv“, „negativ“ oder „gemischt“ statt „bullish“ und „bearish“. Namen von Indikatoren und Mustern bleiben englisch, weil man sie überall so findet. Englische Schlagzeilen sind als Original gekennzeichnet.

## Was aus der Wunschliste anders gelöst ist

| Vorschlag | Entscheidung |
| --- | --- |
| Konten als Punkt im Hauptmenü | Bleibt oben rechts, das war der neuere Wunsch |
| Hochladen als Knopf in der Kopfzeile | Steht unter „Konten“; eine Datei lässt sich weiter überall ablegen |
| Hinweis „Demo-Modus“ | Entfällt, die App hat keine Beispieldaten |
| „Modell-Einfluss: neutral“ bei den Meldungen | Wäre falsch: Meldungen zählen in der Prognose erst nach 365 Tagen Aufzeichnung. Die Zeile sagt, ob sie eher gut oder schlecht für Kurse klingen |

## Nicht geprüft

Mit Menschen, die die App zum ersten Mal sehen, wurde das Aussehen nicht erprobt. Angesehen wurde es in Chromium mit erfundenen Daten, nicht in Firefox und Safari.
