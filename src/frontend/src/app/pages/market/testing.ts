import { AiAnalysis } from '../../core/api/ai-api';
import { ForecastView, PatternStats, WaveCount } from '../../core/api/forecast-api';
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
  holders: [
    { from: 10000, to: null, addresses: 93, addressesBefore: 94, bitcoin: 3000000, bitcoinBefore: 2900000 }, { from: 1, to: 10000, addresses: 1000, addressesBefore: 1000, bitcoin: 6000000, bitcoinBefore: 6000000 },
    { from: 0.01, to: 1, addresses: 9000, addressesBefore: 8900, bitcoin: 1000000, bitcoinBefore: 990000 }, { from: 0, to: 0.01, addresses: 89907, addressesBefore: 90000, bitcoin: null, bitcoinBefore: null },
  ],
  extremes: [{ day: '2025-10-06', isTop: true }],
  halvings: ['2020-05-11', '2024-04-20'],
  ...change,
});

export const waveOf = (change: Partial<WaveCount> = {}): WaveCount => ({
  swing: 0.2, setup: 'Third', up: true, target: 280, limit: 100, hits: 17, cases: 20, chance: 0.62,
  points: [{ day: '2023-01-10', price: 100, isTop: false, label: '0' }, { day: '2023-02-10', price: 200, isTop: true, label: '1' }, { day: '2023-03-10', price: 140, isTop: false, label: '2' }], ...change,
});

export const patternOf = (change: Partial<PatternStats> = {}): PatternStats => ({ kind: 'GoldenCross', up: true, cases: 12, right: 8, usual: 0.56, last: { day: '2023-06-01', price: 180, change: -3.5 }, ...change });

export const forecastView = (change: Partial<ForecastView> = {}): ForecastView => {
  const band = (factor: number) => Array.from({ length: 366 }, (_, i) => 200 * factor ** (i / 365));
  return {
    start: '2023-01-01',
    closes: Array.from({ length: 400 }, () => 200),
    outlook: {
      day: '2024-02-04', price: 200, bands: { p10: band(0.5), p25: band(0.75), p50: band(1), p75: band(1.5), p90: band(2) },
      horizons: [30, 90, 365].map((days) => ({ days, upShare: 0.55, inside80: 0.82, inside50: 0.51, checks: 400 })),
      levels: [{ price: 500, factor: 2.5, reached: [0, 0.02, 0.09] }, { price: 100, factor: 0.5, reached: [0.001, 0.05, 0.12] }],
    },
    waves: [waveOf()],
    patterns: [patternOf(), patternOf({ kind: 'DeathCross', up: false, right: 4, usual: 0.44, last: { day: '2024-01-20', price: 210, change: null } })],
    ...change,
  };
};

export const analysisOf = (change: Partial<AiAnalysis> = {}): AiAnalysis => ({
  id: 'a1', createdAtUtc: '2026-12-26T18:00:00Z', model: 'claude-opus-5-6', day: '2026-12-26', price: 87_500, costUsd: 0.42,
  report: {
    summary: 'Ruhige Lage.',
    scenarios: [
      { direction: 'up', probability: 40, reason: 'Zinsen sinken', trigger: 'Kurs über 95.000 $' },
      { direction: 'sideways', probability: 35, reason: 'Wenig Impulse', trigger: 'Ruhiger Handel' },
      { direction: 'down', probability: 25, reason: 'Abflüsse', trigger: 'Kurs unter 80.000 $' },
    ],
    drivers: [{ topic: 'US-Notenbank', effect: 'good', text: 'Zinssenkung erwartet' }, { topic: 'Dollar', effect: 'bad', text: 'Stärker' }],
    chart: 'Die Wellenzählung zeigt abwärts.',
    risks: ['Neue Zölle'],
    events: [{ when: '27.01.2027', what: 'Sitzung der US-Notenbank' }],
    news: [{ text: 'Fed lässt Zinsen gleich', url: 'https://a.example/1' }, { text: 'Ohne Beleg', url: null }],
  },
  base: { up: 0.36, sideways: 0.4, down: 0.24 },
  outcome: null,
  ...change,
});
