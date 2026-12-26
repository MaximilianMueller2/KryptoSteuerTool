# 11 – Markt-Bereich (Reiter „Markt“)

Überblick, was von außen auf Bitcoin wirkt: große Anleger, Bewertung, Stimmung, Geldpolitik, US-Wirtschaft, Aktienmarkt, Altcoins und Schlagzeilen.
**Nichts davon geht in die Steuer ein**, und nichts ist eine Anlageempfehlung.

## Aufbau

- **Auf einen Blick:** ein Satz zur Lage und je Bereich die Zahl der günstigen, neutralen und ungünstigen Anzeichen.
- **Je Bereich:** Aussagen mit ihrer üblichen Lesart. „Was bedeutet das?“ erklärt sie und sagt, was Bitcoin früher in ähnlicher Lage tat. Schaubilder öffnen sich auf Knopfdruck
  und lassen sich wie im Bitcoin-Bereich filtern und zoomen.
- **Schlagzeilen** in englischer Sprache.

## Datenquellen

Öffentlich und ohne Anmeldung. Die Anfragen enthalten keine Angaben zur Person oder zu Beständen. Geprüft mit echten Antworten am 26.12.2026.

| Daten | Quelle | Abstand | Einstellung |
|---|---|---|---|
| BIP, Schulden, Inflation, Arbeitslosigkeit, Rezessionswahrscheinlichkeit, OECD-Frühindikator, Rezessionen, M2 | FRED, `fred.stlouisfed.org`, zwei Anfragen | 12 Stunden | `Market:FredUrl` |
| Zinsen, Realzins, Zinskurve, Notenbankbilanz, Dollar, VIX, Nasdaq 100 | FRED, eine Anfrage | 4 Stunden | `Market:FredUrl` |
| Bitcoin auf Börsen, MVRV | Coin Metrics Community | 3 Stunden | `Market:CoinMetricsUrl` |
| Marktwert und Kurs von rund 190 Coins seit 01.07.2019 | Coin Metrics Community | 6 Stunden | `Market:CoinMetricsUrl` |
| Bitcoin-Fonds IBIT, MSCI World (URTH), US-Technologie (IYW) | Fondsdatei von iShares, `www.ishares.com` | 6 Stunden | `Market:IsharesUrl` |
| Unternehmen mit Bitcoin | CoinGecko, `api.coingecko.com` | 6 Stunden | `Market:CoinGeckoUrl` |
| Schlagzeilen | GDELT, `api.gdeltproject.org` | 1 Stunde | `Market:GdeltUrl` |

- Der Abruf läuft im Hintergrund (`MarketRefresher`). `POST /api/market/refresh` antwortet sofort mit dem bisherigen Stand und `refreshing: true`; die Seite fragt dann alle vier Sekunden nach.
- Reihen liegen in der Tabelle `MarketSeries`. Fällt eine Quelle aus, bleibt ihr letzter Stand, und die Seite nennt sie. Nach einem Fehler wird frühestens nach fünf Minuten erneut gefragt.
- **FRED** sperrt viele einzelne Anfragen kurz hintereinander, deshalb stecken mehrere Reihen in einer Anfrage. Bei gemischten Rhythmen kommt ein ZIP zurück.
- **iShares** liefert eine „XML-Kalkulationstabelle 2003“ mit kleinen Formfehlern (nackte `&`-Zeichen); `IsharesWorkbook` bereinigt sie vor dem Lesen.
- **GDELT** erlaubt eine Anfrage je fünf Sekunden und Internetanschluss und antwortet zeitweise gar nicht. Dann fehlen die Schlagzeilen; der Rest der Seite ist davon unberührt.

## Aussagen (`MarketSignals`)

Die Grenzen sind gängige Faustregeln, keine Ergebnisse einer Optimierung. Fehlt ein Wert, fehlt die Aussage.

