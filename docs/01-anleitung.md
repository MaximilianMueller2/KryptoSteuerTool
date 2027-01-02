# 01 – Anleitung: Schritt für Schritt durch die App

**Benouly Financial Assistant** (kurz Benouly FA) – Total Financial Control. Bis Dezember 2026 hieß die App „Krypto-Steuer“.

Diese Anleitung führt durch den normalen Ablauf. Die App ist eine **Berechnungshilfe, keine Steuerberatung**; prüfe die Ergebnisse vor der Abgabe.

## 1. Starten

```bash
cp .env.example .env     # optional: eigene Passwörter für die Datenbank setzen
docker compose up --build
```

Oberfläche: <http://localhost:4200>. Alle Ports sind nur auf deinem Rechner erreichbar (`127.0.0.1`). Es gibt **keine Anmeldung**: Stelle die App nicht ohne
Zugriffsschutz (VPN, Reverse-Proxy mit Login) ins Netz. Beim ersten Start legt die API die Datenbank selbst an.

## 2. Start: Was möchtest du wissen?

Die Startseite zeigt das Wichtigste auf einen Blick: dein **Vermögen** mit Verlauf, wie viel deiner Coins du heute **steuerfrei** verkaufen könntest, deinen nächsten Schritt zur **Steuer**, den Stand deiner **Konten**, was dir laut **Finanzplan** im Monat bleibt, die wichtigsten **Meldungen** und die Lage am **Markt**. Jede Kachel führt zu ihren Einzelheiten. Ohne Daten fragt sie „Wo liegt dein Geld?“: Füge ein Konto hinzu, trag etwas von Hand ein oder lade gleich deine Exporte hoch.

**Konten** steht auf jeder Seite oben rechts, weil alles andere daraus entsteht: Dort verbindest du Banken, Börsen und Broker und lädst Dateien hoch. Exporte kannst du auch irgendwo in die App ziehen, sie öffnet dann das passende Fenster.

**Wo bin ich?** Der Pfad über jeder Seite („Überblick > Finanzplan > Ausgaben“) sagt es dir, jeder Teil davon führt zurück. Die Leiste darunter im Kopf zeigt, was es im selben Bereich noch gibt, und am Ende einer Seite steht, wie es weitergeht: Konten, Vermögen, Finanzplan, Steuer. Der Markt steht für sich.

**Vielleicht nicht mehr aktuell:** Kommt ein Konto ohne Anbindung länger als 30 Tage ohne neuen Export aus, steht das auf dem Überblick unter „Zu erledigen“ und auf Konten, Vermögen und Steuer. Dasselbe gilt, wenn der Abruf einer Börse seit Tagen gestört ist oder deine Bank Bewegungen meldet, die im letzten Export fehlen. Gab es einfach nichts Neues, genügt ein Klick auf „Es gab nichts Neues“; ein Export ohne neue Buchungen zählt genauso.

- **Deine Finanzen:** **Vermögen** (Wie viel ist alles zusammen wert?), **Finanzplan** (Wohin geht mein Geld, und was kann ich daraus machen?), **Steuer** (Was muss ich versteuern?). Alle drei entstehen von selbst aus deinen **Konten**.
- **Der Markt:** getrennt nach **Krypto** (Marktlage, Indikatoren, Kursprognose, Coin-Check), **Aktien** (dazu der Aktien-Check) und **Rohstoffe** (jeweils Marktlage, Indikatoren, Kursprognose). Dafür brauchst du keine eigenen Daten, und nichts davon fließt in die Steuer ein.

**Schrift zu klein?** Das Zahnrad oben rechts stellt die ganze App auf „Groß“ oder „Sehr groß“. Die Wahl gilt für alle Seiten und bleibt in diesem Browser gemerkt.

**Ein Wort ist unklar?** „Begriffe“ unten auf jeder Seite erklärt alle Fachwörter in ein, zwei Sätzen.

**Suchen** (oben rechts oder Strg+K) findet Seiten, Themen und Coins, auch über andere Begriffe: „Haltefrist“, „Gold“, „DAX“ oder „SOL“.
Die Leiste oben bleibt beim Scrollen stehen und hebt den Bereich hervor, in dem du gerade bist. Das Logo links und „Überblick“ führen zur Startseite.

Ein Klick auf einen Bereich öffnet ihn; seine Seiten stehen dann in der zweiten Leiste. Auf dem Handy liegen die Bereiche als feste Leiste am unteren Rand. Unter **Markt** wechselst du in der zweiten Leiste zwischen Krypto, Aktien und Rohstoffen.

**Zu erledigen** auf dem Überblick sammelt alles, was noch offen ist: unvollständige Coins, Konten mit altem Stand, Hinweise aus dem Finanzplan und offene Schritte der Steuer. Jeder Punkt führt direkt an seine Stelle.

Unter **Steuer** führt die Übersicht durch das gewählte Jahr und hebt den nächsten Schritt hervor:

1. **Konten vollständig machen** (**Konten**): alle Käufe und Verkäufe deiner Börsen und Broker, abgerufen oder als Datei.
2. **Krypto prüfen**: Die App rechnet und fragt nach, wenn etwas unklar ist. Ergebnis ist der **Krypto-Report** mit den Unterlagen fürs Finanzamt.
3. **Steuererklärung ausfüllen** (Reiter **Steuererklärung**): ein paar Fragen beantworten, Erstattung sehen, Werte nach Mein ELSTER übertragen.

Darunter stehen die gespeicherten Krypto-Reports. Ein Report fasst **alle Konten** eines Jahres zusammen. Haben sich die Daten seit dem Speichern geändert
(neuer Import, Kurse, Entscheidungen), steht das dabei; „Neu berechnen“ übernimmt die Angaben und ersetzt den alten Report beim Speichern.

## 3. Krypto prüfen

Vier Schritte; „Weiter“ und „Zurück“ führen durch, jeder Schritt lässt sich auch oben direkt anklicken.

1. **Jahr und Daten:** Jahr wählen und nachsehen, ob jedes Konto Daten für das Jahr hat. Fehlt etwas, lädst du es hier direkt hoch; bei Bitget mit hinterlegtem
   API-Key genügt „Neue Buchungen abrufen“.
2. **Prüfen:** nur die Punkte, die die App nicht allein entscheiden kann, mit Coin, Menge, Zeitpunkt und Konto.
   - **Euro-Kurs fehlt:** Die App ermittelt Kurse selbst, bei der Europäischen Zentralbank (USDT und andere Dollar-Coins) und in der Kurshistorie von Bitget, Bitvavo,
     Binance, Bybit und OKX. Findet sie nirgends einen, trägst du ihn direkt an der Buchung ein (mit Quelle). Ohne Internet: EZB-Datei auswählen. Fehlende Kurse werden **nie als 0 €
     angenommen**.
   - **Vor deinem Export gekauft:** Coins, die schon auf dem Konto lagen, als der Export beginnt. Am besten ist ein älterer Export. Sonst genügt ein Klick auf „Kurs vom … nehmen“
     (die Haltefrist beginnt dann auch erst an diesem Tag), oder du trägst Kaufdatum und Betrag ein und hebst den Beleg auf. USDT und andere Dollar-Coins setzt die App ohne
     Rückfrage an. Unter „Bestand vor deinem Export“ siehst und änderst du alles.
   - **Wohin ging diese Auszahlung?** Eigenes Konto antippen und „Ging an mich“. Es ist bewusst nichts vorbelegt.
   - **Woher kam diese Einzahlung?** Export des Kontos hochladen, von dem die Coins kamen.
   - Solange ein Punkt offen ist, rechnet die App für diesen Coin nicht weiter; danach können neue Fragen auftauchen.
   - Jede Entscheidung steht im Audit-Log und lässt sich zurücknehmen; Rohdaten werden nie verändert.
