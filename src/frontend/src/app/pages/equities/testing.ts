import { CheckQuestion, CompanyPeriod, EquityCard, EquitySheet, InsiderSummary, ResultDates, StockInfluence } from '../../core/api/equities-api';

export const equityCard = (over: Partial<EquityCard> = {}): EquityCard =>
  ({ id: 'muster', name: 'Muster', ticker: 'MSTR', country: 'USA', sector: 'Technologie', weight: 1.5, priceUsd: 100, priceEur: 80, day: '2026-12-24', ...over });

export const period = (year: number, over: Partial<CompanyPeriod> = {}): CompanyPeriod =>
  ({ end: `${year}-12-31`, quarters: 0, revenue: 1e9, netIncome: 2e8, operatingIncome: 2.5e8, operatingCash: 3e8, capex: 5e7, ...over });

export const missing = (id: CheckQuestion['id'], why: CheckQuestion['missing'] = 'NoNumbers'): CheckQuestion => ({ id, position: null, missing: why, readings: [] });

export const resultDates = (over: Partial<ResultDates> = {}): ResultDates =>
  ({ last: '2026-10-28', next: '2027-01-27', from: '2027-01-25', until: '2027-01-29', offDays: 2, checked: 4, moves: [{ day: '2026-10-28', percent: -6.4 }, { day: '2026-07-29', percent: 3.1 }], usualMove: 1.8, ...over });

export const insider = (over: Partial<InsiderSummary> = {}): InsiderSummary =>
  ({ days: 180, buyers: 0, boughtUsd: 0, sellers: 3, soldUsd: 12e6, plannedSoldUsd: 9e6, unpriced: 0, skipped: 0, buys: [], ...over });

export const influence = (over: Partial<StockInfluence> = {}): StockInfluence => ({
  days: 210, from: '2026-03-03', through: '2026-12-28', market: 31.4, tech: 8.2, own: 60.4, beta: 1.62, recent: { from: '2026-11-27', percent: -8.3, market: -5.1 },
  ownDays: [{ day: '2026-10-29', percent: -6.4, market: 0.3, results: true }, { day: '2026-08-12', percent: 9.1, market: 1.2, results: false }], ...over,
});

/** Alle fünf Fragen beantwortet. */
export const equitySheet = (over: Partial<EquitySheet> = {}): EquitySheet => ({
  card: equityCard(), state: 'Ready', cik: 77, refreshing: false, sec: { hasContact: true, error: null },
  numbers: { name: 'MUSTER CORP', currency: 'USD', shares: 10, years: [period(2023), period(2024, { netIncome: -1e8 }), period(2025)], latest: period(2026, { end: '2026-09-30', quarters: 3 }) },
  check: {
    questions: [
      { id: 'Growth', position: 80, missing: null, readings: [{ id: 'revenueGrowth', value: 14.2, score: 80 }, { id: 'profitGrowth', value: -3, score: 20 }] },
      { id: 'Profit', position: 90, missing: null, readings: [{ id: 'operatingMargin', value: 25, score: 90 }] },
      { id: 'Price', position: 12, missing: null, readings: [{ id: 'pe', value: 41.3, score: 12 }, { id: 'ps', value: 8, score: null }] },
      { id: 'Solid', position: 50, missing: null, readings: [{ id: 'debtYears', value: 2.6, score: 50 }] },
      { id: 'Calm', position: 70, missing: null, readings: [{ id: 'volatility', value: 25, score: 70 }, { id: 'worstFall', value: -12.3, score: null }, { id: 'days', value: 300, score: null }] },
    ],
    marketCapUsd: 1e12, implied: { growthPercent: 18, pastPercent: 14.2 }, warnings: ['Dilution'],
  },
  forecast: {
    ranges: [{ days: 7, p10: -5, p25: -3, p75: 3, p90: 5 }, { days: 30, p10: -10, p25: -5, p75: 5, p90: 11 }],
    records: [{ days: 7, outer: 81, inner: 53, periods: 38 }, { days: 30, outer: 80, inner: 53, periods: 8 }], stocks: 92, measuredOn: '2026-12-28', through: '2026-12-27',
  },
  eventsState: 'Ready', results: resultDates(), insider: insider(), influence: influence(),
  ...over,
});
