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
| Arbeitet mein Geld gut verteilt? | | mehr als 10 % in einer Aktie oder einem Coin, viel Geld über der Reserve, Aufteilung zehn Punkte neben der Stufe | Guthaben unbekannt, keine Stufe |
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

## 4. Wie lege ich an?

**Stufe** (`RiskProfile`). Fünf Fragen: Wann wird das Geld gebraucht, was täte jemand nach einem Verlust, welcher Rückschlag ist auszuhalten, wie viel Erfahrung gibt es, wie sicher ist das Einkommen. Die vorsichtigste Antwort zählt, und die App sagt, welche es war. Eine selbst gewählte Stufe geht vor; neue Antworten heben sie auf.

**Geschichte** (`Mixes`). Je Stufe misst die App ab August 2000 Anstieg, größten Rückschlag, Verluste nach 1, 3, 5 und 10 Jahren und den Vergleich „einmal oder zwölf Raten“. Die Werte stimmen mit der getrennt gerechneten Studie in [30](30-finanzberater-konzept.md) überein.

**Verhalten** (`Conduct`). Schwach ist ein Monat, wenn der Weltkorb mehr als 10 % unter dem Hoch der letzten zwölf Monate steht. Hat jemand in mindestens zwei solchen Monaten mehr Wertpapiere verkauft als gekauft und trotzdem „abwarten“ gewählt, weist die Seite darauf hin. Gehebelte Geschäfte nennt sie ebenso. Die Stufe ändert das nicht von selbst.

**Aufteilung** (`Allocation`).

- Was über der gewünschten Reserve liegt, geht erst in Kredite ab 5 % Zinsen, dann bleibt es für Ziele der nächsten drei Jahre liegen, der Rest lässt sich anlegen.
- Der monatliche Betrag kommt aus den Schritten in [28](28-finanzplan.md) und geht dorthin, wo über die nächsten zwölf Monate am meisten fehlt, gerundet auf 5 €; Teile unter 25 € gehen in die größte Lücke.
- Unter 5.000 € samt einem Jahr Sparen genügen Aktien und Tagesgeld.
- Umgeschichtet wird nur über neue Beträge. Ab zehn Punkten Abweichung meldet es der Fahrplan.
- Krypto schlägt die App nie neu vor. Wer es hat, behält höchstens 5 % als Ziel; selbst wählen lassen sich bis 10 %, sie gehen von den Aktien ab.
- Genannt werden nur Anlageklassen, nie Produkte.

**Ziele.** Unter drei Jahren bis zum Termin gehört das Geld aufs Tagesgeld, bis sieben Jahre höchstens in „Vorsichtig“, danach gilt die eigene Stufe.

**Märkte** (`MarketNotes`, `MarketOutlooks`). Der Abstand zum Schnitt aus 200 Wochen wird mit seiner eigenen Geschichte verglichen: niedrigstes Viertel „günstiger als üblich“, höchstes „weit gelaufen“. Die Spanne für ein Jahr kommt aus der Kursprognose und nur, wenn der 80-%-Bereich früher in 72 bis 88 % der Fälle hielt; bei Bitcoin zuerst mit Zyklus, sonst ohne. Bei Gold fehlt sie deshalb. Beides ändert weder Stufe noch Betrag, weil Warten gemessen nicht half.

## 5. Bleibe ich dran?

**Prüftermine** (`Reviews`). Jeden Monat Sparen und Reserve, jedes Vierteljahr Ziele, teurer gewordene Verträge und Aufteilung, jedes Jahr Einkommen gegen Preise, Lebenslage und Stufe. Was sich nachsehen lässt, prüft die App selbst und zeigt das Ergebnis. Was nur der Nutzer weiß, steht als Frage da. Ist etwas unbekannt, fehlt der Punkt; er gilt nie als bestanden.

- Ein Abschnitt beginnt am Monatsersten. Das Jahr abzuhaken gilt auch für Vierteljahr und Monat, zurücknehmen lässt sich jeder Abschnitt einzeln.
- „Noch nicht angesehen“ ist kein Versäumnis. Erinnert wird nur, wer schon einmal einen Monat abgehakt hat, und nur als letzter der höchstens drei Hinweise.

**Fortschritt** (`WorthChange`). Reinvermögen heute gegen den gespeicherten Tagesstand von vor drei Monaten und einem Jahr, höchstens 21 Tage daneben. Davon getrennt steht, was in den vollen Monaten dazwischen selbst übrig blieb; der Rest sind Kurse und alles Übrige. Klassen, die damals fehlten, nennt die Seite als „noch nicht erfasst“, weil ihr Wert kein echter Zuwachs ist. Solange Kurse oder Kontostände laden oder fehlen, gibt es keinen Vergleich. Wird in einer schon vorhandenen Klasse ein weiteres Konto verbunden, erkennt die App das nicht.