3. **Zusatzangaben (freiwillig):** Name fürs Deckblatt (kommt aus dem Steuerprofil), Krypto-Verluste aus Vorjahren, andere private Verkäufe (z. B. Gold), Kosten für Staking.
   Den **Verlustvortrag** rechnet die App selbst aus, wenn deine Daten Vorjahre enthalten: Sie rechnet jedes Vorjahr ab dem ersten Datenjahr und zeigt die Herleitung. Passt ein früher eingetragener Betrag nicht mehr zu deinen Daten, steht das beim Ergebnis, und ein Klick übernimmt den neuen.
   Maßgeblich bleibt der Feststellungsbescheid des Finanzamts; weicht er ab, trag seinen Betrag ein. Ein von Hand eingetragener Wert wird nicht überschrieben.
   Darunter ergänzt du fehlende **Kennungen** (Kunden-ID/UID, Depotnummer, Wallet-Adresse), damit das Finanzamt die Konten dir zuordnen kann. Der Reform-Entwurf 2027 (nur Vorschau)
   erscheint erst für Jahre ab 2027.
4. **Ergebnis:** was in die Steuererklärung kommt. Balken zeigen, wie viel von der Freigrenze verbraucht ist; „Je Konto“ und „Deine Zusatzangaben“ klappst du auf. **Nicht-Krypto-Buchungen** (Wertpapiere, Dividenden, Zinsen, Euro-Ein- und Auszahlungen …)
   stehen zugeklappt darunter: importiert, aber nicht Teil der Krypto-Berechnung. Was du mit Wertpapieren verdient hast, zeigt „Aktien und Fonds“; maßgeblich ist die Jahressteuerbescheinigung deines Brokers
   (Anlage KAP). **Speichern** legt den Report als festen Stand ab; mit offenen Punkten heißt der Knopf „Als Entwurf speichern“.

Nach dem Speichern öffnet sich der Report mit den Downloads. Das **Paket (ZIP)** enthält ein Anschreiben ans Finanzamt, den Gesamtreport,
**einen Kontonachweis je Börse** (z. B. `03-Kontonachweis-2025-Bitget.pdf`), Excel/CSV, die unveränderten Originaldateien und SHA-256-Prüfsummen.
Kauf- und Verkaufsgebühren sind bereits abgezogen und in der Einzelaufstellung je Verkauf ausgewiesen. Gib den Report erst ab, wenn kein Punkt mehr offen ist.
Details: `docs/06-berichte.md`.

## 4. Konten

Am besten fängst du hier an und lädst einfach deine Exporte hoch; fehlende Konten von Trade Republic, Scalable, Bitget und Bitvavo legt die App dabei selbst an.
Alle anderen Börsen, Broker und Wallets legst du mit **„Konto hinzufügen“** an:

1. **Suchen:** Tippe den Namen ein, zum Beispiel „Bybit“, und klicke den Treffer mit Logo an. Tippfehler sind kein Problem. Steht dein Anbieter nicht in der Liste, übernimm den getippten Namen.
2. **Art und Land** setzt die App selbst. Der Unterschied: Bei einer **Börse** kaufst und tauschst du Krypto direkt, ein **Broker** ist eine Bank oder App mit Depot für Aktien und ETFs, die Krypto nebenbei anbietet,
   bei einer **Wallet** verwahrst du die Coins selbst. Nur bei unbekannten Namen musst du das selbst wählen. Bei manchen Anbietern bleibt das Land offen, weil es davon abhängt, mit welcher Firma du den Vertrag hast.
3. **Weg wählen:** Die App schlägt den vor, der am wenigsten Arbeit macht, und führt dich Schritt für Schritt hindurch. **„Später“** schließt das Fenster; das Konto bleibt, und der Knopf oben rechts an der Karte öffnet es wieder.

Dieser Knopf ist immer derselbe: **Verbinden**, **Datei hochladen** oder der Stand der Verbindung. Im Menü daneben (drei Punkte) stehen Datei hochladen, Angaben ändern, Löschen und die **Hilfe** zu diesem Anbieter: wo die Datei zu finden ist,
was geholt wird, wer etwas sieht und wie du es wieder beendest. Dieselbe Hilfe gibt es oben auf der Seite für alle Anbieter. Bei Wallets trägst du nur die **öffentliche** Adresse ein, niemals die Seed-Phrase.
Liegen in der Wallet Bitcoin, Ethereum oder Solana, holt **„Verbinden“** am Konto den Bestand direkt aus der Blockchain und hält ihn alle 30 Minuten aktuell. Bei Bitcoin nimmst du am besten den öffentlichen Kontoschlüssel (xpub, ypub oder zpub) aus den
Kontoeinstellungen deiner Wallet, weil viele Wallets für jede Zahlung eine neue Adresse nehmen. Für die Steuer ordnest du Überweisungen an die Wallet weiter unter „Krypto prüfen“ zu.
Fehlt etwas fürs Finanzamt, steht am Konto genau ein Knopf dafür, z. B. „UID ergänzen“ oder bei einem Broker „Depotnummer ergänzen“ (eine Kunden-ID ist dort nicht nötig). „Angaben ändern“ im Menü ändert Name, Art, Land,
Kennung und Unterkonto; der Anbieter bleibt fest, weil Importe und der automatische Abruf an ihm hängen.

Deine Konten stehen nach Art geordnet in Karten zum Ausklappen: Bankkonten, Broker, Kryptobörsen, Wallets, Immobilien und weitere Vermögenswerte. Zugeklappt siehst du Anzahl, Wert und Namen; fehlen Buchungen
oder ist ein Abruf gestört, steht das ebenfalls schon dort. Arten, die du nicht nutzt, erscheinen nicht. Immobilien, Edelmetalle, Bargeld und Schulden trägst du unter „Vermögen“ ein, hier werden sie nur mitgezeigt. Bankkonten legst du hier an und verbindest sie, oder du trägst auch sie von Hand ein.

### Passende Börse finden

Noch kein Konto oder unsicher, ob deins gut ist? **„Passende Börse finden“** oben auf der Seite empfiehlt nach ein paar Antworten (Wohnort, Krypto, Aktien oder beides, was das Konto können soll, was dir wichtig ist, üblicher Betrag)
eine Börse oder einen Broker und dazu ein zweites Konto für den Notfall. Du siehst die Gebühr für deinen Betrag, was bei einer Pleite mit deinem Geld passiert, die Zulassung, bekannte Ausfälle und die Quellen.
Willst du mehr als kaufen und halten, wähle die Funktionen aus: Hebel und Futures, Stop-Loss, Sparplan, Staking oder viele Coins. Wer sie nachweislich hat, steht dann vorn, auch wenn er teurer ist.
Liegen mehrere gleichauf, steht das dabei. Der Finder fragt keinen Standort ab und sendet nichts. Preise ändern sich: Sieh vor dem Eröffnen in die Preisliste des Anbieters. Keine Anlageberatung.

### Exporte hochladen und Datenbestand

Oben auf der Seite lädst du beliebig viele Exporte auf einmal hoch: mit **„Dateien wählen“** ein ZIP (nicht
entpacken) oder einzelne CSV-Dateien, mit **„Ordner wählen“** (bzw. per Ziehen) einen **ganzen Ordner**. Geprüft wird sofort. Die App erkennt jede Datei, ordnet sie dem Konto ihres Brokers zu (gibt es das Konto noch
nicht, legt sie es mit den Vorgaben an) und zeigt je Datei Konto, Zeitraum, neue und schon vorhandene Buchungen. **„Übernehmen“** speichert nur
neue Buchungen; was schon gespeichert ist, wird übersprungen, auch wenn sich Dateien überschneiden. Dateien ohne neue Buchungen (z. B. derselbe Export
ein zweites Mal) werden nicht gespeichert. Wird etwas falsch oder gar nicht erkannt, legst du unter
„Falsch erkannt?“ Konto, Dateityp oder Zeitzone selbst fest; für das allgemeine CSV-Format ist das Konto Pflicht.

