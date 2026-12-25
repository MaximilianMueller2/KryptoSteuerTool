# 01 – Anleitung: von den Rohdaten zum Steuerreport

Diese Anleitung führt durch den normalen Ablauf. Die App ist eine **Berechnungshilfe, keine Steuerberatung**; prüfe die Ergebnisse vor der Abgabe.

## 1. Starten

```bash
cp .env.example .env     # optional: eigene Passwörter für die Datenbank setzen
docker compose up --build
```

Oberfläche: <http://localhost:4200>. Alle Ports sind nur auf deinem Rechner erreichbar (`127.0.0.1`). Es gibt **keine Anmeldung**: Stelle die App nicht ohne
Zugriffsschutz (VPN, Reverse-Proxy mit Login) ins Netz. Beim ersten Start legt die API die Datenbank selbst an.

## 2. Übersicht: deine Steuermeldungen

Die **Übersicht** (Startseite) listet alle gespeicherten Steuermeldungen untereinander: Jahr, Bezeichnung, Status (vollständig oder Entwurf mit Zahl offener Punkte),
die wichtigsten Zahlen (§ 23, § 22, Futures) und die Downloads. Eine Meldung fasst **alle Konten** eines Jahres zusammen (Trade Republic, Bitget und weitere).
Haben sich die Daten seit dem Speichern geändert (neuer Import, Kurse, Entscheidungen), steht dort „Die Daten haben sich seit dem Speichern geändert“ mit „Neu erstellen“: Die Strecke übernimmt die Angaben und ersetzt beim Speichern die alte Meldung.

## 3. Neue Steuermeldung (Formularstrecke)

„Neue Steuermeldung“ öffnet eine Strecke mit sechs Schritten. „Weiter“ und „Zurück“ führen durch, jeder Schritt lässt sich auch oben direkt anklicken.

1. **Steuerjahr:** Jahr wählen (die letzten vier Jahre und alle Jahre mit Daten), optional Bezeichnung und Name für das Deckblatt.
2. **Konten & Daten:** Jedes Konto zeigt, ob es Daten für das Jahr hat. „Daten hinzufügen“ öffnet den Import direkt am Konto: Datei in die Fläche ziehen,
   **Datei prüfen**, **Übernehmen**. Fehlende Konten legst du mit „+ Trade Republic“, „+ Bitget“, „+ Bitvavo“ oder unter „Andere Börse oder Wallet“ an
   (ein Name gibt es nur einmal). Bitget-Konten haben zusätzlich „Per API synchronisieren“, sobald unter **Konten und Bestand** ein Key mit nur Leserechten hinterlegt ist; sonst steht dort ein Link dorthin.
3. **Euro-Kurse:** zeigt, ob für das Jahr Kurse fehlen. „EZB-Kurse laden“ holt den Dollar-Kurs der EZB (für USDT bei Bitget). Ohne Internet: Datei hochladen.
   Einzelne Kurse trägst du von Hand ein (mit Quelle). Fehlende Kurse werden **nie als 0 € angenommen**.
4. **Prüfen:** offene Punkte des Jahres, nach Art gruppiert und erklärt (z. B. „Auszahlung ohne Ziel“: Ziel wählen – es ist bewusst nichts vorbelegt – und „Als eigenen Transfer bestätigen“; Wertpapier-Buchungen → „Geprüft“).
   Jede Entscheidung steht im Audit-Log und lässt sich zurücknehmen; Rohdaten werden nie verändert.
5. **Zusatzangaben (optional):** Verlustvortrag aus dem Vorjahr, andere private Verkäufe (z. B. Gold), Werbungskosten für Staking und Co., Reform-Entwurf 2027 (nur Vorschau).
   Den **Verlustvortrag** rechnet die App selbst aus, wenn deine Daten Vorjahre enthalten (z. B. eine CSV über mehrere Jahre): Sie rechnet jedes Vorjahr ab dem
   ersten Datenjahr und zeigt die Herleitung (Ergebnis und Vortrag je Jahr). Maßgeblich bleibt der Feststellungsbescheid des Finanzamts; weicht er ab, trag
   seinen Betrag ein. Ein von Hand eingetragener Wert wird nicht überschrieben („Berechneten Wert übernehmen“ setzt ihn zurück).
