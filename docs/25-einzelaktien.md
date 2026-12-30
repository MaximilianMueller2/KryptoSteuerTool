# 25 Einzelaktien: Kursspanne, Quartalszahlen, Käufe der Führung

Vier Teile auf der Seite einer Aktie im Aktien-Check (`/markt/aktien/check/{id}`, Grundlagen in [24](24-aktien-check.md)). Reine Anzeige, geht nie in die Steuer ein. Eine KI kann die Kursspanne auf Knopfdruck prüfen und höchstens zur Hälfte korrigieren ([13](13-ki-analyse.md), „Einzelne Aktien“); Track Record und Messwerte hier gelten nur für die App. Keine Anlageempfehlung.

**Stand der Prüfung (28.12.2026):** Die Kursspanne ist mit echten Kursen von 92 US-Aktien gemessen, aber nur aus dem Jahr 2026. Quartalstermine und Käufe der Führung sind **nur mit nachgestellten Antworten** der US-Börsenaufsicht (SEC) geprüft.

## Wo könnte der Kurs stehen? (`StockOutlook`)

- **Rechnung:** Schwankung je Kalendertag in den letzten 60 Tagen, hochgerechnet mit der Wurzel der Zeit. Daraus entstehen ein enger Bereich (50 %) und ein weiter (80 %).
- **Keine Richtung.** Im gemessenen Jahr stiegen nur etwa 41 % der Kurse binnen 30 Tagen, das lässt sich nicht auf andere Jahre übertragen. Die Seite nennt deshalb weder eine Mitte noch eine Chance auf „höher“.
- **Keine Spanne** bei weniger als 38 Kursen in 60 Tagen, einer Lücke von mehr als sechs Tagen oder einem letzten Kurs, der älter als sieben Tage ist.
- **Splits** werden vorher herausgerechnet (`StockCloses`), auch wenn der Kurs am selben Tag kräftig lief. Einen Sprung auf mehr als das Fünffache, den kein Split erklärt, überspringt die Rechnung samt allem davor.

### Trefferquote

Gemessen am 28.12.2026: Für jeden früheren Tag wurde gerechnet, was die App damals gesagt hätte.

| Zeitraum | im weiten Bereich (Ziel 80 %) | im engen (Ziel 50 %) | getrennte Zeiträume | gezeigt |
|---|---|---|---|---|
| 7 Tage | 81 % | 53 % | 38 | ja |
| 14 Tage | 82 % | 55 % | 19 | ja |
| 30 Tage | 80 % | 53 % | 8 | ja |
| 60 Tage | 78 % | 53 % | 4 | ja |
| 90 Tage | 86 % | 55 % | 2 | nein |

Es gilt dieselbe Regel wie bei den Aktienmärkten ([21](21-kursprognose.md)): 72 bis 88 % im weiten Bereich und mindestens vier Zeiträume, die sich nicht überschneiden. Zwei Monate bestehen nur knapp.

Grenzen: Alle Aktien stammen aus demselben Jahr und bewegen sich gemeinsam, eine Krise ist nicht dabei. Die Spannen können dann zu eng sein. Für längere Zeiträume fehlen freie Kursreihen.

Neu messen, nach jeder Änderung an der Rechnung und sonst jährlich (danach `Records`, `StudyStocks`, `MeasuredOn` und diese Tabelle anpassen):

```bash
psql … -Atc "select \"Json\" from \"EquityDocuments\" where \"Key\" like 'okx:%'" > kurse.jsonl
dotnet run -c Release --project tools/ChartStudy -- aktien kurse.jsonl
```

## Was bewegt diese Aktie? (`StockForces`)

Zeigt bei US-Aktien, welcher Teil der täglichen Bewegungen vom Gesamtmarkt, von Technologie-Aktien und von der Firma selbst kam, das Beta und die auffälligsten eigenen Tage. Beschreibt die Vergangenheit, sagt keine Richtung voraus und ändert die Kursspanne nicht. Rechenweg und Messung an 67 Aktien in [38](38-faktoren.md).

## Nächste Quartalszahlen (`CompanyFilings.DatesOf`)

- **Frühere Termine:** Ad-hoc-Meldungen (8-K) mit Punkt 2.02. Zu jedem Quartals- und Jahresbericht zählt die letzte in den 45 Tagen davor, weil manche Firmen unter demselben Punkt auch Zwischenstände melden.
- **Schätzung:** derselbe Termin des Vorjahres plus 52 Wochen, vom Wochenende auf den nächsten Werktag verschoben. Dieselbe Regel wird an den letzten bis zu acht Terminen geprüft; die Seite nennt den größten Fehler.
- **Kein Termin** bei weniger als zwei prüfbaren Terminen oder einem Fehler von mehr als 14 Tagen. Ausländische Firmen kennzeichnen ihre Zahlen meist nicht, dann steht das da.
- **Kursbewegung:** vom Schluss des Handelstags davor bis zum Schluss des Handelstags danach, weil nicht sicher feststeht, ob die Zahlen vor oder nach der Börse kamen. Daneben steht die übliche Bewegung über dieselbe Zahl an Tagen.
- Fällt der geschätzte Termin in die Kursspanne, weist die Seite darauf hin. Die Spanne selbst wird nicht breiter, weil sich das mit den vorhandenen Kursen nicht messen lässt.

## Kauft die Führung selbst? (`CompanyFilings.InsiderOf`)

- **Quelle:** Pflichtmeldung „Form 4“ der letzten 180 Tage, höchstens die 60 neuesten. Wie viele ungelesen blieben, steht da.
- **Gezählt** werden Käufe und Verkäufe am Markt, keine Zuteilungen und Optionen. Lange vorher geplante Käufe (Regel 10b5-1) zählen nicht. Fehlt ein Preis, fehlt der Betrag in der Summe, und die Seite sagt das.
- **Verkäufe** stehen nur dabei, weil sie oft private Gründe haben.
- **Aussagekraft:** Laut [Cohen, Malloy, Pomorski](https://www.nber.org/papers/w16454) hatten nur ungewöhnliche Geschäfte Aussagekraft, regelmäßige keine. Die App unterscheidet das nicht, hat die Wirkung nicht selbst gemessen und rechnet sie nirgends ein.
- **Namen** speichert die App nicht, nur Funktion und SEC-Nummer zum Zählen.

## Abruf und Speicherung

- `data.sec.gov/submissions/CIK##########.json` und `www.sec.gov/Archives/edgar/data/…`, nur für geöffnete Aktien und nur mit hinterlegter E-Mail-Adresse ([24](24-aktien-check.md)). Rhythmus zwölf Stunden, eine gelesene Meldung wird nie erneut geholt.
- Tabelle `EquityDocuments`, Schlüssel `sec-events:{cik}`.
- `GET /api/equities/{id}` liefert `forecast`, `influence`, `eventsState`, `results` und `insider`.

## Offen

- Einmal mit echten Meldungen der SEC prüfen.
- Kursspanne neu messen, sobald mehr als ein Jahr Kurse vorliegt.