Jedes Konto zeigt als **Zeitstrahl**, bis wann deine Daten reichen: „Jede Transaktion bis zum …“. Wo Buchungen fehlen, hat der Balken eine Lücke. Ein Klick auf „… Buchungen aus … Dateien“ zeigt den Rest:
letzte Aktualisierung, die Quellen (Dateien mit Zeitraum, API-Abrufe) und **„Alle Buchungen (CSV)“** zum Herunterladen. Diese fortlaufende CSV enthält jede Buchung des Kontos aus allen Dateien und
API-Abrufen, chronologisch, ohne Duplikate, mit Herkunft je Zeile; sie wird nicht gespeichert, sondern bei jedem Download aus dem aktuellen Stand erzeugt
und ist damit nach jedem Import und Sync aktuell.

Beim **Sammelexport von Bitget** (ein ZIP mit über 40 Dateien) sind die meisten Dateien leer oder nur Übersichten; die App nutzt die mit den Buchungen und
fasst den Rest in einer Zeile zusammen. Der Export reicht nur **zwei Jahre** zurück. Hattest du davor schon Coins, steht im Konto „Vor dem … fehlen
Transaktionen“: Lade dann zusätzlich einen älteren Export hoch, sonst fehlen Kaufdatum und Kaufpreis dieser Coins.

So genügt bei Bitget **ein** vollständiger CSV-Export (Bitget erlaubt nur wenige kostenlose Exporte): einmal hochladen, danach regelmäßig
„Jetzt abrufen“ (oder der tägliche Abruf) hängt neue Buchungen an. Die Bitget-API reicht nur **90 Tage** zurück. Die App zeigt deshalb, bis
wann spätestens du wieder abrufen musst, und warnt rot, wenn zwischen zwei Abrufen eine Lücke entstanden ist; schließen lässt sich eine solche
Lücke nur mit einem CSV-Export, der den Zeitraum enthält. Bei Trade Republic und Scalable lädst du einfach immer den neuesten Export hoch.

**Exporte von selbst einlesen:** Unter dem Upload auf „Ordner wählen“ klicken und z. B. einen OneDrive-Ordner aussuchen. Speicherst du dort vom Handy aus einen Export („Teilen“), liest ihn die offene App selbst ein; die Schritte stehen in der Hilfe zu deinen Konten. Das geht in Chrome und Edge.

**Scalable verbinden:** Am Windows-Rechner, auf dem die App läuft, beim Konto auf „Verbinden“ klicken, die Datei laden und doppelt anklicken. Sie holt das offizielle Programm von Scalable und öffnet dessen Anmeldung im Browser. Fragt Windows nach, ob du die Datei ausführen willst, wähle „Weitere Informationen“ und „Trotzdem ausführen“. Danach kommen Depot, Guthaben und Kurse jede Stunde von selbst, auch die Kurse deiner Wertpapiere bei Trade Republic. Etwa einmal in der Woche meldest du dich neu an, mit derselben Datei. „Trennen“ in der App beendet auch den stündlichen Abruf. Die App sieht dein Passwort nie, und die Datei arbeitet nur mit Schreibsperre. Für die Steuer brauchst du weiter den Export; die App sagt dir, wenn Käufe fehlen.

**Bank oder Trade Republic verbinden:** Das Konto anlegen oder öffnen und auf „Verbinden“ klicken. Danach sind es zwei Schritte:

1. **Konto einmalig freigeben.** „Enable Banking öffnen“, dort bei deiner Anwendung auf „Link accounts“ klicken, die Bank wählen und bestätigen. Das ist bei jeder Bank einmal nötig, fertig ist es, wenn sie dort in der Liste steht.
2. **Bei deiner Bank anmelden.** Der Knopf führt direkt zur Bank, bei Trade Republic zum QR-Code. Danach landest du von selbst wieder in der App, und der erste Kontostand wird geholt. Kopieren musst du nichts.

Beide Anmeldungen sehen gleich aus, ersetzen sich aber nicht: Die erste gibt das Konto bei Enable Banking frei, die zweite verbindet es mit der App. Fehlt die erste, sagt die App „Es fehlt nur noch die Freigabe“. Beliebig viele Banken und Konten gehen so, auch mehrere Anmeldungen nebeneinander.

- **Nur beim allerersten Mal** richtest du einen kostenlosen Zugang bei Enable Banking ein (etwa zehn Minuten); die App führt dich durch. Der Schlüssel bleibt danach gespeichert und gilt für alle Banken.
- **Der Browser warnt beim ersten Rückweg vor „localhost“.** Das ist dein eigener Rechner: „Erweitert“, dann „Weiter zu localhost“.
- **Kommt stattdessen eine Fehlerseite**, ist Port 443 auf deinem Rechner belegt oder die App läuft ohne Docker. Dann am Konto „Der Browser zeigte danach eine Fehlerseite?“ aufklappen und die Adresse aus der Adresszeile einfügen.

Die App sieht weder Zugangsdaten noch PIN. Guthaben und Umsätze kommen alle acht Stunden von selbst. Öfter geht es nicht, weil Banken nur vier Abrufe am Tag erlauben; am Konto steht, wann der nächste ansteht. Nach höchstens 90 Tagen meldest du dich neu an, manche Banken erlauben länger; die Freigabe aus Schritt 1 bleibt. Für die Steuer zählt nichts davon.

**Trade Republic:** Nach dem Verbinden kommt dein Guthaben von selbst, und die App sagt dir, wenn es Bewegungen gibt, die im letzten Export noch fehlen.
Was in deinem Depot liegt, gibt Trade Republic auf diesem Weg nicht heraus; das kommt aus dem Export. Läuft ein Sparplan, zählt die App ihn bis dahin geschätzt mit und kennzeichnet das. Alle anderen Bewegungen stehen unter „Vermögen“ als noch nicht zugeordnet.

**Von selbst aktuell:** Ist bei Bitget, Bitvavo, Bybit, Kraken, Kraken Futures oder Coinbase ein API-Key hinterlegt, holt die App neue Buchungen beim Start und beim Öffnen. Danach prüft sie alle zehn Sekunden den
Kontostand und holt bei einer Änderung sofort die Buchungen dazu. Oben steht, wie viele Konten live sind; ein Klick führt zu den Konten. Am Konto steht **Live**, **Verbinden** (es fehlt nur der Key) oder **Datei hochladen**.
Dein Passwort braucht die App nie, nur einen eigenen Key mit Leserecht. Am Konto siehst du den **Kontostand direkt von der Börse** mit ungefährem Euro-Wert; klappt ein Abruf nicht, steht dort der Grund.
„Lückenlos bis“ ist bei Dateien vorsichtig gerechnet: die letzte Buchung der Datei, weil das Exportdatum nicht in der Datei steht.

Bei Bitget, Bitvavo, Bybit, Kraken, Kraken Futures und Coinbase verbindest du dort auch die API („Verbinden“ oben rechts an der Karte); bei Bitget, Bybit und Kraken wird die Nummer des Kontos dabei als Kennung übernommen.
**Löschen** gibt es nur für Konten ohne Buchungen, z. B. ein
versehentlich doppelt angelegtes Konto.

## 5. Woher kommen die Dateien?