6. **Zusammenfassung:** alle Angaben mit „Ändern“-Knöpfen, das Ergebnis je Anlage und die **Aufschlüsselung je Konto** mit Gesamtsumme.
   Darunter stehen getrennt die **Nicht-Krypto-Buchungen** (Wertpapiere, Dividenden, Zinsen, Euro-Ein- und Auszahlungen …): importiert, aber nicht Teil
   der Krypto-Berechnung. Wertpapiere und Kapitalerträge erklärst du über die Jahressteuerbescheinigung deines Brokers (Anlage KAP).
   **Speichern** legt die Meldung als festen Stand ab; mit offenen Punkten heißt der Knopf „Als Entwurf speichern“.

Nach dem Speichern öffnet sich die Meldung mit den Downloads. Das **Unterlagenpaket (ZIP)** enthält ein Anschreiben ans Finanzamt, den Gesamtreport,
**einen Kontonachweis je Börse** (z. B. `03-Kontonachweis-2025-Bitget.pdf`), Excel/CSV, die unveränderten Originaldateien und SHA-256-Prüfsummen.
Gib die Meldung erst ab, wenn sie „final“ ist (keine offenen Punkte). Details: `docs/06-berichte.md`.

Im Schritt **Zusatzangaben** trägst du je Konto eine **Kennung** ein (Kunden-ID/UID der Börse, Depotnummer oder Wallet-Adresse). Bei Bitget
übernimmt die App die UID automatisch, sobald der API-Key hinterlegt ist; CSV-Exporte (Trade Republic, Bitvavo, Bitget-Futures) enthalten keine eigene
Kontonummer, dort bleibt das Feld leer, bis du es ausfüllst. Sie erscheint im
Kontenverzeichnis und im Anschreiben, damit das Finanzamt die Konten dir zuordnen kann. Kauf- und Verkaufsgebühren sind bereits abgezogen
und in der Einzelaufstellung je Verkauf ausgewiesen. „Als Vorlage für eine neue Meldung“ übernimmt die Angaben in eine neue Strecke.

## 4. Konten und Bestand

Am besten fängst du hier an: Unter **Konten und Bestand** legst du mit **„Konto hinzufügen“** alle Börsen, Broker und Wallets mit den Angaben fürs
Finanzamt an. Vorlagen für Trade Republic, Bitget und Bitvavo füllen Art, Anbieter und Land aus und sagen dir, wo die Kennung steht (Depotnummer, UID,
Kunden-ID); bei Wallets trägst du nur die **öffentliche** Adresse ein, niemals die Seed-Phrase. Jedes Konto zeigt „Vollständig“ oder was noch fehlt
(Kennung; bei Börsen und Brokern auch das Land) und seinen Datenbestand (unten). „Bearbeiten“ ändert Name, Art, Land, Kennung und
Unterkonto; der Anbieter bleibt fest, weil Importe und die Bitget-Anbindung an ihm hängen.

### Exporte hochladen und Datenbestand

Oben auf der Seite lädst du unter **„Exporte hochladen“** beliebig viele Exporte auf einmal hoch: mit **„ZIP oder Dateien wählen“** ein ZIP (nicht
entpacken) oder einzelne CSV-Dateien, mit **„Entpackten Ordner wählen“** (bzw. per Ziehen) einen **ganzen Ordner**. Die App erkennt jede Datei, ordnet sie dem Konto ihres Brokers zu (gibt es das Konto noch
nicht, legt sie es mit den Vorgaben an) und zeigt je Datei Konto, Zeitraum, neue und schon vorhandene Buchungen. **„Alle übernehmen“** speichert nur
neue Buchungen; was schon gespeichert ist, wird übersprungen, auch wenn sich Dateien überschneiden. Dateien ohne neue Buchungen (z. B. derselbe Export
ein zweites Mal) werden nicht gespeichert. Für eine Datei im allgemeinen CSV-Format wählst du vorher das Konto aus.

