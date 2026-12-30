# Bitget-Fixtures

**Synthetisch, nicht aufgezeichnet.** Diese Bündel sind von Hand aus dem dokumentierten Antwortschema der Bitget-API
(V2 klassisch, V3 UTA; Quelle: `bitget-api` 3.2.6, Stand 20.10.2026) abgeleitet. Sie enthalten keine echten Daten
und keine Keys. Liegen echte Antworten vor, wird nur ihr Aufbau übernommen, nie ihr Inhalt.

## Bitget-CSV (Futures)

- `futures-usdtm-start.csv`: **erfunden** (100 Zeilen, Kontostand beginnt bei 0 und ist lückenlos, Funding kurz nach 2, 10 und 18 Uhr).
  Nur der Aufbau entspricht dem USDT-M-Futures-Export: BOM, CRLF, neueste Zeile zuerst, Tabulator vor der Order-Nummer, Zeitzone UTC+2.
- `futures-usdtm-mixed.csv`: synthetisch, deckt `adjust_*`, `user_grants_issue`, unbekannten Typ, Liquidation und Funding ab; Kontostand lückenlos.
- `futures-usdtm-gap.csv`: wie `mixed`, aber eine Zeile entfernt (Kontostand-Lücke).
