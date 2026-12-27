import { CoinAspect, CoinCard, CoinFacts, CoinProfile, CoinSheet } from '../../core/api/coins-api';
import { ASPECTS } from './coin-readings';

export const facts = (over: Partial<CoinFacts> = {}): CoinFacts => ({
  priceEur: 46_405, marketCapEur: 933_864_508_320, rank: 1, volumeEur: 11_787_962_187, change24h: 0.7, change1y: -43.2, fromHigh: -56.9, highOn: '2025-10-06',
  circulating: 20_000_000, totalSupply: 20_000_000, maxSupply: 21_000_000, atUtc: '2026-12-27T10:00:00Z', ...over,
});

const ids = ASPECTS.map((a) => a.id);
const ratings = (values: (number | null)[]) => ids.map((aspect: CoinAspect, i) => ({ aspect, value: values[i] }));

export const card = (symbol: string, values: (number | null)[], over: Partial<CoinCard> = {}): CoinCard => ({
  symbol, name: symbol + '-Name', aliases: [], group: 'Platform', since: 2020, summary: `Was ${symbol} ist.`, scores: ratings(values), facts: facts(), ...over,
});

export const cards: CoinCard[] = [
  card('NEU', [1, 1, 5, 2, 4, null, 1], { since: 2025, facts: facts({ rank: 90 }) }),
  card('BTC', [5, 3, 1, 5, 5, 1, 5], { group: 'Money', since: 2009, name: 'Bitcoin' }),
  card('S', [2, 1, 5, 2, null, 4, 2], { aliases: ['FTM'], since: 2019, facts: null }),
];

export const profile = (over: Partial<CoinProfile> = {}): CoinProfile => ({
  symbol: 'BTC', name: 'Bitcoin', aliases: [], group: 'Money', since: 2009, summary: 'Digitales Geld.', what: 'Senden und aufbewahren.', who: 'Satoshi Nakamoto.', vision: 'Geld ohne Staat.',
  world: 'Schutz vor Inflation.', now: 'Größter Coin.', next: 'Wertspeicher.', improve: 'Quantenschutz.', strengths: ['Feste Menge', 'Bewährt'], risks: ['Quantencomputer', 'Mining-Pools'],
  scores: ratings([5, 3, 1, 5, 5, 1, null]).map((s) => ({ ...s, why: `Grund ${s.aspect}` })), sources: [{ title: 'Quelle', url: 'https://quelle.example' }], asOf: '2026-12-27', ...over,
});

export const sheet = (over: Partial<CoinSheet> = {}): CoinSheet => ({ symbol: 'BTC', profile: profile(), brief: null, facts: facts(), ...over });
