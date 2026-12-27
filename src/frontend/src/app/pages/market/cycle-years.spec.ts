import { addDays } from '../../core/charts/scales';
import { phaseOf, yearRanges } from './cycle-years';

describe('Zyklus nach Jahren', () => {
  it('teilt Jahre in Bärenmarkt, Übergang und Bullenmarkt', () => {
    expect([2014, 2018, 2022, 2026].map(phaseOf)).toEqual(Array(4).fill('bear'));
    expect([2019, 2023, 2027].map(phaseOf)).toEqual(Array(3).fill('turn'));
    expect([2016, 2017, 2024, 2025, 2028].map(phaseOf)).toEqual(Array(5).fill('bull'));
  });

  it('nennt je Jahr den tiefsten und höchsten Kurs', () => {
    const values = [5, 3, 9, 7];
    expect(yearRanges(4, (i) => addDays('2025-12-30', i), (i) => values[i] - 1, (i) => values[i])).toEqual([
      { year: 2025, phase: 'bull', low: 2, high: 5 }, { year: 2026, phase: 'bear', low: 6, high: 9 },
    ]);
  });
});
