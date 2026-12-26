import { MarketSignal, MarketView } from '../../core/api/market-api';

export const signalOf = (change: Partial<MarketSignal> = {}): MarketSignal => ({
  id: 'mvrv', area: 'valuation', name: 'MVRV', reading: 'Der Kurs liegt nahe am Einstand.', tone: 1, why: 'Erklärung', evidence: { days: 90, upShare: 0.7, usualShare: 0.6, episodes: 9, stable: true }, ...change,
});

/** Kleiner, vollständiger Stand für Tests. */
export const marketView = (change: Partial<MarketView> = {}): MarketView => ({
  start: '2000-01-01',
  series: { 'btc-mvrv': { days: [9000, 9001, 9002], values: [1, 1.1, 1.2] }, 'fred-USREC': { days: [0, 31, 60, 91], values: [0, 1, 1, 0] } },
  signals: [signalOf(), signalOf({ id: 'debt', area: 'economy', name: 'Schulden', tone: null, evidence: null }), signalOf({ id: 'vix', area: 'stocks', name: 'VIX', tone: -1 })],
  treasuries: { total: 1000, holders: [{ name: 'Groß', country: 'US', bitcoin: 500 }, { name: 'Klein', country: 'DE', bitcoin: 50 }] },
  news: [{ title: 'Fed holds rates', url: 'https://a.example/1', source: 'a.example', atUtc: '2026-12-26T10:00:00Z' }],
  sources: [{ id: 'btc-onchain', provider: 'Coin Metrics (Community)', website: 'https://coinmetrics.io/', checkedAtUtc: '2026-12-26T12:00:00Z', error: null }],
  refreshing: false,
  ...change,
});
