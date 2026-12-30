# 36 – Steuer auf Aktien, Fonds und andere Wertpapiere

Seite „Aktien und Fonds“ unter „Steuer“ (`/steuer/wertpapiere`). Sie beantwortet zwei Fragen: Was habe ich mit Wertpapieren verdient, und ist die Steuer schon bezahlt?

## Was die Seite leistet

- **Depot mit deutschem Steuerabzug:** Maßgeblich ist die Jahressteuerbescheinigung. Die App rechnet nach und sagt, ob die einbehaltene Steuer zu den Buchungen passt. In die Steuererklärung übernimmt sie von hier nichts.
- **Depot ohne deutschen Steuerabzug:** Niemand hat gerechnet, also gehören die Werte in die Anlagen KAP und KAP-INV. Die App füllt sie aus den Buchungen. Eigene Eintragungen gehen vor.
- **Papiere mit Lieferanspruch** (etwa manche Gold-ETC): Sie zählen wie Gold oder Coins (§ 23 EStG) und stehen auf keiner Steuerbescheinigung. Verkäufe innerhalb eines Jahres gehen in der Steuererklärung in dieselbe Freigrenze wie Krypto. Broker liefern solche Papiere mal als Derivat, mal als Fonds; bei einem Edelmetall im Namen (ohne Minen und Hebelprodukte) fragt die App deshalb nach der Art (#165). Wer den Krypto-Report für sich speichert, gibt sie dort unter „Zusatzangaben“ selbst an.

Ob ein Broker Steuer abführt, erkennt die App an Steuerbuchungen oder am Land des Kontos (Broker oder Bank in Deutschland).

## Regeln

| Thema | Regel | Grundlage |
| --- | --- | --- |
| Reihenfolge | Zuerst Gekauftes gilt als zuerst verkauft (FIFO), je Depot für sich; ein Unterdepot ist ein eigenes Depot | § 20 Abs. 4 Satz 7 EStG, BMF Rz. 97 bis 99 |
| Steuersatz | 25 % und Solidaritätszuschlag, zusammen 26,375 %; angezeigt vor Pauschbetrag und ohne Kirchensteuer | § 32d EStG |
| Verluste mit Aktien | nur gegen Gewinne mit Aktien; alles Übrige gegen alle Kapitalerträge; Reste gehen je Depot ins nächste Jahr | § 20 Abs. 6, § 43a Abs. 3 EStG |
| Aktiensplit | kein Verkauf, der Kaufpreis verteilt sich neu | BMF Rz. 89 |
| Bezugsrechte | Anschaffungskosten 0 € | § 20 Abs. 4a Satz 4 EStG |
| Umtausch, Fusion | Kauftag und Kaufpreis gehen auf das neue Papier über | § 20 Abs. 4a EStG |
| Wertlos ausgebucht | Verkauf zu 0 €; bei Aktien ein Aktienverlust | BMF Rz. 63 und 118 |
| Teilfreistellung | Aktienfonds 30 %, Mischfonds 15 %, Immobilienfonds 60 %, Auslands-Immobilienfonds 80 % | § 20 InvStG |
| Vorabpauschale | Wert am Jahresanfang × Basiszins × 70 %, höchstens der Wertzuwachs samt Ausschüttungen, abzüglich der Ausschüttungen; im Kaufjahr je vollem Monat davor ein Zwölftel weniger; gilt am ersten Werktag des Folgejahres als zugeflossen | § 18 InvStG |
| Verkauf eines Fonds | Schon versteuerte Vorabpauschalen mindern den Gewinn, vor der Teilfreistellung | § 19 InvStG |

**Basiszins:** 2018 0,87 %, 2019 0,52 %, 2020 0,07 %, 2021 −0,45 %, 2022 −0,05 %, 2023 2,55 %, 2024 2,29 %, 2025 2,53 %, 2026 3,20 % (`SecurityRules`). Die Zahlen stammen aus Fachveröffentlichungen, nicht aus den BMF-Schreiben selbst.

### Aktienverluste: verfassungswidrig, aber noch gültig

Das Bundesverfassungsgericht hat am 17. November 2026 entschieden (2 BvL 3/21, Pressemitteilung 80/2026), dass die Beschränkung auf Aktiengewinne mit dem Grundgesetz unvereinbar ist. Sie gilt bis zu einer Neuregelung weiter, längstens für Erträge bis zum 31. Dezember 2027. Die App rechnet deshalb weiter damit (`StockLossRuleUntil`). **Sobald ein neues Gesetz da ist, muss diese Regel angepasst werden.** Die frühere Grenze für Verluste aus Termingeschäften und Ausfällen ist rückwirkend entfallen und wird nicht gerechnet.

## Woher die Zahlen kommen

1. `SecurityLedger` liest die gespeicherten Buchungen und die Rohzeilen von Trade Republic und Scalable noch einmal (`ISecurityRowReader`), ohne neuen Import. So sind ISIN und Name auch bei Dividenden und Kapitalmaßnahmen bekannt.
2. Eindeutiges deutet die App selbst: Aktie, Derivat, Fonds auf einen bekannten Aktienindex, zurückgenommene Vorgänge, Ausübung und Auszahlung eines Scheins binnen 14 Tagen.
3. Alles andere fragt sie. **Geraten wird nie.** Bis zur Antwort zählt ein Fonds unbekannter Art ohne steuerfreien Teil; ein Verkauf ohne bekannten Kauf zählt nicht mit und heißt „unbekannt“, nie 0.
4. `SecurityCalculator` (`TaxEngine`, ohne Datenbank und Uhr) rechnet Jahr für Jahr.

### Fragen

| Frage | Wann | Antwort |
| --- | --- | --- |
| Art des Papiers | Name verrät sie nicht, und es gab Verkauf oder Ertrag | Aktienfonds, Mischfonds, ETC mit Lieferanspruch … |
| Kapitalmaßnahme | Broker bucht Stücke ohne Erklärung ein oder aus | Split, Umtausch, neue Stücke, wertlos, Umzug … |
| Buchung | Kein Eurobetrag, oder der Import war unsicher | Betrag laut Abrechnung oder bestätigen |
| Kauf | Mehr verkauft als gekauft | Tag, Stück, Preis |
| Kurse eines Fonds | Vorabpauschale fließt zu oder mindert einen Verkauf | Kurs am Jahresanfang und Jahresende oder Betrag laut Abrechnung |

**Nötig** ist eine Frage nur, wenn ohne Antwort etwas in der Steuererklärung fehlt. Fragen zu Depots mit deutschem Steuerabzug sind freiwillig und eingeklappt. Antworten liegen in `SecurityDecisions` mit Audit-Log, Rohdaten bleiben unverändert, und jede Angabe lässt sich unter „Schon geklärt“ zurücknehmen. Der Kurs eines Fonds gilt für alle Depots, der Betrag einer Abrechnung nur für eines.

### „Passt zu deinen Buchungen“

Die Spanne ist gesetzt, nicht gemessen: höchstens 28 % (Kirchensteuer) und mindestens 26,375 % auf alles über 2.000 € (Pauschbetrag eines Paares), jeweils mit 5 € Spielraum. Außerhalb nennt die Seite mögliche Gründe und verweist auf die Bescheinigung.

## Steuererklärung

`SecurityFacts` und `ForeignCapital` (`Application/TaxReturns`) liefern die Werte der Konten eines Profils:

- **Anlage KAP:** Zeile 19 Summe, 20 Aktiengewinne, 22 Verluste ohne Aktien, 23 Aktienverluste.
- **Anlage KAP-INV je Fondsart:** Ausschüttungen Zeile 4 bis 8, Vorabpauschalen 9 bis 13, Verkäufe 14, 17, 20, 23 und 26, alles vor Teilfreistellung.
- Offene nötige Fragen erscheinen in der Prüfung als Fehler, solange nichts selbst eingetragen ist.
- Weicht Zeile 7 der eingetragenen Steuerbescheinigung um mehr als 2 % (mindestens 5 €) von den Buchungen ab, sagt die Prüfung es. Es gilt die Bescheinigung.

Schnittstellen: `GET /api/tax/securities?year=`, `GET /api/tax/securities/csv?year=`, `PUT /api/tax/securities/answers` (`value: null` nimmt zurück).

## Grenzen

- **Fonds, die vor 2018 gekauft wurden:** Die Übergangsregel (fiktiver Verkauf Ende 2017) ist nicht gerechnet; der Verkauf fehlt und wird gemeldet.
- **Prämien** (Saveback, Stockperk) werden gezeigt, aber nicht gezählt.
- **Ausländische Quellensteuer** steht nicht in den Dateien und wird nicht angerechnet; einzutragen ist sie in der Steuererklärung.
- **Verluste zwischen Brokern** verrechnet nur das Finanzamt. Die Seite nennt die Verlustbescheinigung und den 15. Dezember als Tatsache, nicht als Rat.
- **Kurse für die Vorabpauschale** gibt es nicht automatisch, weil eine freie amtliche Quelle fehlt.
- Ob ein Krypto-ETN unter § 20 oder § 23 EStG fällt, ist nicht abschließend geklärt; die Einordnung wählt der Nutzer.
- Gelesen werden bisher nur Dateien von Trade Republic und Scalable.
- **Geprüft nur mit erfundenen Buchungen.** Kein Abgleich mit einer echten Jahressteuerbescheinigung und keine Prüfung durch eine Steuerberatung.

## Quellen

- BMF, Einzelfragen zur Abgeltungsteuer, 14. Mai 2025 (BStBl 2025 I S. 1330)
- Bundesverfassungsgericht, Pressemitteilung 80/2026 zu 2 BvL 3/21
- InvStG 2018 (§§ 2, 18, 19, 20) und § 43a EStG im Wortlaut (gesetze-im-internet.de)
- Vordrucke Anlage KAP und KAP-INV 2025