Jedes Konto zeigt seinen **Datenbestand**: „Bei Bitget hast du jede Transaktion bis zum …“, „Zuletzt aktualisiert am …“, die Quellen (Dateien mit
Zeitraum, API-Abrufe) und **„Datenbestand (CSV)“** zum Herunterladen. Diese fortlaufende CSV enthält jede Buchung des Kontos aus allen Dateien und
API-Abrufen, chronologisch, ohne Duplikate, mit Herkunft je Zeile; sie wird nicht gespeichert, sondern bei jedem Download aus dem aktuellen Stand erzeugt
und ist damit nach jedem Import und Sync aktuell.

Beim **Sammelexport von Bitget** (ein ZIP mit über 40 Dateien) sind die meisten Dateien leer oder nur Übersichten; die App nutzt die mit den Buchungen und
fasst den Rest in einer Zeile zusammen. Der Export reicht nur **zwei Jahre** zurück. Hattest du davor schon Coins, steht im Konto „Vor dem … fehlen
Transaktionen“: Lade dann zusätzlich einen älteren Export hoch, sonst fehlen Kaufdatum und Kaufpreis dieser Coins.

So genügt bei Bitget **ein** vollständiger CSV-Export (Bitget erlaubt nur wenige kostenlose Exporte): einmal hochladen, danach regelmäßig
„Jetzt synchronisieren“ (oder der tägliche Abruf) hängt neue Buchungen an. Die Bitget-API reicht nur **90 Tage** zurück. Die App zeigt deshalb, bis
wann spätestens du wieder synchronisieren musst, und warnt rot, wenn zwischen zwei Abrufen eine Lücke entstanden ist; schließen lässt sich eine solche
Lücke nur mit einem CSV-Export, der den Zeitraum enthält. Bei Trade Republic und Bitvavo (ohne API) lädst du einfach immer den neuesten Export hoch.
„Lückenlos bis“ ist bei Dateien vorsichtig gerechnet: die letzte Buchung der Datei, weil das Exportdatum nicht in der Datei steht.

Bei Bitget verbindest du dort auch die API (Schritt-für-Schritt-Hinweis im Konto); die UID wird dabei als Kennung übernommen. Darunter steht dein
heutiger Bestand mit Kaufkosten und dem Datum, ab dem ein Verkauf steuerfrei ist. **Löschen** gibt es nur für Konten ohne Buchungen, z. B. ein
versehentlich doppelt angelegtes Konto.

## 5. Woher kommen die Dateien?

| Quelle | Wo bekomme ich die Datei? |
|---|---|
| Trade Republic | Transaktionsexport als CSV aus der Trade-Republic-App bzw. dem Webzugang (Menüpunkt kann sich ändern) |
| Bitget komplett | Sammelexport aus dem Bitget-Webzugang: das ZIP unverändert hochladen (Spot und USDT-M-Futures) |
| Bitget Futures | Bitget: Transaktionsverlauf der USDT-M-Futures als CSV exportieren. Ist der Zeitraum je Export begrenzt, mehrere Dateien nacheinander importieren (Überschneidungen sind unkritisch) |
| Bitget API | **Konten und Bestand**: API-Key mit **nur Leserechten** anlegen und eintragen, dann „Jetzt synchronisieren“ |
| Bitvavo | Im Webzugang (nicht in der App): Profil → Transaktionsverlauf → Exportieren → CSV, am besten „Gesamter Verlauf“ |

Genaue Spalten und Annahmen: `docs/04-importe.md`. Bitget-Exporte für Earn, Margin, Onchain und Unified Account
werden noch nicht als CSV ausgewertet; enthalten sie Buchungen, meldet die App das beim Hochladen.

## 6. Sichern

```bash
scripts/backup.sh            # Datenbank und Schlüsselring nach ./backups
scripts/restore.sh backups/db-….dump [backups/keys-….tar.gz]
```

Mache vor jedem größeren Import und nach der Steuererklärung ein Backup und lege es verschlüsselt und getrennt vom Rechner ab.

## 7. Wohin mit den Zahlen? (Steuererklärung, z. B. mit WISO)

Die folgenden Hinweise sind allgemeine Orientierung aus öffentlichen Quellen, **keine Beratung**; Formulare und Programmmenüs ändern sich von Jahr zu Jahr. Prüfe die Zeilen im aktuellen Formular.

