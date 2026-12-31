# 32 – Rechtlicher Rahmen

**Stand 30.12.2026.** Der Nutzer hat vorgegeben, die ganze App auf fünf Bereiche zu prüfen: Aufsichtsrecht, Steuerrecht, Datenschutz, Zivil- und Wettbewerbsrecht samt Datenlizenzen, Abschluss-Check. Dieses Kapitel hält fest, was gilt, was geändert wurde und was offen ist.

**Keine Rechtsberatung.** Geprüft hat hier niemand mit juristischer Zulassung, sondern ein Programm anhand öffentlich auffindbarer Texte, zum Teil nur in Auszügen. Vor einer Weitergabe der App an andere müssen eine Steuerberatung und eine Fachanwältin oder ein Fachanwalt prüfen (Abschnitt „Vor der Weitergabe“).

## 1. Keine persönliche Anlageberatung

**Regel.** Anlageberatung ist eine Empfehlung an eine Person zu Geschäften mit bestimmten Finanzinstrumenten, die sich auf ihre persönlichen Umstände stützt oder als für sie geeignet dargestellt wird (§ 2 Abs. 2 Nr. 4 WpIG). Die App zieht die Grenze bewusst enger als das Gesetz: Auch Anlageklassen, Quoten und Zeitpunkte verknüpft sie nie mit den Zahlen des Nutzers.

**Zwei getrennte Seiten:**

| | Eigene Zahlen (Konten, Steuer, Vermögen, Finanzplan) | Markt |
|---|---|---|
| kennt | Buchungen, Umsätze, Bestand | nur öffentliche Daten |
| sagt | was war, was ist, was übrig bleibt, was die eigenen Ausgaben kosten | wie es um Märkte steht und stand, für alle gleich |
| sagt nie | was, wie viel oder wann jemand kaufen, verkaufen oder umschichten soll | was für diese Person passt |

Zwei Prüfungen halten das fest: Ein Architekturtest verbietet den Marktbereichen im Backend Konten, Buchungen, Bankumsätze, Vermögen, Finanzplan und Steuer. Eine Lint-Regel (`eslint.config.js`) verbietet den Marktseiten der Oberfläche die Schnittstellen dazu.

