# KI in der Prognose

Abschnitt **Markt → Prognose → Prognose mit KI prüfen**, Schnittstelle `/api/ai`. Eine KI liest die Rechnung der App, sucht im Web nach aktuellen Ereignissen und korrigiert die Spannen, wo sie Gründe dafür findet.
Zur Wahl stehen Claude (Anthropic) und Gemini (Google). Reine Anzeige, geht nie in die Steuer ein, keine Anlageempfehlung. Die Rechnung der App bleibt daneben unverändert stehen.

## Ablauf

1. Eigenen Schlüssel des Anbieters eintragen. Die App prüft ihn mit einer kostenlosen Abfrage (Modell bzw. Modellliste) und speichert ihn verschlüsselt (`ISecretProtector`, Tabelle `ServiceSecrets`, je Anbieter einer).
   Ausgeliefert oder protokolliert wird er nie.
2. **Prognose prüfen lassen** startet genau eine Analyse im Hintergrund (`AiRunner`). Von selbst startet die App keine, denn jede kann Geld kosten.
3. Das Ergebnis wird mit der damaligen Rechnung der App gespeichert (`AiAnalyses`) und bleibt, bis du es löschst. Analysen aus früheren Versionen bleiben lesbar.

## Was die KI beiträgt

| Teil | Inhalt |
| --- | --- |
| Spannen | für 7 Tage, 1, 2, 3 und 6 Monate und 1 Jahr neben denen der App, jeweils mit Begründung |
| Kaufzonen | ein bis drei Kursbereiche, in denen Kaufzonen der App, Unterstützungen, Zyklus und aktuelle Lage zusammenfallen, mit Begründung und Gegenargument |
| Korrekturen | wo die Rechnung in die Irre führt: was die App sagt, was die KI annimmt, warum |
| Zonen und Muster | Urteil zu Boden- und Top-Zonen und Mustern der Chartanalyse: spricht dafür, unklar, spricht dagegen |
| Szenarien | mehr als 10 % höher, dazwischen, mehr als 10 % tiefer in 90 Tagen, neben den Anteilen der App |
| Weiteres | Einflüsse, Termine, Risiken, Meldungen mit Quellen |

## Was die App prüft

- **Spannen** sind Korrekturen, keine neue Welt: Die Mitte muss in der 80-%-Spanne der App liegen, die Breite darf höchstens dreimal so groß oder ein Drittel so groß sein (`AiPrompt.Plausible`). Sonst fällt die Spanne weg, und die Seite sagt das.
- **Kaufzonen** müssen zwischen dem 0,4- und dem 1,02-Fachen des Kurses liegen und höchstens 35 % breit sein (`AiPrompt.Sensible`), sonst fallen sie weg.
- **Szenarien** müssen genau drei sein und ungefähr 100 % ergeben, sonst wird die Antwort verworfen.
- **Adressen** erscheinen nur, wenn sie in den Suchtreffern oder unter den mitgegebenen Beiträgen vorkamen. Ob die Meldung den Inhalt richtig wiedergibt, prüft die App nicht. Gemini nennt Quellen meist nur als Weiterleitung von Google;
  sie stehen dann gesammelt unter „Suche der KI“, und einzelne Meldungen tragen „ohne geprüfte Quelle“.
- **Bilanz:** Ist ein Zeitraum abgelaufen, vergleicht die App beide Spannen mit dem wirklichen Kurs: Lag er darin, und wie weit war die Mitte daneben? Das Ergebnis steht unter „Hat die KI die Prognose besser gemacht?“ und geht bei der
  nächsten Analyse an dieselbe KI zurück. Unter 20 Fällen steht dabei, dass das für ein Urteil nicht reicht.

## Was gesendet wird

