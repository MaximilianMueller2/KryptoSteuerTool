# 24 Aktien-Check

Seite „Aktien-Check“ (`/markt/aktien/check`, je Aktie `/markt/aktien/check/{id}`): fünf Fragen an ein Unternehmen, jede mit einer Skala, einem Wort und dem wichtigsten Beleg. Reine Anzeige, geht nie in die Steuer ein. An eine KI geht nur auf Knopfdruck etwas, und dann nur Prozente und Einstufungen ([13](13-ki-analyse.md), „Einzelne Aktien“). Keine Anlageempfehlung. Kursspanne, Quartalszahlen und Käufe der Führung auf derselben Seite: [25](25-einzelaktien.md).

**Stand der Prüfung (28.12.2026):** Suche, Kurse und Schwankung sind mit echten Fondsdateien und echten OKX-Kursen geprüft. Die Zahlen der US-Börsenaufsicht (SEC) sind **nur mit nachgestellten Antworten** geprüft, weil sie seit Dezember 2026 jede Anfrage ohne Kontaktangabe ablehnt.

## Woher die Daten kommen

| Angabe | Quelle | Rhythmus | Einstellung |
|---|---|---|---|
| Name, Kürzel, Land, Branche, Anteil am Weltindex, Tageskurs | Fondsdateien von iShares, dieselben wie in [11](11-markt.md) | 6 Stunden | `Market:IsharesUrl` |
| Umsatz, Gewinn, Geldfluss, Bilanz, Aktienzahl | SEC, `data.sec.gov/api/xbrl/companyfacts` | 24 Stunden, nur für geöffnete Aktien | `Market:SecDataUrl` |
| Welche Firma welche SEC-Nummer hat | SEC, `www.sec.gov/files/company_tickers.json` | 7 Tage | `Market:SecFilesUrl` |
| Tageskurse für die Schwankung | Terminkontrakte bei OKX, sonst eigene Aufzeichnung | 12 Stunden | `Market:OkxUrl` |

### Kontaktangabe für die SEC

Die SEC verlangt von jedem Programm eine E-Mail-Adresse in der Programmkennung (`User-Agent`). Die App erfindet keine und nimmt auch keine aus den eigenen Daten, sondern fragt auf der Seite danach.

- Ohne Adresse fragt die App bei der SEC **nichts** ab. Es bleiben Kurs, Branche und Schwankung.
- Die Adresse wird mit einer Probeanfrage geprüft und verschlüsselt gespeichert (`ISecretProtector`, Schlüssel `sec-contact`). Die Schnittstelle gibt sie nie wieder heraus.
- Sie geht nur an die beiden Adressen der SEC. Ein Test prüft das für alle Anfragen.
- Höchstens fünf Anfragen je Sekunde, erlaubt sind zehn.

## Die fünf Fragen (`CompanyChecks`)

Jeder Messwert wird zwischen festen Stützstellen in 0 bis 100 Punkte umgerechnet, die Skala zeigt den Durchschnitt.

| Frage | Zählt | Steht nur dabei |
|---|---|---|
| Wächst es? | Umsatz und Gewinn je Jahr über drei bis fünf Jahre | Umsatz zuletzt zum Vorjahr |
| Verdient es gut? | Operating Margin (sonst Net Margin), Gross Profitability, Free Cash Flow Margin; bei Banken Return on Equity | Schnitt der Marge über fünf Jahre, Return on Equity |
| Ist es teuer? | P/E Ratio, Free Cash Flow Yield, EV/EBIT | P/S und P/B Ratio |
| Ist es solide? | Schulden in Jahren des Geldzuflusses, Zinsdeckung, Current Ratio | Eigenkapitalquote |
| Wie stark schwankt es? | Schwankung im Jahr | größter Rückgang |

- **Die Stützstellen sind gesetzt, nicht zurückgerechnet.** Sie ordnen ein und sagen keine Kurse voraus. Einen Gesamtwert gibt es mit Absicht nicht.
- Die Grenzen gelten für alle Branchen gleich. Ein Händler hat immer eine kleinere Marge als ein Softwarehaus.
- **Was fehlt, steht mit Grund da** und wird nie als 0 gerechnet: Verlust (kein P/E), Bank oder Versicherer (Schulden gehören zum Geschäft), Aktienzahl passt nicht zum Kurs, kein Wechselkurs, zu wenige Kurse, keine Meldung bei der SEC.

