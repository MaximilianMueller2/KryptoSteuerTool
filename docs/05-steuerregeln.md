# 05 – Steuerregeln

Stand: 20.10.2026. Die App ersetzt keine Steuerberatung. Dieses Kapitel beschreibt, **was die Steuer-Engine rechnet**, mit Rechtsgrundlage,
Beispiel und Testverweis. Alle Regeln liegen im Projekt `TaxEngine` (reine Logik, keine Datenbank). Die Rechtsgrundlagen sind Gesetzestexte
und das BMF-Schreiben vom 06.03.2025; ich konnte sie in der Entwicklungsumgebung nicht online abrufen, sie stehen so im Prompt-Katalog
und im Gesetzestext, wie ich ihn kenne. **Vor der Abgabe prüfen oder mit einer Beraterin klären.**

## Regelsätze (`Rules/RuleSetCatalog.cs`)

Jeder Parameter hat Gültigkeit (ab/bis Veranlagungszeitraum), Rechtsgrundlage, Quelle und steht als JSON im Snapshot des Berechnungslaufs.

| Regelsatz | Parameter | Wert | Gültig | Rechtsgrundlage |
|---|---|---|---|---|
| `DE-23EStG` 2026.1 (geltendes Recht) | Haltefrist | 1 Jahr | immer | § 23 Abs. 1 Satz 1 Nr. 2 EStG |
| | Freigrenze § 23 | 600 EUR | bis VZ 2023 | § 23 Abs. 3 Satz 5 EStG |
| | Freigrenze § 23 | 1.000 EUR | ab VZ 2024 | § 23 Abs. 3 Satz 5 EStG |
| | Freigrenze § 22 Nr. 3 | 256 EUR | immer | § 22 Nr. 3 Satz 2 EStG |
| `DE-Reform-2027-Entwurf` 2026-09-08 (Entwurf, **nicht beschlossen**) | Abgeltungsteuer | 25 % | ab 2027 | Referentenentwurf vom 08.09.2026 |
| | Solidaritätszuschlag | 5,5 % (26,375 % gesamt) | ab 2027 | § 4 SolzG |
| | Sparer-Pauschbetrag | 1.000 / 2.000 EUR | ab 2027 | § 20 Abs. 9 EStG |

**Reform-Schalter** („Reform 2027 anwenden“, Standard **aus**): Solange er aus ist, wird alles nach § 23 gerechnet. Jedes Lot trägt trotzdem schon sein
Regime (Alt/Neu), damit ein späteres Einschalten nur eine Neuberechnung ist. Ein Wechsel erzeugt eine Warnung im Report (geplant, P25).

## Haltefrist und Stichtage (`Time/HoldingPeriod.cs`, `Time/BerlinTime.cs`)

- Fristberechnung nach §§ 187, 188 BGB auf Kalendertagen **in Europe/Berlin**. Die Frist endet mit Ablauf des Jahrestags; steuerfrei ist ein Verkauf ab dem Tag danach.
  - Kauf 15.03.2025 → Frist endet 15.03.2026 → steuerfrei ab **16.03.2026**.
  - Kauf 29.02.2024 → Frist endet 28.02.2025 → steuerfrei ab **01.03.2025**.
- Fristbeginn ist der Vertragsabschluss (Zeitstempel des Trades), nicht die Gutschrift.
- Berliner Zeit ist eigenständig implementiert (EU-Sommerzeit-Regel), nicht von der Zeitzonendatenbank des Systems abhängig; der Test vergleicht sie stündlich von 2023 bis 2029 mit der Systemdatenbank.
- **Regime-Tag je Lot:** *Neu*, wenn die Anschaffung (Berliner Datum) am oder nach dem 01.01.2027 liegt **und** das Asset ein Tauschkryptowert ist (Standard: alle Krypto und Stablecoins; Ausnahmen konfigurierbar). Sonst *Alt*.
- Tests: `HoldingPeriodTests`, `BerlinTimeTests`; Golden 01, 02, 03, 12, 13.

## Lots und Verbrauchsfolge (`Engine/TaxCalculator.cs`)

