# 32 – Rechtlicher Rahmen

**Stand 01.01.2027.** Der Nutzer hat vorgegeben, die ganze App auf fünf Bereiche zu prüfen: Aufsichtsrecht, Steuerrecht, Datenschutz, Zivil- und Wettbewerbsrecht samt Datenlizenzen, Abschluss-Check. Dieses Kapitel hält fest, was gilt, was geändert wurde und was offen ist.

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
| Vermögen in 5 bis 30 Jahren, „Wege im Vergleich“ | Sparrate der nächsten Monate, „Wie bisher“ und „Mit den Vorschlägen“ ([28](28-finanzplan.md), Abschnitt 7) |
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

**Ergebnis (01.01.2027): Privat ja, öffentlich nur ein Teil.** Auf dem eigenen Rechner, nur für sich, ist die Nutzung nach dem Gelesenen in Ordnung, mit Vorbehalt bei iShares und bei FRED ohne Schlüssel: Beide schränken Kopieren oder automatisches Auslesen ein. Kurse auf einer öffentlichen Website zu zeigen, ist etwas anderes: Dafür braucht es ein Recht zur Anzeige, und das geben viele Anbieter nicht.

### Der MSCI World und andere Indizes

Der Hinweis des Nutzers stimmt. Gelesen wurden nur Auszüge einer Suche, weil die Seiten von MSCI und LSEG Programme abweisen.

