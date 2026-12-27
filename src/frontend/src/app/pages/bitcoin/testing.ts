import { BitcoinView, LineName } from '../../core/api/bitcoin-api';
import { addDays } from '../../core/charts/scales';

const names: LineName[] = ['day50', 'day200', 'week200', 'week20', 'week21', 'year2', 'year2x5', 'pi111', 'pi350x2', 'strength', 'balanced', 'terminal'];

/** Kleiner, vollständiger Stand für Tests: 800 Tage bis 26.12.2026, Kurs steigt gleichmäßig von 20.000 auf 99.900 $. */
export function bitcoinView(change: Partial<BitcoinView> = {}): BitcoinView {
  const days = 800;
  const closes = Array.from({ length: days }, (_, i) => 20000 + i * 100);
  const start = addDays('2026-12-26', 1 - days);
  const lines = Object.fromEntries(names.map((n) => [n, closes.map((c, i) => (i < 100 ? null : n === 'strength' ? 0.5 : c * 0.8))])) as BitcoinView['lines'];
  lines.year2x5 = lines.year2.map((v) => (v === null ? null : v * 5));
  lines.pi350x2 = lines.pi111.map((v) => (v === null ? null : v * 1.25));
  lines.terminal = lines.balanced.map((v) => (v === null ? null : v * 5));
  return {
    start, closes, filledDays: 0, price: { usd: 100000, eur: 85000, change24h: 1.5, atUtc: '2026-12-26T12:00:00Z' }, lines,
    rainbow: { slope: 5.7, intercept: -17, edges: Array.from({ length: 10 }, (_, i) => -0.9 + i * 0.2) }, rainbowPosition: 0.4,
    extremes: [{ day: addDays(start, 10), price: 21000, isTop: true, confirmed: true }, { day: addDays(start, 400), price: 60000, isTop: false, confirmed: true }],
    halvings: ['2012-11-28', '2016-07-09', '2020-05-11', '2024-04-20'],
    theory: { halvingToTop: { min: 371, max: 546 }, topToLow: { min: 364, max: 406 }, nextHalving: '2028-04-20', nextLow: { from: '2026-10-05', to: '2026-11-16' }, nextTop: { from: '2029-04-26', to: '2029-10-18' } },
    piCrosses: ['2025-04-12'],
    fearGreed: [{ day: '2026-12-25', value: 30 }, { day: '2026-12-26', value: 22 }],
    fedRate: [{ day: '2008-12-16', value: 0.25 }, { day: '2026-01-10', value: 4 }, { day: '2026-12-10', value: 3.75 }, { day: '2026-12-26', value: 3.75 }],
    fedBalance: [{ day: addDays(start, 0), value: 7e6 }, { day: addDays(start, 400), value: 6e6 }, { day: '2026-12-26', value: 6.6e6 }],
    gauge: { value: 34, rainbow: 40, twoYear: 40, fearGreed: 22 },
    sources: [{ id: 'btc-usd-history', provider: 'Coin Metrics (Community)', website: 'https://coinmetrics.io/', checkedAtUtc: '2026-12-26T12:00:00Z', error: null }],
    ...change,
  };
}
