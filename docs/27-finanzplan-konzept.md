# 27 – Konzept: Finanzplan, der persönliche Finanzassistent

**Stand 29.12.2026.** Das Konzept vergleicht die Vorgabe „Personal Finance Assistant“ (acht Phasen) mit dem, was die App schon kann, und legt fest, was übernommen wird, was anders gelöst wird, was nicht kommt und in welcher Reihenfolge.

Ziel: Die App beantwortet drei Fragen des Alltags, ohne dass man ein Haushaltsbuch führt. **Wohin geht mein Geld? Was kann ich mir leisten? Was bringt am meisten?**

## 1. Das Wichtigste in Kürze

1. **Ausgaben lassen sich schon heute zuordnen.** Der Export von Trade Republic nennt zu fast jeder Kartenzahlung Händler und Branchencode (MCC). Bisher nutzt die App davon nur den Betrag. Dafür braucht es weder Bankverbindung noch KI.
2. **Das Bild bleibt ohne Bankkonto lückenhaft.** Gehalt, Miete und Lastschriften stehen meist auf einem Girokonto. Eine Prognose nur aus Kartenzahlungen wäre falsch. Deshalb rechnet der Plan mit wenigen eigenen Angaben (Einkommen, feste Kosten) und ersetzt sie, sobald eine Bank verbunden ist.
3. **Es wird immer gesagt, worauf eine Zahl beruht:** angegeben, gemessen oder geschätzt. Fehlt etwas, gibt es keine Zahl statt einer falschen.
4. **Regeln zuerst.** Zuordnung, wiederkehrende Zahlungen, Prognose und Vorschläge sind nachrechenbare Funktionen. Eine KI darf später erklären, nie rechnen.
5. **Die App bewegt kein Geld.** Sie hat nur Leserechte, und das bleibt so. „Autopilot“ heißt hier: erinnern, vorrechnen, berichten.
6. **Vermögen und Steuer sind der Vorteil.** Andere Haushalts-Apps kennen weder Haltefristen noch Freigrenzen, Futures-Gebühren oder den Bestand auf Börsen. Die besten Vorschläge entstehen aus dieser Verbindung.

## 2. Was schon da ist und wiederverwendet wird

| Baustein | Woher | Verwendung |
|---|---|---|
| Kartenzahlungen, Bankumsätze | `CardPayment`, `IBankMoveStore` | Grundlage aller Ausgaben |
| Eigene Überweisungen erkennen | `CashFlow` (IBAN, gleicher Betrag in drei Banktagen) | dieselbe Regel, nicht noch einmal gebaut |
| Einnahmen, Ausgaben, Erträge je Monat | `CashFlow`, Bereich „Geldfluss“ | bleibt unter „Vermögen“; der Finanzplan geht ins Einzelne |
| Vermögen, Schulden, Kredite mit Rate | `WealthService`, `Possession`, `LoanPlan` | Reserve, Restschuld, feste Kosten |
| Gehalt | Lohnbelege der Steuererklärung (`WageDocumentService`) | Vorschlag für das Nettoeinkommen |
| Haltefristen, Freigrenzen, Verlustvortrag | Steuer-Engine | Steuerhinweise unter den Vorschlägen |
| Gebühren und Funding | Buchungen der Broker und Börsen | Kosten, die man leicht übersieht |
| Verschlüsselung, Hintergrundabrufe, Diagramme, Ansichten | `ISecretProtector`, `SingleRun`, `core/charts`, `view-tabs` | unverändert |

## 3. Was übernommen wird und was nicht