- Jeder **Zugang** (Kauf, Tausch, Staking, Airdrop, Bonus, Transfer-Eingang) erzeugt ein Lot mit Anschaffungszeitpunkt und Kosten in EUR.
- Jeder **Abgang** verbraucht Lots **FIFO je Konto** (Wallet/Börse) und erzeugt je verbrauchtem Lot einen Disposal-Datensatz (Teilverbrauch möglich). Erlös, Kosten und Gebühren werden nach Menge verteilt.
- Alternative **Durchschnittsmethode** (gleitend): die Menge wird anteilig aus allen Lots entnommen, Kosten je Einheit = Durchschnitt; vor jeder Entnahme werden alle Restkosten nach Menge auf die Lots verteilt ([ADR 0004](adr/0004-durchschnitt-je-stueck.md)). Die Methode ist hinter einer Schnittstelle austauschbar und muss für ein Jahr stetig bleiben.
- Reihenfolge von Alt- und Neu-Lots im selben Konto konfigurierbar (Standard FIFO, also Alt zuerst; Alternative „Neubestand zuerst“), weil der Entwurf das nicht abschließend regelt.
- **Negative Bestände** stoppen die Berechnung für dieses Asset und erzeugen einen Befund; es wird nie mit 0 EUR Kosten weitergerechnet. Spätere Buchungen des Assets werden übersprungen und gemeldet (*AssetBlocked*).
- **Deterministisch:** Sortierung nach Zeitstempel, dann externer ID, dann ID. Gleiche Eingabe ergibt gleiches Ergebnis, auch bei anderer Reihenfolge der Eingabe.
- Tests: Golden 04, 15, 17; Property-Tests (`LotInvariantProperties`): Summe der Lot-Restmengen = Bestand je Konto zu jedem Zeitpunkt, Kostenerhaltung, Mengen- und Erlösverteilung, Reihenfolge-Unabhängigkeit.

## Tausch, Stablecoins, Wrapping, Gebühren

- **Krypto → Krypto, Krypto → Stablecoin, Bezahlen mit Krypto:** Abgang zum EUR-Marktwert (Veräußerungspreis), Zugang des erhaltenen Assets zum selben Wert. Maßgeblich ist der Kurs des **Erhaltenen**; fehlt er, der Kurs des Hingegebenen (BMF-Schreiben vom 06.03.2025). Fehlt beides: Befund, nie 0 EUR. Tests: Golden 05; `Bezahlen_mit_Krypto_*`.
- **Wrapping/Unwrapping** (BTC↔WBTC, ETH↔WETH, Liquid-Staking-Token): Standard = Tausch mit neuer Frist (BMF-Schreiben vom 06.03.2025, Rn. 55). Test: Golden 11. *Konfigurierbar je Asset-Paar ist als Einstellung vorbereitet (`WrappingNotATaxEvent`), aber noch nicht in der Berechnung verdrahtet.*
- **Gebühren:** Kaufgebühren in EUR erhöhen die Anschaffungskosten; Verkaufsgebühren mindern den Erlös (Gebührenanteil je Disposal). Gebühr im erhaltenen Coin mindert die Lot-Menge; im hingegebenen Coin erhöht sie die verbrauchte Menge; in einem **dritten Coin** (z. B. BGB) ist sie ein eigener Abgang dieses Coins, dessen Marktwert die Kosten bzw. den Erlös beeinflusst. Ist die Herkunft dieses dritten Coins offen, wartet nur er; der Handel selbst zählt, weil der Wert der Gebühr feststeht. Fehlt ihr Kurs, warten alle beteiligten Coins. Tests: Golden 10, `Gebuehr_*`, `BookingFeeTests`.
  Beim **Bezahlen** gelten dieselben Regeln. Eine Gebühr auf einen **Zufluss** (etwa Staking) mindert den Bestand, aber nicht die Einnahme; sie kann als Werbungskosten angegeben werden.
  Kaufgebühren werden je Lot als `AcquisitionFeeEur` mitgeführt (auch eine Gebühr im gekauften Coin, bewertet zum Kaufpreis), wandern bei Transfers anteilig mit
  und erscheinen je Veräußerung als „davon Kaufgebühren“. Sie sind bereits in den Anschaffungskosten enthalten, werden also nicht doppelt abgezogen. Tests: `FeeTests`.
