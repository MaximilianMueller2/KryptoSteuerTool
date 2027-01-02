/**
 * Was mit einem möglichen Einfluss auf den Kurs geschieht. `counts`: steckt in der Rechnung, `shape`: formt Pfeile, Zonen oder Anzeigen, ändert aber keine Chance,
 * `tested`: im Rückblick geprüft, ohne Nutzen, `ai`: fragt die KI ab, `missing`: nicht berücksichtigt.
 */
export type FactorUse = 'counts' | 'shape' | 'tested' | 'ai' | 'missing';
export interface Factor { name: string; use: FactorUse; note?: string }
export interface FactorGroup { name: string; factors: Factor[] }

const list = (use: FactorUse, ...names: (string | [string, string])[]): Factor[] => names.map((n) => (typeof n === 'string' ? { name: n, use } : { name: n[0], use, note: n[1] }));

/** Stand 27.12.2026; Belege in docs/12-prognose.md. Nach jeder Änderung an Einflüssen, Prüfungen oder am Auftrag der KI anpassen. */
export const FACTORS: FactorGroup[] = [
  { name: 'Wirtschaft & Notenbanken', factors: [
    ...list('counts', 'Leitzins der Fed', 'Inflation (CPI)', 'Arbeitslosenquote', 'Frühindikator der OECD', 'Rezessionswahrscheinlichkeit'),
    ...list('tested', 'Leitzins der EZB', 'Kerninflation (CPI, PCE)', 'BIP-Wachstum', 'Staatsschulden', 'Zinskurve', ['Zinserwartung', '2-jährige Zinsen gegen Leitzins']),
    ...list('ai', 'Erwartete Zinsschritte', 'Daten gegen Erwartung', 'US-Haushalt'),
  ] },
  { name: 'Liquidität', factors: [
    ...list('counts', 'Fed-Bilanz', 'Reverse Repo (RRP)', 'Treasury General Account', 'Realzinsen', 'Dollar', 'Geldmenge M2 der USA'),
    ...list('tested', 'Bilanzen von EZB und Bank of Japan', 'Stablecoins'),
    ...list('ai', 'Weltweite Geldmenge', 'Kapitalflüsse'),
  ] },
  { name: 'Chart & Handel', factors: [
    ...list('counts', '50- und 200-Tage-Schnitt', '200-Wochen-Schnitt', 'Trend über 90 Tage'),
    ...list('shape', ['Support & Resistance', 'formen die Pfeile'], 'Trendlinien & Kanäle', 'Steigende Hochs und Tiefs', 'Elliott-Wellen', ['Open Interest & Liquidationen', 'geschätzte Bereiche unter „Günstige Zonen“']),
    ...list('tested', 'RSI', 'MACD', '100-Tage-Schnitt', 'Handelsvolumen', 'Death Cross allein'),
    ...list('ai', 'Funding Rates'),
    ...list('missing', ['Orderbook', 'keine frei verfügbare Vergangenheit'], ['Volumenprofil', 'braucht Handelsdaten je Kurs']),
  ] },
  { name: 'Bitcoin-Netzwerk', factors: [
    ...list('counts', 'MVRV & Realized Price', 'Wale & Kleinanleger', 'Adressen mit Guthaben', ['Long-Term Holder', 'LTH-SOPR, RHODL'], 'Einnahmen der Miner (Puell)', 'Abstand zum Halving'),
    ...list('tested', 'Aktive Adressen', 'Transaktionen & Gebühren', 'Hashrate & Difficulty', 'Bestand auf Börsen', 'Zu- und Abflüsse der Börsen'),
    ...list('ai', ['Zuflüsse aller Bitcoin-Fonds', 'die App zeigt nur den größten Fonds, IBIT']),
  ] },
  { name: 'Andere Coins', factors: [
    ...list('counts', 'Bitcoin-Prognose', 'Empfindlichkeit gegenüber Bitcoin', 'Korrekturphasen von Bitcoin'),
    ...list('tested', 'Eigenes MVRV', 'Aktive Nutzer', 'Transaktionen & Gebühren', 'Umlaufmenge & Inflation', 'Bitcoin-Dominanz', 'Altcoin Season'),
    ...list('ai', 'Token Unlocks', 'Angelegtes Kapital (TVL)', 'Upgrades & Entwickler', 'Konkurrenz'),
  ] },
  { name: 'Stimmung', factors: [
    ...list('counts', 'Fear & Greed', 'VIX', ['Öffentliches Interesse', 'Wikipedia statt Google Trends, das keine offene Schnittstelle hat']),
    ...list('ai', 'Put/Call Ratio', 'COT Report', 'Long/Short-Verhältnis', 'Google Trends'),
  ] },
  { name: 'Andere Märkte', factors: [
    ...list('counts', 'Nasdaq 100'),
    ...list('tested', 'S&P 500', '10- und 2-jährige US-Zinsen', 'Gold & Silber', 'Öl', 'Kupfer', 'Wechselnde Korrelation mit Aktien'),
  ] },
  { name: 'Nachrichten & Risiken', factors: [
    ...list('missing', ['Nachrichtenlage', 'kein freies Archiv; die App zählt selbst mit und prüft nach einem Jahr mit Meldungen, ob es hilft']),
    ...list('ai', 'Regulierung', 'Geopolitik', 'Politische Entscheidungen', 'Unternehmen & Staaten', 'Technologie', 'Systemische Risiken'),
    ...list('tested', 'US-Wahlen', 'Unsicherheit in US-Zeitungen', 'Wikipedia-Interesse an Krieg und Zöllen'),
    ...list('missing', ['Schwarze Schwäne', 'lassen sich nicht vorhersagen; die Spannen kennen nur Ausschläge, die es schon gab']),
  ] },
  { name: 'Vergangenheit', factors: [
    ...list('counts', 'Alle Tageskurse', 'Vierjahreszyklus', 'Aktuelle Schwankung', ['Backtesting & Walk-Forward', 'jede Trefferquote nur aus damals Bekanntem']),
    ...list('tested', 'Saisonalität', 'Ähnliche Marktphasen'),
  ] },
];
