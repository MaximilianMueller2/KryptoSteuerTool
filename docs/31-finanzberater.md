# 31 – Finanzberater

Der Finanzberater (im Programm „Deine Finanzen im Check“, bis #190 „Dein Fahrplan“) ist der rote Faden des Finanzplans (`/finanzplan`). Konzept, Messungen und Etappen: [30](30-finanzberater-konzept.md). **Seit #142 sagt er nichts mehr darüber, wie jemand sein Geld anlegen, sich versichern oder Steuern sparen soll** ([32](32-konformitaet.md)); er kümmert sich um Einnahmen, Ausgaben, Sparen, Reserve, Schulden und Ziele. Alles ist Anzeige: Nichts geht in Steuer oder Report ein, die App bewegt kein Geld, und jede Angabe ist freiwillig. Grundlage sind Umsätze eines verbundenen Bankkontos; ohne sie führt die Seite zuerst dorthin.

## 1. Deine Finanzen im Check

Unter „Dein Stand“ steht der eine nächste Schritt, darunter die übrigen Fragen mit ihrem Stand als Wort: in Ordnung, noch offen, ausbaufähig, zuerst angehen (`Checkup`).

| Frage | Zuerst angehen | Ausbaufähig | Noch offen |
|---|---|---|---|
| Wo stehe ich? | | Schulden größer als Besitz | nichts bekannt |
| Wie viel bleibt übrig? | nichts übrig | unter 90 % des Sparziels; regelmäßig mehr zurückgelegt, als übrig bleibt, der Rest kommt aus früherem Guthaben (`FromSavings`, nur bei selbst ermitteltem Ziel); bis zur vollen Reserve dauert es so noch über zwei Jahre; über 60 % feste Kosten, solange die Reserve fehlt | weniger als drei volle Monate |
| Reicht meine Reserve? / Was kosten meine Schulden? | Reserve unter einem Monat, Kredit ab 5 % Zinsen | Reserve unter dem Ziel | Guthaben unbekannt |
| Wo möchte ich hin? | | Ziel bis zum Termin nicht zu schaffen | kein Ziel |
| Läuft das Sparen von selbst? | | kein regelmäßiges Sparen, später als eine Woche nach dem Gehalt | |
| Wie entwickelt sich mein Einkommen? | | Einkommen stieg, mehr als die Hälfte davon ging in Ausgaben; Einkommen wächst langsamer als die Preise | weniger als zwölf Monate |

- Je Frage gilt der wichtigste Grund. Dringendes steht vorn, dann Auffälliges, dann Offenes; bei Gleichstand erst Überschuss und Reserve, dann Ziele und Gewohnheit.
- Die Grenzen sind Faustregeln und gesetzt, nicht gemessen. Sie stehen auch in der App.
- Was die App nicht weiß, heißt „noch offen“ und nie „schlecht“.

## 2. Was gehört mir wirklich?

`Balance` rechnet Besitz minus Schulden für den Fahrplan und die Prüftermine. Ein eigenes Schaubild gibt es im Finanzplan seit #177 nicht mehr: Dasselbe steht ausführlicher unter „Vermögen“, und die Frage „Wo stehe ich?“ führt dorthin.

## 3. Versicherungen und Schulden

**Versicherungen** (`Protection`, „Bin ich abgesichert?“ unter „Dein Stand“). Eine Liste zum Abhaken: je Versicherung ein Satz, was sie zahlt, und ob die App in den Umsätzen eines Jahres einen Beitrag gefunden hat. Findet sie keinen, heißt das „unbekannt“, nie „fehlt“: Vieles läuft über Familie, Arbeitgeber oder ein anderes Konto. Die eigene Angabe geht vor. Die App bewertet nicht, was jemand braucht, und fragt deshalb auch nicht mehr nach der Lebenslage: Das wäre eine Beratung zu Versicherungen (§ 34d GewO). Nur gesetzlich Vorgeschriebenes heißt so.

**Schulden** (`pages/finance/debts`, unter „Sparen und Ziele“). Ein eigener Betrag geht zuerst in den teuersten Kredit, danach in den nächsten; gezeigt werden gesparte Zinsen und Zeit. Gerechnet wird im Browser (`payoff`), gespeichert nichts. Vorschlag ist die Hälfte des freien Geldes. Deckt eine Rate nicht einmal die Zinsen, verweist die Seite auf kostenlose Schuldnerberatung.

## 4. Geldanlage gehört nicht dazu

Bis #141 gab es hier fünf Fragen zum Risiko, eine Stufe und daraus eine Aufteilung mit Beträgen. Das verknüpfte Quoten von Anlageklassen mit den persönlichen Zahlen eines Menschen und ist entfernt: `RiskProfile`, `Allocation`, `Conduct`, `MarketNotes`, die Wege im Vergleich und die Rechnung „Was wäre daraus angelegt geworden?“. Gespeicherte Antworten zu Risiko, Lebenslage und Krypto-Anteil liest die App nicht mehr; beim nächsten Speichern fallen sie weg.

Die gemessene Geschichte von fünf Beispielen steht für alle gleich unter „Markt“, „Geldanlage verstehen“ ([33](33-geldanlage-verstehen.md)). Von hier führt kein Weg mit eigenen Zahlen dorthin.

## 5. Bleibe ich dran?

Steht unter „Rückblick“ als „Komme ich voran?“.

**Prüftermine** (`Reviews`). Zugeklappt, damit die Seite ruhig bleibt; nur ein Hinweis, der dorthin führt, klappt den fälligen auf. Jeden Monat Sparen und Reserve, jedes Vierteljahr Ziele und teurer gewordene Verträge, jedes Jahr Einkommen gegen Preise und Versicherungen. Was sich nachsehen lässt, prüft die App selbst und zeigt das Ergebnis. Was nur der Nutzer weiß, steht als Frage da. Ist etwas unbekannt, fehlt der Punkt; er gilt nie als bestanden.

- Ein Abschnitt beginnt am Monatsersten. Das Jahr abzuhaken gilt auch für Vierteljahr und Monat, zurücknehmen lässt sich jeder Abschnitt einzeln.
- „Noch nicht angesehen“ ist kein Versäumnis. Erinnert wird nur, wer schon einmal einen Monat abgehakt hat, und nur als letzter der höchstens drei Hinweise.

**Fortschritt** (`WorthChange`). Reinvermögen heute gegen den gespeicherten Tagesstand von vor drei Monaten und einem Jahr, höchstens 21 Tage daneben. Davon getrennt steht, was in den vollen Monaten dazwischen selbst übrig blieb; der Rest sind Kurse und alles Übrige. Klassen, die damals fehlten, nennt die Seite als „noch nicht erfasst“, weil ihr Wert kein echter Zuwachs ist. Solange Kurse oder Kontostände laden oder fehlen, gibt es keinen Vergleich. Wird in einer schon vorhandenen Klasse ein weiteres Konto verbunden, erkennt die App das nicht.

**Neue Hinweise** (`Hints`). `IncomeLow`: Im letzten vollen Monat kam weniger als 70 % des Üblichen herein (mindestens drei Monate davor). `Slipping`: zwei Monate hintereinander „verfehlt“ oder „deutlich darunter“. `ReviewDue`: der eigene Termin steht an. Sie rechnen mit Daten, die ohnehin geladen sind.

## 6. Wie viel kann ich sparen?

Die Vorausschau „Wie bisher / Mit den Vorschlägen“ steht in [28](28-finanzplan.md), Abschnitt 7. Sie ersetzt die früheren „Wege im Vergleich“.

## 7. Sparsam bei gleichem Ergebnis

- **Laden:** Fahrplan, Hinweise, freies Geld und Vorschläge teilen sich Zahlungen und Vermögen, wenn sie gleichzeitig gefragt werden (`PageLoads`). Regeln und Messwerte in [07](07-betrieb.md).
- **KI:** Der ganze Finanzberater kommt ohne KI aus.

## 10. Speicherung und Schnittstelle

- Dokument `advice` in `FinanceDocuments`, verschlüsselt: Angaben zu Versicherungen und Tage der letzten Prüfung.
- `GET /api/finance/advice`: Fahrplan, Bilanz, Versicherungen und Schulden, Prüftermine in einer Antwort; 204 ohne Bankumsätze.
- `PUT /api/finance/advice/covers` (`kind`, `has`; ohne `has` gilt wieder, was die Umsätze sagen), `PUT …/reviews` (`span`, `done`). Ohne Wert wird die Angabe gelöscht.

## 11. Geprüft und offen

- Fahrplan und Bilanz mit einer Kopie echter Buchungen und Bankumsätze gerechnet, dort ohne Kontostände; Versicherungen, Reserve und Schuldenplan nur mit erfundenen Daten.
- Alle Grenzen sind gesetzt.
- Wie gut die Texterkennung echte Versicherungsbeiträge findet, ist nicht bekannt.
