# Bitvavo-Testdaten

`bitvavo-sample.csv` ist **synthetisch**. Kopfzeile und Aufbau folgen dem Bitvavo-Transaktionsexport, wie er im Open-Source-Projekt
[Export-To-Ghostfolio](https://github.com/dickwolff/Export-To-Ghostfolio) (Beispieldatei `samples/bitvavo-export.csv`) dokumentiert ist:
Komma als Trennzeichen, Zeit in der Zeitzone der Spalte `Timezone`, Verkäufe und Auszahlungen mit negativer Menge, Käufe mit negativem
`Received / Paid Amount` (bezahlter Betrag inklusive Gebühr), Verkäufe mit positivem Erlös nach Abzug der Gebühr.
Mit einem echten Export prüfen, bevor man sich auf die Zahlen verlässt.
