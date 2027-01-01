import { MarketSource } from '../../../core/api/market-api';

export type MarketClass = 'crypto' | 'stocks' | 'commodities';

/** Was fehlt, wenn eine Quelle nicht antwortet, und auf welchen Seiten das jemanden betrifft. */
interface Topic { ids: string[]; what: string; classes: MarketClass[] }

const TOPICS: Topic[] = [
  { ids: ['usda-reserves'], what: 'Vorräte an Getreide, Soja, Kaffee und Zucker', classes: ['commodities'] },
  { ids: ['eia-stocks', 'eia-storage'], what: 'Öl- und Gaslager der USA', classes: ['commodities'] },
  { ids: ['worldbank'], what: 'langjährige Rohstoffpreise', classes: ['commodities'] },
  { ids: ['okx-metals', 'iau', 'slv', 'gsg'], what: 'Preise von Edelmetallen und Rohstoffen', classes: ['commodities'] },
  { ids: ['cftc'], what: 'Positionen am Terminmarkt', classes: ['stocks', 'commodities'] },
  { ids: ['oecd'], what: 'Wirtschaftsdaten der Länder', classes: ['stocks', 'commodities'] },
  { ids: ['geopolitical-risk', 'excess-bond-premium', 'ecb-stress', 'treasury-auctions'], what: 'einzelne Werte im Black-Swan-Barometer', classes: ['stocks'] },
  { ids: ['ecb'], what: 'Wechselkurse', classes: ['stocks', 'commodities'] },
  { ids: ['btc-onchain', 'btc-addresses', 'btc-signals', 'btc-history', 'btc-recent', 'btc-balanced', 'btc-terminal'], what: 'Bitcoin: Bestände und Bewertung', classes: ['crypto'] },
  { ids: ['fear-greed'], what: 'Fear & Greed Index', classes: ['crypto'] },
  { ids: ['altcoin-rotation', 'altcoins', 'coin-prices'], what: 'Kurse der Altcoins', classes: ['crypto'] },
  { ids: ['wikipedia'], what: 'Aufmerksamkeit für Bitcoin', classes: ['crypto'] },
  { ids: ['ibit'], what: 'Bitcoin-Fonds', classes: ['crypto'] },
  { ids: ['treasuries-btc'], what: 'Bitcoin-Bestände von Unternehmen', classes: ['crypto'] },
];
/** Alle übrigen Quellen sind Fonds und Indizes einzelner Aktienmärkte. */
const MARKETS: Omit<Topic, 'ids'> = { what: 'Kurse einzelner Aktienmärkte', classes: ['stocks'] };

export interface Gap { what: string; provider: string; reason: string; checkedAtUtc: string | null; nextAtUtc: string | null; checking: boolean }

/** Je Thema und Anbieter eine Zeile, damit dreißig Fonds derselben Quelle nicht dreißigmal dastehen. */
export function gapsOf(sources: MarketSource[], only: MarketClass | null = null): Gap[] {
  const gaps = new Map<string, Gap>();
  for (const s of sources) {
    const topic = TOPICS.find((t) => t.ids.includes(s.id)) ?? MARKETS;
    if (!s.error || !s.outdated || (only && !topic.classes.includes(only))) continue;
    const key = `${topic.what}|${s.provider}`;
    const known = gaps.get(key);
    gaps.set(key, { what: topic.what, provider: s.provider, reason: s.error, checkedAtUtc: s.checkedAtUtc, nextAtUtc: s.nextAtUtc ?? null, checking: !!s.checking || !!known?.checking });
  }
  return [...gaps.values()];
}
