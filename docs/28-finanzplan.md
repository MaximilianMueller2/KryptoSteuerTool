# 28 – Finanzplan

Bereich „Finanzplan“ (`/finanzplan`). Konzept und Etappen: `docs/27-finanzplan-konzept.md`. Reine Anzeige: Nichts davon geht in Steuer, Haltefristen oder Report ein. An eine KI gehen gerundete Summen nur, wenn du dem ausdrücklich zustimmst ([Abschnitt 9](#9-eigene-frage-an-eine-ki)).

**Aufbau seit #177:** vier Unterseiten unter `/finanzplan` (`?ansicht=`), in der Reihenfolge, in der man fragt. Ausdrücklicher Wunsch: Vorher waren es sieben, und dieselbe Aufteilung der Ausgaben stand an drei Stellen.

| Unterseite | Frage | Abschnitte |
|---|---|---|
| Dein Stand | Wo stehe ich? | Dein Monat, So arbeitest du mit dem Finanzplan, Reserve, Hinweise, Deine Finanzen im Check, Bankkonten, Bin ich abgesichert? |
| Ausgaben | Wohin geht mein Geld? | Jahr und Monat, Was war das?, Was läuft regelmäßig? |
| Sparen und Ziele | Was lege ich zurück, was ginge noch, wofür? | Was lege ich zurück?, Wo kann ich weniger ausgeben?, Wofür spare ich? (Ziele, Reihenfolge, Schulden), Kann ich mir das leisten?, Eigene Frage an eine KI |
| Rückblick | Wie waren Monat und Jahr, komme ich voran? | Wie war der Monat?, Wie war das Jahr?, Komme ich voran? |

**Jede Auswertung steht nur an einer Stelle:**

| Auswertung | Steht nur hier |
|---|---|
| Aufteilung des Einkommens | „Dein Monat“ unter „Dein Stand“ |
| Kategorien eines Monats mit Anteil | „Ausgaben“ |
| Sparrate mit Tacho, Ziel, Zurückgelegtes | „Sparen und Ziele“ |
| Vergleich mit dem Üblichen und mit dem Vorjahr | „Rückblick“ |
| Besitz und Schulden nach Art | „Vermögen“, nicht mehr im Finanzplan |

Alte Adressen (`sparen`, `ziele`, `reihenfolge`, `absichern`, `frage`, `bilanz` …) führen weiter an die richtige Stelle. Festgelegt in `core/navigation/areas.ts`, Gründe in `docs/34-bedienkonzept.md`. Fehlt etwas noch, sagt die Unterseite, warum.

**Auf Anhieb verständlich (#190, ausdrücklicher Wunsch).** Beim ersten Öffnen war unklar, was welche Zahl bedeutet, womit man anfängt und ob „Optimierung“ das Sparen oder das Anlegen meint. Seitdem gilt:

- **Erst die Antwort, dann der Weg.** „Dein Monat“ steht oben, direkt darunter `plan-path`: Ansehen, Ändern, Nachsehen, je mit Frage, einer Zahl und dem Verweis auf die Seite dazu. Die Zahl ist nur ein Vorgeschmack, ausgewertet wird dahinter.
- **Kein „Optimierung“, kein „Vorher“.** Es heißt „Wie bisher“ und „Mit den Vorschlägen“, und daneben steht, dass es nur um Ausgaben geht, nicht ums Anlegen.
- **Euro vor Prozent.** Die Vorausschau zeigt Euro im Monat, der Anteil vom Einkommen steht klein darunter. Was die Sparrate ist, erklärt das Info-Zeichen mit einem Beispiel.
- **Antwort vor Rückfrage.** Unter „Ausgaben“ kommt zuerst, wohin das Geld ging, danach erst „Was war das?“.
- **Eine Störung, eine Zeile.** Mehrere getrennte Banken stehen in einem Hinweis. Welche Konten zählen, steht einmal unten auf „Dein Stand“ (`bank-step`, `part`).
- **Farben meinen etwas.** Im Rückblick ist mehr ausgegeben Ocker, weniger Grün, immer mit dem Wort daneben.

## Für jeden Haushalt aus seinen eigenen Daten (#174)

Ausdrücklicher Wunsch: Die App darf auf niemanden zugeschnitten sein. Was sie über einen Haushalt annimmt, ermittelt sie aus dessen Zahlungen, für jeden neu. Eine eigene Angabe geht immer vor.

| Was | Früher für alle gleich | Jetzt aus den eigenen Daten |
|---|---|---|
| Sparziel | nur, wenn eingetragen | die eigene Gewohnheit: fester Betrag in jedem Rhythmus, Anteil vom Einkommen oder schwankend |
| Einkommen | monatliches Gehalt | auch Lohn alle ein, zwei oder vier Wochen, Honorare, Schichten, Saisonarbeit, zwei Gehälter |
| Konten des Alltags | ein Hauptkonto | alle Bankkonten, von denen gelebt wird, auch ein gemeinsames |
| Was viel Geld ist | feste Euro-Beträge | Verhältnis zum eigenen Einkommen (`Yardstick`) |
| Reserve | drei Monate | drei Monate und so viele, wie im letzten Jahr am Stück fehlten |
| Ob genug übrig bleibt | 10 % vom Einkommen | wie lange die eigene Reserve damit noch bräuchte |

**Maßstab** (`Yardstick`): Die Euro-Grenzen in diesem Kapitel gelten bei 2.500 € Einkommen im Monat und wachsen oder schrumpfen mit dem eigenen, höchstens auf ein Fünftel und das Sechsfache. „Groß“ ist also eine Zahlung ab etwa 8 % des Einkommens. Wo etwas nachweislich falsch oder vermeidbar ist, etwa eine doppelte Zahlung oder Bankgebühren, sinkt die Grenze bei kleinem Einkommen, steigt aber nie. Ohne bekanntes Einkommen gilt der Bezugswert.

**Geprüft an 1.000 erfundenen Haushalten** (`PopulationTests`, läuft bei jedem Testlauf mit): zehn Arten von Einkommen mal zwölf Gewohnheiten beim Sparen, verschiedene Höhen, Verträge und Banken. Die Wahrheit ist beim Erfinden bekannt.

| | vorher | jetzt |
|---|---|---|
| Hauptkonto richtig | 100 % | 100 % |
| Einkommen höchstens 10 % daneben | 81 % | 99 % |
| Gespartes höchstens 15 % daneben | 71 % | 98 % |
| Verträge gefunden, falsche | 87 %, 0 | 94 %, 0 |
| schwächste Gruppen | Vierteljährlich und jährlich Sparende: 0 % | Selbstständige beim Einkommen: 91 %, unregelmäßig Sparende: 85 % |

Die fehlenden Verträge waren im ganzen Zeitraum meist erst einmal fällig. Erfundene Haushalte sind ordentlicher als echte: Die Zahlen zeigen, dass keine Gruppe vergessen ist, nicht, wie gut die App bei echten Umsätzen trifft.

## 1. Grundlage: die Bankkonten

Beraten kann die App nur, wenn sie die Bankkonten kennt. Gehalt, Miete, Abos und Lastschriften stehen nur dort.

| Stand | Was die Seite zeigt |
|---|---|
| kein Bankkonto | „Verbinde zuerst dein Bankkonto“ mit dem Weg zur Bankensuche (`/konten?art=bank`), darunter Kartenzahlungen aus dem Export von Trade Republic, als unvollständig gekennzeichnet |
| angelegt, nicht verbunden | derselbe Schritt, führt direkt zum Konto |
| verbunden, noch keine Umsätze | Hinweis, dass sie gleich kommen |
| verbunden | nur eine Zeile: welche Konten zählen und ob noch eins fehlt |
| Abruf gestört | Warnung mit dem Weg zur Verbindung |
| früher verbunden, jetzt getrennt | „… ist nicht mehr verbunden“ mit „Wieder verbinden“; die bisherigen Umsätze zählen weiter |

Einkommen, freies Geld und Prognose erscheinen nur mit Bankumsätzen. Ohne sie bleibt die Fläche weg, statt eine falsche Zahl zu nennen. Vorschläge, die allein aus Buchungen folgen (Handelsgebühren, Funding, Steuer, Abos über die Karte), gibt es schon vorher; der Weg zur Bank bleibt darüber stehen.

## 2. Wohin geht mein Geld?

`Payments.From` macht aus Kartenzahlungen und Bankumsätzen einheitliche Zahlungen, bei jedem Aufruf frisch aus den Rohdaten. Was nur zwischen eigenen Konten wandert, erkennt dieselbe Regel wie im Geldfluss (`CashFlow.OwnMoves`).

`Categorizer` prüft der Reihe nach, der erste Treffer gilt:

1. eigene Zuordnung dieser Zahlung
2. eigene Regel für den Laden
3. eigene Überweisung: vom oder aufs Hauptkonto „Gespart und angelegt“, sonst „Umgebucht“
4. Branchencode der Karte (MCC, ISO 18245)
5. bekannter Name aus den eigenen Listen
6. eine von rund 2.500 Marken in Deutschland oder 15.000 in anderen Ländern (`Brands`)
7. ein Wort im Namen, das das Geschäft nennt (`TradeWords`, `Umlauts.StemOf`): „Dorfbäckerei“ verrät es immer, kurze Wörter wie „Bar“ oder „Tank“ nur bei Unternehmen
8. bei Bankumsätzen Wörter im Verwendungszweck, etwa „Kreditrate“ oder „Spende“
9. Vereinskürzel am Anfang („TSV“, „SV“), abgeschnittene Namen, Gemeinden und Ämter (#175)
10. auf Wunsch die Antwort einer KI
11. Einschätzung aus Zweck, Zahlungsart, Betrag und Häufigkeit, gekennzeichnet als „vermutet“ (`Guesses`, #175)
12. „Nicht zugeordnet“: Dann fragt die Liste „Was war das?“

Namen aus einzelnen Buchstaben („C&A“, „1&1“) zählen nur am Anfang; sonst machte die Rechtsform „S.C.A.“ jede PayPal-Zahlung zu C&A. Nennt PayPal den Laden nicht, gilt die Zahlung als vermuteter Einkauf. Den Geldautomaten nennen Sparkassen und Volksbanken „GA NR…“. Allgemeine Wörter wie „Restaurant“, „Parkhaus“ oder „Fitness“ ordnen auch Läden zu, die in keiner Liste stehen.

### Selbst einschätzen, nur im Notfall fragen (#175)

Ausdrücklicher Wunsch: Die App findet das meiste im Hintergrund selbst heraus, auch ohne KI. Der Nutzer soll nur im Notfall etwas angeben.

`Guesses.Fill` läuft nach allen sicheren Regeln und nur für das, was übrig bleibt. Jede Einschätzung trägt `CategoryBasis.Likely`, heißt in der Oberfläche „vermutet“ und lässt sich mit einem Tippen ändern. In dieser Reihenfolge:

1. **Der Zweck sagt es:** „Pizza“, „Urlaub Anteil“, „Netflix Anteil“. Diese Wörter gelten nur hier und nie in `Categorizer.OfName`, sonst sähe „Urlaub“ auf das eigene Sparkonto aus wie eine Reise.
2. **Zahlungsdienst ohne Laden** (PayPal, Klarna): Einkaufen.
3. **Karte an unbekannter Kasse:** mindestens sechsmal im Jahr und im Schnitt wenig gilt als Lebensmittel, bei Zeiten rund ums Essen als Essen gehen, sonst als Einkaufen.
4. **Vereine** (e. V.): Freizeit. **Alles andere:** Sonstiges.

**Gefragt wird nur**, was für diesen Haushalt viel Geld ist (`Yardstick`) und sich nicht herauslesen lässt: eine Zahlung an einen Menschen ab 6 % eines Monatseinkommens, ein einzelner Einkauf oder ein Unternehmen im ganzen Jahr ab 12 %. Nach Zahlungen, die über ein Jahr her sind, fragt niemand mehr. Diese Grenzen sind gesetzt.

Eine Einschätzung bleibt vorsichtig: Sie verdeckt keinen Vertrag (`Contracts.Of`), auf ihr baut kein Vorschlag auf (`Ideas`), und die KI darf unbekannte Läden weiter genauer nachsehen (`ShopSorting`).

**Menschen** (`People`): Wer wie eine Person heißt, bekommt jede Zahlung einzeln zugeordnet, denn einmal ist es Pizza und einmal der Urlaub. Vorher zeigte die Liste die Summe aller Zahlungen an eine Person, aber nur den letzten Zweck; das las sich, als habe allein dieser so viel gekostet. Ab drei gleichen Beträgen genügt eine Antwort; die Regel heißt dann „Laden=Betrag“ (`People.SeriesKey`). Bei mehreren Zahlungen steht jede mit Tag, Betrag und Zweck unter „Alle Zahlungen ansehen“.

**Geliehenes Geld** (`Lending`): zwei Kategorien, „Geliehenes Geld zurückzahlen“ (Ausgabe) und „Geliehen bekommen“ (weder Einkommen noch Ausgabe). Erkannt wird es

- an der Antwort des Nutzers: Dann sucht die App den Eingang davor und die übrigen Raten,
- am Zweck („Darlehen“, „geliehen“, „Rückzahlung“) oder
- am Muster: viel auf einmal von einem Menschen, danach zwischen 25 und 130 % in Teilen zurück. Wer öfter als dreimal Geld schickt, beteiligt sich wohl an Kosten und verleiht nichts.

Raten laufen in der Vorausschau nur, bis das Geliehene zurückgezahlt ist (`RegularPayment.Left`), und zählen nicht zum Alltag. Lag der Eingang vor den ersten bekannten Umsätzen, bleibt das Ende offen. Eine einzelne Rate ohne Regel sagt die Vorausschau nicht voraus. Der Geldfluss unter „Vermögen“ zeigt Geliehenes weiter als Geld, das hereinkam.

**Gemessen** an 1.000 erfundenen Haushalten mit Zahlungen an Freunde, PayPal ohne Laden, unbekannten Kassen und bei jedem vierten geliehenem Geld (`QuestionsTests`): Von 181 Zahlungen ohne sicheren Namen je Haushalt schätzt die App 179 ein, es bleiben 1,6 Fragen (höchstens 7). Geliehenes erkennt sie bei 250 von 250, fälschlich bei keinem der 750 anderen. Ob eine Einschätzung im Alltag stimmt, sagt diese Messung nicht.

### Marken und die Liste „Was war das?“ (#166)

Ziel ist, dass jede Ausgabe zugeordnet ist. Was die App weder erkennt noch einschätzen kann, fragt sie genau einmal.

**Marken** (`Brands`): Namen und Branchen aus dem name-suggestion-index von OpenStreetMap (BSD-3-Clause, Hinweis steht in den Dateien). `scripts/marken-erzeugen.mjs` erzeugt beide Listen neu: `brands.txt` mit allem, was es in Deutschland geben kann, und seit #168 `brands-world.txt` mit den übrigen Ländern.

- **Keine Läden von Hand eintragen** (ausdrücklicher Wunsch, #168): Eine gepflegte Liste hilft nur in einer Gegend. Was die offene Datenbank nicht kennt, etwa kleine örtliche Ketten, fragt die App einmal.
- **Zweite Wahl** (#175, `MORE` im Skript): Betreiber von Bus und Bahn, Versorger, Kliniken, Parkhäuser, Haushaltsgeräte und Paketdienste. Sie füllen nur Lücken und ändern keinen Namen, der schon vergeben ist.
- Die weltweite Liste gilt nur für Unternehmen und nur mit dem ganzen Namen oder mindestens zwei Wörtern am Anfang; unter so vielen Namen wäre ein einzelnes Wort schnell Zufall. Ketten mit mehreren Branchen gelten als Supermarkt, wenn sie einen haben, sonst als Tankstelle.
- **Unlesbare Umlaute** („B.ckerei“): `Umlauts` ergänzt sie nur, wenn danach ein bekanntes Wort entsteht. Kennungen folgen weiter der Schreibweise der Bank, sonst gälten gespeicherte Antworten nicht mehr.

- Eine falsche Zuordnung, die als sicher gilt, fällt niemandem auf. Unsicheres heißt deshalb immer „vermutet“. Der ganze Name darf immer passen, der Anfang nur bei Unternehmen (Karte oder Rechtsform). Marken, die auch Nachname oder gewöhnliches Wort sind, gelten nie nur am Anfang (`NotAlone`): „Adler Reinigung“ ist kein Modehaus.
- 37 Marken mit mehreren Branchen fehlen absichtlich.
- **Keine Suche im Internet durch die App.** Die Bedingungen des naheliegenden Dienstes (Nominatim) ließen sich nicht lesen, und jede Anfrage verriete, wo jemand einkauft. Stattdessen öffnet „Im Internet suchen“ DuckDuckGo im Browser des Nutzers, nur auf Tippen und nur mit dem Namen.

**Liste** (`pages/finance/unclear`, `?ansicht=ungeklaert`): steht zuerst unter „Ausgaben“, solange etwas offen ist.

- Eine Zeile je Laden, bei Menschen je Zahlung, die teuerste zuerst, Beträge auf den Cent, weil man die Zahlung daran wiedererkennt. Die Antwort speichert sofort und gilt für alle Zahlungen dort, auch künftige.
- Bei Zahlungsdiensten (`Shop.Service`: PayPal, Klarna und andere) steht jede Zahlung einzeln; hinter ihnen steckt jedes Mal ein anderer Laden.
- Darunter, zugeklappt: was die App selbst eingeschätzt hat, zum Ändern.
- „Sonstiges oder weiß ich nicht mehr“ gilt als Antwort; die App fragt nicht noch einmal.
- Beantwortetes bleibt während des Besuchs stehen, damit nichts springt, und lässt sich ändern oder umbenennen.
- **Eigene Namen** (`CategoryRules.Names`, höchstens 60 Zeichen) erscheinen überall statt der Schreibweise der Bank, auch bei Verträgen und doppelten Zahlungen. Eingesetzt werden sie erst am Ende von `Spending.Build`, weil an den Namen der Bank gespeicherte Kennungen hängen.
- Unter „Zu erledigen“ steht, wie viele Ausgaben offen sind (`HintsView.Unclear`).

Drei Kategorien kamen dazu: Haustiere, Geschenke mit Familie und Spenden, Kredite mit Bankgebühren. An eine KI gehen sie wie bisher nur in der Summe „Übriges“.

Besonderheiten:

- **Händler** (`Merchants`): Zahlungsdienst, Filialnummer, Rechtsform und Schreibweise fallen weg, damit eine Regel für alle Filialen gilt. Aus dieser Kennung (`KeyOf`) entstehen gespeicherte Kennungen (Verträge, Ausgeblendetes), deshalb bleibt sie, wie sie ist.
- **Laden** (`Merchants.ShopOf`): fasst zusätzlich alle Filialen zusammen, für die Anzeige und für eigene Regeln. Girokarten hängen Straße, Ort und Land an („Laden/Straße/Ort/DE“); das fällt weg, ebenso der Ort am Ende des Namens. Bekannte Ketten (`Chains`) zählen am Anfang des Namens;
  andere Geschäfte derselben Marke („ALDI TALK“, „Amazon Prime“) nicht (`OtherBusiness`). Regeln aus der Zeit davor gelten weiter. Die Oberfläche zeigt je Laden Summe, Zahl und Schnitt (`shopsOf`), auf Wunsch jede Zahlung nach Datum, und macht den Zeitstempel der Karte lesbar (`detailOf`).
- **Erstattung:** Ein Eingang auf der Karte zählt immer als Erstattung. Auf dem Bankkonto nur, wenn an denselben Händler auch bezahlt wurde, sonst ist er eine Einnahme.
- **Gespart und angelegt:** Einzahlungen bei Brokern und Börsen sind keine Ausgabe; mehr im Abschnitt „Hauptkonto und Gespartes“. **Umgebucht** ist, was zwischen anderen eigenen Konten wandert.
- **Fremde Währung** zählt nicht mit; die Zahl der Umsätze steht dabei.

**Üblich** ist die Mitte (Median) der bis zu zwölf vollen Monate davor, mindestens drei. Der erste und der laufende Monat gelten nie als voll. Weil am Tag des Abrufs noch etwas kommen kann, reicht die Kenntnis (`KnownUntil`) nur bis zum Tag davor. Monate mit und ohne Bank werden nie miteinander verglichen. Abweichungen unter 20 % oder 15 € heißen „wie üblich“. Diese Grenzen sind gesetzt, nicht gemessen.

### Hauptkonto und Gespartes

Das **Hauptkonto** ist das Bankkonto, auf dem das Einkommen ankommt. Der Nutzer wählt es oben auf der Seite; ohne Wahl nimmt die App das Konto mit dem meisten Gehalt der letzten zwölf Monate (Wörter wie „Gehalt“, „Lohn“, „Rente“), sonst das mit den meisten Eingängen (`MainAccount.Of`). Gibt es nur ein Bankkonto, ist es das. Wählbar sind nur Bankkonten.

**Konten des Alltags** (`MainAccount.Everyday`): das Hauptkonto und jedes andere Bankkonto, von dem mehr als die Hälfte des Eingezahlten wieder ausgegeben wird, etwa ein gemeinsames Haushaltskonto. Geld dorthin ist nicht gespart; was von dort weggelegt wird, schon.

**Gespart** ist, was von den Konten des Alltags weg auf ein anderes eigenes Konto geht; kommt etwas zurück, wird es abgezogen. Gezählt wird nur auf der Seite dieser Konten. Erkannt wird es so, der stärkste Beleg zuerst (`CashFlow.MarkTransfers`):

| Beleg | Anzeige |
|---|---|
| Gegenkonto (IBAN) gehört dem Nutzer | „auf ‚Tagesgeld‘“ |
| gleicher Betrag am selben Tag auf einem anderen Konto (Bank, Export eines Brokers, Börse) | „gleicher Betrag am selben Tag“ |
| gleicher Betrag bis zu drei Banktage später; Wochenenden zählen nicht mit | „gleicher Betrag, dort am …“, ohne weiteren Hinweis mit „vermutlich“ |
| nur der Name eines Brokers oder ein Zweck wie „Sparplan“, „Tagesgeld“, „Rücklage“ | Gegenüber und Zweck |

- **Uhrzeit:** Die Kontoschnittstelle der Banken nennt nur den Tag. Die Uhrzeit entscheidet deshalb nur zwischen Brokern und Börsen, bei denen beide Seiten sie kennen.
- **Eingang vor Abgang:** Broker schreiben am Wochenende sofort gut, die Bank bucht erst am Montag. Darum darf der Eingang bis zu zwei Banktage früher stehen.
- **Zufall:** Einkäufe, Miete, Bargeld und Kartenzahlungen werden nie zugeordnet, jede Buchung nur einmal. Zwei gleiche Beträge in derselben Zeit lassen sich trotzdem verwechseln; die Summe stimmt dann, nur die Zeile nicht. Der Stift ändert sie.
- **Zurück vom Broker** ist kein Einkommen. „Zinsen Tagesgeld“ dagegen schon: Bei Eingängen zählt nur der Name, nicht der Zweck.
- **Grenze:** Wird vom anderen Konto wieder bezahlt, etwa mit der Karte des Brokers, steht das als Ausgabe da und mindert das Gesparte nicht.

Fristen und Wörter sind gesetzt, nicht gemessen.

### Jahr, Monat und Sparrate

Unterseite „Ausgaben“, von oben nach unten:

1. **Das Jahr** als Säulen: zusammen ausgegeben, Schnitt je vollem Monat, teuerster Monat. Der laufende Monat steht mit dem da, was schon ausgegeben ist, und gestreift mit dem, was bis Monatsende voraussichtlich dazukommt. Eine gestrichelte Linie zeigt, bis wohin die Sparrate hält. Dieselben Zahlen stehen als Tabelle darunter.
2. **Der gewählte Monat**, zuerst der laufende: ausgegeben und was übrig bleibt. Eine eigene Wahl bleibt bei neuen Daten stehen.
3. **Wofür:** die Kategorien mit Prozent, Läden und Korrektur.

Der Tacho steht seit #177 unter „Sparen und Ziele“, immer für den laufenden Monat.

**Sparrate** (`SavingRate`, reine Funktion; `pages/finance/saving-rate`): Ziel ist, was der Nutzer angibt, als Prozentsatz oder fester Betrag. Gibt er nichts an, ist es seine eigene Gewohnheit aus Abschnitt 7 nach Abzug dessen, was er davon wieder ausgibt; das steht dabei und folgt jeder Änderung. Für Monate vor der ersten Überweisung gibt es dann kein Ziel. Ein bloßer Durchschnitt wird nie zum Ziel. „Kein Ziel“ schaltet es ab (`SavingOff`); dann zeigt die App nur, was üblich übrig blieb, und keine Bewertung.

- **Gespart ist, was nicht ausgegeben wurde:** Einkommen minus Ausgaben, egal ob es schon zur Seite gelegt ist. Zählte nur die Überweisung aufs Sparkonto, ließe sich die Rate schönrechnen: erst weglegen, dann mit der Karte des Brokers wieder ausgeben. Blieb Geld auf dem Konto liegen, steht das dabei.
- **Stufen des Tachos**, gemessen am Ziel: ab 98 % gehalten (grün), ab 75 % knapp verfehlt, ab 25 % deutlich verfehlt, darunter weit verfehlt (rot). Das Wort steht immer dabei. Die Skala endet beim Anderthalbfachen des Ziels.
- **Laufender Monat:** ausgegeben + noch fällige Verträge + üblicher Alltag für die Tage, zu denen noch keine Umsätze bekannt sind. Das ist geschätzt und heißt „voraussichtlich“. „Kannst du noch ausgeben“ zieht Ziel und fällige Verträge schon ab. Dazu der Vergleich mit demselben Tag im Vormonat, nur über Tage, die ganz bekannt sind.
- **Unklare große Zahlung:** Macht eine nicht zugeordnete Zahlung mindestens ein Fünftel des Monats aus, fragt die App nach, statt still zu urteilen. „Das war gespart“ ordnet genau diese Zahlung zu.
- **Vorschläge für ein eigenes Ziel** liegen rund um das, was bisher übrig blieb, von zehn Punkten weniger bis 15 mehr.
- **Gehalt am Monatswechsel:** Kommt es einmal am 31. und einmal am 1., hätte ein Monat zwei Gehälter und der nächste keins. Dann rückt eins hinüber (`Evened`).
- **Mehrere Monate:** Es zählen nur volle Monate mit Bankumsätzen.

**Anteile** (`sharesOf`): je Kategorie ihr Teil vom Einkommen. Ohne bekanntes Einkommen beziehen sie sich auf die Ausgaben, und die Überschrift sagt das. Den zweiten Balken mit fünf Gruppen gibt es seit #177 nicht mehr, er wiederholte nur die Liste darunter und „Dein Monat“.

**Was unter dem Tacho steht**, folgt aus eigenen Zahlen und fehlt sonst:

| Satz | Wann |
|---|---|
| Ein höheres Ziel (`raiseOf`) | in den letzten drei vollen Monaten war es gehalten, und es blieben immer mindestens 3 Prozentpunkte mehr übrig |
| Mehr Einkommen, mehr Ausgaben (`driftOf`) | Vergleich der letzten sechs vollen Monate mit den sechs davor: Wie viel vom Mehr blieb? |

Ob das Sparen gleich nach dem Gehalt geschieht, sagt „Deine Finanzen im Check“; wie viel gebunden ist, zeigt „Dein Monat“.

Bewusst weggelassen: Durchschnitte fremder Haushalte und Faustregeln wie 50/30/20 (sagen nichts über den eigenen Fall), ein Hebel „viele kleine Beträge“ (träfe auch den Wocheneinkauf) und „In wie vielen Jahren bin ich finanziell unabhängig?“ (bräuchte eine angenommene Rendite).

## 3. Was läuft regelmäßig?

`Recurring.Find` erkennt Abos, Verträge, feste Kosten und regelmäßige Einnahmen je Händler. **Zuerst zählt, wer das Geld bekommt, dann erst der Abstand** (#168, `Contracts`): Wer jeden Samstag einkauft oder tankt, hat keinen Vertrag, auch wenn der Betrag zufällig zweimal gleich ist.

| Empfänger | gilt als regelmäßig |
|---|---|
| Zahlung an der Kasse, Supermarkt, Restaurant, Tankstelle, Parkplatz, Taxi, Zigaretten, Bargeld | nie |
| Läden, Freizeit, Gesundheit, Reisen, Fahrkarten | nur bei festem Betrag und mindestens viermal, nie mit Preissprung |
| Unbekannter Empfänger einer Überweisung | nach der Tabelle unten, jährlich erst ab dreimal, wöchentlich nur mit festem Betrag |
| Anbieter von Verträgen (Wohnen, Handy und Netz, Versicherung, Steuern, Kredit, Bildung) | nach der Tabelle unten |
| Zweck oder Name nennt einen Vertrag („Mitgliedsbeitrag“, „Abo“, „Deutschlandticket“, „Subscription“) | nach der Tabelle unten, auch bei Läden |

Nichts davon hängt an einem Land: Ob eine Karte an der Kasse steckte, sieht man am Umsatz selbst, die Branche kommt vom Kartencode oder aus der Markenliste.

| Rhythmus | Abstand | Spielraum | mindestens |
|---|---|---|---|
| wöchentlich | 7 Tage | 2 Tage | 6-mal |
| alle zwei Wochen | 14 Tage | 2 Tage | 5-mal |
| alle vier Wochen | 28 Tage | 1 Tag | 5-mal |
| monatlich | 30 Tage | 5 Tage | 3-mal |
| alle zwei Monate | 61 Tage | 6 Tage | 3-mal |
| alle drei Monate | 91 Tage | 8 Tage | 3-mal |
| halbjährlich | 182 Tage | 10 Tage | 3-mal |
| jährlich | 365 Tage | 12 Tage | 2-mal derselbe Betrag |

- **Fester Betrag:** gleich bis auf 1 %. Springt er einmal um höchstens die Hälfte und bleibt dann, ist es eine Preisänderung desselben Vertrags.
- **Schwankender Betrag** (Strom, Handy): mindestens fünfmal, höchstens 35 % von der Mitte entfernt und nur drei Tage Spielraum. Sonst sähe jeder monatliche Einkauf aus wie ein Vertrag.
- **Mehrere Verträge** beim selben Anbieter trennt der Betrag. Nur zwei gleiche Beträge zählen dabei nicht, wenn es dort noch mehr als zwei andere Zahlungen gibt.
- **Beendet** ist, was länger als der doppelte Spielraum ausblieb, aber nur, soweit die Daten reichen.
- **Preiserhöhung:** Hinweis für 120 Tage, bis man ihn wegklickt. **Vielleicht doppelt bezahlt:** derselbe Betrag ab 20 € beim selben Händler binnen zwei Tagen, in den letzten 120 Tagen. Kommt das dort öfter vor oder kam das Geld zurück, schweigt die App.
- Alles lässt sich dauerhaft ausblenden und wieder zeigen. Hinweise bleiben auch am zugeklappten Teil sichtbar.

**Gemessen** (#168, `HouseholdTests`: 30 erfundene Haushalte, je zwei Jahre, 222 Verträge, jeder dritte Einkauf mit glattem Betrag):

| | vorher | jetzt |
|---|---|---|
| echte Verträge gefunden | 222 | 222 |
| fälschlich als regelmäßig gemeldet | 103 | 0 |
| Ausgaben eines Monats lagen in der vorausgesagten Spanne | 81 % | 88 % |

Dazu prüft `PaymentCollectionTests` rund 150 erfundene Zahlungen aus `payments.tsv` in den Schreibweisen vieler Banken und Länder. **Jeder gemeldete Fehlgriff wird dort eine Zeile**, mit erfundenem Namen. Wie viele echte Zahlungen offen bleiben, ist nicht gemessen.

Die Grenzen selbst sind gesetzt.

## 4. Wie viel ist frei?

Unterseite „Dein Stand“, nur mit Bankumsätzen. `Budgets.Build` rechnet aus den letzten vollen Monaten:

| Zeile | Rechnung |
|---|---|
| Einkommen | eigene Angabe, sonst die Höhe seit der letzten Gehaltsänderung (mindestens drei Monate, höchstens 2 % Unterschied, ein Ausreißer wie Weihnachtsgeld stört nicht); Lohn alle ein, zwei oder vier Wochen auf den Monat umgerechnet; schwankt es, der Schnitt: ähnliche Monate ohne bis zu zwei Ausreißer, sonst alle aus bis zu zwölf. Gab es dieselbe Höhe schon vor einer Pause von mindestens drei Monaten, ist es Saisonarbeit und zählt mit dem Schnitt |
| Feste Kosten | laufende Verträge aus Abschnitt 3, Jahresbetrag durch zwölf |
| Alltag | Mitte der übrigen Ausgaben aus bis zu zwölf vollen Monaten |
| Seltenes und Großes | Schnitt minus Mitte derselben Monate |
| **Frei** | Einkommen minus alle drei |

Angezeigt wird das als „Dein Monat“ (`partsOf`): Feste Kosten, Alltag, Urlaub und Größeres, Zurückgelegtes, Übriges. Zurückgelegt ist dieselbe Zahl wie in Abschnitt 7 (`keptOf`).

- **Mindestens drei volle Monate** mit Bankumsätzen. Vorher nennt die Seite, wie viele da sind und ab wann es voraussichtlich reicht. Auch eine eigene Angabe zum Einkommen ersetzt die Monate nicht.
- **Lohn vom eigenen Laden:** Wer bei einem Händler arbeitet, bei dem er auch einkauft, bekommt Lohn und keine Erstattung. Eine Erstattung ist nur, was als Lohn nicht erkennbar ist und zusammen nicht mehr ausmacht, als dort bezahlt wurde.
- Die Rechnung lässt bei festem Gehalt Sonderzahlungen wie das Weihnachtsgeld weg, das freie Geld ist also eher zu niedrig als zu hoch.
- Eine einmalige Anschaffung, die nicht wiederkommt, ordnet man als „Umgebucht“ ein, dann zählt sie nicht mit.
- Beendete Verträge zählen weder zu den festen Kosten noch zum Alltag. Ausgeblendetes zählt zum Alltag.
- Was im Schnitt der vollen Monate gespart wird, ist Teil des freien Geldes und steht dabei. Ist nichts als gespart erkannt, gilt, was regelmäßig umgebucht wird.
- Kommt kein regelmäßiges Einkommen an, gibt es kein freies Geld, sondern die Frage nach dem Gehaltskonto.

**Reserve:** alles Geld laut „Vermögen“ (Bank- und Verrechnungskonten, eingetragenes Bargeld) ohne das Geld für Ziele, geteilt durch die Kosten im Monat. Coins und Wertpapiere zählen nicht. Ohne eigene Wahl sind es drei Monate und dazu so viele Monatskosten, wie im letzten Jahr am Stück gefehlt haben, höchstens zwölf (`ReserveChosen`, „ermittelt“). Wer schon einmal einen Plan gespeichert hat, behält seine Angabe.

**Ziele:** Name, Betrag, Termin (optional) und Stand. Den Stand gibt man selbst an oder wählt ein Konto, das nur dafür da ist; ein Konto gehört höchstens zu einem Ziel. Ziele mit Termin kommen zuerst, das früheste zuerst: Die Seite nennt den nötigen Betrag im Monat und ob das freie Geld dafür reicht. Wann ein Ziel erreicht ist und ob ein Termin zu halten ist, folgt aus der Reihenfolge in Abschnitt 7: Polster und teure Kredite kommen vorher, Ziele ohne Termin erst nach der vollen Reserve.

Alle Grenzen sind gesetzt, nicht gemessen.

## 5. Kann ich mir das leisten?

Unterseite „Ziele und Pläne“, sobald Einkommen, Kosten und Guthaben bekannt sind. `Liquidity.Build` rechnet das Guthaben zum Ende des laufenden und der zwölf folgenden Monate:

- **Start:** alles Geld laut „Vermögen“.
- **Einkommen und Alltag:** dieselben Werte wie im Überblick, Alltag samt Seltenem und Großem. Vom laufenden Monat zählen nur die restlichen Tage; ist das Gehalt schon da, kommt es nicht noch einmal.
- **Verträge und Sparpläne** stehen in dem Monat, in dem sie fällig werden, eine Jahresversicherung also auf einmal. Was fällig war, aber noch nicht gebucht ist (Feiertag, Wochenende), geht im laufenden Monat noch ab: Das Geld liegt ja noch auf dem Konto.
- **Spanne:** Schwankung der eigenen vollen Monate (Einkommen minus Ausgaben ohne Verträge), t-Verteilung, 80 %. Sie wächst mit der Zeit und ist bei wenigen Monaten breiter, weil dann auch der Durchschnitt unsicher ist: Schwankung · √(k + k²/n) für k Monate voraus aus n Monaten.
- **Nachgerechnet** (`LiquidityChecks`): Die App stellt sich an das Ende von bis zu zwölf früheren Monaten, kennt nur, was damals bekannt war, und prüft, ob das Ergebnis nach drei Monaten in der Spanne lag. Umbuchungen bleiben dabei außen vor. Trafen von mindestens fünf weniger als 60 %, steht die Warnung sichtbar da.
- **Muster im Jahr** (Weihnachten, Sommer) rechnet die App nicht ein.

**Was wäre, wenn** (`planning-view.ts`): Kauf, höhere Kosten, weniger Einkommen oder mehr übrig, ab einem Monat und auf Wunsch befristet; mehrere lassen sich sammeln. Gerechnet wird beim Tippen im Browser, gespeichert nichts. Die Antwort:

| Antwort | Wann |
|---|---|
| Das passt | Guthaben bleibt immer über Reserve und Zielgeld |
| Geht, kostet aber Reserve | es fällt zeitweise darunter |
| Wird knapp | am unteren Rand der Spanne unter 0 € |
| Reicht nicht | schon im üblichen Verlauf unter 0 € |

Bei einem Kauf nennt sie den ersten Monat, ab dem er passt.

## 6. Was bringt am meisten?

Unterseite „Sparen und Ziele“, sobald es einen Vorschlag gibt, auch ohne Bank. `Ideas.Find` ist eine reine Funktion über eigene Zahlen der letzten zwölf Monate. Fremde Preise kennt die App nicht und nennt deshalb keine; sie kündigt nichts und bewegt kein Geld.

| Vorschlag | Wann | Genannter Betrag |
|---|---|---|
| Brauchst du das noch? | laufendes Abo mit festem Preis (Digitales, Freizeit, Einkaufen) ab 24 € im Jahr | Jahreskosten, so viel spart ein Verzicht |
| Gewohnheit | am Laden erkannt: Tabak, Lieferdienst, Fast Food und Café, Bars, Glücksspiel, Spiele, Taxi, Kiosk; in mindestens der Hälfte der Monate und ab 120 € im Jahr | Kosten im Jahr, dazu die Hälfte davon |
| Eigene Angabe | was keine Zahlung einzeln zeigt, etwa Zigaretten an der Supermarktkasse; selbst eingetragen, höchstens zehn | eigene Schätzung mal zwölf |
| Teurer geworden | eine steuerbare Kategorie kostet in den letzten drei Monaten ab 30 € und 20 % mehr als davor (mindestens sechs Monate zum Vergleich) | Mehrkosten im Jahr |
| Ging schon günstiger | sonst: Im günstigsten Viertel der eigenen Monate waren es ab 20 € und 15 % weniger als üblich | Unterschied im Jahr |
| Vertrag vergleichen | Versicherung, Strom, Gas, Handy, Internet ab 60 € im Jahr und erst nach einem Jahr Laufzeit | Jahreskosten; was ein Wechsel bringt, bleibt offen |
| Gebühren und Zinsen der Bank | ab 12 €, erkannt an Wörtern im Verwendungszweck | bezahlte Summe |
| Handelsgebühren | ab 50 € je Konto | Summe, Anzahl und Schnitt |
| Funding | ab 20 € je Konto, Erhaltenes abgezogen | Summe |
| Freistellungsauftrag prüfen | ab 10 € einbehaltener Steuer im Jahr; das Vorjahr bis Ende Juli | höchstens 263,75 € (1.000 € Pauschbetrag · 26,375 %) |

- **Keine Vorschläge zu Käufen, Verkäufen oder Steuern auf Coins.** „Verluste verrechnen“ und „Freigrenze ausnutzen“ gab es bis #141. Sie hätten aus dem eigenen Bestand abgeleitet, wann jemand etwas verkaufen sollte ([32](32-konformitaet.md)). Früher Angenommenes bleibt lesbar.
- **Reihenfolge:** zuerst, wo die Ersparnis feststeht, dann nach Betrag. Drei stehen offen da, der Rest klappt auf.
- **Gewohnheiten** (`Habits`) erkennt die App an Branchencode oder Namen des Ladens, nie am Einkauf. Jede Zahlung zählt höchstens in einem Vorschlag: Vertrag, Gewohnheit oder Kategorie. Lebensmittel, Essen gehen, Verkehr, Einkaufen, Digitales und Freizeit gelten als steuerbar; Reisen und Gesundheit fallen zu unregelmäßig an. Ob etwas „unnötig“ ist, entscheidet der Nutzer; die App nennt nur, was es kostet.
- Die Schlüssel in `Habits` (`tobacco`, `delivery` …) sind Teil gespeicherter Kennungen und bleiben, wie sie sind.
- **„Mach ich“** merkt sich Tag und Kosten. Danach misst die App: bei Verträgen jede ausgebliebene oder günstigere Zahlung, bei Gebühren, Funding, Gewohnheiten und Kategorien nach 90 Tagen den Unterschied zum alten Tempo, soweit Buchungen bekannt sind. Fehlen die Zahlungen, heißt es „nicht messbar“, nie 0 €. Hinweise zur Steuer und eigene Angaben lassen sich nur abhaken.
- **„Passt so“** blendet dauerhaft aus; Hinweise zur Steuer gelten je Jahr.

**Was steckt dahinter? (#170, `IdeaProofs`, `Idea.Proof`, `pages/finance/idea-proof`)** Wer einen Vorschlag antippt, sieht sofort den Grund und muss nirgends suchen:

- **Monate** als kleine Balken; hervorgehoben sind beim Anstieg die letzten drei, bei „ging schon günstiger“ die eigenen günstigen Monate.
- **Läden** mit Betrag im Monat und dem Stand davor, geordnet nach dem Unterschied: bei „Teurer geworden“ die, bei denen mehr zusammenkam, bei „ging schon günstiger“ die, die in den übrigen Monaten dazukamen. Höchstens vier, der Rest als Zahl.
- **Tage und Beträge** der neuesten sechs Zahlungen je Laden.
- Bei eigenen Angaben und dem Freistellungsauftrag gibt es keine einzelnen Zahlungen, dann fehlt der Teil. An eine KI geht davon nichts.

**Eine Liste statt zwei.** Bis #169 standen dieselben Vorschläge unter der Vorausschau noch einmal zum Anhaken. Jetzt hat jeder Vorschlag vorn einen Haken: Er rechnet nur in der Vorausschau darüber mit und speichert nichts. „Mach ich“ ist der Vorsatz, den die App nachmisst. Eigenes trägt man direkt darunter ein (`own-habit`).

Alle Grenzen sind gesetzt, nicht gemessen. Ablaufende Haltefristen zeigt schon die Startseite.

## 7. Wie viel kann ich sparen?

Unterseite „Sparen und Ziele“, „Wo kann ich weniger ausgeben?“ (`SavingForecasts`, `forecast` in `/api/finance/plan`, `pages/finance/saving-forecast`). Er beantwortet: Was bleibt in den nächsten Monaten übrig, wenn alles so weitergeht, und was, wenn ich etwas ändere? Vorausgesagt wird nur das eigene Sparen. **Wie viel daraus angelegt würde, sagt die App nicht:** Das kann niemand vorhersagen, und auf eine Person bezogen wäre es ein Schritt zur Anlageberatung ([32](32-konformitaet.md)).

### Was du heute zurücklegst (#169)

Steht zuerst (`StandingSavings`, `pages/finance/saving-now`), seit #177 als kleine Rechnung:

| Zeile | Woher |
|---|---|
| Fest überwiesen | der wiederkehrende Betrag |
| + Einzeln dazu, im Schnitt (`Extra`) | einzelne Überweisungen aufs selbe Konto, verteilt auf die Monate |
| − Dort wieder ausgegeben oder zurückgeholt (`Returned`) | Buchungen des Zielkontos und Rücküberweisungen |
| = Bleibt im Schnitt zurückgelegt (`Kept`) | |

Aufklappen lassen sich die einzelnen Überweisungen mit Tag, Betrag und „fest“ oder „einzeln“ (`Transfers`) und der Verbleib des Geldes.

**Berichtigt mit #177:** Die App nahm als festen Betrag die Mitte der Monatssummen. Wer neben der festen Überweisung ab und zu etwas Kleines dazulegte, sah deshalb einen zu hohen festen Betrag. Jetzt sucht sie denselben Betrag in den einzelnen Überweisungen (`Orders`); mehrere feste Beträge aufs selbe Konto zählen zusammen. Das selbst ermittelte Sparziel ist der kleinere Wert aus festem Betrag und Zurückgelegtem (`Goal`), damit einmalig Dazugelegtes es nicht anhebt.

- **Eigene Gewohnheit** (`SavingPattern`), je Zielkonto, die erste passende zählt: derselbe Betrag jede Woche, alle zwei oder vier Wochen; derselbe Betrag jeden Monat; derselbe Betrag alle zwei, drei, sechs oder zwölf Monate; derselbe Anteil vom Einkommen (mindestens vier Monate); schwankend in mindestens zwei von drei Monaten, dann der Schnitt samt den leeren. Alles auf den Monat umgerechnet, ab 5 €. Einmaliges und Beendetes zählt nicht.
- **Jeden Monat derselbe Betrag** heißt: mindestens drei Monate, höchstens 10 % Unterschied. Ein Monat darf abweichen. „Seit“ ist der erste Monat auf dieser Höhe (`Level.Of`). Kommt die Überweisung einmal am 31. statt am 1., rückt sie in den richtigen Monat.
- **Was daraus wurde:** aus den Buchungen des Zielkontos, also bei Trade Republic aus dessen CSV: angelegt (Käufe minus Verkäufe), mit der Karte ausgegeben, abgehoben, noch da. Der Tag, bis zu dem die Buchungen reichen, steht dabei. Reichen sie nicht mindestens 25 Tage in die Zeit hinein, fragt die App nach einer neueren Datei, statt zu raten.
- **Wirklich zurückgelegt** ist die Überweisung minus Kartenzahlungen von dort und Rücküberweisungen. Ein zweites Bankkonto, von dem mehr als die Hälfte wieder ausgegeben wird, ist ein Haushaltskonto und kein Sparen.
- **Noch möglich** ist das freie Geld aus Abschnitt 4 minus wirklich Zurückgelegtes. Wird mehr überwiesen, als übrig bleibt, steht das ebenso da, und zwar erst, nachdem das dort wieder Ausgegebene abgezogen ist; der Satz nennt beides getrennt.
- **Woraus die Kosten bestehen:** Verträge, Alltag, Urlaub und Größeres. Reisezahlungen mit höchstens zehn Tagen Abstand gelten als eine Reise, „groß“ ist eine einzelne Zahlung ab 8 % des Einkommens (Wocheneinkauf und Bargeld nicht); die Seite nennt den Betrag. Die Teile ergeben zusammen genau die Kosten des Budgets.

Alle Grenzen sind gesetzt. Kursgewinne, Zinsen und Dividenden stehen bewusst nicht dabei.

### Vorausschau

**„Wie bisher“** schreibt fort, was die App aus den vollen Monaten gelernt hat (mindestens drei): übliches Einkommen, Verträge in dem Monat, in dem sie fällig werden, üblicher Alltag und ein gleichmäßiger Anteil für Seltenes. Gelerntes heißt gemessene Mitte, kein lernendes Modell.

**„Mit den Vorschlägen“** zieht ab, was angehakt ist (`leversOf` in `pages/finance/ideas/levers-view.ts`): Gewohnheiten zur Hälfte, weil kaum jemand ganz verzichten will, Abos und Bankgebühren ganz, Verteuerungen zurück auf den Stand davor. Verträge zum Vergleichen fehlen, weil niemand weiß, was ein Wechsel bringt. Schon Vorgenommenes zählt bis zu 90 Tage als „schon vorgenommen“; danach steckt es in den Zahlungen selbst. Welche Häkchen gesetzt sind, merkt sich der Browser.

- **Bild:** oben „Wie bisher → Mit den Vorschlägen“ in Euro im Monat und der Unterschied im Jahr. Darunter Balken (`core/charts/group-bars`): grau die gemessenen Monate, gestreift der laufende, dann je Monat zwei Balken nebeneinander. Gestrichelt ist das Sparziel in Euro. Antippen nennt die Zahlen, eine Tabelle steht aufgeklappt darunter.
- **Farben:** Blau und Grün sind auch bei Farbfehlsichtigkeit getrennt (OKLab-Abstand ab 12, gerechnet mit der Simulation nach Machado); im Dunklen ist das Grün dafür heller als sonst. Reihenfolge und Legende sagen dasselbe ohne Farbe.
- **Spanne:** Je Monat acht von zehn Fällen, aus den eigenen Schwankungen. Nachgerechnet wird an früheren Monaten nur mit damals Bekanntem. Liegt weniger als erwartet darin, steht das sichtbar da.
- **Teure Monate:** Werden irgendwo Verträge für deutlich mehr fällig als sonst, sagt ein Satz, warum der Balken dort kürzer ist.
- **Nicht enthalten:** Gehaltserhöhungen, Weihnachtsgeld, neue Verträge, steigende Preise.

**Wohin mit dem freien Geld?** (`MoneySteps`, `steps`, unter „Wofür spare ich?“) verteilt das freie Geld Monat für Monat und nennt je Schritt Betrag, Beginn und voraussichtliches Ende: ein Monat Polster, Kredite ab 5 % Sollzins (der teuerste zuerst), Ziele mit Termin, volle Reserve, Ziele ohne Termin. Danach steht „Frei für dich“; wofür, entscheidet der Nutzer. Das Konzept sah die volle Reserve ganz vorn. Dann käme ein Urlaub in sechs Monaten nie an die Reihe, solange die Reserve wächst. Reihenfolge und 5 % sind gesetzt.

**Entfallen mit #142:** „Was kann daraus werden?“ und „Wege im Vergleich“ (Vermögen in 5 bis 30 Jahren aus eigenen Zahlen) sowie „Wie lege ich an?“ (Risikostufe und Aufteilung). Die gemessene Geschichte steht ohne jeden Bezug zur Person unter „Geldanlage verstehen“ ([33](33-geldanlage-verstehen.md)).

## 8. Was ist gerade wichtig, und wie war der Monat?

**Hinweise** (`Hints`, `HintService`, `pages/finance/hints`): höchstens drei, oben im Überblick und auf der Startseite. Diese Reihenfolge ist gesetzt:

1. Das Guthaben fällt voraussichtlich unter null; bloß möglich zählt nur für den laufenden und die zwei folgenden Monate, weil die Spanne später fast immer so weit reicht.
2. vielleicht doppelt bezahlt
3. Im letzten Monat kam deutlich weniger herein als sonst
4. eine seltene Abbuchung ab 100 € (bei 2.500 € Einkommen) in den nächsten 30 Tagen
5. teurer geworden in den letzten 120 Tagen
6. ein Ziel, das bis zum Termin nicht zu schaffen ist
7. übrige Vorschläge, ohne „vergleichen“ und „ging schon günstiger“: Was sich nur vielleicht lohnt, drängt sich nicht auf

**Jeder Hinweis führt genau zu seiner Ursache** (#170, `entryOf` und `queryFor` in `hint-view.ts`): Die Adresse nennt mit `eintrag=` den Vorschlag, den Vertrag, das Ziel oder den Monat. Die Seite springt dorthin, klappt ihn auf und hebt ihn hervor; siehe [34](34-bedienkonzept.md). Auch „Was war anders?“ im Rückblick klappt je Kategorie die Zahlungen auf.

Ausblenden gilt dauerhaft und an allen Stellen, an denen derselbe Hinweis steht; gleich danach lässt es sich zurücknehmen. Eine neue Preiserhöhung oder ein neuer Termin meldet sich wieder.

**Startseite** (`finance-tile`): freies Geld, Stand der Sparrate im laufenden Monat, letzter voller Monat, Hinweise. Ohne Bank steht dort der Weg zum Verbinden, dazu nur, was aus Buchungen folgt.

**Monat wählen unter „Ausgaben“** (#178, ausdrücklicher Wunsch): Die Karte mit den Kategorien hat eigene Pfeile und den Schalter „Ein Monat“ oder alle gezeigten Monate. Niemand muss wissen, dass die Säulen darüber dasselbe steuern. Der gewählte Monat bleibt gemerkt (`ownMonth`), während alle zusammen zu sehen sind (`all`); ein zweiter Tipp auf dieselbe Säule ändert nichts.

**Rückblick** (`review-view.ts`, `?ansicht=monat`), seit #177 neu aufgebaut:

1. **Ein Satz** (`headlineOf`): was übrig blieb, der Abstand zum Üblichen und, nur wenn es eindeutig ist, was den Ausschlag gab. Eindeutig heißt: Eine Kategorie oder das Einkommen erklärt mindestens die Hälfte des Abstands.
2. **Drei Zahlen** (`figuresOf`): Eingenommen, Ausgegeben, Übrig, jede mit dem Abstand zum Üblichen. Mehr auszugeben ist nie grün.
3. **Übrig je Monat:** bis zu zwölf Säulen, Antippen wählt den Monat.
4. **Was war anders?** Balken von der Mitte aus, rechts mehr, links weniger als üblich, dazu Verträge, die neu, beendet oder teurer sind. Aufklappen zeigt die Zahlungen.
5. **Größte einzelne Ausgaben** ohne Verträge, mit dem Weg zu allen Ausgaben dieses Monats.

Üblich ist die Mitte von bis zu zwölf vollen Monaten davor, mindestens drei. Als anders gilt eine Kategorie ab 15 € und 20 %. „Neu“ heißt ein Vertrag nur, wenn eine frühere Zahlung in den Umsätzen zu sehen gewesen wäre. Der Rückblick rechnet allein aus `/api/finance/spending` und speichert nichts.

### Wie war das Jahr? (#190)

`pages/finance/year-review`, `?ansicht=jahr`, gerechnet im Browser aus den Monaten, die ohnehin geladen sind: ein Satz, eingenommen, ausgegeben und übrig (mit Schnitt im Monat), bester und schwächster Monat, die Kategorien und ab zwei Jahren eine Tabelle aller Jahre. Die Pfeile blättern.

- Es zählen nur volle Monate mit verbundener Bank. Wie viele es sind, steht im Satz.
- **Verglichen werden nur gleiche Monate** beider Jahre, mindestens drei. Ein angefangenes Jahr sähe sonst sparsam aus, und ein teurer Dezember verschöbe das Bild.
- „Nicht zugeordnet“ steht am Ende und gilt nie als Veränderung: Es sagt nichts darüber, wofür mehr ausgegeben wurde.

## 9. Eigene Frage an eine KI

Unterseite „KI fragen“ (`?ansicht=frage`, `money-ai`, `MoneyAiService`). **Ausgeschaltet als Vorgabe** (ausdrücklicher Wunsch): Ohne Einwilligung geht nichts hinaus, und die App fragt nie von selbst.

**Einwilligung**
- Ein eigenes Häkchen im Fenster „KI“ (#171), nie vorbelegt, daneben aufklappbar, was hinausgeht, samt genauem Text. Es lässt sich beim Einschalten der KI setzen oder später. Die Seite selbst hat keine Einrichtung mehr.
- Sie gilt für genau einen Empfänger und eine Fassung des Textes (`MoneyAiService.Terms`, zurzeit 4). **Wird mehr oder anderes gesendet oder ändert sich der Einwilligungstext, muss die Fassung erhöht werden**; dann gilt die alte nicht mehr. Fassung 4 nennt Google als einzigen Empfänger und die Namen unbekannter Läden.
- Mit „Ausschalten“ endet sie sofort. Geprüft wird beim Absenden und noch einmal unmittelbar vor dem Senden. Bereits Gesendetes lässt sich nicht zurückholen; das steht dabei.
- Der Schlüssel ist derselbe wie bei der Prognose ([13](13-ki-analyse.md)). Ein hinterlegter Schlüssel ist keine Einwilligung.

**Was mit einer Frage gesendet wird** (`MoneyBrief`, der einzige Weg für eigene Zahlen)
- Gerundete Beträge, zwei Stellen genau: Einkommen, feste Kosten, Alltag, freies Geld; Ausgaben und Verträge nur als Summe je Art; Reserve; Sparziele ohne Namen; teure Kredite; die Schätzung des Guthabens; Auffälligkeiten als Summe. Unbekanntes heißt „unbekannt“, nie 0.
- **Kein Vermögen und keine Geldanlage** (seit Fassung 3, #142): Aufteilung, Risikostufe, Handelsgebühren, Funding und Steuerhinweise gehen nicht mehr hinaus, und der Auftrag verbietet der KI Empfehlungen zu Anlagen, Versicherungen und Steuern. Wer vorher eingewilligt hatte, wird neu gefragt.
- **Nie:** Namen von Händlern, Banken, Konten und Zielen, Verwendungszwecke, Kontonummern, einzelne Zahlungen, einzelne Coins und Wertpapiere. Gesundheit, Bildung und Kinder, Ämter und Unklares stecken namenlos in „Übriges“.
- Die Frage geht so hinaus, wie sie geschrieben ist. IBAN, Kartennummern, geheime Schlüssel und E-Mail-Adressen weist der Server ab; Namen erkennt er nicht, deshalb der Hinweis am Feld.
- Gesendet wird nur, was zu sehen war: Der angezeigte Text trägt ein Kennzeichen (`mark`). Haben sich die Zahlen geändert, lehnt der Server ab und zeigt den neuen Text.

**Antwort**
- Keine Websuche: Die Zahlen gelangen so nicht in Suchanfragen. Die KI soll daher keine Zinssätze, Preise, Fristen oder Gesetze als Tatsache nennen, auch keine bestimmten Wertpapiere oder Anbieter.
- Beträge, die weder in den Daten noch in der Frage stehen, markiert die App als „von der KI selbst gerechnet, bitte nachprüfen“.
- Die letzten 30 Antworten liegen verschlüsselt auf dem eigenen Rechner, jeweils mit dem gesendeten Text, und lassen sich löschen.

**Unbekannte Läden zuordnen** (#171, `ShopSorting`, `UnknownShops`, `pages/finance/shop-sort` unter „Was war das?“)
- Freiwillig: Alles, was die App selbst erkennt, geht ohne KI, und jede Zuordnung geht weiter von Hand. Die KI hilft nur bei Läden, die in keiner Markenliste stehen, gleich in welchem Land, seit #175 auch dort, wo die App nur etwas vermutet.
- Gesendet werden nur nummerierte Namen, alle in einer Anfrage, höchstens 150, nach dem Alphabet: keine Beträge, Tage oder Häufigkeit. Nummern fallen weg. Nach Menschen, Praxen, Kanzleien, Kirchen, Vereinen und Zahlungsdiensten fragt die App nie, sie könnten etwas über den Nutzer verraten.
- **Jeder Name nur einmal.** Auch was die KI nicht kannte, merkt sich die App und fragt nicht wieder; dann gilt weiter die Einschätzung der App.
- Die Antwort steht als eigene Herkunft da (`CategoryBasis.Ai`). Eine eigene Wahl des Nutzers und die Marken der App gehen immer vor.
- Nur mit nachgestellten Antworten geprüft. Wie viele Läden Gemini richtig zuordnet, ist nicht gemessen.

**Bedingungen von Google** (gelesen am 29.12.2026, jährlich prüfen; ändern sie sich, Text und `Terms` anpassen): Google verwendet Anfragen aus der EU, der Schweiz und dem Vereinigten Königreich auch bei kostenlosen Schlüsseln nicht zur Verbesserung seiner Produkte, protokolliert sie aber eine nicht genannte Zeit lang gegen Missbrauch.

## 10. Speicherung und Schnittstelle

- Tabelle `FinanceDocuments`: je Art ein verschlüsseltes Dokument (`IFinanceStore`). Bisher `category-rules`, `decisions` (Ausgeblendetes, angenommene Vorschläge), `plan` (eigenes Einkommen, Reserve, Ziele, Sparrate, eigene Angaben zu Gewohnheiten), `ai-consent` (Einwilligung) und `ai-answers` (Fragen und Antworten). Zahlungen werden dort nie abgelegt.
- `GET /api/finance/spending`: Monate, Zahlungen mit Kategorie und Grundlage, bekannt bis, dazu `saving` mit Sparrate je Monat und Vorschau (ohne Bank `null`); 204 ohne Zahlungen.
- `PUT /api/finance/saving-rate`: `percent` (1 bis 90) oder `eur`; ohne beides gilt die erkannte Gewohnheit, mit `off` kein Ziel. `POST /api/finance/habits` (`name`, `perMonth`), `DELETE /api/finance/habits/{id}`: eigene Angaben.
- `PUT /api/finance/categories`: `paymentId`, `category`, `all`, `name`. Ohne Kategorie gilt wieder, was die App erkennt; ohne `name` bleibt der eigene Name, leer nimmt ihn zurück.
- `PUT /api/finance/dismissed`: `id` (`regular:`, `raised:`, `double:`, `idea:`, `short:`, `due:`, `goal:`) und `dismissed`.
- `GET /api/finance/hints`: freies Geld, letzter voller Monat, höchstens drei Hinweise; antwortet immer, `bank` sagt, ob Bankumsätze da sind.
- `GET /api/finance/ideas`: Vorschläge, angenommene mit gemessener Ersparnis, ausgeblendete. `PUT /api/finance/accepted`: `id` und `accepted`; die Kosten als Ausgangspunkt bestimmt der Server.
- `/api/finance/ai`: `GET` Zustand und Antworten; `GET /input` der genaue Text mit Kennzeichen; `PUT`, `DELETE /consent` einwilligen, widerrufen; `POST /questions` (`question`, `mark`): 403 ohne Einwilligung, 409 bei geändertem Text oder laufender Frage; `DELETE /answers[/{id}]`. `GET`, `POST /shops`: unbekannte Läden samt genauem Text ansehen, zuordnen lassen (`mark`).
- `GET /api/finance/plan`: freies Geld, Reserve und Ziele; dazu `outlook` mit dem Guthaben der nächsten Monate, `steps` mit der Reihenfolge fürs freie Geld und `forecast` mit der Vorausschau der Sparrate; 204 ohne Bankumsätze. `refreshing`, solange Kontostände noch laden.
- `PUT /api/finance/plan`: `income` (ohne: gemessen) und `reserveMonths` (ohne: ermittelt). `PUT /api/finance/goals`, `DELETE /api/finance/goals/{id}`: Ziele, höchstens zwanzig.

## 11. Geprüft und offen

- Mit echten Kartenzahlungen geprüft: Jede mit Händlernamen bekam über den Branchencode eine Kategorie; offen blieben nur Gutschriften ohne Namen.
- Regelmäßiges: In den echten Kartenzahlungen fand die App das eine laufende Abo und nichts Falsches. Lastschriften, Gehalt und schwankende Beträge nur mit erfundenen Daten.
- Freies Geld, Reserve und Ziele nur mit erfundenen Daten geprüft, weil noch keine Bank verbunden ist.
- Vorschläge: Gebühren, Funding und einbehaltene Steuern mit einer Kopie echter Buchungen geprüft und getrennt mit SQL nachgerechnet; gemeldet wurde nur, was über den Grenzen lag. Verträge, Bankgebühren und gemessene Ersparnis nur mit erfundenen Daten.
- Sparrate, Anteile und Zuordnung an einer Kopie echter Bankumsätze durchgesehen: Gehalt, Sparen und Läden mit bekanntem Namen stimmten, PayPal und kleine örtliche Läden bleiben offen. Von den Gewohnheiten kam dort nur Fast Food vor; die übrigen sind nur mit erfundenen Umsätzen geprüft. Grenzen und Stufen sind gesetzt, nicht gemessen.
- Vorausschau der Sparrate und Reihenfolge fürs freie Geld nur mit erfundenen Daten geprüft. Wie gut die Vorausschau bei echten Monaten trifft, zeigt die App selbst an.
- Hinweise und Rückblick nur mit erfundenen Daten; mit der Kopie echter Buchungen erschien wie erwartet allein der Vorschlag zu Handelsgebühren.
- Die Spanne an 250 erfundenen Haushalten geprüft: 79,6 % von 1.425 nachgerechneten Prognosen lagen darin, gewollt sind 80 %. Echte Haushalte haben Sprünge, die niemand vorhersieht; dafür ist die eigene Nachrechnung da.
- Kommt später ein zweites Bankkonto dazu, fehlen dessen Umsätze in den Monaten davor; bis genug neue da sind, wirkt das freie Geld zu hoch oder zu niedrig.
- Fragen an eine KI: Text, Einwilligung und Ablauf mit nachgestellten Antworten geprüft, nie mit einem echten Schlüssel. Wie gut und wie teuer die Antworten sind, ist nicht bekannt; „wenige Cent“ ist geschätzt.
- Umsätze einer echten Bank liegen seit dem 29.12.2026 vor; was darüber hinaus nur mit erfundenen Daten geprüft ist, steht bei den einzelnen Punkten.
- Marken, eigene Namen und die Liste „Was war das?“ nur mit erfundenen Umsätzen geprüft. Wie viele echte Umsätze offen bleiben, ist nicht gemessen.
- Einschätzungen, Zahlungen an Menschen und geliehenes Geld nur mit erfundenen Umsätzen geprüft. Wie Menschen ihre Zwecke wirklich schreiben, ist angenommen.
- Der Branchencode beschreibt den Händler, nicht den Einkauf.