**Geändert im Finanzplan (#142):**

| Vorher | Jetzt |
|---|---|
| Vermögen in 5 bis 30 Jahren, „Wege im Vergleich“ | Sparrate der nächsten Monate, „Vorher“ und „Nach Optimierungen“ ([28](28-finanzplan.md), Abschnitt 7) |
| fünf Fragen zum Risiko, Stufe, Aufteilung mit Beträgen | entfernt |
| Marktlage und Prognosen neben den eigenen Beträgen | entfernt |
| „Verluste verrechnen“, „Freigrenze ausnutzen“ | entfernt |
| Reihenfolge fürs freie Geld endet mit „langfristig anlegen“ | endet mit „Frei für dich“ |
| Bewertung, welche Versicherung jemand braucht | Liste, was jede zahlt, ohne Urteil (§ 34d GewO) |
| Vermögen und Aufteilung an eine KI, nach Einwilligung | gehen nicht mehr hinaus; der Auftrag verbietet Empfehlungen |

**Geändert im Markt und unter Vermögen (#143):**

| Vorher | Jetzt |
|---|---|
| Coin-Check „welcher passt zu dir?“, „passt 4,5 von 5“, Filter „In deinem Bestand“ | sortiert nach gewählten Merkmalen, kennt den Bestand nicht |
| Aktien-Check mit „Die größten Firmen in deinem Depot“ | entfernt; der Weg dorthin führt über „Vermögen“ |
| Meldungen mit „hast du: …“ neben „eher gut für Kurse“ | allen dieselbe Auswahl |
| „Kaufzonen“, „Wann kaufen, wann verkaufen?“, „Nutze die Zonen für zusätzliches Geld“, „Warte nicht nur auf Grün“ | „Günstige Zonen“ (gemessen an der Geschichte), „Wo lägen das nächste Tief und Hoch?“, ohne Aufforderung |
| „Ein bewährtes Kaufsignal schlägt gerade an“ | „Ein bewährtes positives Signal schlägt gerade an“ |
| Depot „breit gestreut“ in Grün, „wenige Firmen bestimmen alles“ in Rot | „Auf wenige / einige / viele Firmen“, ohne Farbe und Urteil |
| Verweis „Wo steht Bitcoin im Zyklus?“ neben den eigenen Coins | entfernt |
| Börsen-Finder „eine Empfehlung“, „Passt am besten zu dir“ | „Erfüllt deine Angaben am besten“, dazu wie viele Anbieter verglichen sind und dass niemand dafür zahlt |

**Bewusst geblieben:** Kursprognosen, Signale und günstige Zonen. Sie stützen sich nur auf öffentliche Daten, gelten für alle gleich, nennen ihre Trefferquote und fordern zu nichts auf. Gibt jemand die App an andere weiter, ist zusätzlich zu klären, ob Teile davon als Anlagestrategieempfehlung nach Art. 20 der Marktmissbrauchsverordnung gelten (Abschnitt „Vor der Weitergabe“).

## 2. Steuer: rechnen und ausfüllen helfen, nicht beraten

**Regel.** Hilfe in Steuersachen im Einzelfall ist Steuerberatern vorbehalten (Steuerberatungsgesetz). Die App führt Daten zusammen, rechnet nach festen Regeln und zeigt, in welche Zeile was gehört. Sie rät nicht, was jemand steuerlich tun sollte.

**Geändert (#144):**

| Vorher | Jetzt |
|---|---|
| „Das nutzt die App für dich“, „Sparer-Pauschbetrag voll nutzen“, „Verlust sichern“ | „In der Rechnung berücksichtigt“, sachliche Titel |
| „Da geht vielleicht noch mehr“, „lohnt es sich ab 1.230 €“ | „Noch nicht ausgefüllt“ mit der allgemeinen Regel |
| „fertige Steuererklärung“, „enthält alles, was das Finanzamt braucht“, „die Zahlen sind vollständig“ | Ausfüllhilfe, nachvollziehbar bis zur Originaldatei, keine offenen Punkte in den hinterlegten Daten |
| Airdrops ohne eigene Kennzeichnung, falscher Satz zu ihren Kosten | „Besondere Vorgänge“, Text und Rechnung stimmen überein |
| kein Vergleich mit Meldungen nach dem KStTG | „Das melden deine Börsen“ ab 2026 |
| kein Wort zu Betriebsvermögen im Report | Hinweis in der Verfahrensdokumentation |

Welche Vorgabe des BMF-Schreibens wo im Report steht, zeigt `docs/06-berichte.md`. Für Richtigkeit und Vollständigkeit der Erklärung bleibt der Nutzer verantwortlich; das sagt jede Seite des Reports.

## 3. Datenschutz und Sicherheit

**Regel.** Wer die App nur für sich nutzt, verarbeitet Daten im persönlichen Bereich; dafür gilt die DSGVO nicht (Art. 2 Abs. 2 Buchst. c). Die App erfüllt ihre wichtigsten Pflichten trotzdem, weil sie das gesamte Vermögen eines Menschen kennt. Betreibt sie jemand für andere, gilt die DSGVO ganz (Abschnitt „Vor der Weitergabe“).

| Vorgabe | Umsetzung |
|---|---|
| Auskunft (Art. 15) | Seite „Deine Daten“ (`/daten`, Link in der Fußzeile): was gespeichert ist, was davon verschlüsselt liegt, welche Verbindungen nach außen bestehen und was jede sieht |
| Mitnehmen (Art. 20) | ZIP mit allen eigenen Tabellen als JSON, Originaldateien, Lohnbelegen und Steuerbelegen im Klartext, ohne Schlüssel |
| Berichtigen (Art. 16) | Konten, Profile und eigene Einträge an Ort und Stelle; Originaldateien bleiben als Beleg unverändert |
| Widerruf (Art. 7 Abs. 3) | je Zugang einzeln oder alle auf einmal; Freigaben der Banken werden auch dort beendet |
| Löschen (Art. 17) | „Alles löschen“ mit eingetipptem Wort. Es bleiben öffentliche Marktdaten und die Zählung der Bankabrufe ohne Namen und IBAN, sonst ließe sich die Acht-Stunden-Regel umgehen |
| Zweckbindung | Umsätze nie in Steuer oder Markt, Marktbereiche ohne Zugriff auf eigene Daten (Architekturtest) |
| Sparsamkeit | keine Nutzungsauswertung, keine Werbung, keine fremden Skripte oder Schriften; an eine KI nur nach Einwilligung und nur gerundete Summen sowie Namen unbekannter Geschäfte |
| Verschlüsselung bei der Übertragung | alle fremden Dienste über HTTPS; die Oberfläche spricht nur mit dem eigenen Rechner |
| Verschlüsselung der Ablage | Zugänge, Steuerprofile, Steuererklärungen, Lohnbelege, Belege zur Steuer, Finanzplan, Empfänger und Zweck von Bankumsätzen. **Nicht:** Buchungen, Originaldateien, Kontonamen, Tag und Betrag der Umsätze. Dafür empfiehlt die Seite die Verschlüsselung der Festplatte |
| Zugriffsschutz | nur an `127.0.0.1`; keine Anmeldung, wer am Rechner angemeldet ist, sieht alles |

Ein Test verlangt, dass jede Tabelle als eigen oder öffentlich eingeordnet ist (`PersonalTables`). So kann keine neue Tabelle in Auskunft und Löschung fehlen.

**Schutz vor fremden Webseiten (#145).** Ohne Anmeldung könnte jede im selben Browser geöffnete Seite Anfragen an `localhost` schicken. Bisher hätte sie zwar nichts lesen, aber etwas auslösen können. Jetzt gilt:

- Änderungen nimmt der Server nur von der eigenen Oberfläche an (`OwnBrowserOnly`: `Sec-Fetch-Site`, sonst `Origin`). Programme ohne diese Kopfzeilen, etwa das Skript für Scalable, gehen weiter.
- Umgelenkte Namen (DNS-Rebinding) weist `AllowedHosts` ab: nur `localhost`, `127.0.0.1` und `[::1]`.
- Die Oberfläche lädt nur eigene Skripte und verbindet sich nur mit dem eigenen Rechner (Content-Security-Policy in `security-headers.conf`), lässt sich in keine fremde Seite einbetten, und Antworten mit eigenen Zahlen bleiben nicht im Zwischenspeicher des Browsers (`no-store`).

**Auftragsverarbeitung.** Für die eigene Nutzung braucht es keinen Vertrag nach Art. 28. KI-Anbieter verarbeiten Anfragen nach ihren Bedingungen; die Seite sagt das.

## 4. Verträge, Werbung, KI

| Punkt | Stand |
|---|---|
| Leistungsbeschreibung | Seite „Über die App“ (`/ueber`, Link in der Fußzeile): was die App tut, was nicht, was Sache des Nutzers bleibt (vollständige Angaben, Prüfen, Fristen, Belege, Berichtigung nach § 153 AO). Die Fußzeile sagt auf jeder Seite „Rechen- und Ausfüllhilfe, keine Steuer- oder Anlageberatung“ |
| AGB, Impressum | Für die eigene Nutzung nicht nötig, es gibt keinen Vertragspartner. Vor einer Weitergabe siehe unten |
| Versprechen | Oberfläche, README und Berichte nach „garantiert“, „100 %“, „finanzamtssicher“, „risikolos“ durchsucht: keine Treffer. „Genauere Prognose mit KI“ heißt jetzt „Prognose mit KI abgleichen“, weil nicht belegt ist, dass sie genauer wird |
| KI erkennbar (Art. 50 KI-Verordnung) | Die KI wird nur auf Wunsch eingerichtet; ihre Antworten stehen in eigenen Kästen, nennen das Modell und den Hinweis, dass sie sich irren kann |
| Namen, Logos, Fotos | nur zum Erkennen des Anbieters; Lizenzen in `public/logos/LICENSE.txt`, Urheber der Fotos am Bild |

## 5. Lizenzen der Daten

**Ergebnis: Die App darf privat genutzt, aber so nicht verkauft oder als Dienst angeboten werden.** Mehrere Quellen erlauben nur die eigene, nicht gewerbliche Nutzung. Die Angabe „gelesen“ meint den Text der Bedingungen, „Auszug“ nur das, was eine Websuche zeigte.

| Quelle | Privat | Gewerblich oder für andere | Grundlage (30.12.2026) |
|---|---|---|---|
| OKX | ja | nein, nur mit schriftlicher Zustimmung; auch Anzeigen und Weitergeben untersagt | [Abschnitt 9.3 und 9.4](https://www.okx.com/en-eu/help/okx-api-agreement), gelesen |
| iShares (Fondsdateien) | mit Vorbehalt: Kopieren und Anzeigen sind weit gefasst untersagt | nein | [britische Fassung](https://www.ishares.com/uk/individual/en/compliance/terms-and-conditions), zum größten Teil gelesen; die deutsche nicht. Dazu Rechte der Indexanbieter (MSCI, S&P) |
| FRED | ja, mit Pflichthinweis (steht auf „Über die App“ und beim Schlüssel) | je Reihe: fremde Rechteinhaber müssen zustimmen; dann auch Link auf die Bedingungen | [Bedingungen der Schnittstelle](https://fred.stlouisfed.org/docs/api/terms_of_use.html), gelesen. Die [allgemeinen Bedingungen](https://fred.stlouisfed.org/legal/terms/) schränken Speichern und automatisches Auslesen weiter ein (Auszug); der Weg mit eigenem Schlüssel ist deshalb dem Abruf über CSV vorzuziehen |
| Coin Metrics | ja, CC BY-NC 4.0 | nein | [Bedingungen](https://coinmetrics.io/?p=16175), Auszug |
| CoinGecko | ja, mit Nennung | nur mit bezahltem Tarif | [Preise](https://www.coingecko.com/en/api/pricing), Auszug |
| Binance (Datensätze) | ja, CC BY-NC-SA 4.0 | nein, eigener Vertrag | [Bedingungen](https://data.binance.vision/Binance_Vision-Terms_of_Use.pdf), Auszug |
| Bitvavo, Bitget, Bybit, Kraken (auch Futures), Coinbase | ja, eigene Konten | offen, vermutlich nur mit Vertrag | [Bitvavo](https://www.bitvavo.com/de/developer-agreement), Auszug; die übrigen nicht gelesen |
| alternative.me | ja | ja, wenn die Quelle direkt neben dem Wert steht (umgesetzt) | [Seite des Index](https://alternative.me/crypto/fear-and-greed-index/), Auszug |
| Bitview | ja, CC BY 4.0 | ja, mit Nennung | Angabe des Projekts |
| Enable Banking | ja, eigene verknüpfte Konten | nur mit Vertrag | [Bedingungen](https://enablebanking.com/terms), Auszug |
| US-Notenbank (Mitteilungen) | ja | ja, gemeinfrei, mit Nennung der Fed als Quelle | [Hinweise der Fed](https://www.federalreserve.gov/disclaimer.htm), gelesen |
| EZB (Mitteilungen) | ja | ja, mit Nennung und unverändert | [Hinweise der EZB](https://www.ecb.europa.eu/services/using-our-site/disclaimer/html/index.en.html), gelesen |
| FinancialJuice | nein, nicht eingebaut: Sammeln und Anzeigen nur mit schriftlicher Erlaubnis | nein | [Nutzungsbedingungen](https://www.financialjuice.com/tos.aspx), gelesen |
| Telegram, X | nur Anzeige; Telegram nie an eine KI | eigene Prüfung nötig | [11](11-markt.md) |
| name-suggestion-index (Markennamen, OpenStreetMap) | ja, BSD-3-Clause | ja, mit Lizenzhinweis (steht in `brands.txt` und `brands-world.txt`) | Lizenzdatei im Paket, gelesen; die Markenrechte bleiben bei den Inhabern |
| EZB, OECD, Weltbank, SEC, CFTC, EIA, USDA, US-Finanzministerium | ja | voraussichtlich ja, mit Nennung | nicht einzeln nachgelesen |

Neue Quelle: hier und in `pages/about/about-page/sources.ts` eintragen.

## Vor der Weitergabe

Solange die App nur auf dem eigenen Rechner einer Person läuft, ist hiervon nichts Pflicht. **Bevor sie jemand anders bekommt**, auch kostenlos, sind diese Punkte zu klären. Sie lassen sich nicht im Code erledigen.

**Steuerberatung (fachliche Abnahme)**

1. Rechenlogik an echten Fällen: FIFO je Konto, Haltefristen, Freigrenzen, Transfers, Futures, Airdrops und Hard Forks (`docs/05-steuerregeln.md`, Golden Tests).
2. ELSTER-Zeilen des Jahres gegen die amtlichen Vordrucke, Schätzung der Einkommensteuer.
3. Unterlagenpaket gegen das BMF-Schreiben vom 06.03.2025 im vollen Wortlaut; hier lagen nur Auszüge vor.
4. Betriebsvermögen: Die GoBD gelten dort uneingeschränkt. Die App ist dafür nicht gebaut und sagt das im Report.

**Anwalt für Bank- und Kapitalmarktrecht**

5. Sind Prognosen, Signale und günstige Zonen für andere eine Anlagestrategieempfehlung (Art. 20 Marktmissbrauchsverordnung) mit Offenlegungspflichten? Reicht die Trennung zwischen Markt und eigenen Zahlen, auch nach MiCA? Nach MiCA kann schon der Anschein einer persönlichen Empfehlung genügen.
6. Kontozugriff für andere: eigener Vertrag mit Enable Banking oder eigene Erlaubnis als Kontoinformationsdienst.
7. Börsen-Finder: Werden je Provisionen gezahlt, ändert sich die Einordnung.

**Anwalt für IT-, Medien- und Berufsrecht**

8. Grenze zum Steuerberatungsgesetz bei „Steuererklärung“ und Lohnbelegen; Grenze zur Versicherungsvermittlung (§ 34d GewO).
9. AGB mit Leistungsbeschreibung und Haftung, Impressum, Widerruf, Preisangaben, Barrierefreiheit.
10. Datenschutz: eigene Datenschutzerklärung, Verzeichnis der Verarbeitungen, Folgenabschätzung, Verträge zur Auftragsverarbeitung mit Hosting und KI-Anbietern, Übermittlung in Drittländer.
11. Markenrecherche zum Namen „Benouly“.

**Technik und Lizenzen**

12. Anmeldung, getrennte Nutzer und Rechte, Verschlüsselung der ganzen Datenbank. Heute sieht jeder alles, der den Rechner benutzt.
13. Datenquellen nach Abschnitt 5 ersetzen oder lizenzieren, vor allem OKX, iShares, Coin Metrics und Binance.
14. Lizenz für das Repository festlegen: Es ist öffentlich, enthält aber keine; ohne Angabe darf es niemand nutzen. QuestPDF ist nur für kleine Unternehmen kostenlos. Das Image der App enthält Poppler (GPL-2.0) als eigenes Programm; wer das Image weitergibt, muss dessen Quelltext anbieten.
15. Gemini mit Google-Suche: Googles Zusatzbedingungen verlangen offenbar, Suchvorschläge mit anzuzeigen, und schränken das Speichern der Antworten ein. Die App hebt Analysen dauerhaft auf. Gelesen wurden nur Auszüge einer Suche, die Seite war nicht erreichbar (`docs/13-ki-analyse.md`, „Nichts doppelt abfragen“).

## Quellen

- Deutsche Bundesbank und BaFin, Informationsblatt zum Tatbestand der Anlageberatung: https://bundesbank.de/resource/blob/598312/f39e5ee8c04f323690cc8ca1b5fdfa26/mL/informationsblatt-zum-tatbestand-der-anlageberatung-data.pdf
- Zur Fassung des BaFin-Merkblatts vom Februar 2025: https://www.gvw.com/aktuelles/blog/detail/aktualisiertes-merkblatt-der-bafin-zur-anlageberatung-und-einordnung-von-finfluencern
- KStTG, § 11: https://www.gesetze-im-internet.de/ksttg/__11.html
- BMF-Schreiben vom 06.03.2025: https://www.bundesfinanzministerium.de/Content/DE/Downloads/BMF_Schreiben/Steuerarten/Einkommensteuer/2025-03-06-einzelfragen-kryptowerte.html

§ 11 KStTG ist im Wortlaut gelesen. Von allen anderen Texten wurden nur Auszüge aus einer Websuche gelesen; das BMF-Schreiben war mehrmals nicht erreichbar.
- Haushaltsausnahme der DSGVO: https://www.activemind.legal/guides/dsgvo-haushaltsausnahme/
- Beratung zu Kryptowerten nach MiCA: https://www.wko.at/information-consulting/finanzdienstleister/kryptowerte-leitfaden-gewerbliche-beratung
- Steuerberatungsgesetz: https://www.gesetze-im-internet.de/stberg/BJNR013010961.html
- Fristen der KI-Verordnung nach der Verordnung (EU) 2026/1744: https://www.frankfurt-main.ihk.de/recht/uebersicht-alle-rechtsthemen/digitalisierung2/neue-ki-omnibus-verordnung-eu-2026-1744-7137020
- GoBD und Coins im Betrieb: https://www.taxandbytes.de/360/neues-zu-kryptowerten-mehr-pflichten-mehr-unsicherheiten