| Aussage | günstig | ungünstig |
|---|---|---|
| Käufe über den BlackRock-Fonds, 30 Tage | ab +1 % des Bestands | ab −1 % |
| Bitcoin auf Börsen, 90 Tage | ab −1 % | ab +1 % |
| MVRV | bis 1,2 | ab 2,8 |
| Kurs zum 200-Tage-Schnitt | ab +2 % | ab −2 % |
| Fear & Greed | bis 25 | ab 75 |
| Netto-Liquidität, 180 Tage | ab +1 % | ab −1 % |
| Geldmenge M2 zum Vorjahr | ab 5 % | bis 2 % |
| Leitzins, 180 Tage | gesenkt | erhöht |
| Realzins 10 Jahre, 180 Tage | ab −0,25 Punkte | ab +0,25 Punkte |
| Dollar, 180 Tage | ab −2 % | ab +2 % |
| Konjunkturphase (OECD-Frühindikator, Richtung über 3 Monate) | Erholung, Aufschwung | Abschwung |
| Reales BIP, aufs Jahr gerechnet | ab 1 % | bis 0 % |
| Sahm-Regel | bis 0,2 Punkte | ab 0,5 Punkte |
| Inflation | bis 2,5 % | ab 3,5 % |
| Zinskurve 10 Jahre minus 2 Jahre | ab 0,5 Punkte | bis 0 |
| Rezessionswahrscheinlichkeit | bis 10 % | ab 30 % |
| MSCI World und US-Technologie zum 200-Tage-Schnitt | ab +1 % | ab −1 % |
| VIX | bis 16 | ab 25 |

Verschuldung, Gleichlauf mit dem Nasdaq, Dominanz und Altcoin-Season stehen ohne Wertung da, weil es für Bitcoin keine eindeutige Lesart gibt.

**Vierjahreszyklus:** günstig vor dem erwarteten Hoch, ungünstig vor dem erwarteten Tief, sonst neutral. Ist das Fenster für das Tief verstrichen, ohne dass es bestätigt ist, sagt die App genau das.

**Sprünge im Börsenbestand:** An 99 % der Tage seit 2016 änderte sich der Bestand um weniger als 1,5 %. Liegt in den letzten 90 Tagen eine Änderung über 2 % an einem Tag, gibt es keine Wertung.
Solche Sprünge entstehen, wenn Börsen Coins auf Adressen verschieben, die Coin Metrics noch nicht zugeordnet hat. Im Dezember 2026 war das der Fall: Der Bestand fiel um rund 300.000 BTC,
passte aber nicht zu den gemeldeten Zu- und Abflüssen.

## Rückblick („In ähnlicher Lage …“)

`MarketMath.Look` teilt die Werte seit 01.01.2015 in fünf gleich große Stufen und zählt, wie oft Bitcoin nach Tagen in der heutigen Stufe 90 Tage später höher stand.

- Jeder Wert zählt erst ab dem Tag, an dem er veröffentlicht war (`Lag` in `MarketSignals`). Spätere Korrekturen der Statistikämter lassen sich nicht herausrechnen.
- Angegeben ist die Zahl getrennter Phasen, weil aufeinanderfolgende Tage nicht unabhängig sind. Oft sind es weniger als zehn; das trägt keine sichere Vorhersage.
- Zeigt die erste Hälfte der Zeit in eine andere Richtung als die zweite, steht das dabei.
- Spricht die Geschichte deutlich (ab fünf Punkten) und in beiden Hälften gegen die übliche Lesart, weist die Seite darauf hin.

## Berechnete Reihen

- **Bestand des Fonds IBIT:** umlaufende Anteile × Bitcoin je Anteil. Der heutige Wert je Anteil stammt aus der Bestandsliste, früher war er um die Jahresgebühr von 0,25 % höher.
- **Netto-Liquidität:** `WALCL − WTREGEN − RRPONTSYD`.
- **Dominanz:** Anteil am geschätzten Marktwert der Coins in `AltcoinMarket.Coins` und `AltcoinMarket.Stable`. Die Liste enthält auch früher große, heute wertlose Coins. Neue große Coins dort nachtragen.
- **Altcoin-Season-Index:** Anteil der 50 größten Coins (ohne Bitcoin und Stablecoins), die in 90 Tagen besser liefen als Bitcoin; mindestens 30 vergleichbare Coins nötig.

## Grenzen

- Wer Großanleger und wer Privatanleger ist, lässt sich auf der Blockchain nicht frei ablesen. Fonds- und Firmenbestände stehen für die einen, der Bestand auf Börsen ist nur eine Näherung für die anderen.
- Berücksichtigt ist nur der Fonds von BlackRock, der größte seiner Art, nicht alle Bitcoin-Fonds.