| Quelle | Wo bekomme ich die Datei? |
|---|---|
| Trade Republic | Transaktionsexport als CSV aus der Trade-Republic-App bzw. dem Webzugang (Menüpunkt kann sich ändern) |
| Bitget komplett | Sammelexport aus dem Bitget-Webzugang: das ZIP unverändert hochladen (Spot und USDT-M-Futures) |
| Bitget Futures | Bitget: Transaktionsverlauf der USDT-M-Futures als CSV exportieren. Ist der Zeitraum je Export begrenzt, mehrere Dateien nacheinander importieren (Überschneidungen sind unkritisch) |
| Bitget API | Reiter **Konten**, beim Bitget-Konto: API-Key mit **nur Leserechten** anlegen und eintragen, dann „Jetzt abrufen“ |
| Bybit API | Reiter **Konten**, beim Bybit-Konto: auf der Website einen Key vom Typ „System-generated“ mit „API Transaction“ und „Read-Only“ anlegen, alle Bereiche anhaken und eintragen. Reicht zwei Jahre zurück; ohne feste IP-Adresse nach drei Monaten erneuern |
| Bitvavo API | Reiter **Konten**, beim Bitvavo-Konto: API-Key **nur mit Leserecht** anlegen und eintragen |
| Kraken API | Reiter **Konten**, beim Kraken-Konto: Key nur mit „Query Funds“ und „Query ledger entries“ anlegen und eintragen. Der erste Abruf kann einige Minuten dauern |
| Kraken Futures | Reiter **Konten**, eigenes Konto „Kraken Futures“: dort bei „General API“ „Read Only“ und bei „Withdrawal API“ „No Access“ wählen, Key eintragen. Ein Key von Kraken selbst passt nicht |
| Coinbase API | Reiter **Konten**, beim Coinbase-Konto: im Portal für Entwickler einen Key nur mit „View“ und der Signatur „ECDSA“ anlegen, Name und privaten Schlüssel eintragen |
| Scalable Capital | Im Webzugang die Transaktionen als CSV exportieren (Aufbau noch nicht mit einer echten Datei geprüft; Zahlen bitte vergleichen) |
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
  durch das Jahressteuergesetz 2024 in allen noch offenen Fällen entfallen. Eine Haltefrist gibt es für Futures nicht. Für die USDT, mit denen du handelst, gilt sie dagegen schon: Ein Verlust wird mit ihnen bezahlt, das ist ein Abgang nach § 23. Bei Zweifeln hilft eine Steuerberatung oder das Finanzamt.
- **Aktien, ETF und andere Wertpapiere:** Die Seite „Aktien und Fonds“ unter „Steuer“ zeigt je Jahr und Depot Gewinne, Dividenden, Zinsen und die schon abgeführte Steuer. Beantworte die Fragen unter „Fragen an dich“; freiwillige sind eingeklappt.
  Führt dein Broker keine deutsche Steuer ab, trägt die App die Werte selbst in die Steuererklärung ein. Regeln und Grenzen: [36](36-wertpapiere.md).
- **Trade Republic (Wertpapiere):** Die Jahressteuerbescheinigung des Brokers ist maßgeblich; Krypto bei Trade Republic ist dort nicht enthalten und gehört in die Anlage SO.
- **Belege:** Einzelaufstellung (PDF/Excel) bereithalten oder beifügen. Eine automatische Übermittlung an ELSTER gibt es noch nicht.