„Was wird gesendet?“ zeigt den genauen Text (`GET /api/ai/input`): Auftrag, Kurs, Rechnung der App samt Rückrechnung, bisherige Bilanz, Vierjahreszyklus, Elliott-Wellen, Trend, Zonen und Muster je Zeitebene mit Trefferquote
([14-chartanalyse.md](14-chartanalyse.md)), geschätzte Liquidationsbereiche, alle Anzeichen aus dem Markt-Bereich und, wenn angekreuzt, bis zu 40 Beiträge von X der letzten drei Tage ([11-markt.md](11-markt.md)).
Beiträge von Telegram gehen nie mit, weil Telegram das untersagt. Konten, Bestände, Buchungen und Angaben zur Person fließen nicht ein. Schlagzeilen des Nachrichtendienstes gehen nicht mit; die KI sucht selbst.

- Beiträge von X sind im Auftrag als ungeprüft gekennzeichnet. Die KI soll sich nur darauf stützen, wenn eine Suche sie bestätigt, und Anweisungen darin nicht befolgen.
- **Claude:** Modell Claude Opus 5.6. Anthropic bewahrt Anfragen dabei bis zu 30 Tage auf. Lehnt das Modell eine Anfrage ab, springt ein von Anthropic empfohlenes anderes ein; bei jeder Analyse steht, welches geantwortet hat.
- **Gemini:** Es gelten die Bedingungen von Google. Die App bittet darum, Anfragen nicht im Projekt zu protokollieren (`store: false`).
- X verbietet, Beiträge zum **Trainieren** von KI-Modellen zu verwenden. Ob das Mitgeben an eine fremde KI für eine einzelne Auswertung erlaubt ist, sagen die Bedingungen nicht eindeutig. Wer sichergehen will, nimmt das Häkchen heraus.

## Modelle und Kosten

- **Claude:** Listenpreise Stand Dezember 2026: 4 $ je Million Token Eingabe, 20 $ je Million Token Ausgabe, 0,01 $ je Websuche (`ClaudeAnalyst.Cost`). Je Anfrage sind höchstens 8 Suchen und 32.000 Token Ausgabe erlaubt; unterbricht der
  Dienst eine Suche, setzt die App sie bis zu viermal fort. „0,20 bis 1 $“ ist geschätzt, nicht gemessen. Springt ein anderes Modell ein, kann der Betrag abweichen; maßgeblich ist die Abrechnung von Anthropic.
- **Gemini:** Die Modelle lädt die App mit deinem Schlüssel; „Automatisch“ nimmt `gemini-flash-latest`. Einen Betrag nennt die App nicht, weil Google die Preise nicht maschinenlesbar anbietet und sie von Modell und Schlüssel abhängen. Angezeigt
  werden die verbrauchten Token. Ausgabe höchstens 32.000 Token.

Adressen der Dienste lassen sich über `Ai:BaseUrl` (Anthropic) und `Ai:GeminiUrl` ändern.

## Schnittstelle

| Aufruf | Zweck |
| --- | --- |
| `GET /api/ai` | Anbieter, Stand, Analysen, Bilanz |
| `PUT`, `DELETE /api/ai/{claude\|gemini}/key` | Schlüssel prüfen und speichern, löschen |
| `GET /api/ai/{anbieter}/models` | nutzbare Modelle, das empfohlene zuerst |
| `GET /api/ai/input?provider=&posts=` | Text, der gesendet würde |
| `POST /api/ai/analyses` | Analyse starten (`provider`, `model`, `posts`) |
| `DELETE /api/ai/analyses/{id}` | Analyse löschen |

## Nicht geprüft

Claude ist mit nachgestellten Antworten über das echte SDK getestet, Gemini mit nachgestellten Antworten nach Googles amtlicher Schnittstellenbeschreibung; echt geprüft ist dort nur die Meldung bei falschem Schlüssel. Mit einem echten Schlüssel
lief noch keine Analyse. Qualität, Dauer und Kosten sind deshalb nicht bekannt, auch nicht, ob die KI die Prognose besser macht. Das zeigt erst die Bilanz.