**Neue Hinweise** (`Hints`). `IncomeLow`: Im letzten vollen Monat kam weniger als 70 % des Üblichen herein (mindestens drei Monate davor). `Slipping`: zwei Monate hintereinander „verfehlt“ oder „deutlich darunter“. `ReviewDue`: der eigene Termin steht an. Sie rechnen mit Daten, die ohnehin geladen sind.

## 6. Was bringt mich am schnellsten weiter?

**Wege im Vergleich** (`pages/finance/paths`, unter „Wie baue ich Vermögen auf?“). Fünf Wege mit demselben Anfang: wie bisher, weniger ausgeben, mehr verdienen, anders anlegen, alles zusammen, über 5 bis 30 Jahre. Oben steht in einem Satz, was am meisten bringt.

- Anfang sind Geld und Angelegtes heute samt Reserve, im Monat kommt das freie Geld dazu. Beides wächst wie die eigene Stufe seit 2000; ohne Stufe rechnet die Seite mit „Vorsichtig“ und sagt es.
- „Weniger ausgeben“ ist mit dem vorbelegt, was „Da geht noch was“ gefunden hat. Vom höheren Einkommen zählt die Hälfte (gesetzt).
- Spannen und Rundung wie bei „Was kann daraus werden?“ (`growth-view.ts`). Der Preisanstieg steht sichtbar darunter, Steuern sind nicht abgezogen.

**Ausgaben auf lange Sicht** (`costOver`). „Da geht noch was“ nennt die Summe über 10, 20 oder 30 Jahre und was sie in der eigenen Stufe üblicherweise geworden wäre. „Kann ich mir das leisten?“ zeigt denselben Vergleich ab 500 € einmalig oder 10 € dauerhaft im Monat. Ohne eigene Stufe entfällt er. Beides urteilt nicht.

Alles rechnet der Browser aus Zahlen, die schon da sind: kein weiterer Abruf, nichts wird gespeichert.

## 7. Sparsam bei gleichem Ergebnis

- **Laden:** Fahrplan, Hinweise, freies Geld und Vorschläge teilen sich Zahlungen und Vermögen, wenn sie gleichzeitig gefragt werden (`PageLoads`). Regeln und Messwerte in [07](07-betrieb.md).
- **KI:** Der ganze Finanzberater kommt ohne KI aus. Nur wer der eigenen Frage an eine KI samt Vermögen zugestimmt hat, schickt auch Stufe und Aufteilung mit: höchstens sieben kurze Zeilen, nur Prozente und der gerundete Betrag im Monat. So passt die Antwort zur eigenen Aufteilung, ohne dass jemand sie abtippt. Fahrplan, Versicherungen, Antworten zum Risiko und Verhalten bleiben auf dem Rechner.

## 10. Speicherung und Schnittstelle

- Dokument `advice` in `FinanceDocuments`, verschlüsselt: Lebenslage, Angaben zu Versicherungen, Antworten zum Risiko, eigene Stufe, eigener Anteil an Krypto, Tage der letzten Prüfung.
- `GET /api/finance/advice`: Fahrplan, Bilanz, Absicherung, Anlegen und Prüftermine in einer Antwort; 204 ohne Bankumsätze.
- `PUT /api/finance/advice/life` (`life`, ohne: gelöscht), `PUT /api/finance/advice/covers` (`kind`, `has`; ohne `has` gilt wieder, was die Umsätze sagen), `PUT …/risk` (`answers`), `PUT …/level` (`level`), `PUT …/crypto` (`share`, 0 bis 0,1), `PUT …/reviews` (`span`, `done`). Ohne Wert wird die Angabe gelöscht.
- Die gemessene Geschichte hält `AdviceCache`, bis sich eine der Reihen ändert oder ein Monat beginnt. Prognosen werden nur gelesen, nie angestoßen.

## 11. Geprüft und offen

- Fahrplan und Bilanz mit einer Kopie echter Buchungen und Bankumsätze gerechnet, dort ohne Kontostände; Versicherungen, Reserve und Schuldenplan nur mit erfundenen Daten.
- Stufen, Geschichte und Marktlage mit echten Kursen gerechnet; Beträge und Verhalten nur mit erfundenen Daten, weil in der Kopie kein Guthaben bekannt ist.
- Die Zuordnung der Antworten, die Anteile und alle Grenzen sind gesetzt.
- Wie gut die Texterkennung echte Versicherungsbeiträge findet, ist nicht bekannt.
