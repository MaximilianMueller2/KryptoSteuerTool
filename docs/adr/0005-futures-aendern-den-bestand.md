# ADR 0005: Futures verändern den Bestand der Coins, in denen sie abgerechnet werden

- Status: Akzeptiert
- Datum: 2026-12-31

## Kontext

Futures werden in Coins abgerechnet, meist in USDT: Verlust, Gebühren und Funding gehen vom Guthaben ab, Gewinne kommen dazu. Die Engine rechnete nur das Ergebnis der Futures in Euro (Anlage KAP) und ließ den
Bestand unberührt. Nach vielen Verlusten zeigte die App deshalb weit mehr USDT, als auf dem Konto lagen, mit Kaufpreis und Haltefrist für Coins, die es nicht mehr gab. „Vermögen“ kannte außerdem das
Anfangsguthaben im Futures-Bereich nicht und nannte eine dritte Zahl.

## Entscheidung

- Das Ergebnis der Futures bleibt, wie es war: Einkünfte aus Kapitalvermögen, keine Haltefrist (Szenario 16 unverändert).
- Zusätzlich zählt je Konto, Coin und Tag die Summe aus Gewinn, Verlust, Gebühren und Funding:
  - Bleibt ein Plus, ist es eine Anschaffung zum Kurs des Tages mit eigener Haltefrist.
  - Bleibt ein Minus, wurde mit Coins bezahlt: Abgang zum Marktwert nach FIFO, Ergebnis nach § 23 (Szenario 20).
- Nichts zählt doppelt: Nach § 20 zählt der Verlust zum Marktwert, nach § 23 nur der Unterschied zwischen Marktwert und Kaufpreis der Coins.
- Reicht der bekannte Bestand eines Stablecoins nicht, hält das nichts an; ein Hinweis je Coin und Jahr nennt die fehlende Menge. Bei anderen Coins fragt die App nach der Herkunft, weil der Kaufpreis dort viel ausmacht.
- Guthaben im Futures-Bereich, das keine Buchung erklärt, kommt aus dem Kontostand der Datei (`FuturesWallet`), fehlende Abgänge ebenso (`FuturesLost`).

Grundlage: BMF-Schreiben vom 06.03.2025 (Bezahlen mit Kryptowerten ist eine Veräußerung). Es sagt nichts Ausdrückliches zu Verlusten aus Futures, die in Coins abgerechnet werden. Die Regel ist eine Übertragung und steht
so in der Verfahrensdokumentation des Reports.

## Konsequenzen

- Bestand in „Steuer“, „Vermögen“ und laut Kontostand der Datei stimmen überein.
- Bei USD-Stablecoins sind die zusätzlichen Beträge nach § 23 klein (nur Währungsschwankung), bei Abrechnung in Bitcoin können sie groß sein.
- Gespeicherte Krypto-Reports aus der Zeit davor weichen ab und sollten neu berechnet werden.

## Betrachtete Alternativen

- **Nur die Anzeige korrigieren:** ließe Kaufpreise und Haltefristen für Coins stehen, die es nicht mehr gibt, und spätere Verkäufe bekämen die falschen Kosten.
- **Je Buchung statt je Tag:** Tausende winziger Abgänge im Report ohne anderes Ergebnis, weil es je Tag nur einen Kurs gibt.