| Vorgabe | Entscheidung | Warum |
|---|---|---|
| Transaktionen kategorisieren, Korrekturen lernen | **ja**, mit Regeln: eigene Regel, Branchencode, Händlername | nachvollziehbar; eine Korrektur gilt sofort für alle Zahlungen dieses Händlers |
| Lernendes Modell | **nein** | rund zehn Zahlungen im Monat sind zu wenig, und niemand könnte den Fehler erklären |
| Wiederkehrende Zahlungen, Preiserhöhungen, Doppelzahlungen | **ja** | rechnet sich aus Abstand und Betrag |
| „Financial DNA“ | **klein**: Einkommen, feste Kosten, Reserve, Ziele, geschützte Bereiche | Ein langer Fragebogen veraltet und wird nicht ausgefüllt. Vermutungen über den Lebensstil bringen keine bessere Rechnung |
| Prognose der Liquidität | **ja**, mit Rückrechnung an den eigenen Monaten | wie bei den Kursprognosen: nur zeigen, was sich bewährt hat |
| Saisonale Muster | **erst ab zwei vollen Jahren** | vorher ist es Zufall |
| What-if | **ja** | beantwortet „kann ich mir das leisten?“ direkt |
| Günstigere Alternativen nennen | **nein, nur der Hinweis zum Vergleichen** | Dafür gibt es keine freie, verlässliche Quelle; erfundene Preise wären schlimmer als keine |
| Ersparnis gemessen statt nur versprochen | **ja** | die App sieht an späteren Zahlungen, ob sich etwas geändert hat |
| Verteilung des freien Geldes | **ja**, als Reihenfolge: Reserve, teure Schulden, nahe Ziele, langfristig anlegen | feste, erklärbare Regel. Seit #142 endet die Reihenfolge bei „frei für dich“ |
| Bestimmte Wertpapiere empfehlen | **nein** | Anlageberatung; außerdem fehlt jeder Beleg, dass es hilft. Auch keine Aufteilung nach Anlageklassen: Es gab sie von #135 bis #141, sie ist auf Wunsch des Nutzers entfernt ([32](32-konformitaet.md)) |
| Fragen in freier Sprache (KI) | **umgesetzt, ausgeschaltet als Vorgabe** (Abschnitt 6) | gerundete Summen gehen nur nach Einwilligung an einen fremden Dienst |
| Überweisen, kündigen, umschichten | **nein** | Zahlungen auszulösen braucht eine Zulassung oder Zugangsdaten zur Bank; beides ist ausgeschlossen ([26](26-aggregation-konzept.md)) |
| Hinweise dosieren | **ja**: höchstens drei zugleich, jeder lässt sich abstellen | sonst liest sie niemand |
| Kennzahl „Nutzerzufriedenheit“ | **nein** | eine Person, die es einfach sagt |

## 4. So sieht es für den Nutzer aus

Ein neuer Bereich **„Finanzplan“** zwischen „Vermögen“ und „Markt“, **eine Seite** mit höchstens vier Ansichten:

| Ansicht | Frage | Inhalt |
|---|---|---|
| Überblick | Wie stehe ich da? | freies Geld im Monat, Reserve in Monaten, Stand der Ziele, die drei wichtigsten Hinweise |
| Ausgaben | Wohin geht mein Geld? | Kategorien, Vergleich mit dem eigenen üblichen Monat, einzelne Zahlungen mit Korrektur, Abos |
| Planen | Was kann ich mir leisten? | Verlauf der nächsten zwölf Monate, Was-wäre-wenn, Ziele, Vermögen auf lange Sicht |
| Sparen | Was bringt am meisten? | Vorschläge mit Betrag im Jahr und Aufwand, erledigte mit gemessener Ersparnis |

- Eine Ansicht erscheint erst, wenn sie etwas zeigen kann.
- Erst Bild und Zahl, Rechenweg in `<details>`.
- Auf der Startseite kommt eine Kachel dazu, kein zweiter Überblick.

## 5. Bausteine

```
Quellen           Kartenzahlungen, Bankumsätze, eigene Angaben
  ↓
Payment           eine Zahlung mit Tag, Betrag, Händler, Branchencode, Quelle
  ↓
Categorizer       eigene Regel → eigene Überweisung → Branchencode → Händlername → „Nicht zugeordnet“
  ↓
Recurring         Abstand und Betrag → Abo, nächster Termin, Preiserhöhung
  ↓
Budget            Einkommen, feste Kosten, übliche Ausgaben → freies Geld, Reserve
  ↓
Forecast, Ideas   Verlauf mit Spanne, Vorschläge
```