- **MSCI World:** Die Werte sind nach den [Bedingungen](https://www.msci.com/legal/index-terms) nur zur Information und nicht gewerblich frei; Weitergeben ohne schriftliche Zustimmung ist untersagt.
- **FTSE All-World ist kein Ausweg:** FTSE Russell verlangt für jede Nutzung oder Verbreitung der Indexwerte eine Lizenz.
- **Ein Fonds auf den Index auch nicht:** Die App zeigt nicht den Index, sondern den Wert des iShares-Fonds darauf. Dessen Bedingungen untersagen das Anzeigen genauso.
- **Den Namen nennen** („Fonds auf den MSCI World“) ist etwas anderes als Werte zeigen und als Hinweis auf den Bezugswert zulässig (BGH, 30.04.2009, I ZR 42/07, Auszug).
- **DAX, EURO STOXX, S&P 500, Nasdaq:** dieselbe Lage, Lizenz des jeweiligen Anbieters.

### Erlaubte Wege

| Weg | Was bleibt | Was er kostet |
|---|---|---|
| **Die App weitergeben, nicht die Kurse.** Jeder betreibt sie auf dem eigenen Rechner | alles. Jeder holt die Kurse selbst und für sich, in der App liegen keine | keine Lizenz für Kurse; die Liste „Vor der Weitergabe“ gilt trotzdem |
| **Öffentlich und kostenlos** (`Licences__Use: Public`) | Bitcoin samt Blockchain-Werten, lange Reihen von Coins, Rohstoffpreise je Monat, Zinsen, Inflation, Konjunktur, Lager, Zahlen der SEC | nichts; laufende Kurse, Aktienmärkte und Kerzen fehlen |
| **Gewerblich** (`Commercial`) | dasselbe ohne Coin Metrics, der Bitcoin-Verlauf kommt dann von Bitview | nichts |
| **Mit Vertrag oder bezahltem Tarif** (`Licences__Granted: "coingecko;okx"`) | die genannten Quellen zusätzlich | je Anbieter; CoinGecko verkauft Tarife mit Anzeigerecht |

Nicht gegangen: Lizenzen umgehen, Kurse leicht verfremden, von fremden Seiten abgreifen oder Werte aus Schaubildern ablesen. Geprüft und verworfen: fertige Kurs-Fenster von TradingView (laden fremde Skripte, die App erlaubt keine) und Pyth (der freie Zugang enthält laut Preisseite kein Anzeigerecht, Auszug).

### Die Sperre (#186)

`Application/Licensing/DataLicences` führt alle Quellen mit ihren Adressen. Jeder Abruf von Marktdaten läuft durch `LicenceGate`; was die Einstellung nicht erlaubt, verlässt den Server nicht erst. Ungeklärtes gilt als verboten. Ein Tippfehler in der Einstellung und eine Quelle ohne Eintrag verhindern den Start.

- **Vorgabe ist `Private`**, dort ändert sich nichts.
- **Bei FRED** zählen öffentlich nur der Weg mit eigenem Schlüssel und Reihen von US-Behörden (nach dem Herausgeber eingeordnet, nicht je Reihe nachgelesen). VIX, Nasdaq, Moody’s, Währungsfonds und BIZ bleiben gesperrt.
- **Eine öffentliche Fassung startet nicht, wenn die Datenbank eigene Konten enthält.** Sie enthielte sonst das Vermögen eines Menschen. Auf schon gespeicherte Kurse prüft die App nicht, deshalb immer mit einer leeren Datenbank beginnen. Die App hat keine Anmeldung.
- **Einstellen:** `LICENCES_USE` und `LICENCES_GRANTED` in der Datei `.env`.
- **Das ist eine Sperre, keine fertige Website.** Erreichbar ist die App weiter nur vom eigenen Rechner ([07](07-betrieb.md)). Seiten ohne erlaubte Quelle bleiben leer, und die Bereiche für eigene Daten sind nicht abgeschaltet.
- **Nennung:** Name, Lizenz und Link jeder Quelle stehen auf „Über die App“, erreichbar von jeder Seite.

### Die Quellen

Die vollständige Liste mit Begründung steht auf „Über die App“ und im Code. „Gelesen“ meint den Text der Bedingungen, „Auszug“ nur das, was eine Websuche zeigte, „offen“ nicht gefunden oder nicht gelesen.

| Quelle | Öffentlich kostenlos | Gewerblich | Grundlage |
|---|---|---|---|
| iShares (BlackRock) | nein | nein | BlackRock untersagt Kopieren und Anzeigen, und die Indizes gehören MSCI, S&P, STOXX oder FTSE Russell. [Bedingungen](https://www.ishares.com/uk/individual/en/compliance/terms-and-conditions), gelesen |
| OKX | nein | nein | Anzeigen und Weitergeben nur mit schriftlicher Zustimmung. [Bedingungen](https://www.okx.com/en-eu/help/okx-api-agreement), gelesen |
| Binance | ungeklärt | nein | Nicht gewerblich unter CC BY-NC-SA 4.0. Die Bedingungen zählen dafür aber enge Zwecke auf, eine Webseite ist nicht dabei. [Bedingungen](https://data.binance.vision/Binance_Vision-Terms_of_Use.pdf), gelesen |
| Bitvavo | ungeklärt | ungeklärt | Zur öffentlichen Anzeige nichts gefunden. [Bedingungen](https://www.bitvavo.com/de/developer-agreement), Auszug |
| Bitget | ungeklärt | ungeklärt | Zur öffentlichen Anzeige nichts gefunden. Keine Bedingungen gefunden, offen |
| Bybit | ungeklärt | ungeklärt | Zur öffentlichen Anzeige nichts gefunden. Keine Bedingungen gefunden, offen |
| CoinGecko | nein | nein | Der kostenlose Zugang ist für die eigene Nutzung. Bezahlte Tarife erlauben das Anzeigen. [Bedingungen](https://www.coingecko.com/en/api/pricing), Auszug |
| Coin Metrics | ja | nein | CC BY-NC 4.0, mit Nennung. [Bedingungen](https://coinmetrics.io/community-network-data/), Auszug |
| Bitview | ja | ja | CC BY 4.0, auch gewerblich, mit Nennung. [Bedingungen](https://bitview.space/), gelesen |
| alternative.me | ja | ja | Erlaubt, wenn die Quelle direkt am Wert steht. [Bedingungen](https://alternative.me/crypto/fear-and-greed-index/), Auszug |
| Weltbank | ja | ja | CC BY 4.0, auch gewerblich, mit Nennung. [Bedingungen](https://www.worldbank.org/ext/en/legal/terms-conditions/datasets), gelesen |
| US-Energiebehörde (EIA) | ja | ja | Gemeinfrei, mit Nennung. [Bedingungen](https://www.eia.gov/about/copyrights_reuse.php), gelesen |
| FRED (Federal Reserve Bank of St. Louis) | ja | ja | Nur mit eigenem Schlüssel und nur Reihen von US-Behörden. Andere Reihen gehören Cboe, Nasdaq, Moody’s oder dem Währungsfonds und bleiben gesperrt. [Bedingungen](https://fred.stlouisfed.org/docs/api/terms_of_use.html), gelesen |
| FRED ohne Schlüssel | nein | nein | Die Website schränkt automatisches Auslesen und Speichern ein. [Bedingungen](https://fred.stlouisfed.org/legal/terms/), Auszug |
| Europäische Zentralbank | ja | ja | Erlaubt mit Nennung und unverändert. [Bedingungen](https://www.ecb.europa.eu/services/using-our-site/disclaimer/html/index.en.html), gelesen |
| US-Notenbank | ja | ja | Gemeinfrei, mit Nennung. [Bedingungen](https://www.federalreserve.gov/disclaimer.htm), gelesen |
| OECD | ja | ja | CC BY 4.0 als Regel, auch gewerblich, mit Nennung. Rechte Dritter an einzelnen Reihen bleiben möglich. [Bedingungen](https://www.oecd.org/en/about/terms-conditions.html), Auszug |
| US-Behörden (SEC, CFTC, Finanzministerium, USDA) | ja | ja | Werke von US-Bundesbehörden sind dort gemeinfrei. Die Seiten selbst wurden nicht einzeln gelesen. Keine Bedingungen gefunden, offen |
| Wikimedia | ja | ja | CC0, ohne Auflagen. [Bedingungen](https://wikimedia.org/api/rest_v1/), Auszug |
| Index für geopolitische Risiken (Caldara und Iacoviello) | ungeklärt | ungeklärt | Zur öffentlichen Anzeige nichts gefunden. [Bedingungen](https://www.matteoiacoviello.com/gpr.htm), offen |
| GDELT | ungeklärt | ungeklärt | Die Schlagzeilen gehören den Zeitungen. [Bedingungen](https://www.gdeltproject.org/about.html), offen |
| Telegram | ungeklärt | ungeklärt | Die Beiträge gehören den Kanälen. Keine Bedingungen gefunden, offen |
| X | nein | nein | Nur mit dem eigenen Zugang für die eigene Ansicht. Keine Bedingungen gefunden, offen |
| OpenStreetMap (name-suggestion-index) | ja | ja | BSD-Lizenz, der Hinweis liegt bei. [Bedingungen](https://github.com/osmlab/name-suggestion-index), gelesen |
| Kraken, Coinbase (nur eigene Konten) | entfällt | entfällt | Die App zeigt keine Kurse von dort |
| Enable Banking (nur eigene Konten) | entfällt | nur mit Vertrag | [Bedingungen](https://enablebanking.com/terms), Auszug |
| FinancialJuice | nicht eingebaut | nicht eingebaut | Sammeln und Anzeigen nur mit schriftlicher Erlaubnis, [Nutzungsbedingungen](https://www.financialjuice.com/tos.aspx), gelesen |

Neue Quelle: erst die Bedingungen lesen, dann in `DataLicences` und hier eintragen. Die Seite „Über die App“ liest dieselbe Liste.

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
13. Für eine öffentliche Website: Einstellung nach Abschnitt 5 wählen und fehlende Kurse lizenzieren. Die Bedingungen von MSCI, FTSE Russell, CoinGecko und OECD im vollen Wortlaut lesen; hier lagen nur Auszüge vor. Wird nur das Programm weitergegeben, prüfen lassen, ob die Bedingungen von OKX und iShares auch die Verbreitung eines Programms berühren, das dort abruft.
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
