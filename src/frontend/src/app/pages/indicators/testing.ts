import { FactorView, IndicatorBoard, IndicatorView, SignalRecord } from '../../core/api/indicator-api';

export const recordOf = (change: Partial<SignalRecord> = {}): SignalRecord => ({
  id: 'mayer-low', indicator: 'mayer', up: true, level: 0.8, verdict: 'Helped',
  halves: [{ from: 1999, to: 2010, markets: 22, better: 21, gain: 20, cases: 6 }, { from: 2011, to: 2025, markets: 14, better: 14, gain: 29, cases: 8 }], ...change,
});
const mixed = [{ from: 1999, to: 2010, markets: 22, better: 16, gain: 2, cases: 11 }, { from: 2011, to: 2025, markets: 24, better: 0, gain: -2.3, cases: 15 }];
export const recordsOf = (): SignalRecord[] => [
  recordOf({ id: 'rsi-high', indicator: 'rsi', up: false, level: 70, verdict: 'Useless', halves: mixed }), recordOf({ id: 'above-200', indicator: 'ma200', level: null, verdict: 'Mixed', halves: mixed }), recordOf(),
  recordOf({ id: 'relative-up', indicator: 'relative', level: 0, verdict: 'Thin', halves: [{ from: 1999, to: 2010, markets: 0, better: 0, gain: 0, cases: 0 }, mixed[1]] }),
];

export const boardOf = (change: Partial<IndicatorBoard> = {}): IndicatorBoard => ({
  class: 'Stocks', currency: 'EUR', records: recordsOf(), monthRecords: [], missing: [],
  assets: [{ id: 'world', name: 'Aktien weltweit', note: '', group: '', monthly: false, day: '2026-12-24', active: ['above-200'] }, { id: 'germany', name: 'Deutschland', note: '', group: 'Europa', monthly: false, day: '2026-12-24', active: [] }], ...change,
});

/** 300 Handelstage: Der Kurs steigt gleichmäßig von 101 auf 400, der 50-Day MA kreuzt am 200. Tag nach oben. */
export const valueView = (change: Partial<IndicatorView> = {}): IndicatorView => {
  const closes = Array.from({ length: 300 }, (_, i) => 101 + i);
  const from = (start: number, value: (i: number) => number) => closes.map((_, i) => (i < start ? null : value(i)));
  return {
    id: 'germany', name: 'Deutschland', note: 'Fonds auf den deutschen Markt', monthly: false, currency: 'EUR', unit: null, start: '2025-11-03', days: closes.map((_, i) => Math.floor(i / 5) * 7 + (i % 5)), closes, compared: 'Aktien weltweit', active: ['mayer-low', 'rsi-high'],
    lines: {
      ma50: from(49, (i) => (i < 200 ? 90 : 380)), ma200: from(199, () => 320), week200: closes.map(() => null), mayer: from(199, (i) => closes[i] / 320), rsi: from(14, () => 74), weekRsi: from(80, () => 28), macd: from(25, () => 1), macdSignal: from(33, () => 2),
      bandLower: from(19, (i) => closes[i] - 10), bandUpper: from(19, (i) => closes[i] + 10), bandPosition: from(19, () => 50), drawdown: from(260, () => -12), momentum: from(260, () => 25), volatility: from(30, () => 14), relative: from(90, () => -3.4),
    },
    months: [{ year: 2025, month: 12, change: 0.05, running: false }, { year: 2026, month: 12, change: 0.02, running: true }], ...change,
  };
};

/** Deutschland mit hohem Buffett Indicator (dort umgekehrt) und Angst. */
export const factorOf = (change: Partial<FactorView> = {}): FactorView => ({
  id: 'germany', name: 'Deutschland', active: ['buffett-high', 'mood-fear'], missing: [],
  lines: [
    { id: 'buffett', start: '1957-06-30', days: [0, 31], values: [50, 246.7], rank: 99.5 }, { id: 'vix', start: '1999-01-04', days: [0, 1], values: [20, 31.5], rank: 97 }, { id: 'mood', start: '2006-03-06', days: [0, 1], values: [50, 18], rank: 10 },
    { id: 'curve', start: '2026-10-31', days: [0, 30], values: [0.2, -0.4], rank: 5 }, { id: 'yield10', start: '2026-10-29', days: [0, 2], values: [4, 4.1], rank: 40 }, { id: 'shortRate', start: '2026-10-30', days: [0, 1], values: [4.4, 4.5], rank: 45 },
  ],
  records: [
    recordOf({ id: 'buffett-high', indicator: 'buffett', up: false, level: 80, verdict: 'Helped', halves: [{ from: 1999, to: 2010, markets: 22, better: 0, gain: -3.7, cases: 12 }, { from: 2011, to: 2025, markets: 24, better: 4, gain: -2, cases: 15 }] }),
    recordOf({ id: 'mood-fear', indicator: 'mood', level: 20 }),
  ],
  own: [{ id: 'buffett-high', first: 4.6, second: 1.5 }, { id: 'mood-fear', first: null, second: 15 }],
  later: [{ indicator: 'buffett', years: 10, now: 'high', halves: [{ from: 1977, to: 1993, cases: 2, groups: [{ key: 'low', months: 111, yearly: 6.6 }, { key: 'middle', months: 76, yearly: 8 }, { key: 'high', months: 13, yearly: 5.7 }] }, { from: 1994, to: 2016, cases: 3, groups: [{ key: 'low', months: 0, yearly: null }, { key: 'middle', months: 17, yearly: 7 }, { key: 'high', months: 258, yearly: 2.5 }] }] }],
  season: { from: 1999, split: 2011, to: 2026, steady: 7, months: Array.from({ length: 12 }, (_, i) => ({ month: i + 1, first: i % 2 ? 1 : -1, second: 0.5 })) },
  winter: { verdict: 'Helped', halves: [{ from: 1999, to: 2010, markets: 22, better: 21, gain: 7.4, cases: 12 }, { from: 2011, to: 2026, markets: 24, better: 20, gain: 4, cases: 16 }] }, ...change,
});