- **Dust, Convert und Kleinstbeträge** werden wie Tausch behandelt (Typ `Trade`).

## Transfers zwischen eigenen Konten (`Engine/TransferMatcher.cs`)

- Auszahlung (TransferOut/Withdrawal) und Eingang (TransferIn/Deposit) werden über Asset, Menge minus Netzwerkgebühr (Toleranz 2 %) und Zeitfenster (Standard 48 h) gepaart; jede Zuordnung hat eine Konfidenz, unter der Mindest-Konfidenz (Standard 0,6) wird nicht gepaart, sondern ein Vorschlag gemeldet. (Es gibt noch keine Transaktions-Hash-Zuordnung, weil die Importer den Hash nicht liefern.)
- Ein Transfer ist **steuerneutral**: die Lots wandern mit ursprünglichem Anschaffungsdatum und Kosten ins Zielkonto, das sie nach Anschaffungsdatum einreiht. Test: Golden 06.
- **Netzwerkgebühr** (Menge Auszahlung minus Eingang): Option (a, Standard) Abgang ohne Erlös, steuerlich neutral markiert und im Report gesondert ausgewiesen mit Hinweis „mit Berater klären“; Option (b) Abgang mit Erlös in Höhe des Marktwerts (Veräußerung). Eine Gebühr am Eingang mindert, was ankommt; eine Gebühr in einem **anderen Coin** (etwa Ether für einen Token) geht vom Bestand dieses Coins ab. Tests: Golden 06, `Netzwerkgebuehr_*`.
- **Paare:** Die Freigrenzen nach § 23 und § 22 Nr. 3 gelten je Person, auch bei Zusammenveranlagung; nicht Genutztes geht nie auf die andere Person über. Mehr in [08](08-steuererklaerung.md).
- **Über Silvester:** Geht ein Transfer im alten Jahr los und kommt bis 48 Stunden später im neuen an, gilt er im alten Jahr als Transfer (`TaxEngineInput.Arrivals`). Die Coins stehen am Jahresende schon beim Zielkonto, der Report nennt den Tag der Ankunft. Andere Eingänge des neuen Jahres bleiben ohne Wirkung. Tests: `Coins_die_ueber_Silvester_*`, `Ein_Transfer_ueber_Silvester_*`.
- **Ohne Gegenstück:** Eine Auszahlung bleibt im Quellkonto (Befund *UnmatchedTransferOut*, Nutzer entscheidet: eigenes externes Konto, Verkauf außerhalb, Schenkung, Verlust). Ein Eingang erzeugt kein Lot, weil Datum und Kosten fehlen (*UnmatchedTransferIn*). Test: Golden 18.

## Laufende Einkünfte, § 22 Nr. 3 EStG

- Staking, Lending, Zinsen, Bonus/Referral und Airdrops **mit** Gegenleistung: Einnahme = EUR-Marktwert im Zuflusszeitpunkt; zugleich Anschaffung (Lot mit diesen Kosten, Frist beginnt mit dem Zufluss).
- Airdrop **ohne** Gegenleistung (Standard): Einnahme 0, Kosten 0, Frist beginnt mit dem Zufluss; je Airdrop über die Einstellung klassifizierbar.
- **Hard Fork, DeFi, Umstellung:** Der Report führt sie unter „Besondere Vorgänge“ (Vermerk der Quelle, Spalte `note` der Vorlage). Beim Hard Fork teilt die App die Anschaffungskosten des
  ursprünglichen Coins nicht auf, sondern führt den neuen Coin wie einen Airdrop mit Kosten 0. DeFi folgt der Buchungsart: Token gegen Token ist ein Tausch.