### Wie viel Wachstum steckt schon im Kurs?

Rückwärts gerechnet: Wie stark müsste der freie Geldzufluss zehn Jahre lang wachsen, damit sein heutiger Wert dem Börsenwert entspricht? Annahmen: 8 % gewünschte Rendite, danach 2,5 % Wachstum. Daneben steht das Umsatzwachstum der letzten Jahre. Nicht bei Banken, Versicherern, Immobilien und ohne freien Geldzufluss. Wer gerade viel investiert, wirkt hier zu teuer.

### Warnungen

- Gewinn kommt nicht als Geld an: In drei Jahren floss weniger als 80 % des gemeldeten Gewinns herein.
- Immer mehr Aktien: über 3 % im Jahr über drei Jahre, Aktiensplits ausgenommen.
- Negatives Eigenkapital.

## Zahlen lesen (`SecFacts`)

- US-Regeln (`us-gaap`) und IFRS (`ifrs-full`). Je Kennzahl gibt es eine Liste gebräuchlicher Namen, weil Unternehmen sie wechseln. Es gilt die Währung mit den meisten Angaben.
- Geschäftsjahre kommen nur aus Jahresberichten (10-K, 20-F, 40-F). Bei mehreren Meldungen zum selben Zeitraum gilt die letzte, sie enthält Berichtigungen und Aktiensplits.
- „Zuletzt“ sind zwölf Monate: letztes Jahr plus neue Quartale minus dieselben Quartale des Vorjahres. Fehlt ein Teil, bleibt der Wert leer.
- **Aktienzahl:** vom Deckblatt des letzten Berichts. Ist sie älter als die Zahlen, was bei mehreren Aktiengattungen vorkommt, gilt die verwässerte aus dem Bericht. Weichen beide um mehr als die Hälfte ab, gibt es keine Bewertung.
- **Aktiensplit nach dem Bericht:** Ein Tagessprung auf ein Halb, ein Drittel, ein Zehntel und ähnliche glatte Teile gilt als Split, ab 5:1 mit etwas mehr Spielraum, weil der Kurs am selben Tag auch laufen kann. Er zählt nicht als Kurssturz, und bis zum nächsten Bericht entfällt die Bewertung.

## Kurse für die Schwankung

- OKX kennzeichnet Kontrakte auf Aktien selbst (`instCategory` 3). Genommen wird nur ein Kürzel einer US-Börse, dessen Kurs höchstens 6 % von der Fondsdatei abweicht. So wird nie geraten, was ein Kürzel meint. Die meisten Reihen beginnen 2026.
- Für alle übrigen Aktien hält die App ab jetzt jeden Tag die Kurse der Weltindex-Datei fest. Nach rund drei Monaten reicht das für eine Skala.

## Kerzenchart

Eingeklappt unter den Kursen, geladen erst beim Aufklappen. Regeln, Handelszeiten und Rückrechnung stehen in [14-chartanalyse.md](14-chartanalyse.md). Ohne geprüften Kontrakt nennt die Seite den Grund.

## Speicherung

Tabelle `EquityDocuments` (`Key`, `AtUtc`, `Json`): Firmenliste, ausgewertete Zahlen je Unternehmen (nicht die Rohdatei mit mehreren Megabyte), Kerzen je Kürzel und eine Zeile je Tag mit allen Schlusskursen. Alles lässt sich löschen und lädt neu, bis auf die aufgezeichneten Tageskurse.

## Schnittstelle

- `GET /api/equities?q=` Suche, ohne Suchwort die 24 größten
- `GET /api/equities/{id}` der Check; `refreshing` heißt, dass im Hintergrund noch etwas lädt. Länger als drei Sekunden wartet keine Anfrage auf eine fremde Quelle; auch die Firmenliste wird im Hintergrund erneuert.
- `PUT /api/equities/contact`, `DELETE /api/equities/contact`

## Offen

- Einmal mit echten SEC-Zahlen prüfen und die Listen der Kennzahlen danach ergänzen.
- Vergleich mit Wettbewerbern.
- Firmen ohne Meldung bei der SEC, darunter die meisten deutschen: Es gibt keine freie, erlaubte Quelle.
