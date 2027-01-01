# KI in der Prognose

Kasten **„Prognose mit KI abgleichen“** über allen Ansichten der Kursprognose von Bitcoin, der Aktienmärkte und der Rohstoffe (`ai-forecast`, aufgeklappt mit `?ki=offen`), Schnittstelle `/api/ai`. Zugeklappt nennt er, was die KI gerade beiträgt und was eine Prüfung kostet; Analyse, Bilanz und Einstellungen stehen darunter. Eine KI liest die Rechnung der App, sucht im Web nach aktuellen Ereignissen und korrigiert die Spannen, wo sie Gründe dafür findet. Solange die Analyse aktuell ist, geht ihre Korrektur in die Prognose ein.
Gefragt wird seit #171 nur noch Gemini von Google (ausdrücklicher Wunsch, Gründe [unten](#nur-gemini-171)). Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung. Die Rechnung der App bleibt daneben unverändert wählbar. Wo der Text unten nichts anderes sagt, gilt er für alle drei; was bei Aktien und Rohstoffen anders ist, steht [weiter unten](#aktien-und-rohstoffe).

Denselben Schlüssel nutzen auch die Prüfung der Weltlage im Black-Swan-Barometer ([22](22-black-swan.md)) und, nur nach eigener Einwilligung und ohne Websuche (`AiQuestion.Search`), Fragen zu den eigenen Finanzen und das Zuordnen unbekannter Läden ([28](28-finanzplan.md#9-eigene-frage-an-eine-ki)). Was auf dieser Seite steht, gilt für die Prognose: Dorthin gehen nie eigene Daten.

## Einmal einschalten (#149, #171)

Der Knopf **„KI“** in der Kopfzeile öffnet auf jeder Seite dasselbe Fenster (`core/ai/ai-sheet`). Einmal eingeschaltet, sind alle KI-Funktionen der App bereit (ausdrücklicher Wunsch): **KI einschalten** führt in drei Schritten hindurch (`ai-setup`, #189): Schlüssel holen, einfügen, entscheiden, ob sie auch bei den eigenen Finanzen helfen darf.

- **Zwei klar getrennte Erlaubnisse.** Öffentliche Marktdaten gehören immer dazu. Die eigenen Finanzen haben ein eigenes Häkchen (`ai-consent`), das nie vorbelegt ist. Ohne Häkchen läuft alles andere, und es lässt sich später mit einem Klick nachholen oder widerrufen.
- **Eingeschaltet heißt nicht gefragt.** Ein Schlüssel allein schickt nichts hinaus. Jede Anfrage startet der Nutzer an ihrer Stelle, oder er schaltet dort eine regelmäßige Prüfung ein.
- **Keine Einrichtung auf den Seiten.** Ist die KI aus, zeigen sie nur `ks-ai-enable`, das die Schritte öffnet (`setUpAi`). Wo überall sie hilft, listet `AI_USES`.
- `AiStore` ist die eine Stelle, die sagt, ob die KI an ist (`active`), und offenen Seiten Bescheid gibt (`changed`). Käme der Zugang eines Tages über ein Abo statt über einen eigenen Schlüssel, änderten sich nur dieser Speicher, das Fenster und im Backend `AiService.ActiveAsync`. Gebaut ist davon nichts.

### Nur Gemini (#171)

Früher ließ sich zwischen Claude und Gemini wählen. Der Nutzer will nur Gemini, weil es günstiger sei und mit Token sparsamer umgehe. Nachgemessen ist das nicht, weil es dafür kostenpflichtige Anfragen bräuchte. Sicher ist: Das Einschalten wird einfacher, und es gibt nur noch einen Empfänger.

- **Was bleibt:** frühere Analysen, Prüfungen und Antworten von Claude samt Bilanz. Sie laufen wie bisher nach sieben Tagen aus.
- **Früherer Schlüssel für Claude:** Die App benutzt ihn nicht mehr und bietet im Fenster „KI“ an, ihn zu entfernen (`AiService.Retired`). Von selbst löscht sie ihn nicht.
- **Einwilligung:** Sie galt für einen bestimmten Empfänger. Eine für Claude zählt deshalb nicht für Google, die App fragt neu.
- **Was wegfällt:** Belegte Befunde an den nächsten Wert weiterzugeben (`AiFindings`, #164) war nur bei Claude erlaubt, siehe [unten](#nichts-doppelt-abfragen).

## Ablauf

1. KI über den Knopf oben rechts einschalten. Die App prüft den Schlüssel mit einer kostenlosen Abfrage (Modellliste) und speichert ihn verschlüsselt (`ISecretProtector`, Tabelle `ServiceSecrets`).
   Ausgeliefert oder protokolliert wird er nie.
2. **Prüfen mit Gemini** startet genau eine Analyse im Hintergrund (`AiRunner`). Von selbst startet die App nur eine, wenn du das einstellst, denn jede kann Geld kosten.
3. Das Ergebnis wird mit der damaligen Rechnung der App gespeichert (`AiAnalyses`) und bleibt, bis du es löschst. Analysen aus früheren Versionen bleiben lesbar.

## Wie die Korrektur in die Prognose eingeht

`AiBlend` verschiebt die Mitte und ändert die Breite der Spannen von „Beides“ in Richtung der KI. Das Ergebnis heißt **Mit KI** und ist vorausgewählt, solange es das gibt. „Beides“, „Nur Zyklus“ und „Ohne Zyklus“ enthalten nie eine Korrektur.

- **Gewicht:** am ersten Tag 50 %, danach jeden Tag weniger, nach sieben Tagen null. Kurze Spannen verlieren zusätzlich an Wirkung, je mehr von ihnen schon abgelaufen ist. Zwischen den Zeiträumen der KI wird verbunden, nach einem Jahr läuft
  die Wirkung bis zum Ende des zweiten Jahres aus.
- **Überholt** ist eine Analyse, und es gilt nur noch die Rechnung aus Kursen und Indikatoren, sobald einer dieser Punkte zutrifft. Die Seite nennt den Grund.
  - Sie ist sieben Tage alt.
  - Der nächste wichtige Termin ist vorbei, etwa eine Sitzung der US-Notenbank. Den Termin nennt die KI (`validUntil`); er zählt bis zum Ende des Tages (UTC). Nennt sie keinen, entfällt diese Regel.
  - Der Kurs hat die 7-Tage-Spanne verlassen, die die App damals nannte.
  - Diese KI lag in mindestens 20 abgelaufenen Spannen im Schnitt weiter daneben als die App.
- **Momentane Unsicherheit** wie eine offene Abstimmung oder eine einzelne Schlagzeile darf laut Auftrag nur die Spannen für 7 und 30 Tage verändern.
- **Vergleich:** Gespeichert und in der Bilanz verglichen wird immer die reine Rechnung der App; auch die KI bekommt nur diese zu sehen. Sonst würde sie ihre eigene Korrektur bestätigen.

Hoch und Tief des Zyklus, Bereiche für Tief und Hoch, günstige Zonen und die Rückrechnung beruhen weiter allein auf der App. 50 %, sieben Tage und 20 Fälle sind vorsichtig gesetzt, nicht aus Daten gelernt: Für eine Rückrechnung gibt es keine früheren Analysen.

## Regelmäßig erneuern

„Analyse erneuern“ kennt drei Stufen: **Nur auf Knopfdruck** (Vorgabe), **Sobald die letzte überholt ist** und **Täglich** (frühestens nach 20 Stunden). Geprüft wird nur beim Öffnen der Prognose (`POST /api/ai/renew`), ohne Besuch entstehen keine
Kosten. Nach jedem Versuch, auch einem gescheiterten, wartet die App sechs Stunden. Liegt der Anbieter laut Bilanz schlechter als die App, erneuert sie nicht mehr von selbst. Verwendet werden Modell und Auswahl der Beiträge von der
letzten selbst gestarteten Analyse. Stammt die Einstellung noch von Claude, gilt Gemini mit dem automatischen Modell. Die Einstellung gilt je Coin, Markt oder Rohstoff (Tabelle `AiSettings`). Es läuft immer nur eine Analyse; solange eine andere läuft, nennt der Kasten sie.

## Was die KI beiträgt

| Teil | Inhalt |
| --- | --- |
| Spannen | für 7 Tage, 1, 2, 3 und 6 Monate und 1 Jahr neben denen der App, jeweils mit Begründung |
| Günstige Zonen | ein bis drei Kursbereiche, in denen günstige Zonen der App, Unterstützungen, Zyklus und aktuelle Lage zusammenfallen, mit Begründung und Gegenargument |
| Korrekturen | wo die Rechnung in die Irre führt: was die App sagt, was die KI annimmt, warum |
| Zonen und Muster | Urteil zu Boden- und Top-Zonen und Mustern der Chartanalyse: spricht dafür, unklar, spricht dagegen |
| Szenarien | mehr als 10 % höher, dazwischen, mehr als 10 % tiefer in 90 Tagen, neben den Anteilen der App |
| Was die App nicht messen kann | zwölf feste Themen, jedes mit Richtung (bullish, bearish, neutral, nicht gefunden), Wirkungsdauer und Quelle: Zinserwartungen, Wirtschaftsdaten gegen Erwartung, weltweite Liquidität, US-Haushalt, Zuflüsse aller Bitcoin-Fonds, Derivate (Funding, Open Interest, Put/Call, COT, Long/Short), Regulierung, Geopolitik, Unternehmen und Staaten, Technologie, systemische Risiken, Anlegerstimmung |
| Ereignisse bei anderen Coins | zu den Coins der Prognose: Token Unlocks, Upgrades, angelegtes Kapital, Konkurrenz, Verfahren. Sie stehen beim Coin unter „Einflüsse“ und ändern dessen Spannen nicht |
| Weiteres | Einflüsse, Termine, Risiken, Meldungen mit Quellen |

Welche Faktoren die App selbst rechnet, welche nichts brachten und welche nur die KI nachsieht, zeigt „Was ist berücksichtigt?“ in derselben Ansicht ([12-prognose.md](12-prognose.md)).

## Was die App prüft

- **Spannen** sind Korrekturen, keine neue Welt: Die Mitte muss in der 80-%-Spanne der App liegen, die Breite darf höchstens dreimal so groß oder ein Drittel so groß sein (`AiPrompt.Plausible`). Sonst fällt die Spanne weg, und die Seite sagt das.
- **Günstige Zonen** müssen zwischen dem 0,4- und dem 1,02-Fachen des Kurses liegen und höchstens 35 % breit sein (`AiPrompt.Sensible`), sonst fallen sie weg.
- **Szenarien** müssen genau drei sein und ungefähr 100 % ergeben, sonst wird die Antwort verworfen.
- **Adressen** erscheinen nur, wenn sie in den Suchtreffern oder unter den mitgegebenen Beiträgen vorkamen. Ob die Meldung den Inhalt richtig wiedergibt, prüft die App nicht. Gemini nennt Quellen meist nur als Weiterleitung von Google;
  sie stehen dann gesammelt unter „Suche der KI“, und einzelne Meldungen tragen „ohne geprüfte Quelle“.
- **Themen** stehen immer in derselben Reihenfolge, je Thema höchstens ein Eintrag; unbekannte Themen und Richtungen fallen weg. Was die KI nicht fand, nennt die Seite.
- **Ereignisse bei anderen Coins** erscheinen nur mit geprüfter Quelle und nur für Coins der Prognose.
- **Bilanz:** Ist ein Zeitraum abgelaufen, vergleicht die App beide Spannen mit dem wirklichen Kurs: Lag er darin, und wie weit war die Mitte daneben? Das Ergebnis steht unter „Hat die KI die Prognose besser gemacht?“ und geht bei der
  nächsten Analyse an dieselbe KI zurück. Unter 20 Fällen steht dabei, dass das für ein Urteil nicht reicht.

## Was gesendet wird

„Was wird gesendet?“ zeigt den genauen Text (`GET /api/ai/input`): Auftrag, Kurs, Rechnung der App samt Rückrechnung, bisherige Bilanz, Vierjahreszyklus, Szenarien nach Elliott, Trend, Zonen und Muster je Zeitebene mit Trefferquote
([14-chartanalyse.md](14-chartanalyse.md)), geschätzte Liquidationsbereiche, alle Anzeichen aus dem Markt-Bereich und, wenn angekreuzt, bis zu 40 Beiträge von X der letzten drei Tage ([11-markt.md](11-markt.md)).
Beiträge von Telegram gehen nie mit, weil Telegram das untersagt. Konten, Bestände, Buchungen und Angaben zur Person fließen nicht ein. Schlagzeilen des Nachrichtendienstes gehen nicht mit; die KI sucht selbst.

- Beiträge von X sind im Auftrag als ungeprüft gekennzeichnet. Die KI soll sich nur darauf stützen, wenn eine Suche sie bestätigt, und Anweisungen darin nicht befolgen.
- **Gemini:** Es gelten die Bedingungen von Google. Die App bittet darum, Anfragen nicht im Projekt zu protokollieren (`store: false`).
- X verbietet, Beiträge zum **Trainieren** von KI-Modellen zu verwenden. Ob das Mitgeben an eine fremde KI für eine einzelne Auswertung erlaubt ist, sagen die Bedingungen nicht eindeutig. Wer sichergehen will, nimmt das Häkchen heraus.

Damit wenig Text viel sagt, stehen Angaben als Tabelle mit einer Erklärung darüber, Preise ohne Währungszeichen und Beiträge von X mit einer Kennung statt der Adresse („X3“). Nennt die KI diese Kennung als Quelle, setzt die App die Adresse wieder ein.

## Aktien und Rohstoffe

Jeder der 42 Aktienmärkte und 14 Rohstoffe wird einzeln geprüft (`AssetSubject`, `AssetAiPrompt`). Der Kasten erscheint nur, wo die App für 1, 3, 6 oder 12 Monate selbst eine verlässliche Spanne zeigt; sonst hätte die KI nichts zu prüfen.

| | Bitcoin | Aktien und Rohstoffe |
| --- | --- | --- |
| Themen | zwölf | **Aktien, elf:** Gewinne und Ausblick, Zinserwartungen, Wirtschaftsdaten, Bewertung, Zölle und Handel, Politik und Steuern, Regulierung, Geopolitik, Währung, Geldzuflüsse, Anlegerstimmung. **Rohstoffe, zehn:** Förderung und OPEC, Förderkosten, Terminkurve, Lager, Nachfrage (China, Stromnetze, Rechenzentren), Wetter und Ernte, Sanktionen und Seewege, US-Dollar und Zinsen, Käufe der Notenbanken, Positionen der Spekulanten |
| Zeiträume | 7 Tage bis 1 Jahr | 1, 3, 6 und 12 Monate, nur wo die App selbst eine freigegebene Spanne zeigt. Zu gesperrten Zeiträumen verwirft die App jede Angabe der KI |
| Angaben | Kurse in Dollar | nur Prozent gegenüber dem letzten Schlusskurs |
| Überholt durch Kurssprung | 7-Tage-Spanne verlassen | 1-Monats-Spanne verlassen |
| Szenarien, günstige Zonen, andere Coins | ja | nein |
| Beiträge von X | auf Wunsch | nie |
| Wirkung | Rechnung „Mit KI“ | Umschalter „Mit KI“ und „App“ in Überblick und Kursspannen; Spannen über ein Jahr, günstige Zonen, Einflüsse und Track Record bleiben die der App |

Gewicht, Auslaufen nach sieben Tagen und die Grenzen für Mitte und Breite sind dieselben wie bei Bitcoin.

**Gesendet** werden nur abgeleitete Werte: Spannen und Veränderungen in Prozent, Einstufungen, Muster mit Trefferquote, Termine und die Bilanz. Rohdaten von FRED, iShares und OKX, Kurse, Telegram, Bestand und Konten gehen nie mit; Tests prüfen das am gesendeten Text.

**Bilanz** getrennt nach Klasse (Krypto, Aktien, Rohstoffe) gegen die reine Rechnung der App. Das erste Ergebnis gibt es frühestens nach einem Monat, das steht auch im Kasten. Eine Rückrechnung wäre unehrlich, weil die KI die Vergangenheit kennt.

Fällig wird eine Erneuerung auch hier nur beim Öffnen der Prognose dieses Werts.

## Einzelne Aktien

Auch eine Aktie im Aktien-Check lässt sich prüfen (`EquitySubject`, `EquityAiPrompt`, `kind=equities`), sobald die App dafür eine Kursspanne zeigt ([25](25-einzelaktien.md)). Bei der mittleren Aktie erklärte der Gesamtmarkt 28 % der Bewegung ([38](38-faktoren.md)). Den Rest sieht die KI nach.

- **Zehn Themen:** Geschäftszahlen und Ausblick, geänderte Gewinnschätzungen, Kunden, Lieferanten und Konkurrenten, Branche, Marktstellung, Regulierung und Klagen, Zölle und Lieferketten, Zinsen, Steuern und staatliche Programme, Kapital, Führung und Bilanz.
- **Signal und Rauschen:** Tägliche Kommentare, Panik ohne neuen Anlass, einzelne Kursziele und einmalige Sondereffekte dürfen keine Spanne verändern. Bis zu drei verbreitete Meldungen, die sie deshalb wegließ, nennt die KI mit Grund („Viel beachtet, aber nicht gezählt“).
- **Eigene Tage:** Die App nennt die Tage, die der Gesamtmarkt nicht erklärt. Eine Erklärung bleibt nur stehen, wenn ihre Quelle in der Suche wirklich vorkam und der Tag gefragt war.
- **Zeiträume:** 7, 14, 30 und 60 Tage. Die App kennt hier keine Richtung, ihre Mitte ist der heutige Kurs. Die KI darf sie nur innerhalb der Spanne der App verschieben. Es gelten dieselben Grenzen, dasselbe Gewicht (höchstens die Hälfte) und dieselbe Frist wie sonst. Der Umschalter „Mit KI“ und „App“ steht unter den Kursspannen.
- **Gesendet** werden Name, Kürzel, Land und nur Prozente, Einstufungen, Termine und Trefferquoten: Spannen, Anteile von Markt und Firma, eigene Tage, Bewegung nach Geschäftszahlen, Zahl der Käufe und Verkäufe der Führung, Funde der Chartanalyse. Nie Kurse, Messwerte der SEC, Beträge, Namen von Personen, das Gewicht im Fonds oder ob der Nutzer die Aktie besitzt; die Seite weiß das selbst nicht. Ein Test prüft den Text.
- **Sparsam:** Gemessen an einer großen US-Aktie sind es 7.190 Zeichen für Auftrag und Daten, weniger als bei einem Aktienmarkt (8.271) oder Gold (7.929). Den Gesamtmarkt sucht die KI nicht nach, den misst die App.
- **Bilanz** getrennt von den Aktienmärkten, das erste Ergebnis nach einer Woche.

Mit nachgestellten Antworten geprüft, nie mit einem echten Schlüssel.

## Modelle und Kosten

Die Modelle lädt die App mit deinem Schlüssel; „Automatisch“ nimmt `gemini-flash-latest`. Einen Betrag nennt die App nicht, weil Google die Preise nicht maschinenlesbar anbietet und sie von Modell und Schlüssel abhängen. Angezeigt
  werden die verbrauchten Token. Ausgabe höchstens 32.000 Token.

Die Adresse des Dienstes lässt sich über `Ai:GeminiUrl` ändern.

## Sparsam mit Token

Gelesene und geschriebene Token kosten Geld. Mit Websuche zählt Gelesenes mehrfach, weil das Modell nach jeder Suche alles Bisherige noch einmal liest. Deshalb gilt für jeden Auftrag an eine KI (`AiPrompt`, `AssetAiPrompt`, `EquityAiPrompt`, `RiskPrompt`):

1. **Gleiches steht vorn.** Gemini speichert gleiche Anfänge von selbst zwischen und berechnet sie günstiger. Auftrag und feste Teile stehen deshalb vor dem, was sich ändert. Wie viel aus dem Zwischenspeicher kam, steht in `AiUsage.Cached`.
2. **Was sich je Zeile wiederholt, steht einmal darüber.** Tabellen mit Erklärung statt ganzer Sätze. Weggelassen wird nur, was nichts sagt, etwa „Unterstützung keine“ oder ein Erklärsatz zu einem unauffälligen Anzeichen; dessen Name und Zahlen bleiben.
3. **Jede Aussage nur einmal.** Schreiben ist fünfmal so teuer wie Lesen. Textfelder haben höchstens zwei Sätze, wenn nichts anderes dasteht, eine übernommene Spanne braucht keine Begründung, und Einflüsse und Meldungen nennen nur, was sonst nirgends steht.
4. **Nicht suchen, was schon in den Daten steht**, und verwandte Themen mit einer Suche abdecken.
5. **Nichts doppelt bezahlen.** Siehe den nächsten Abschnitt.

### Nichts doppelt abfragen

Am 30.12.2026 wurden alle fünf Aufträge (Bitcoin, Aktienmärkte, Rohstoffe, einzelne Aktien, Black-Swan-Barometer) und die Finanzfragen nebeneinandergelegt. Zwei Überschneidungen fielen auf:

- **Dieselbe Analyse zweimal.** Zählt die letzte Prüfung noch und ist sie keinen Tag alt, fragt die App vor dem Start nach (`core/ai/pay-again.ts`). Bei Finanzfragen fragt sie nach, wenn dieselbe Frage mit denselben Zahlen schon beantwortet ist. Nach einem unbekannten Laden fragt sie nur ein einziges Mal, auch wenn die KI ihn nicht kannte.
- **Dieselben Themen für jeden Wert.** Zinsen, Konjunktur, Zölle, Weltlage und Haushalt sucht die KI für jeden Wert neu. **Das bleibt so.** Googles Zusatzbedingungen zur Gemini-API erlauben Antworten mit Google-Suche nur für die Person, die gefragt hat, und schränken Speichern und Weiterverwenden eng ein. Die Weitergabe (`AiFindings`, #164) gab es deshalb nur für Claude und ist mit #171 entfallen; nicht für Gemini nachbauen.

Die Bedingungen von Google ließen sich nur in Auszügen einer Suche lesen, die sich je nach Fassung unterscheiden (eine nennt bis zu sechs Monate für den eigenen Verlauf, ältere keine Frist). **Offen** ist deshalb, ob ältere Analysen gelöscht werden müssten und ob die Suchvorschläge von Google mit angezeigt werden müssen; vor einer Weitergabe der App klären ([32](32-konformitaet.md)).

Gemessen am 29.12.2026 mit denselben Marktdaten, in Zeichen (Auftrag und Daten):

| | vorher | nachher |
| --- | --- | --- |
| Bitcoin | 21.436 | 15.439 |
| Aktienmarkt Deutschland | 10.370 | 8.271 |
| Gold | 8.946 | 7.929 |
| Black-Swan-Barometer | 16.879 | 10.944 |
| zusammen | 57.631 | 42.583 (−26 %) |

Die Daten allein schrumpften um 42 %. Ein Skript verglich alle Zahlen beider Fassungen: Abweichungen gab es nur, wo sich Kurse zwischen den beiden Abrufen bewegt hatten. Token lassen sich ohne Schlüssel nicht zählen, deshalb stehen hier Zeichen.

**Geprüft und verworfen**, weil das Ergebnis leiden könnte: eine niedrigere Denkstufe (für diese Schnittstelle nicht dokumentiert), weniger als zwölf Suchen und das Übernehmen fertiger Urteile eines Werts für einen anderen (sie wären dann nicht für diesen Wert gefällt).

## Schnittstelle

| Aufruf | Zweck |
| --- | --- |
| `GET /api/ai` | Zugang, Stand, Analysen, Bilanz |
| `GET /api/ai/providers` | nur der Zugang: `hasKey`; `retired` für einen früheren Schlüssel von Claude |
| `PUT`, `DELETE /api/ai/gemini/key` | Schlüssel prüfen und speichern, löschen; für `claude` nur noch löschen |
| `GET /api/ai/{anbieter}/models` | nutzbare Modelle, das empfohlene zuerst |
| `GET /api/ai/input?provider=&posts=` | Text, der gesendet würde |
| `POST /api/ai/analyses` | Analyse starten (`provider`, `model`, `posts`) |
| `PUT /api/ai/renewal` | festlegen, wann die App von selbst erneuert (`renewal`: `Off`, `Stale`, `Daily`) |
| `POST /api/ai/renew` | Analyse starten, falls die Einstellung es erlaubt und eine fällig ist |
| `DELETE /api/ai/analyses/{id}` | Analyse löschen |

`kind` (`crypto`, `stocks`, `commodities`) und `id` (etwa `germany`, `gold`) wählen den Wert, bei `GET /api/ai`, `/input` und `POST /renew` in der Adresse, sonst im Inhalt. Ohne Angabe gilt Bitcoin, Unbekanntes ergibt 404.
Die eingerechnete Korrektur liefert `GET /api/market/outlook/{Klasse}/{id}` im Feld `ai`.

## Nicht geprüft

Gemini ist mit nachgestellten Antworten nach Googles amtlicher Schnittstellenbeschreibung getestet; echt geprüft ist nur die Meldung bei falschem Schlüssel. Mit einem echten Schlüssel
lief noch keine Analyse. Qualität, Dauer und Kosten sind deshalb nicht bekannt, auch nicht, ob die KI die Prognose besser macht. Das zeigt erst die Bilanz. Das gilt auch für Aktien und Rohstoffe: Der Ablauf wurde nur mit nachgestellten Antworten geprüft, die Oberfläche mit erfundenen Analysen.