- Jahressumme abzüglich Werbungskosten (Eingabe): Freigrenze **256 EUR** (unter 256 steuerfrei, sonst voll). Test: Golden 07.
- Mining oder Validator-Betrieb erzeugt einen Hinweis (möglicherweise gewerblich, außerhalb des Umfangs).
- Unter dem Reform-Regelsatz zählen Einkünfte mit Regime Neu zum Kapitalertrags-Topf.
- *Noch nicht umgesetzt:* Bewertung zum Claiming-Zeitpunkt (BMF-Vereinfachungsregel) als Einstellung.

## Jahresergebnis § 23 und Verlustverrechnung (`Engine/YearlyAggregator.cs`)

- Gewinne und Verluste der Disposals **innerhalb der Frist**, je Asset und Konto aufgeschlüsselt; Disposals nach Fristablauf werden vollständig aufgelistet, aber als steuerfrei ausgewiesen („steuerfrei nach Frist“).
- **Freigrenze:** Gesamtgewinn (Disposals plus Eingabe „andere private Veräußerungsgeschäfte“, z. B. Gold) unter 1.000 EUR (ab VZ 2024) → steuerfrei; ab 1.000 EUR ist der **gesamte** Betrag steuerpflichtig (Freigrenze, kein Freibetrag). Tests: Golden 08a (999,99) und 08b (1.000,00).
- **Verlustvortrag** (Eingabe aus dem Bescheid über die gesonderte Feststellung): bei Gesamtverlust wächst der Vortrag um den Verlust; bei Gewinn über der Freigrenze wird er bis zur Höhe des Gewinns verrechnet. Tests: Golden 09a, 09b.
  *Annahme:* Die Freigrenze wird auf den Gesamtgewinn **vor** Abzug des Verlustvortrags geprüft; bleibt der Gewinn darunter, bleibt der Vortrag unverändert erhalten. Bitte mit Beraterin bestätigen.
- Verluste aus Krypto-Veräußerungen sind nur mit Gewinnen aus privaten Veräußerungsgeschäften verrechenbar.
- **Verlustvortrag aus den Daten** (`TaxRunService.LossCarryAsync`, `POST /api/tax/loss-carry`): Ab dem ersten Jahr mit Buchungen wird jedes Vorjahr mit
  denselben Einstellungen gerechnet (eine Berechnung bis zum Ende des Vorjahres; Veräußerungen hängen nicht von späteren Buchungen ab) und der Vortrag
  mit derselben Logik wie oben fortgeschrieben, beginnend bei 0. Gibt es für ein Vorjahr einen gespeicherten Krypto-Report, kommen „andere private
  Veräußerungsgeschäfte“ und – wenn größer 0 – der dort eingetragene Vortrag zu Jahresbeginn aus ihr (z. B. aus einem Feststellungsbescheid für die Zeit
  vor den Daten). Offene Befunde der Vorjahre werden mitgezählt. Tests: `LossCarryAndNonCryptoTests`.
  *Nicht berücksichtigt:* Verlustrücktrag ins Vorjahr (§ 10d Abs. 1, auf den man verzichten kann) und Verluste aus Jahren ohne Daten. Maßgeblich ist der
  Feststellungsbescheid; der Wert ist nur ein Vorschlag.

## Futures, Termingeschäfte

Auch in Euro, Dollar oder einem Coin abgerechnete Futures zählen; reine Gebühren in einer Landeswährung ohne Futures-Bezug nicht.

