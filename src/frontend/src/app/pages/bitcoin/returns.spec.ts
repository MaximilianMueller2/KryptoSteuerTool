import { monthStats, yearRows, yearStats } from './returns';

describe('Monatsrenditen', () => {
  const m = (year: number, month: number, change: number, running = false) => ({ year, month, change, running });
  const months = [m(2022, 11, 0.1), m(2022, 12, -0.5), m(2024, 12, 0.9), m(2026, 11, 0.3), m(2026, 12, 0.5, true)];

  it('ordnet Jahre und filtert nach dem Wahlzyklus', () => {
    expect(yearRows(months, 'all').map((r) => r.year)).toEqual([2026, 2024, 2022]);
    const rows = yearRows(months, 'midterm');
    expect(rows.map((r) => [r.year, r.running])).toEqual([[2026, true], [2022, false]]);
    expect(rows[1].total).toBeCloseTo(-0.45);
    expect(rows[1].months[0]).toBeNull();
  });

  it('mittelt ohne den laufenden Monat', () => {
    const stats = monthStats(yearRows(months, 'midterm'));
    expect(stats[10]).toEqual({ mean: 0.2, deviation: expect.closeTo(0.1414, 3), up: 2, count: 2 });
    expect(stats[11]).toEqual({ mean: -0.5, deviation: null, up: 0, count: 1 });
    expect(stats[0]).toBeNull();
    expect(yearStats(yearRows(months, 'all'))).toBeNull();
  });
});
