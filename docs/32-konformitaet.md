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
| Mitnehmen (Art. 20) | ZIP mit allen eigenen Tabellen als JSON, Originaldateien und Lohnbelegen im Klartext, ohne Schlüssel |
| Berichtigen (Art. 16) | Konten, Profile und eigene Einträge an Ort und Stelle; Originaldateien bleiben als Beleg unverändert |
| Widerruf (Art. 7 Abs. 3) | je Zugang einzeln oder alle auf einmal; Freigaben der Banken werden auch dort beendet |
| Löschen (Art. 17) | „Alles löschen“ mit eingetipptem Wort. Es bleiben öffentliche Marktdaten und die Zählung der Bankabrufe ohne Namen und IBAN, sonst ließe sich die Acht-Stunden-Regel umgehen |
| Zweckbindung | Umsätze nie in Steuer oder Markt, Marktbereiche ohne Zugriff auf eigene Daten (Architekturtest) |
| Sparsamkeit | keine Nutzungsauswertung, keine Werbung, keine fremden Skripte oder Schriften; an eine KI nur nach Einwilligung und nur gerundete Summen |
| Verschlüsselung bei der Übertragung | alle fremden Dienste über HTTPS; die Oberfläche spricht nur mit dem eigenen Rechner |
| Verschlüsselung der Ablage | Zugänge, Steuerprofile, Steuererklärungen, Lohnbelege, Finanzplan, Empfänger und Zweck von Bankumsätzen. **Nicht:** Buchungen, Originaldateien, Kontonamen, Tag und Betrag der Umsätze. Dafür empfiehlt die Seite die Verschlüsselung der Festplatte |
| Zugriffsschutz | nur an `127.0.0.1`; keine Anmeldung, wer am Rechner angemeldet ist, sieht alles |

Ein Test verlangt, dass jede Tabelle als eigen oder öffentlich eingeordnet ist (`PersonalTables`). So kann keine neue Tabelle in Auskunft und Löschung fehlen.

**Schutz vor fremden Webseiten (#145).** Ohne Anmeldung könnte jede im selben Browser geöffnete Seite Anfragen an `localhost` schicken. Bisher hätte sie zwar nichts lesen, aber etwas auslösen können. Jetzt gilt:

- Änderungen nimmt der Server nur von der eigenen Oberfläche an (`OwnBrowserOnly`: `Sec-Fetch-Site`, sonst `Origin`). Programme ohne diese Kopfzeilen, etwa das Skript für Scalable, gehen weiter.
- Umgelenkte Namen (DNS-Rebinding) weist `AllowedHosts` ab: nur `localhost`, `127.0.0.1` und `[::1]`.
- Die Oberfläche lädt nur eigene Skripte und verbindet sich nur mit dem eigenen Rechner (Content-Security-Policy in `security-headers.conf`), lässt sich in keine fremde Seite einbetten, und Antworten mit eigenen Zahlen bleiben nicht im Zwischenspeicher des Browsers (`no-store`).

**Auftragsverarbeitung.** Für die eigene Nutzung braucht es keinen Vertrag nach Art. 28. KI-Anbieter verarbeiten Anfragen nach ihren Bedingungen; die Seite sagt das.

## Quellen

- Deutsche Bundesbank und BaFin, Informationsblatt zum Tatbestand der Anlageberatung: https://bundesbank.de/resource/blob/598312/f39e5ee8c04f323690cc8ca1b5fdfa26/mL/informationsblatt-zum-tatbestand-der-anlageberatung-data.pdf
- Zur Fassung des BaFin-Merkblatts vom Februar 2025: https://www.gvw.com/aktuelles/blog/detail/aktualisiertes-merkblatt-der-bafin-zur-anlageberatung-und-einordnung-von-finfluencern
- KStTG, § 11: https://www.gesetze-im-internet.de/ksttg/__11.html
- BMF-Schreiben vom 06.03.2025: https://www.bundesfinanzministerium.de/Content/DE/Downloads/BMF_Schreiben/Steuerarten/Einkommensteuer/2025-03-06-einzelfragen-kryptowerte.html

§ 11 KStTG ist im Wortlaut gelesen. Von allen anderen Texten wurden nur Auszüge aus einer Websuche gelesen; das BMF-Schreiben war mehrmals nicht erreichbar.