- Das Ergebnis hat **keine Haltefrist** und zählt nicht zur Freigrenze nach § 23. Realisierter Gewinn/Verlust, Funding, Gebühren und Liquidationen werden je Buchung mit dem EUR-Kurs des Buchungstags (USDT, USD oder Coin → EUR) umgerechnet und je Steuerjahr summiert. Test: Golden 16.
- Steuersatz für das Ergebnis: 25 % und 5,5 % Soli darauf (zusammen 26,375 %), gegebenenfalls Kirchensteuer, nach Abzug des Sparer-Pauschbetrags von 1.000 € (Paare 2.000 €).
- Fehlt der Kurs, entsteht **eine** Sammelmeldung je Coin mit Anzahl und Zeitraum; diese Buchungen fehlen dann in der Summe (nie 0 EUR).
- Zuordnung: Einkünfte aus Kapitalvermögen (Termingeschäfte), Ausweis in **Anlage KAP**, getrennt von § 23. Bei ausländischen Anbietern ohne Steuerabzug ist der Eintrag in der Anlage KAP nötig.
  Die frühere Verlustverrechnungsgrenze von 20.000 € für Termingeschäfte ist durch das Jahressteuergesetz 2024 in allen noch offenen Fällen entfallen; die App wendet keine Beschränkung an. Die Einordnung von Krypto-Futures als Termingeschäfte vor Abgabe mit einer Beraterin klären.
- **Der Bestand folgt** ([ADR 0005](adr/0005-futures-aendern-den-bestand.md), Test: Golden 20): Futures werden in Coins abgerechnet. Je Konto, Coin und Berliner Tag zählt die Summe aus Gewinn, Verlust, Gebühren und Funding (`SettleFutures`). Ein Plus ist
  eine Anschaffung zum Tageskurs (`LotKind.Futures`), ein Minus ein Abgang zum Marktwert nach FIFO, Ergebnis nach § 23. Das ist eine Übertragung der Regel „Bezahlen mit Krypto ist eine Veräußerung“, keine ausdrückliche Aussage der Finanzverwaltung. Bis Dezember 2026 blieben die Coins im Bestand stehen,
  die App zeigte dadurch zu viel USDT.
