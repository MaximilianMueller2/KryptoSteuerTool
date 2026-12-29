# 28 – Finanzplan

Bereich „Finanzplan“ (`/finanzplan`). Konzept und Etappen: `docs/27-finanzplan-konzept.md`. Reine Anzeige: Nichts davon geht in Steuer, Haltefristen, Report oder KI ein.

## 1. Grundlage: die Bankkonten

Beraten kann die App nur, wenn sie die Bankkonten kennt. Gehalt, Miete, Abos und Lastschriften stehen nur dort.

| Stand | Was die Seite zeigt |
|---|---|
| kein Bankkonto | „Verbinde zuerst dein Bankkonto“ mit dem Weg zur Bankensuche (`/konten?art=bank`), darunter Kartenzahlungen aus dem Export von Trade Republic, als unvollständig gekennzeichnet |
| angelegt, nicht verbunden | derselbe Schritt, führt direkt zum Konto |
| verbunden, noch keine Umsätze | Hinweis, dass sie gleich kommen |
| verbunden | nur eine Zeile: welche Konten zählen und ob noch eins fehlt |
| Abruf gestört | Warnung mit dem Weg zur Verbindung |

Einkommen, freies Geld, Prognose und Vorschläge (Etappen 3 bis 6) erscheinen nur mit Bankumsätzen. Ohne sie bleibt die Fläche weg, statt eine falsche Zahl zu nennen.

## 2. Wohin geht mein Geld?

`Payments.From` macht aus Kartenzahlungen und Bankumsätzen einheitliche Zahlungen, bei jedem Aufruf frisch aus den Rohdaten. Was nur zwischen eigenen Konten wandert, erkennt dieselbe Regel wie im Geldfluss (`CashFlow.OwnMoves`).

`Categorizer` prüft der Reihe nach, der erste Treffer gilt:

1. eigene Zuordnung dieser Zahlung
2. eigene Regel für den Händler
3. eigene Überweisung
4. Branchencode der Karte (MCC, ISO 18245)
5. bekannter Name, bei Bankumsätzen auch Wörter im Verwendungszweck
6. „Nicht zugeordnet“

Besonderheiten:

- **Händler** (`Merchants`): Zahlungsdienst, Filialnummer, Rechtsform und Schreibweise fallen weg, damit eine Regel für alle Filialen gilt. Steht ein Ort im Namen, bleiben es verschiedene Händler.
- **Erstattung:** Ein Eingang auf der Karte zählt immer als Erstattung. Auf dem Bankkonto nur, wenn an denselben Händler auch bezahlt wurde, sonst ist er eine Einnahme.
- **Umgebucht oder angelegt:** Einzahlungen bei Brokern und Börsen sind keine Ausgabe.
- **Fremde Währung** zählt nicht mit; die Zahl der Umsätze steht dabei.

**Üblich** ist die Mitte (Median) der bis zu zwölf vollen Monate davor, mindestens drei. Der erste und der laufende Monat gelten nie als voll. Monate mit und ohne Bank werden nie miteinander verglichen. Abweichungen unter 20 % oder 15 € heißen „wie üblich“. Diese Grenzen sind gesetzt, nicht gemessen.

## 3. Was läuft regelmäßig?

`Recurring.Find` erkennt Abos, Verträge, feste Kosten und regelmäßige Einnahmen allein an Abstand und Betrag, je Händler:

| Rhythmus | Abstand | Spielraum | mindestens |
|---|---|---|---|
| wöchentlich | 7 Tage | 2 Tage | 6-mal |
| monatlich | 30 Tage | 5 Tage | 3-mal |
| alle drei Monate | 91 Tage | 8 Tage | 3-mal |
| halbjährlich | 182 Tage | 10 Tage | 3-mal |
| jährlich | 365 Tage | 12 Tage | 2-mal derselbe Betrag |

- **Fester Betrag:** gleich bis auf 1 %. Springt er einmal um höchstens die Hälfte und bleibt dann, ist es eine Preisänderung desselben Vertrags.
- **Schwankender Betrag** (Strom, Handy): mindestens fünfmal, höchstens 35 % von der Mitte entfernt und nur drei Tage Spielraum. Sonst sähe jeder monatliche Einkauf aus wie ein Vertrag.
- **Mehrere Verträge** beim selben Anbieter trennt der Betrag.
- **Beendet** ist, was länger als der doppelte Spielraum ausblieb, aber nur, soweit die Daten reichen.
- **Preiserhöhung:** Hinweis für 120 Tage, bis man ihn wegklickt. **Vielleicht doppelt bezahlt:** derselbe Betrag ab 20 € beim selben Händler binnen zwei Tagen, in den letzten 120 Tagen. Kommt das dort öfter vor oder kam das Geld zurück, schweigt die App.
- Alles lässt sich dauerhaft ausblenden und wieder zeigen. Hinweise bleiben auch am zugeklappten Teil sichtbar.

Alle Grenzen sind gesetzt, nicht gemessen.

## 4. Speicherung und Schnittstelle

- Tabelle `FinanceDocuments`: je Art ein verschlüsseltes Dokument (`IFinanceStore`). Bisher `category-rules` und `decisions` (Ausgeblendetes). Zahlungen werden dort nie abgelegt.
- `GET /api/finance/spending`: Monate, Zahlungen mit Kategorie und Grundlage, bekannt bis; 204 ohne Zahlungen.
- `PUT /api/finance/categories`: `paymentId`, `category`, `all`. Ohne Kategorie gilt wieder, was die App erkennt.
- `PUT /api/finance/dismissed`: `id` (`regular:`, `raised:`, `double:`) und `dismissed`.

## 5. Geprüft und offen

- Mit echten Kartenzahlungen geprüft: Jede mit Händlernamen bekam über den Branchencode eine Kategorie; offen blieben nur Gutschriften ohne Namen.
- Regelmäßiges: In den echten Kartenzahlungen fand die App das eine laufende Abo und nichts Falsches. Lastschriften, Gehalt und schwankende Beträge nur mit erfundenen Daten.
- Bankumsätze nur mit erfundenen Daten geprüft. Wie gut die Namen dort treffen, zeigt erst ein echtes Konto.
- Der Branchencode beschreibt den Händler, nicht den Einkauf.
