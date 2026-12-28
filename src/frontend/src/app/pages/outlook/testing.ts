import { AssetHorizon, AssetOutlookView, OutlookBoard, OutlookRange } from '../../core/api/outlook-api';

export const rangeOf = (scale = 1, change: Partial<OutlookRange> = {}): OutlookRange => ({ low: -0.13 * scale, lowMid: -0.02 * scale, mid: 0.09 * scale, highMid: 0.19 * scale, high: 0.27 * scale, up: 0.72, rise: 0.4, fall: 0.12, ...change });
export const horizonOf = (months: number, change: Partial<AssetHorizon> = {}): AssetHorizon => ({ months, state: 'Shown', range: rangeOf(Math.sqrt(months / 12)), record: { inside: 0.78, insideAll: 0.79, periods: 24, from: 2002, miss: 0.103, plainMiss: 0.15, width: 0.45 }, ...change });

/** 300 Handelstage bis zum Schlusskurs 100; ein Zeitraum ist nicht verlässlich, einer zu kurz belegt. */
export const outlookView = (change: Partial<AssetOutlookView> = {}): AssetOutlookView => ({
  id: 'germany', name: 'Deutschland', note: '', group: 'Europa', monthly: false, currency: 'EUR', unit: null, price: 100, start: '2025-11-03',
  days: Array.from({ length: 300 }, (_, i) => Math.floor(i / 5) * 7 + (i % 5)), closes: Array.from({ length: 300 }, (_, i) => 70.1 + i / 10),
  outlook: {
    day: '2026-12-24', growth: 0.072, swing: 0.3, usualSwing: 0.2, pull: null,
    horizons: [horizonOf(1), horizonOf(3), horizonOf(6), horizonOf(12), horizonOf(24), horizonOf(36, { state: 'Unsure', range: null, record: { ...horizonOf(36).record!, inside: 0.69 } }), horizonOf(60, { state: 'Thin', range: null, record: null })],
    dips: [{ months: 3, half: -0.06, quarter: -0.13, tenth: -0.21, hitHalf: 0.46, hitQuarter: 0.22, hitTenth: 0.08 }, { months: 12, half: -0.1, quarter: -0.22, tenth: -0.38, hitHalf: 0.46, hitQuarter: 0.18, hitTenth: 0.08 }],
  },
  buy: {
    mark: '200-week', markPrice: 75, trust: 'Good', zone: -1, since: '1999-01-01', usualUp: 0.7, usualGain: 0.07, past: { days: 900, phases: 4, upShare: 0.76, gain: 0.14 }, check: null, waiting: [],
    zones: [{ from: 54, to: 64, rarity: 0.1, days: 500, phases: 4, upShare: 0.76, gain: 0.14, drop: -0.12, reached: [0.008, 0.046] }, { from: 45, to: 54, rarity: 0.05, days: 200, phases: 3, upShare: 0.84, gain: 0.19, drop: -0.1, reached: [0.003, 0.008] }, { from: null, to: 45, rarity: 0.02, days: 90, phases: 2, upShare: 1, gain: 0.41, drop: -0.08, reached: [0, 0.001] }],
  }, ...change,
});

export const outlookBoard = (change: Partial<OutlookBoard> = {}): OutlookBoard => ({
  class: 'Stocks', currency: 'EUR', missing: [],
  assets: [
    { id: 'world', name: 'Aktien weltweit', note: '', group: '', monthly: false, day: '2026-12-24', year: rangeOf(0.8) }, { id: 'germany', name: 'Deutschland', note: '', group: 'Europa', monthly: false, day: '2026-12-24', year: rangeOf() },
    { id: 'spain', name: 'Spanien', note: '', group: 'Europa', monthly: false, day: '2026-12-24', year: null },
  ], ...change,
});
