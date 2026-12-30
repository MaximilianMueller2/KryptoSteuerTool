/** Woher die Zahlen kommen. Jede neue Quelle hier eintragen; Bedingungen und Stand in `docs/32-konformitaet.md`, Abschnitt 5. */
export interface SourceGroup {
  readonly title: string;
  readonly from: string;
}

export const SOURCES: readonly SourceGroup[] = [
  { title: 'Kurse von Coins', from: 'Bitvavo, Bitget, Binance, Bybit und OKX. Fehlt dort ein Coin: CoinGecko.' },
  { title: 'Bitcoin und Stimmung', from: 'Coin Metrics, Bitview, alternative.me (Fear & Greed), Wikipedia-Aufrufe (Wikimedia).' },
  { title: 'Aktien und Rohstoffe', from: 'iShares (BlackRock) für Fonds und Indizes, OKX für laufende Kurse, SEC für Zahlen einzelner Firmen.' },
  { title: 'Wirtschaft', from: 'FRED (Federal Reserve Bank of St. Louis), Europäische Zentralbank, OECD, Weltbank, US-Finanzministerium, CFTC, EIA und US-Landwirtschaftsministerium.' },
  { title: 'Weltlage und Meldungen', from: 'Index für geopolitische Risiken von Caldara und Iacoviello, GDELT, Mitteilungen der US-Notenbank und der Europäischen Zentralbank, öffentliche Kanäle bei Telegram, X nur mit deinem eigenen Zugang.' },
  { title: 'Namen von Läden im Finanzplan', from: 'Markenliste von OpenStreetMap (name-suggestion-index). Sie liegt in der App, dafür geht nichts ins Internet.' },
];