Quellen für Zeilenangaben und Hintergründe (Stand Recherche 20.10.2026, bitte aktuell gegenprüfen): [Blockpit: Krypto in WISO eintragen](https://www.blockpit.io/de-de/steuer-guides/krypto-wiso-steuer-eintragen-anleitung),
[Waltio: Krypto-Steuererklärung 2026](https://www.waltio.com/de/krypto-steuererklaerung-2026/),
[CMS: Verlustverrechnung bei Termingeschäften entfällt](https://cms.law/de/deu/legal-updates/ade-verlustabzugsbeschraenkung-fuer-termingeschaefte-gesetzgeber-bereinigt-verfassungswidrigkeit).

## 8. Steuererklärung vorbereiten

1. Reiter „Steuererklärung“: Name und Jahr eintragen, „Los geht’s“. Hast du schon ein Profil, öffnest du auf der Karte das Jahr oder fügst ein weiteres hinzu.
2. Die App stellt eine Frage nach der anderen. Was sie aus deinen Konten, Belegen und dem Profil kennt, fragt sie nicht. **„Später“** merkt eine Frage vor, etwa weil der Beleg fehlt. Gespeichert wird
   von selbst; du kannst jederzeit aufhören und machst beim nächsten Mal an derselben Stelle weiter. „Übersicht“ zeigt alle Antworten, ein Klick ändert sie.
   **Lohn:** Bei der Frage nach dem Lohn deine Gehaltsabrechnungen als PDF, Foto oder ZIP hochladen, am schnellsten die Lohnsteuerbescheinigung oder die Dezember-Abrechnung. Die App trägt Lohn,
   Steuern und Versicherungen ein und zeigt, welche Monate noch fehlen. Monate ohne Job antippen. Steht an einem Beleg „Prüfen“, die Beträge einmal vergleichen. Fotos und Scans liest die App
   auch; dort vergleichst du die Beträge immer einmal mit dem Bild und bestätigst sie.
3. Wer Formulare lieber mag: „Alle Felder auf einer Seite“ steht unter der Übersicht.
4. Unter „Ergebnis“ siehst du als Balken, was du schon gezahlt hast und was die Steuer fürs Jahr ist („So gerechnet“ zeigt die Rechnung). Dort die Hinweise klären („Klären“ führt zu den offenen Krypto-Punkten und danach zurück), unter „Abgabe“ die Werte in Mein ELSTER kopieren, dort prüfen und absenden. Fertige Formulare hakst du ab, „Als abgegeben markieren“ schließt das Jahr ab.
5. Kommt der Steuerbescheid, unter „Abgabe“ auf „Bescheid eintragen“ und die Zahlen abschreiben. Die App zeigt, wo das Finanzamt anders gerechnet hat und bis wann ein Einspruch möglich ist.

**Belege:** Bei Fragen zu Ausgaben kannst du Rechnungen und Quittungen als PDF oder Foto dazulegen. Unter „Abgabe“ siehst du, was noch fehlt, und bekommst alles zum Jahr als ZIP. Einreichen musst du sie nur,
wenn das Finanzamt fragt. **Nächstes Jahr** übernimmt die App, was meist gleich bleibt, und fragt dich, ob es noch stimmt.

**Verheiratet oder verpartnert?** Lege für jede Person ein eigenes Profil an und verbinde beide im Profil unter „Gemeinsam mit“. In der Steuererklärung wechselst du oben zwischen euch beiden. Unter
„Ergebnis“ steht, was gemeinsam und was einzeln herauskäme; ihr entscheidet. Gemeinsame Ausgaben wie Handwerker tragt ihr nur bei einer Person ein, gemeinsame Kinder ebenso.

**Kinder, Rente, Versicherungen:** Bei „Hast du Kinder?“ genügen Vorname, Geburtstag und Steuer-ID; ob Kindergeld oder Freibetrag mehr bringt, rechnet die App aus. Nach der Rente fragt sie, wenn du „Rente“ bei den
Einnahmen antippst. Nach Haftpflicht und ähnlichen Versicherungen fragt sie nur, wenn sie bei dir noch zählen würden.

**Direkt ans Finanzamt senden** ist vorbereitet, aber gesperrt: Dafür muss die Finanzverwaltung die App erst als Steuersoftware zulassen. Bis dahin überträgst du die Werte nach Mein ELSTER (siehe `docs/08-steuererklaerung.md`).

## 9. Indikatoren

Unter **Markt** hat jede Klasse (Krypto, Aktien, Rohstoffe) eine Seite „Indikatoren“. Oben rechts wählst du den Coin, das Land oder den Rohstoff; die App merkt sich deine Wahl. Der **Überblick** zeigt zuerst, welche bekannten Signale gerade anschlagen, und **ob sie früher halfen**: „Half in beiden Zeiträumen“, „Uneinheitlich“, „Half nicht“ oder „Zu wenig Geschichte“. Ein Klick auf eine Zeile zeigt den Beleg.
**Trend**, **Schwung** und **Bewertung und Risiko** enthalten die Schaubilder, **Monate im Vergleich** zeigt gute und schwache Monate, **Trefferquote** alle Signale nach Verlässlichkeit. Auch ein bewährtes Signal ist keine Garantie, weil alle Märkte oft gemeinsam fallen. Rechenweg: `docs/20-indikatoren.md`.

### Bitcoin

Alle Indikatoren sind gleich geordnet: **Überblick**, **Bewertung**, **Trend** und, außer bei anderen Coins als Bitcoin, **Stimmung & Umfeld**. Hat eine Ansicht viele Teile, klappst du sie einzeln auf. Bei Aktien und Rohstoffen gibt es zusätzlich:

- **Bewertung und Risiko:** Ist der Markt teuer? Bei Aktien Buffett Indicator, CAPE, Equity Risk Premium und Dividend Yield, bei Rohstoffen der Preis nach Abzug der Inflation. Die Balken „Was in den folgenden Jahren kam“ zeigen, wie es nach günstigen und teuren Zeiten weiterging. Für das nächste Jahr sagt die Bewertung fast nichts.
- **Stimmung:** Wie ängstlich oder gierig sind die Anleger, und worauf setzen große Spekulanten?
- **Wirtschaft:** Zinsen, Inflation, US-Dollar und Arbeitsmarkt.
- **Monate im Vergleich:** Welche Monate früher gut liefen, und ob das verlässlich war (meist nicht).

Steht an einem Signal **„hier umgekehrt“**, half es zwar bei den meisten, beim gewählten Wert aber nie. Die meisten dieser Zahlen kommen aus den USA, auch wenn du ein anderes Land gewählt hast; das steht unter dem Schaubild.

Für Bitcoin zeigt die Seite zusätzlich, wo er im Zyklus steht: oben Kurs und Zyklus-Barometer, darunter dieselben vier Ansichten. Der **Überblick** zeigt alle Indikatoren mit ihrer Lesart nebeneinander, ein Klick führt zum Schaubild. Die Teile zum Aufklappen: **Bewertung** (teuer oder günstig?), **Zyklus** (Spirale, frühere Zyklen, Monate), **Trend**, **Schwung**, **Chartmuster** (Kerzenchart mit Mustern), **Stimmung und Notenbank** und **Gehebelte Wetten**. Das Menü läuft beim Scrollen oben mit. Alles aktualisiert sich von selbst, solange die Seite offen ist.
„Wie lese ich das?“ erklärt jedes Schaubild. In jedem Schaubild kannst du:

- **filtern:** Klick auf einen Namen in der Legende blendet die Linie aus oder wieder ein.
- **die Zeitspanne wählen:** Knöpfe von einem Monat bis „Alles“, das Kalendersymbol für eigene Daten.
- **Betrag ablesen:** mit der Maus auf eine Stelle zeigen; eine waagerechte Linie zeigt den Betrag genau auf dieser Höhe, das Feld daneben Tag und Werte
- **zoomen:** mit der Maus im Schaubild ziehen, die Griffe der Leiste darunter verschieben, zwei Finger auf dem Handy oder Strg und Mausrad. Mit der Tastatur `+`, `−`, `0`
  (zurück) und Umschalt + Pfeiltasten. Doppelklick stellt den Anfang wieder her.

**Zyklen vergleichen:** „Zyklen übereinander“ legt bei jedem Indikator die letzten vier Zyklen übereinander, ab Halving, Tief oder Hoch. Der laufende ist die dicke Linie, „heute“ markiert den Tag.
In der Spirale hebt ein Klick auf einen Zeitraum diesen Zyklus hervor.

**Moving Averages einstellen:** Unter „Moving Averages“ entfernst du Linien mit dem Kreuz und fügst eigene hinzu: Länge, Tage oder Wochen, einfach oder exponentiell. Die App merkt sich deine Auswahl in diesem Browser.

**Monthly Returns:** Die Tabelle zeigt je Jahr und Monat, wie viel Prozent Bitcoin, der Nasdaq 100 oder ein großer ETF gewann oder verlor. Unter „Jahre“ wählst du zum Beispiel nur Jahre mit US-Kongresswahl.

Unter **Chartmuster** steht der Kerzenchart. Wähle Coin und Kerzendauer: Ein Wort sagt dir, ob die Lage eher positiv, eher negativ oder unklar ist, und bis zu welchem Kurs das gilt. Pfeile zeigen bis zu vier mögliche Fortsetzungen, gestrichelt heißt: gilt erst ab einem bestimmten Kurs.
Ein Klick auf eine Karte darunter zeigt nur diese Theorie, mit Ziel, Stopp und der Quote, mit der sie früher aufging. Alles Weitere steht unter **Details**: jedes Muster, Trends (steigende oder fallende Hochs und Tiefs), Unterstützungen, die Anzeichen für Böden und Hochs und die Rückrechnung. „Vorteil nicht belegt“ heißt dort: Verlass dich nicht darauf. Einzelheiten: `docs/14-chartanalyse.md`.

Bei **Aktien und Rohstoffen** liegt derselbe Chart unter „Trend“ → „Chartmuster“, in der Kursprognose unter „Kursspannen“ → „Chartanalyse“ und bei einzelnen Aktien im Aktien-Check. Er zeigt nur Zeiten, zu denen die Börse offen hat. Für manche Märkte, etwa den DAX, gibt es frei keine Kerzen, dann steht der Grund da. Kein Muster hatte hier früher einen belegten Vorteil.

Mit der Steuer hat der Bereich nichts zu tun, und er ist keine Empfehlung. Quellen und Rechenweg: `docs/09-bitcoin.md`.

## 10. Vermögen

Die Seite zeigt dein gesamtes Vermögen auf vier Seiten: **Gesamtwert** (wie viel ist es, und wo liegt es?), **Bestand** (was gehört dir im Einzelnen?), **Verlauf** (wie hat es sich entwickelt, was kam rein und ging raus?) und **Streuung** (was steckt in deinen Fonds und Aktien?). Krypto und Wertpapiere kommen aus deinen Konten. Über „Besitz eintragen“ ergänzt du den Rest, zum Beispiel Tagesgeld, Immobilie, Gold oder einen Kredit.
Die Kurse deiner Coins laufen mit („Live“). Sind die Kursquellen gestört, gilt der letzte bekannte Kurs mit seinem Datum. Fonds auf einen Coin folgen geschätzt dessen Kurs. Bei anderen Wertpapieren gilt der Kurs von Scalable, wenn du es verbunden hast, sonst der deines letzten Kaufs oder Verkaufs; über den Stift trägst du den heutigen ein. Der Verlauf reicht bis zu deiner ersten Buchung zurück: Die Linie „Wert“ zeigt, was du hattest, „Eingezahlt“ dein eigenes Geld, dazwischen liegt der Gewinn oder Verlust. Beim ersten Mal lädt die App dafür frühere Kurse, das kann eine Minute dauern. Mit der Steuer hat das
Vermögen nichts zu tun. Einzelheiten: `docs/10-cockpit.md`.

**Wie lange reicht dein Geld?** (unter **Gesamtwert**) misst dein Vermögen an deinem eigenen Leben: So lange könntest du davon deine üblichen Ausgaben bezahlen, ohne dass Neues hereinkommt. Darunter steht, was sofort da ist und was du erst verkaufen müsstest. Deine Ausgaben kennt die App vom Bankkonto; ohne trägst du sie ungefähr ein.

**Gold, Kredite und Schätzwerte:** Gold, Silber, Platin und Palladium trägst du am besten nach Gewicht ein, dann folgt der Wert dem Kurs. Barren haben meist den Feingehalt 999,9, Schmuck einen Stempel wie 585. Gibst du bei einem Kredit Rate und Zins an, sinkt die Restschuld jeden Monat von selbst, und du siehst, wann er voraussichtlich abbezahlt ist.
Bei allem anderen fragt die App nach einer Weile, ob der Wert noch stimmt; „Stimmt noch“ genügt.

**Geldfluss** zeigt je Monat oder Jahr, was hereinkam und hinausging: Dividenden, Zinsen und Boni, Einzahlungen auf deine Depots, Gebühren und Steuern. Ausgaben kennt die App aus deinen Kartenzahlungen bei Trade Republic; ist dein Bankkonto verbunden, kommen Einnahmen und alle übrigen Ausgaben dazu.
Tippst du auf eine Säule, stehen oben die Zahlen dieses Monats. Überweisungen zwischen deinen eigenen Konten zählen nicht. Hast du ein Konto, das nicht verbunden ist, etwa Tagesgeld, lege es unter „Konten“ mit seiner IBAN als Kennung an, dann erkennt die App auch diese.

**Rendite:** Beim Verlauf steht neben dem Gewinn die Rendite in Prozent. Sie berücksichtigt, wann du wie viel eingezahlt hast. Ab einem Jahr nennt die App den Schnitt je Jahr; was das für den ganzen Zeitraum heißt, steht unter „So gerechnet“.

**Wo liegt mein Geld?** zeigt jedes Konto mit Wert, Anteil und Stand. Ein grüner Punkt heißt: Das Konto hält sich selbst aktuell. Ist eine Börse gestört, gilt ihr letzter bekannter Stand mit Uhrzeit. Kannst du etwas verbessern, steht der Knopf dafür daneben, zum Beispiel „Verbinden“. Antippen zeigt, was dort liegt.

**Was steckt wirklich in deinem Depot?** zerlegt deine Fonds in ihre Firmen und zählt sie mit deinen Aktien zusammen. Du siehst die größten Firmen (antippen zeigt, über welche Fonds du sie hältst), Länder und Branchen mit einem Strich für den Weltmarkt und Fonds, die sich stark überschneiden. „Nicht mitgezählt“ nennt, was sich nicht zerlegen lässt, zum Beispiel Gold.

**Dein Bestand heute** (Seite **Bestand**) zeigt je Coin ein Balken, wie viel davon die Haltefrist schon hinter sich hat und ab wann der Rest. Kaufkosten und Konten stehen aufgeklappt darunter. „Noch Punkte offen“ heißt: Die Menge kann falsch sein, bis du die Punkte geklärt hast. Der Wert ist ein Richtwert und wird nicht für die Steuer verwendet. Ist die Börse verbunden, nennt sie die Menge selbst; weicht sie von deinen Buchungen ab, steht das dabei.

**Offene Futures** stehen darunter als eigener Bereich: Richtung, Hebel, Sicherheit und Ergebnis bis jetzt. Dafür muss die Börse mit einem Leseschlüssel verbunden sein, denn in den Dateien stehen offene Positionen nicht.
Am schnellsten kommst du über die Kachel **Krypto steuerfrei** auf der Startseite dorthin, über **„Wann ist was steuerfrei?“** bei den Konten oder über die Suche.

## Finanzplan

Unter **Finanzplan** siehst du, wohin dein Geld geht, was dir im Monat bleibt und was du ändern könntest. Er hat vier Seiten, und man nutzt sie in dieser Reihenfolge:

| Seite | Wofür |
| --- | --- |
| **Dein Stand** | Was bleibt in einem üblichen Monat? Was ist gerade wichtig? |
| **Ausgaben** | Ansehen: Wohin ging das Geld, Zahlung für Zahlung? |
| **Sparen und Ziele** | Ändern: Wo kann ich weniger ausgeben, und worauf spare ich? |
| **Rückblick** | Nachsehen: Wie waren der Monat und das Jahr? |

**Deine Finanzen im Check** (unter „Dein Stand“) nennt den einen Schritt, der gerade am meisten bringt, darunter die übrigen Fragen zu deinem Haushalt. „Ansehen“ führt an die passende Stelle. Alle Angaben dort sind freiwillig. **Komme ich voran?** (unter „Rückblick“) zeigt deinen Fortschritt und was regelmäßig einen Blick wert ist; mit „Angesehen“ hakst du es ab. Wie du dein Geld anlegst, sagt dir die App nicht; das entscheidest du.

1. **Bankkonto verbinden.** Der Knopf oben führt zur Suche nach deiner Bank. Verbinde am besten alle Konten, über die du bezahlst; Gehalt, Miete und Abos kennt die App nur von dort.
2. **Sparrate vereinbaren** unter „Sparen und Ziele“: Wie viel vom Einkommen willst du behalten? Danach zeigt der Tacho von Rot bis Grün, ob du auf Kurs bist und wie viel du bis Monatsende noch ausgeben kannst.
3. **Monat antippen** im Diagramm. Darunter steht, wie viel Prozent wohin gingen und ob es mehr war als üblich. „Alle 12 Monate zusammen“ zeigt das ganze Jahr.
4. **„Wo kann ich weniger ausgeben?“ ansehen** (unter „Sparen und Ziele“): Blaue Balken zeigen, wie viel in den nächsten Monaten voraussichtlich übrig bleibt, grüne, wie viel es mit weniger Lieferdienst, Abos oder Zigaretten wäre. Hake an, was für dich in Frage kommt, die Balken rechnen sofort mit. Was die App nicht sehen kann, etwa Zigaretten vom Supermarkt, fügst du mit „Selbst eintragen“ hinzu.
5. **Hauptkonto wählen**, wenn du mehrere Bankkonten hast: das Konto, auf dem dein Gehalt ankommt. Meist hat die App es schon erkannt. Was von dort auf ein anderes eigenes Konto geht, steht unter „Ausgaben“ als „Zur Seite gelegt“.
6. **Kategorie aufklappen** (unter „Ausgaben“), um die einzelnen Zahlungen zu sehen. Zahlungen beim selben Laden stehen zusammen. Der Stift ändert eine Zuordnung, auf Wunsch gleich für alle Zahlungen bei diesem Händler.

**Was läuft regelmäßig?** darunter zeigt Abos, Verträge und feste Kosten mit Betrag im Jahr und nächster Abbuchung. Wird etwas teurer oder vielleicht doppelt abgebucht, steht dort ein Hinweis. Was nicht stimmt, blendest du aus.

**Dein Stand** füllt sich, sobald dein Bankkonto verbunden ist. Nach drei vollen Monaten steht dort, was in einem üblichen Monat frei ist und wie lange deine Reserve reicht. Stimmt das Einkommen nicht, ändert es der Stift. Unter **Sparen und Ziele** trägst du ein, worauf du sparst; mit Termin sagt die App, wie viel es im Monat braucht und ob das passt.

Dort beantwortet die App auch „Kann ich mir das leisten?“: Betrag und Monat eintragen, die Antwort steht sofort darunter, bei einem Kauf auch, ab wann er passt. Mit „Noch etwas dazu“ rechnest du mehrere Dinge zusammen. Nichts davon wird gespeichert.

Unter **Dein Stand** stehen höchstens drei Hinweise, die gerade wichtig sind, zum Beispiel eine doppelte Abbuchung oder ein teurer gewordenes Abo. Mit **Ausblenden** verschwindet ein Hinweis dauerhaft. Der **Rückblick** sagt in einem Satz, wie der Monat war, zeigt Einnahmen, Ausgaben und was übrig blieb neben dem Üblichen und darunter, was anders war als sonst. Die Säulen und Pfeile führen zu früheren Monaten. **Wie war das Jahr?** darunter fasst jedes Jahr zusammen und vergleicht es mit dem davor; verglichen werden nur gleiche Monate.

Unter **Sparen und Ziele** steht auch, was du heute schon zurücklegst und wie sich der Betrag errechnet; die einzelnen Überweisungen klappst du auf. Daneben siehst du, wie du Schulden schneller loswirst, und in welcher Reihenfolge und wie lange dein freies Geld für Polster, teure Schulden, Ziele und Reserve braucht. Was danach frei ist, verplant die App nicht.

Unter **Das könntest du ändern** stehen Abos, Verträge zum Vergleichen, Gebühren und Funding, jeweils mit dem Betrag aus deinen eigenen Zahlen. Mit „Mach ich“ misst die App ab diesem Tag, was es wirklich gebracht hat; „Passt so“ blendet einen Vorschlag aus. Kündigen oder wechseln musst du selbst.

**Eigene Frage an eine KI** (ganz unten auf „Sparen und Ziele“) ist ausgeschaltet, bis du unter **„KI“** oben rechts das Häkchen für deine eigenen Finanzen setzt. Dort siehst du auch, was hinausginge: gerundete Summen, nie Banken, Kontonummern oder einzelne Zahlungen. Jede Frage kann bei Google Geld kosten. Mit **Ausschalten** ist sofort Schluss. Mit demselben Häkchen kann die KI unter **Ausgaben** Läden zuordnen, die die App nicht kennt. Dafür gehen nur deren Namen hinaus, jeder nur einmal und nur auf Knopfdruck. Schreib keine Namen oder Kontonummern in deine Frage, denn sie geht so hinaus, wie sie dasteht.

Ohne Bankkonto stehen hier nur Kartenzahlungen aus dem Export von Trade Republic und Vorschläge zu Gebühren und Steuer. Für die Steuer zählt nichts davon.

## 11. Markt: Lage und Kursprognose

**Geldanlage verstehen** zeigt, was Aktien, Anleihen, Gold und Tagesgeld seit 2000 brachten und wie tief sie fielen. Die Seite ist für alle gleich und kennt deine Zahlen nicht.

**Alle Märkte** (ein Klick auf „Markt“) zeigt je eine Kachel für Krypto, Aktien und Rohstoffe, darunter „Was lief zuletzt am besten?“ in Euro. In jeder Klasse bauen die Seiten aufeinander auf: **Marktlage** (steigt oder fällt es?), **Indikatoren** (teuer oder günstig?), **Kursprognose** (wohin könnte es gehen?). „Weiter“ am Ende jeder Seite führt zur nächsten.

**Aktien** und **Rohstoffe** zeigen 42 Aktienmärkte (von S&P 500, DAX und EURO STOXX 50 bis Japan) und 14 Rohstoffe in Euro: oben das Barometer, darunter eine Landkarte, auf der Grün steigt und Rot fällt. Dazwischen steht, **was den Markt treibt**: vier Balken, rechts stützt, links bremst; antippen zeigt die Zahlen dahinter. Tippe auf eine Kachel, z. B. Japan oder Gold, und du siehst unter **„Ein Markt genau“** Kurs und Verlauf, woher die Entwicklung kam (Kurs, Ausschüttungen, Währung), die größten Firmen und Branchen und wie es der Wirtschaft dort geht; bei Rohstoffen, wie voll die Lager sind. **„Vergleich“** stellt alle nebeneinander. Steht „Die Börse hat zu“ dabei, folgt der laufende Kurs nur ungefähr. Metalle für die Industrie und Ernten gibt es nur als Monatswert.

**„Kurz erklärt“** sagt zu jedem Markt und Rohstoff, was du kaufst, was den Kurs stützt oder drückt und was gerade zählt, mit Quellen. **Termine** zeigt die nächsten Tage, an denen Kurse oft springen, etwa Zinsentscheide oder Lagerberichte, in deutscher Zeit.

Bei **Aktien** steht darunter ein zweiter Tacho, das **Krisen-Barometer**: Wie wahrscheinlich ist ein großer Absturz wie 2008 in den nächsten zwölf Monaten? Vier Warnzeichen aus Wirtschaft, Zinsen, Kursen und Ölpreis bestimmen die Zahl, gemessen an allen Abstürzen seit 1961. **„So kommt die Zahl zustande“** öffnet sechs Ansichten: Der **Überblick** zeigt den Frühwarn-Score von 0 bis 100 (normal, erhöht, kritisch) und welcher von acht Bereichen auffällt. **Krisen** stellt heute neben die Zeit vor 2000, 2008 und 2020. **Kombinationen** zeigt, ob mehrere Warnungen zusammentreffen. In **Weltlage** prüft eine KI Kriege, Drohungen und Politik (eigener Schlüssel, auf Wunsch jede Woche). Der **Stresstest** rechnet einen gedachten Schock durch, und die **Checkliste** sagt, was gemessen wird und was fehlt. Einen echten Black Swan kann niemand vorhersagen; nimm die Zahl als Hinweis, nicht als Warnsystem.
**Krypto** ist geteilt in **Bitcoin**, **Ältere Coins** (die ersten nach Bitcoin, wie Ethereum) und **Neuere Coins** (wie Solana).

Die Seite **Bitcoin** sammelt, was gerade auf Bitcoin wirkt: Käufe großer Anleger, wie viele Bitcoin Wale und Kleinanleger halten, Zinsen und Geldmenge, US-Wirtschaft, Aktienmarkt und andere Coins. Ein Barometer zeigt die Gesamtlage, darunter wählst du einen Bereich; der Punkt davor zeigt, ob er hilft (grün) oder bremst (rot). Dort hat jede Kennzahl ihren Wert und eine Skala: von negativ (links, spricht für fallende Kurse) bis positiv (rechts, spricht für steigende).
Das ist die übliche Lesart eines Werts, keine Vorhersage. Ein Klick auf eine Karte erklärt ihn und sagt, wie es Bitcoin früher in ähnlicher Lage erging.
„Schaubilder anzeigen“ öffnet die Verläufe. Beim ersten Öffnen lädt die App viele Jahre an Daten, das dauert etwa eine Minute. Quellen, Grenzwerte und Rechenweg: `docs/11-markt.md`.

Der **Aktien-Check** beantwortet zu über 4.000 Aktien fünf Fragen: Wächst es? Verdient es gut? Ist es teuer? Ist es solide? Wie stark schwankt es? Such nach Name oder Kürzel, die Firmen aus deinem Depot erreichst du unter „Vermögen“, „Streuung“. „Wie viel Wachstum steckt schon im Kurs?“ zeigt, was das Unternehmen leisten müsste, damit der Kurs passt. Darunter steht, wo der Kurs in den nächsten Wochen liegen könnte und wie oft solche Spannen früher stimmten; ob er steigt oder fällt, sagt sie nicht. Bei US-Firmen siehst du außerdem, wann etwa die nächsten Quartalszahlen kommen und ob die Führung selbst Aktien kauft (`docs/25-einzelaktien.md`). Für Umsatz, Gewinn, Schulden, Termine und Käufe fragt die Seite einmal nach deiner E-Mail-Adresse: Die US-Börsenaufsicht verlangt sie bei jeder Abfrage, sonst bekommt sie niemand. Für viele Firmen außerhalb der USA gibt es dort keine Zahlen, dann steht das da.

Die **Kursprognose für Aktien und Rohstoffe** zeigt, wo der Kurs nach einem Monat bis fünf Jahren am ehesten steht. Unter **Trefferquote** siehst du, wie oft das früher stimmte. Trafen die Spannen für einen Zeitraum nicht verlässlich, zeigt die App sie nicht und sagt das. **Einflüsse** nennt, was mitgerechnet wird und was geprüft und verworfen wurde. Bei Aktien stehen Prozente statt Preisen, weil der Preis eines Fondsanteils nichts über den Markt sagt. Rechenweg: `docs/21-kursprognose.md`.

Die **Kursprognose für Krypto** hat drei Ansichten: **Überblick**, **Kursspannen** (samt Einflüssen) und **Zonen & Zyklus** (günstige Zonen, Zyklus, Signale). Hat eine Ansicht viele Teile, klappst du auf, was dich interessiert.

**„Wohin könnte es laufen?“** (Überblick) zeigt mögliche Wege als Pfeile. Der dicke Pfeil ist der **wahrscheinlichste** Weg, gestrichelt sind die anderen. Am Zielkasten stehen Chance und Kursbereich, seine Breite ist der Zeitraum. Oben wechselst du zwischen Wochen, Monaten und Jahren.
Kreuzt der Kurs die Linie „Hinfällig“, gilt der wahrscheinlichste Weg nicht mehr. „Rückblick“ sagt, wie oft solche Wege früher eintraten.
**„Nachrichten und die nächsten Tage“** (Überblick) zeigt, was zum gewählten Coin gemeldet wird, wie sich der Kurs seither bewegt hat und wie es früher nach ähnlich starken Bewegungen weiterging. So siehst du, ob sich eine schnelle Reaktion lohnen dürfte.
Die Meldungen selbst rechnet die Prognose erst ein, wenn ein Jahr gesammelt ist und sie sich bewährt haben.

Oben wählst du den **Coin**: Neben Bitcoin gibt es die Prognose für 18 weitere etablierte Coins. Sie folgen in der Rechnung der Bitcoin-Prognose, so stark wie bisher. Zyklus, KI-Prüfung und einzelne Marktkennzahlen gelten nur für Bitcoin.

**„Wo lägen das nächste Tief und Hoch?“** (Zyklus) zeigt Bitcoin als Wochenkerzen mit farbigen Kästen am Tief und am Hoch des Zyklus: Rot wird am ehesten erreicht, Gelb ist besser, Grün ist der beste Fall.
Die Breite ist der Zeitraum, in dem der Zyklus das Tief oder Hoch erwarten lässt. Die Liste darunter nennt die Chance oder den Tag, an dem der Kurs dort war.
Die blassen Kästen dahinter sind Bärenmarkt, Übergang und Bullenmarkt des Vierjahreszyklus. „Moving Averages“ blendet deine Linien ein.

**„Was schiebt den Kurs?“** (Einflüsse) zeigt, was die Prognose nach oben oder unten zieht: Bewertung, Trend, Geldpolitik der Fed, Aktienmarkt, Wale, öffentliches Interesse, Fear & Greed und Halving. Das ist in den Spannen schon enthalten.
**Signale** hakt bei Bitcoin ab, welche bewährten Kennzahlen gerade auf einen Boden oder ein Top des Zyklus deuten, und sagt, wie oft der Kurs ein Jahr danach höher stand. Darunter steht, ob gerade viel Geld in andere Coins fließt und was das früher für Bitcoin hieß. „Was zeigt der Kerzenchart?“ fasst für jeden Coin Trend, mögliche Böden und Hochs und laufende Muster zusammen.

**Günstige Zonen** nennt nur Kurse, die gemessen an der Geschichte wirklich günstig waren: rot am ehesten erreichbar, gelb sehr günstig, grün der beste Fall. Je Zone siehst du die Chance, dass der Kurs dorthin kommt, und was früher ein Jahr nach dem Kauf herauskam.
Waren günstige Kurse bei einem Coin früher eine Falle, nennt die App keine Zonen. Unter „Wie tief könnte es zwischendurch gehen?“ stehen Kurse für Limit-Käufe.
Niemand kennt den künftigen Kurs; die Seite ersetzt keine eigene Entscheidung. Rechenweg: `docs/12-prognose.md`.

Eine KI schaltest du auf jeder Seite über **„KI“** oben rechts ein, einmal für die ganze App. Du brauchst dafür einen eigenen Schlüssel für Gemini von Google; das Fenster sagt, wo du ihn bekommst. Dort siehst du auch, wobei die KI hilft, und schaltest sie wieder aus.

Bei Bitcoin, Aktienmärkten und Rohstoffen steht über allen Ansichten **„Prognose mit KI abgleichen“**, bei einzelnen Aktien im Aktien-Check über den Kursspannen: Eine KI prüft die Prognose und kann die Kursspannen korrigieren, weil sie aktuelle Ereignisse aus dem Web kennt. Einstellungen, Analyse und Bilanz klappst du dort auf. Jede Prüfung kann bei Google Geld kosten.
Beide Rechnungen stehen nebeneinander, und später zeigt die App, wer näher lag. Gesendet werden nur öffentliche Daten, nie deine Konten oder Bestände. Einzelheiten: `docs/13-ki-analyse.md`.
Solange die Analyse aktuell ist, steht dort „KI-Korrektur eingerechnet“. Nach spätestens sieben Tagen, nach einem wichtigen Termin oder einem großen Kurssprung zählt sie nicht mehr; dann gilt nur die Rechnung aus Kursen und Indikatoren.
Unter „Analyse erneuern“ legst du fest, ob die App beim Öffnen der Seite von selbst eine neue startet, für jeden Markt und Rohstoff einzeln. Mit „Mit KI“ und „App“ vergleichst du bei Aktien und Rohstoffen beide Rechnungen. Ob die KI dort hilft, zeigt sich frühestens nach einem Monat.

Unter **Marktlage** zeigt die Ansicht „Meldungen“ Meldungen aus drei Tagen: direkt von der US-Notenbank und der Europäischen Zentralbank, dazu von Bloomberg und Watcher Guru über Telegram. Das ist kostenlos und ohne Anmeldung, nach Thema sortierbar und getrennt von Meinungen und Werbung. Berichten mehrere über dasselbe, steht die schnellste Meldung oben, die anderen hängen darunter. Über „Quellen verwalten“ fügst du Kanäle hinzu oder schaltest Quellen ab; dort steht auch, ob Telegram einen Kanal als echt bestätigt hat.
Beiträge von X sind zusätzlich möglich; X verlangt dafür einen eigenen Schlüssel und etwa einen halben Cent je Beitrag.

## 12. Coin-Check

Der Coin-Check erklärt 43 Coins so, dass du sie ohne lange Recherche verstehst. In der Übersicht filterst du nach Art oder Alter; zu deinen eigenen Coins kommst du unter „Vermögen“ über ihren Namen. Unter **„Wonach sortieren?“** wählst du z. B. Tempo und Quantenschutz; dann stehen die Coins oben, die dort am stärksten sind.

Ein Tipp auf einen Coin öffnet den Steckbrief mit drei Ansichten:

- **Auf einen Blick**: sieben Einstufungen mit Begründung, Stärken, Risiken und aktuelle Zahlen. „Vergleichen mit“ stellt einen zweiten Coin daneben.
- **Was steckt dahinter?**: was der Coin kann, wer ihn baut, die Vision und was er für die Welt verbessert.
- **Heute und morgen**: wie etabliert er ist, wie es weitergehen könnte, was besser werden müsste und woran er scheitern könnte.

Für andere Coins suchst du das Kürzel und siehst die Kurzbeschreibung von CoinGecko. Aus dem Vermögen und der Marktlage führt ein Tipp auf den Namen eines Coins zum Steckbrief. Die Einstufungen sind eine Einordnung mit Datum, keine Anlageempfehlung. Maßstab: `docs/15-coins.md`.

## Wenn etwas nicht stimmt

| Beobachtung | Mögliche Ursache |
|---|---|
| „Backend nicht erreichbar“ (Fußzeile: Systemstatus) | `docker compose ps`: läuft `api` und ist `healthy`? Logs: `docker compose logs api` |
| Datei wird nicht erkannt | Unter „Falsch erkannt?“ den Dateityp wählen; Datei unverändert exportieren (kein Excel-Speichern) |
| Bitget-Zeitzone falsch | Unter „Falsch erkannt?“ die Zeitzone angeben (z. B. `UTC+2`); die App leitet sie sonst aus den Funding-Zeiten ab |
| „Coins ohne Kauf in deinen Dateien“ | Die Coins waren laut Datei da, der Kauf steht nicht darin (Übertrag aus Funding/Earn, fehlende Zeilen). „Kurs von damals nehmen“ genügt; ein älterer Export ist noch besser |
| „Mehr verkauft als vorhanden“ | Keine Datei erklärt diese Coins. „Woher kamen sie?“ zeigt, was die Dateien wissen und wo du nachsehen kannst. Älteren Export hochladen, Kaufdatum oder Betrag angeben oder bewusst mit 0 € Kaufpreis rechnen (ergibt eher zu viel Steuer) |
| „Nicht erreichbar: …“ beim Prüfen | Keine Verbindung zu dieser Kursquelle; Internet prüfen und „Erneut versuchen“ |
| Ein Konto ist doppelt da | Im Reiter **Konten** das leere Konto löschen |
| „Ein Teil der Daten ist nicht von heute“ | Eine oder mehrere Datenquellen antworten nicht; aufklappen zeigt, welche. Bis dahin gilt der letzte gespeicherte Stand, meist reicht „Erneut versuchen“ nach ein paar Minuten |
| „Zins- und Notenbankdaten werden gerade nicht aktualisiert“ | FRED bremst Programme ohne Anmeldung aus. Auf „Einrichten“ klicken und den zwei Schritten folgen; bis dahin gilt der letzte gespeicherte Stand |
| Futures-Summe 0 € | EUR-Kurse fehlen: „Krypto prüfen“, Schritt „Prüfen“ |
