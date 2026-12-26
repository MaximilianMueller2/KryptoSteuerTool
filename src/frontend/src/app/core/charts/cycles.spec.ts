import { cycleLines, smooth } from './cycles';

describe('Zyklen übereinander', () => {
  const marks = { halvings: ['2026-01-02', '2026-01-05'], extremes: [{ day: '2026-01-03', isTop: true }] };

  it('beginnt jeden Zyklus bei Tag 0, den laufenden zuerst', () => {
    const lines = cycleLines([1, 2, 4, 8, 16, 32], '2026-01-01', marks, 'halving');
    expect(lines.map((l) => l.values)).toEqual([[16, 32], [2, 4, 8]]);
    expect(lines[0].width).toBeGreaterThan(lines[1].width!);
    expect(cycleLines([1, 2, 4, 8, 16, 32], '2026-01-01', marks, 'halving', true)[1].values).toEqual([1, 2, 4]);
  });

  it('lässt Zyklen ohne Werte weg und behält die Farben', () => {
    const [only] = cycleLines([null, null, null, null, 5, 6], '2026-01-01', marks, 'halving');
    expect(only.color).toBe('var(--ks-price)');
    const [old] = cycleLines([1, 2, 3, 4], '2026-01-01', marks, 'halving');
    expect(old.color).toBe('var(--ks-c1)');
    expect(cycleLines([1], '2026-01-01', marks, 'low')).toEqual([]);
  });

  it('glättet über Lücken hinweg', () => expect(smooth([2, 4, null, 6], 2)).toEqual([2, 3, null, 6]));
});