- **Reicht der bekannte Bestand eines Stablecoins nicht,** entsteht ein Hinweis je Coin und Jahr (`FuturesUncovered`), der nichts anhält und nicht als offener Punkt zählt. Meist fehlt dann der ältere Export. Bei anderen Coins fragt die App nach der Herkunft. Fehlt ein Abgang laut Kontostand der Datei, heißt der Hinweis `MissingFutures`; diese Coins verlassen den Bestand ohne Gewinn oder Verlust.
- **Eine Lücke ist nur, was keine Quelle erklärt** (#187, `BitgetAreas.Walk`): Jede Buchung ist nur einmal gespeichert, teils aus dem Abruf, teils aus der Datei. Die Prüfung nimmt deshalb beide, ordnet sie nach ihrer Nummer und nicht nach der Uhrzeit (die Datei nennt ganze Sekunden, der Abruf Millisekunden) und lässt Abweichungen innerhalb von zehn Sekunden sich aufheben.
  Vorher galten Buchungen derselben Sekunde als fehlend: viele falsche Hinweise und winzige falsche Abzüge vom Bestand.
- **Ein Hinweis je Konto, Coin und Jahr** (`ReviewFinding.Spans`), die einzelnen Stellen stehen zum Aufklappen darunter. Gezeigt wird er nur im geprüften Jahr.
- Hinweis zur Methode: Die Summe der Futures-Buchungen ist die Veränderung des Futures-Kontos; interne Umbuchungen (Transfers Spot ↔ Futures, Margin-Umverteilung) sind nicht steuerrelevant und werden ignoriert.
- **Abgerechnet in einem Coin** (z. B. Bitcoin): Gewinn und Verlust zählen zum Tageskurs. Für den Bestand gilt dasselbe wie bei USDT.

## Fremde Währungen

Käufe und Verkäufe gegen Dollar oder eine andere Währung zählen wie gegen Euro, umgerechnet mit dem EZB-Kurs des Tages; Gebühren ebenso. Test: Golden 19.

- Führt die EZB eine Währung nicht, fragt die App nach dem Kurs.
- **Nicht berechnet:** Kursgewinne der Währung selbst (Dollar gekauft und später teurer zurückgetauscht) und Zinsen in fremder Währung. Zinsen und Gutschriften bei Kraken Futures stehen dafür zur Prüfung an.

## Reform-Entwurf 2027 (nicht beschlossen)

Nur wenn der Schalter an ist, für Lots mit Regime Neu: keine Haltefrist, Einkünfte aus Kapitalvermögen, 25 % + 5,5 % Soli (26,375 %), Sparer-Pauschbetrag 1.000 / 2.000 EUR (Einzel-/Zusammenveranlagung), Kirchensteuer optional (noch nicht berechnet). Alt-Lots bleiben im alten Recht.
Tests: Golden 13a/13b (Stichtag), 14a/14b (Alt und Neu in einer Wallet).

## Befunde (Review-Queue)

Die Engine meldet, was sie nicht sicher rechnen kann: fehlender Kurs, negativer Bestand, Transfers ohne Gegenstück, Buchungen mit Status `NeedsReview`, nicht unterstützte Assets, Schenkungen (brauchen Angaben des Vorbesitzers), Mining-Hinweis. Ein Jahr sollte erst als „final“ gelten, wenn die Befunde gelöst sind (P11).

## Golden Tests (P19) und ADR

`tests/TaxEngine.Tests/Golden/` enthält **23 Szenarien** als JSON (Eingabebuchungen und erwartetes Ergebnis) mit der Hand-Rechnung als Markdown daneben:
01 Kauf/Verkauf in 1 Jahr, 02 nach 1 Jahr + 1 Tag, 03 am Jahrestag, 04 Teilverkauf über drei Lots (FIFO), 05 Tausch BTC→ETH→USDT, 06 Transfer mit Gebühr, 07 Staking, 08a/b Freigrenze,
09a/b Verluste und Vortrag, 10 Gebühr in drittem Coin, 11 Wrapping, 12 Schaltjahr, 13a/b Stichtag 2027 mit Reform AUS/AN, 14a/b Alt-/Neu-Lots, 15 Negativer Bestand, 16 Futures,
17 Durchschnittsmethode, 18 Transfer ohne Gegenstück und fehlender Kurs, 19 Kauf und Verkauf gegen US-Dollar, 20 Futures-Verlust, der in Coins bezahlt wird. Die Golden Tests laufen in der CI. Eine Änderung des erwarteten Ergebnisses braucht einen ADR ([ADR 0003](adr/0003-golden-tests.md)).
Die Zeilenabdeckung der TaxEngine liegt bei 99 % (CI-Mindestwert 95 %).

## Anfangsbestand

Beginnt der Export erst nach den ersten Käufen, nennt er trotzdem die Menge, die schon da war. Ohne diesen Bestand sähe jeder Verkauf daraus wie „mehr verkauft als vorhanden“ aus.

- **USD-Stablecoins** setzt die App ohne Rückfrage zum EZB-Kurs des ersten bekannten Tags an; Gewinne daraus sind nur Währungsschwankungen.
- **Andere Coins:** Die App fragt, sobald der Coin das erste Mal verkauft, getauscht oder übertragen wird. Antworten: Kurs des ersten bekannten Tags, Kaufdatum (dann zählt der Kurs
  dieses Tages), Betrag oder beides.
- Ohne Kaufdatum beginnt die **Haltefrist** erst am ersten bekannten Tag. Das ist die vorsichtige Lesart: Früher gekauft waren die Coins sicher, nachweisen lässt es sich aus den Daten nicht.
- Der angesetzte Wert ist eine **Schätzung bzw. eigene Angabe** und steht so im Report (Abschnitt „Bestände ohne Kaufbeleg“, Einzelaufstellung, Verfahrensdokumentation). Ob das Finanzamt sie
  anerkennt, entscheidet es im Einzelfall; ein älterer Export oder Kaufbeleg ist immer besser.
- Eine Angabe gilt für genau die Menge und den Zeitpunkt, für die sie gemacht wurde. Verschiebt ein älterer Export beides, fragt die App neu.

### Coins, die später ohne Kauf auftauchen

Auch mitten im Export können Coins dazukommen, deren Kauf nicht in der Datei steht. Die App behandelt sie wie einen Anfangsbestand mit eigenem Zeitpunkt (`OpeningBalance.Origin`):

| Herkunft | Woran erkannt | Verhalten |
|---|---|---|
| `BeforeExport` | Bestand vor der ersten Zeile | siehe oben |
| `OtherArea` | „Transfer in“ übersteigt die früheren „Transfer out“ desselben Coins | Frage, sobald die belegten Coins nicht reichen |
| `MissingRows` | Der Bestand laut Datei steigt zwischen zwei Zeilen ohne passende Buchung | wie oben; der Zeitraum steht in der Frage |
| `ReviewedBooking` | Buchung unbekannter Art, die als „Geprüft“ bestätigt wurde und Krypto gutschreibt | wie oben |
| `FuturesWallet` | Guthaben im Futures-Bereich laut Kontostand der Datei, das weder ein Übertrag noch ein Ergebnis erklärt (`BitgetAreas`) | wie `BeforeExport` |
| `FuturesLost` | Der Kontostand im Futures-Bereich sinkt ohne Buchung (negative Menge) | verlässt den Bestand ohne Gewinn oder Verlust, dazu ein Hinweis |
| `Unexplained` | Ein Verkauf braucht mehr Coins, als irgendeine Quelle nennt | eigene Angabe (Datum, Betrag) oder ausdrücklich 0 € Kaufpreis |

- Gefragt wird nur, wenn das Ergebnis davon abhängt: Belegte Käufe werden zuerst geprüft; reichen sie, bleibt der spätere Zugang ohne Folgen und ohne Frage.
- **0 €** setzt die App nie selbst an. Die Person kann es bei `Unexplained` bewusst wählen: Dann gilt der ganze Erlös als Gewinn, die für die Steuer ungünstigste Annahme.
- Es wird nur die fehlende Menge genau dieses Verkaufs ergänzt. Taucht später ein Export mit dem Kauf auf, entfällt die Annahme oder die Frage stellt sich neu.
- Bei USD-Stablecoins setzt die App nur `BeforeExport` und `FuturesWallet` selbst an.

- Nennt eine ältere Quelle desselben Kontos nur einen Teil des Bestands, bleibt der Rest als Zugang ohne Kauf stehen; früher galt dann alles als erklärt.

### Spur eines Coins

`GET /api/review/trail/{Buchung}/{Coin}` (`CoinTrailBuilder`) zeigt zu einem Abgang, für den Coins fehlen, jede Bewegung des Coins auf dem Konto: Menge, Bestand der Berechnung,
Bestand laut Datei und ob die Zeile mitzählt. Daraus nennt die App mögliche Herkünfte, passende Mengen (Abweichung bis 1 %) zuerst: Bestand vor dem Export, Zugang ohne Buchung oder aus
einem anderen Bereich, Einzahlung ohne Absender, nicht deutbare oder nur bestätigte Buchung, Abgang bzw. ausreichender Bestand auf einem anderen eigenen Konto. Die Spur ist reine
Anzeige: Sie ändert keine Buchung und rät keinen Kaufpreis. Auf der Seite „Prüfen“ öffnet sie „Woher kamen sie?“, samt Schritten zum Nachsehen.

Bitget gibt online nur 24 Monate heraus, Älteres nur über ein Support-Ticket (laut Hilfeseite, Stand Dezember 2026, aus Suchergebnissen übernommen; jährlich prüfen).

## Berechnungslauf und Kurse

- **Kursquellen** (`PriceFiller`), Quelle und Genauigkeit stehen je Kurs in der Datenbank und im Report:
  1. Handkurse gehen vor.
  2. USD-Stablecoins und fremde Währungen: EZB-Referenzkurs (Annahme: 1 Stablecoin = 1 USD).
  3. Andere Coins: Kurshistorie von Bitvavo, Bitget, Binance, Bybit und OKX, zuerst die Börse des Kontos. Minutenkerze, sonst Stunde, sonst Tag; notfalls der nächstliegende Kurs
     innerhalb von drei Tagen. Der Startpreis einer Börseneinführung zählt nicht als Kurs. Kurse in USDT werden mit dem EZB-Kurs umgerechnet. Bei einem Tausch genügt der Kurs einer Seite.
  4. Hat ein Coin nirgends mehr einen Kurs (z. B. FTM nach der Umstellung auf S), leitet die App ihn aus einem Tausch innerhalb von drei Tagen ab.
- Ein Coin-Kurs gilt höchstens eine Stunde neben dem Zeitpunkt der Buchung, ein EZB-Kurs fünf Tage (Wochenende, Feiertage). Fehlt ein Kurs, entsteht ein Befund, nie 0 EUR.
- Gesucht wird nach dem automatischen Abruf der Börsen und beim Öffnen des Schritts „Prüfen“ (`POST /api/prices/fill`); erfolglose Suchen merkt sich der Server eine Zeit lang.
- Futures, die in einem schwankenden Coin abgerechnet werden (Coin-M), bekommen den Tageskurs (Schluss, UTC): je Coin ein Abruf für die ganze Zeit statt einer Frage je Buchung. Ein solcher Kurs trägt den Zusatz „Tageskurs für Futures“ und gilt nur für genau diese Buchung, nie für einen Kauf oder Verkauf in der Nähe.
- Ein Lauf speichert Parameter, Regelsatz-Version, Eingabe-Hash und Ergebnis-Snapshot. Gleiche Eingabe ergibt gleichen Hash; Änderungen
  werden gegenüber dem letzten Lauf desselben Jahres aufgelistet.

## Entscheidungen des Nutzers (Review-Queue)

- Auszahlung ohne importiertes Gegenstück, die auf ein eigenes Konto ging: Der Nutzer wählt ein Zielkonto oder legt ein Wallet an. Die Engine bildet einen
  synthetischen Eingang zum Zeitpunkt der Auszahlung; die Lots wandern mit ursprünglichem Anschaffungsdatum und Kosten (steuerneutral, Haltefrist läuft weiter).
  Annahme: Es kam die volle Menge an, eine Netzwerkgebühr ist nicht bekannt. Spätere Verkäufe vom Zielkonto brauchen dessen Import; ohne ihn bleibt der Bestand dort offen.
- Geprüfte Buchungen können bestätigt werden; sie bleiben unberücksichtigt, erzeugen aber keinen Befund mehr.
- Prüfbuchungen **ohne Krypto- oder Stablecoin-Bein** (z. B. Wertpapier-Kapitalmaßnahmen, Tilgungen, Euro-Gutschriften) sind kein Befund der
  Krypto-Berechnung; sie stehen im Bericht unter den Nicht-Krypto-Buchungen. Eine Prüfbuchung ganz ohne Beine bleibt ein Befund.
- Jede Entscheidung steht im Audit-Log und lässt sich zurücknehmen. Die Rohdaten bleiben unverändert.

## Annahmen und offene Punkte

- Rechtsstand und BMF-Rn. sind aus dem Katalog übernommen, nicht online geprüft.
- EUR-Kurse sind Eingabe der Engine. Buchungen aus Trade Republic tragen ihren EUR-Betrag selbst.
- Wertpapiere (Aktien, ETFs, Derivate) werden von der Krypto-Engine bewusst ignoriert; sie haben eine eigene Rechnung (`docs/36-wertpapiere.md`).
- Schenkungen/Erbschaften von Krypto, Wrapping-Ausnahmen je Paar, Claiming-Bewertung, Kirchensteuer: nicht umgesetzt.

## Anzeige „Dein Bestand heute“

Sie steht unter „Vermögen“ (`/cockpit#bestand`). `HoldingsReport` fasst die offenen Lots je Konto und Coin zusammen: Menge, Kaufkosten, `TaxFreeQuantity` (heute ohne Haltefrist verkaufbar) und `AllTaxFreeFrom` (ab dann alles). Stichtag ist der heutige Tag in `Europe/Berlin`.
Bricht die Berechnung bei einem Coin ab, z. B. wegen eines fehlenden Kurses, fehlen spätere Verkäufe in seinen Lots. Die Engine nennt solche Coins in `TaxEngineResult.BlockedAssets`; der Bestand trägt dann `Open`, und die Oberfläche sagt, dass die Menge falsch sein kann.