- Alles unter `Application/Finance` als reine Funktionen, ohne Datenbank und Netz, mit Tests zuerst. `Api/Finance` lädt nur die Daten.
- **Zahlungen werden nie kopiert.** Sie entstehen bei jedem Aufruf aus den unveränderten Rohdaten. Gespeichert werden nur eigene Regeln, eigene Angaben und Entscheidungen zu Vorschlägen.
- **Verschlüsselt** liegen Händlernamen in Regeln, Einkommen, feste Kosten und Ziele, wie die Angaben der Steuererklärung.
- **Getrennt von der Steuer:** Nichts davon geht in Steuer, Haltefristen oder Report ein.
- **Herkunft jeder Zahl:** `Stated` (angegeben), `Measured` (gemessen), `Estimated` (geschätzt).

## 6. KI: nur mit Einwilligung

Grundsatz: An die KI gehen nur öffentliche Marktdaten, nie Bestand, Konten, Bankumsätze oder Angaben zur Person. Einzige Ausnahme sind Fragen zu den eigenen Finanzen. Der Nutzer hat das am 29.12.2026 entschieden: „allerdings muss ich als nutzer einwilligen und die funktion soll nicht standardmäßig aktiv sein.“

Die häufigen Fragen beantwortet die App weiter ohne KI, auf dem eigenen Rechner. Für alles andere gilt: ausgeschaltet als Vorgabe, eigener Schlüssel, nur gerundete Summen je Kategorie, keine Händler, Kontonummern oder Namen, der genaue Text vor dem Senden sichtbar, gerechnet wird weiter in der App.

## 7. Etappen

Jede Etappe ist für sich nützlich, getestet und dokumentiert, bevor die nächste beginnt.

| Etappe | Ergebnis | Vorgabe |
|---|---|---|
| **1. Wohin geht mein Geld?** (umgesetzt, siehe `docs/28-finanzplan.md`) | Bereich „Finanzplan“, Kategorien aus Branchencode und Händler, Korrekturen als Regeln, Vergleich mit dem üblichen Monat | Phase 2, 3, 8 |
| **2. Was läuft regelmäßig?** (umgesetzt) | Abos und feste Kosten, nächste Abbuchung, Preiserhöhungen, mögliche Doppelzahlungen | Phase 2, 4, 7 |
| **3. Wie viel ist frei?** (umgesetzt) | wenige eigene Angaben, freies Geld im Monat, Reserve in Monaten, Ziele | Phase 2, 3, 5 |
| **4. Was kann ich mir leisten?** (umgesetzt) | zwölf Monate voraus mit Spanne und Rückrechnung, Was-wäre-wenn | Phase 3 |
| **5. Was bringt am meisten?** (umgesetzt) | Vorschläge aus Abos, Gebühren, Funding, Zinsen und Steuer; gemessene Ersparnis; dauerhaft abstellbar | Phase 4 |
| **6. Vermögen aufbauen** (umgesetzt; seit #142 nur noch die Reihenfolge, statt des langen Verlaufs die Sparrate „Vorher / Nach Optimierungen“) | Reihenfolge für freies Geld | Phase 5 |
| **7. Hinweise und Monatsbericht** (umgesetzt) | drei wichtigste Hinweise, Kachel auf der Startseite, Rückblick je Monat | Phase 6, 7 |
| **8. Fragen an die KI** (umgesetzt) | eigene Frage mit gerundeten Summen, nur nach Einwilligung, jederzeit widerrufbar | Phase 6 |

**Daneben sinnvoll:** Bankumsätze per Datei im Standardformat CAMT.053, für alle, die keine Bank verbinden wollen.

**Voraussetzung (Vorgabe des Nutzers):** Die Beratung setzt verbundene Bankkonten voraus. Ohne sie steht das Verbinden als erster Schritt da, und Einkommen, freies Geld und Prognose bleiben weg. Vorschläge, die allein aus Buchungen folgen (Gebühren, Funding, Steuer), stehen schon vorher da.

## 8. Grenzen

- Ohne Bankkonto fehlen Gehalt, Miete und Lastschriften; die App sagt das und nennt keine Sparquote.
- Bargeld endet beim Abheben. Wofür es ausgegeben wurde, weiß die App nicht.
- Der Branchencode beschreibt den Händler, nicht den Einkauf: Eine Tankstelle verkauft auch Brötchen. PayPal und ähnliche Dienste verdecken den Händler oft.
- Die App ersetzt weder Anlageberatung noch Steuerberatung.
