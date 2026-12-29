# 31 – Finanzberater

Der Finanzberater ist der rote Faden des Finanzplans (`/finanzplan`). Konzept, Messungen und Etappen: [30](30-finanzberater-konzept.md). Alles ist Anzeige: Nichts geht in Steuer oder Report ein, die App bewegt kein Geld, und jede Angabe ist freiwillig. Grundlage sind Umsätze eines verbundenen Bankkontos; ohne sie führt die Seite zuerst dorthin.

## 1. Dein Fahrplan

Im Überblick steht der eine nächste Schritt, dahinter zum Aufklappen alle Fragen mit ihrem Stand: in Ordnung, noch offen, ansehen, zuerst angehen (`Checkup`).

| Frage | Zuerst angehen | Ansehen | Noch offen |
|---|---|---|---|
| Wo stehe ich? | | Schulden größer als Besitz | nichts bekannt |
| Wie viel bleibt übrig? | nichts übrig | unter 90 % der vereinbarten Sparrate, unter 10 % vom Einkommen, über 60 % feste Kosten | weniger als drei volle Monate |
| Bin ich gut abgesichert? | unverzichtbare Versicherung fehlt laut Angabe, Reserve unter einem Monat, Kredit ab 5 % Zinsen | Reserve unter dem Ziel, Einkommen nicht abgesichert | Versicherungen nicht angegeben |
| Wo möchte ich hin? | | Ziel bis zum Termin nicht zu schaffen | kein Ziel |
| Arbeitet mein Geld gut verteilt? | | mehr als 10 % in einer Aktie oder einem Coin, viel Geld über der Reserve | Guthaben unbekannt |
| Läuft das Sparen von selbst? | | kein regelmäßiges Sparen, später als eine Woche nach dem Gehalt | |
| Komme ich schneller voran? | | Einkommen stieg, mehr als die Hälfte davon ging in Ausgaben; Einkommen wächst langsamer als die Preise | weniger als zwölf Monate |

- Je Frage gilt der wichtigste Grund. Dringendes steht vorn, dann Auffälliges, dann Offenes; bei Gleichstand erst Überschuss und Schutz, dann Ziele, dann Anlegen.
- Die Grenzen sind Faustregeln und gesetzt, nicht gemessen. Sie stehen auch in der App.
- Was die App nicht weiß, heißt „noch offen“ und nie „schlecht“.

## 2. Was gehört mir wirklich?

Die Vermögensbilanz (`Balance`) stellt Besitz und Schulden im selben Maßstab gegenüber: sofort verfügbar, angelegt, gebunden, geschuldet. Fonds auf einen Coin zählen als Krypto, hinterlegtes Gold als Gold, Geldmarktfonds als Geld. Der Klumpen ist die größte einzelne Aktie oder der größte Coin über alle Konten; breite Fonds, Stablecoins und offene Futures zählen dort nicht. Positionen ohne Kurs stehen namentlich darunter.

## 3. Bin ich gut abgesichert?

**Versicherungen** (`Protection`). Aus vier Angaben (wovon man lebt, ob andere davon leben, eigene Immobilie, eigenes Fahrzeug) folgt, was unverzichtbar, sehr wichtig oder nur sinnvoll ist. Beiträge erkennt die App am Text der Umsätze eines Jahres. Findet sie keinen, heißt das „unbekannt“, nie „fehlt“: Vieles läuft über Familie, Arbeitgeber oder ein anderes Konto. Die eigene Angabe geht vor. Kleine Zusatzversicherungen (Handy, Brille, Garantie) nennt sie als vielleicht verzichtbar. Anbieter und Tarife nennt sie nicht.

**Schulden.** Ein eigener Betrag geht zuerst in den teuersten Kredit, danach in den nächsten; gezeigt werden gesparte Zinsen und Zeit. Gerechnet wird im Browser (`payoff`), gespeichert nichts. Vorschlag ist die Hälfte des freien Geldes. Deckt eine Rate nicht einmal die Zinsen, verweist die Seite auf kostenlose Schuldnerberatung.

## 10. Speicherung und Schnittstelle

- Dokument `advice` in `FinanceDocuments`, verschlüsselt: Lebenslage und Angaben zu Versicherungen.
- `GET /api/finance/advice`: Fahrplan, Bilanz, Absicherung in einer Antwort; 204 ohne Bankumsätze.
- `PUT /api/finance/advice/life` (`life`, ohne: gelöscht), `PUT /api/finance/advice/covers` (`kind`, `has`; ohne `has` gilt wieder, was die Umsätze sagen).

## 11. Geprüft und offen

- Fahrplan und Bilanz mit einer Kopie echter Buchungen und Bankumsätze gerechnet, dort ohne Kontostände; Versicherungen, Reserve und Schuldenplan nur mit erfundenen Daten.
- Wie gut die Texterkennung echte Versicherungsbeiträge findet, ist nicht bekannt.
