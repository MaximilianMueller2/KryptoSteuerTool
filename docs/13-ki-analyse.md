# KI-Analyse

Seite **Markt → KI-Analyse** (`/markt/ki`), Schnittstelle `/api/ai`. Claude (Anthropic) liest die Marktdaten der App, sucht im Web nach aktuellen Ereignissen und schätzt die nächsten 90 Tage ein.
Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung.

## Ablauf

1. Eigenen Schlüssel von Anthropic eintragen. Die App prüft ihn mit einer kostenlosen Abfrage und speichert ihn verschlüsselt (`ISecretProtector`, Tabelle `ServiceSecrets`). Ausgeliefert oder protokolliert wird er nie.
2. **Analyse erstellen** startet genau eine Analyse im Hintergrund (`AiRunner`). Von selbst startet die App keine, denn jede kostet Geld.
3. Das Ergebnis wird gespeichert (`AiAnalyses`) und bleibt, bis du es löschst.

## Was gesendet wird

„Was wird gesendet?“ zeigt den genauen Text (`GET /api/ai/input`): Auftrag, Kurs, Kursspannen, Elliott-Wellen, Trend, Zonen und Muster je Zeitebene mit Trefferquote ([14-chartanalyse.md](14-chartanalyse.md)), geschätzte Liquidationsbereiche und alle Anzeichen aus dem Markt-Bereich
samt ihrer Rückrechnung. Konten, Bestände, Buchungen und Angaben zur Person fließen nicht ein. Schlagzeilen des Nachrichtendienstes gehen nicht mit, weil sie ungeprüfter Fremdtext sind; die KI sucht selbst.
Dazu kommt nur die Form, in der die Antwort zurückkommen soll.

- Modell: Claude Opus 5.6. Anthropic verlangt dafür, Anfragen bis zu 30 Tage aufzubewahren.
- Lehnt das Modell eine Anfrage ab, springt automatisch ein von Anthropic empfohlenes anderes ein. Bei jeder Analyse steht, welches geantwortet hat.

## Was die App prüft

- Genau drei Szenarien: mehr als 10 % höher, dazwischen, mehr als 10 % tiefer. Die Prozentwerte müssen ungefähr 100 ergeben und werden darauf gebracht, sonst wird die Antwort verworfen.
- Adressen erscheinen nur, wenn sie in den Suchtreffern vorkamen. Ob die Meldung den Inhalt der Seite richtig wiedergibt, prüft die App nicht.
- „Statistik“ neben jedem Szenario ist der Anteil allein aus der Kursschwankung (siehe [12-prognose.md](12-prognose.md)). So siehst du, wo die KI abweicht.
- Nach 90 Tagen steht daneben, was wirklich geschah, dazu die Trefferquote aller abgelaufenen Analysen. Erst damit lässt sich beurteilen, ob die KI etwas taugt.

## Kosten

Listenpreise Stand Dezember 2026: 4 $ je Million Token Eingabe, 20 $ je Million Token Ausgabe, 0,01 $ je Websuche. Je Anfrage sind höchstens 8 Suchen und 32.000 Token Ausgabe erlaubt; unterbricht der Dienst
eine Suche, setzt die App sie bis zu viermal fort. Die Angabe „0,20 bis 1 $“ ist geschätzt, nicht gemessen. Der Verbrauch steht danach bei der Analyse, bei Fehlern in der Meldung. Springt ein anderes Modell ein, kann der
Betrag abweichen; maßgeblich ist die Abrechnung von Anthropic. Preise stehen in `AiUsage`.

## Nicht geprüft

Der Ablauf ist mit nachgestellten Antworten über das echte SDK getestet, aber noch nie mit einem echten Schlüssel. Qualität, Dauer und Kosten echter Analysen sind deshalb nicht bekannt.
