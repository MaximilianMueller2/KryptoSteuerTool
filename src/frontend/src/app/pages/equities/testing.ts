import { CheckQuestion, CompanyPeriod, EquityCard, EquitySheet } from '../../core/api/equities-api';

export const equityCard = (over: Partial<EquityCard> = {}): EquityCard =>
  ({ id: 'muster', name: 'Muster', ticker: 'MSTR', country: 'USA', sector: 'Technologie', weight: 1.5, priceUsd: 100, priceEur: 80, day: '2026-12-24', ...over });

export const period = (year: number, over: Partial<CompanyPeriod> = {}): CompanyPeriod =>
  ({ end: `${year}-12-31`, quarters: 0, revenue: 1e9, netIncome: 2e8, operatingIncome: 2.5e8, operatingCash: 3e8, capex: 5e7, ...over });

export const missing = (id: CheckQuestion['id'], why: CheckQuestion['missing'] = 'NoNumbers'): CheckQuestion => ({ id, position: null, missing: why, readings: [] });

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
  ...over,
});