- **Verkäufe und Tausch von Krypto (§ 23 EStG):** Anlage SO, Abschnitt „Private Veräußerungsgeschäfte“, andere Wirtschaftsgüter (Kryptowerte). Dort kommen Zeitraum, Veräußerungspreis, Anschaffungskosten,
  Werbungskosten (Gebühren) und Gewinn/Verlust hin: genau die Zeilen im Abschnitt „Anlage SO“ der Zusammenfassung im Bericht. Bei vielen Einzelgeschäften reicht in der Regel eine Summe mit Verweis auf die beigefügte Einzelaufstellung.
  Gewinne unter 1.000 € im Jahr (bis 2023: 600 €) sind steuerfrei (Freigrenze); wird sie erreicht, ist der **gesamte** Gewinn steuerpflichtig. Verkäufe nach mehr als einem Jahr Haltedauer sind steuerfrei.
- **Staking, Lending und ähnliche Einnahmen (§ 22 Nr. 3 EStG):** ebenfalls Anlage SO, eigener Abschnitt „Einkünfte aus sonstigen Leistungen“; Freigrenze 256 €.
- **Futures (Bitget):** gelten als Termingeschäfte, also Einkünfte aus Kapitalvermögen: Anlage KAP (ausländischer Anbieter ohne inländischen Steuerabzug). Die frühere 20.000-€-Grenze für Terminverluste ist
  durch das Jahressteuergesetz 2024 rückwirkend ab 2024 entfallen. Weil du hauptsächlich Futures handelst, lohnt sich hier eine kurze Rücksprache mit Steuerberatung oder Finanzamt, vor allem zur Einordnung und zu Verlusten.
- **Trade Republic (Wertpapiere):** Die Jahressteuerbescheinigung des Brokers ist maßgeblich; Krypto bei Trade Republic ist dort nicht enthalten und gehört in die Anlage SO.
- **Belege:** Einzelaufstellung (PDF/Excel) bereithalten oder beifügen. Eine automatische Übermittlung an ELSTER gibt es nicht.

Quellen für Zeilenangaben und Hintergründe (Stand Recherche 20.10.2026, bitte aktuell gegenprüfen): [Blockpit: Krypto in WISO eintragen](https://www.blockpit.io/de-de/steuer-guides/krypto-wiso-steuer-eintragen-anleitung),
[Waltio: Krypto-Steuererklärung 2026](https://www.waltio.com/de/krypto-steuererklaerung-2026/),
[CMS: Verlustverrechnung bei Termingeschäften entfällt](https://cms.law/de/deu/legal-updates/ade-verlustabzugsbeschraenkung-fuer-termingeschaefte-gesetzgeber-bereinigt-verfassungswidrigkeit).

## 8. Steuererklärung vorbereiten

1. Reiter „Steuererklärung“, „Neues Profil“: Angaben zur Person einmal eintragen und die eigenen Konten ankreuzen. Für ein Unternehmen ein eigenes Profil anlegen.
2. Auf der Karte das Jahr wählen und „Steuererklärung starten“. Bereiche mit Daten sind schon ausgewählt.
3. Zahlen aus Lohnsteuerbescheinigung und Jahressteuerbescheinigung des Brokers eintragen. Gespeichert wird von selbst; oben steht die Schätzung.
4. Unter „Ergebnis“ die Hinweise klären, unter „Abgabe“ die Werte in Mein ELSTER kopieren, dort prüfen und absenden.

Direkt senden kann die App nicht (siehe `docs/08-steuererklaerung.md`).

## Wenn etwas nicht stimmt

| Beobachtung | Mögliche Ursache |
|---|---|
| „API nicht erreichbar“ | `docker compose ps`: läuft `api` und ist `healthy`? Logs: `docker compose logs api` |
| Datei wird nicht erkannt | Dateityp von Hand wählen; Datei unverändert exportieren (kein Excel-Speichern) |
| Bitget-Zeitzone falsch | Beim Import „Zeitzone der Datei“ angeben (z. B. `UTC+2`); die App leitet sie sonst aus den Funding-Zeiten ab |
| Bestand negativ / „Bestand reicht nicht“ | Es fehlt Historie (früherer Export, Transfer von anderswo) |
| Ein Konto ist doppelt da | Unter **Konten und Bestand** das leere Konto löschen |
| Futures-Summe 0 € | EUR-Kurse fehlen: Schritt „Euro-Kurse“ der Steuermeldung |
